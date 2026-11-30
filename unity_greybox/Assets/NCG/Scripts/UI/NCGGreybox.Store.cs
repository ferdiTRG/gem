using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

// In-game Purchase (Top Up) Store using the 3 pixel-art bundle panels from Assets/NCG/topup_assets/.
// Coordinates follow topup_layout.json: 80x144 panel, 64x64 4-frame hero at (8,19),
// text rows at (26,90), (26,103), (26,116), and 66x15 green buy button at (7,125).
public partial class NCGGreybox
{
    const string StoreResourceDir = "NCGStore/";
    const string PendingOrderPrefKey = "NCG_PendingOrder_v1";
    const float BundlePanelW = 80f, BundlePanelH = 144f;
    const float StoreHeroFps = 6f;

    [Header("Payment Backend (Cloudflare Workers + D1)")]
    [Tooltip("URL Cloudflare Worker payment backend, mis. https://ncg-payment-backend.<akun>.workers.dev atau http://127.0.0.1:8787 (JANGAN pernah taruh Midtrans Server Key di Unity!).")]
    public string paymentBackendUrl = "";

    [Serializable] class CreateOrderResponse { public bool ok; public string order_id, order_token, bundle_id, snap_token, redirect_url, status, error; public int gross_amount; }
    [Serializable] class OrderStatusResponse { public bool ok; public string order_id, bundle_id, status, transaction_status, payment_type, error; public bool claimed, claimable; public int gross_amount; }
    [Serializable] class ServerRewardPayload { public string bundle_id, bonus_pack_id; public int coins, fragments, bonus_pack_count; }
    [Serializable] class ClaimOrderResponse { public bool ok; public string order_id, claimed_at, error; public bool already_claimed; public ServerRewardPayload reward; }
    [Serializable] class PendingOrderLocal { public string order_id, order_token, bundle_id, redirect_url, owner_save_key, owner_username; }

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void NCG_OpenCheckoutOverlay(string url, string label);
    [DllImport("__Internal")] static extern void NCG_CloseCheckoutOverlay();
#endif

    static void OpenCheckoutLink(string url, string label)
    {
        if (string.IsNullOrEmpty(url)) return;
#if UNITY_WEBGL && !UNITY_EDITOR
        NCG_OpenCheckoutOverlay(url, label);
#else
        Application.OpenURL(url);
#endif
    }

    static void CloseCheckoutLinkOverlay()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        NCG_CloseCheckoutOverlay();
#endif
    }

    bool HasMidtransConfig() { return !string.IsNullOrEmpty(paymentBackendUrl) && !string.IsNullOrEmpty(paymentBackendUrl.Trim()); }

    class PurchaseBundle
    {
        public string id;
        public string name;
        public string priceLabel;
        public int priceIdr;
        public string panelSprite;
        public string heroSheet;
        public string badgeSprite;
        public float badgeW, badgeH;
        public int coins;
        public int fragments;
        public string bonusPackId;
        public int bonusPackCount;
        public Color accentColor;
    }

    class StoreHeroAnim
    {
        public Image image;
        public Sprite[] frames;
        public float phase;
    }

    static readonly PurchaseBundle[] StoreBundles =
    {
        new PurchaseBundle
        {
            id = "mini",
            name = "MINI BUNDLE",
            priceLabel = "Rp 18.000",
            priceIdr = 18000,
            panelSprite = "bundle_panel_mini",
            heroSheet = "hero_mini_idle",
            badgeSprite = null,
            coins = 50000,
            fragments = 100,
            bonusPackId = "ultimate",
            bonusPackCount = 1,
            accentColor = new Color(.84f, .52f, .24f, 1f)
        },
        new PurchaseBundle
        {
            id = "mega",
            name = "MEGA BUNDLE",
            priceLabel = "Rp 34.000",
            priceIdr = 34000,
            panelSprite = "bundle_panel_mega",
            heroSheet = "hero_mega_idle",
            badgeSprite = "badge_popular",
            badgeW = 33f,
            badgeH = 9f,
            coins = 150000,
            fragments = 300,
            bonusPackId = "ultimate",
            bonusPackCount = 3,
            accentColor = new Color(.76f, .84f, .94f, 1f)
        },
        new PurchaseBundle
        {
            id = "ultra",
            name = "ULTRA BUNDLE",
            priceLabel = "Rp 54.000",
            priceIdr = 54000,
            panelSprite = "bundle_panel_ultra",
            heroSheet = "hero_ultra_idle",
            badgeSprite = "badge_best_value",
            badgeW = 44f,
            badgeH = 9f,
            coins = 400000,
            fragments = 800,
            bonusPackId = "ultimate",
            bonusPackCount = 8,
            accentColor = new Color(1f, .82f, .22f, 1f)
        }
    };

    readonly List<string> purchasedBundles = new List<string>();
    readonly List<StoreHeroAnim> storeHeroAnims = new List<StoreHeroAnim>();
    GameObject storeRoot;
    GameObject storeConfirmRoot;
    Text storeNoticeText;
    Coroutine midtransPollRoutine;
    Text midtransStatusLabel;

    static Sprite LoadStoreSprite(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        Texture2D t = Resources.Load<Texture2D>(StoreResourceDir + name);
        if (t == null) return null;
        t.filterMode = FilterMode.Point;
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 16f);
    }

    static Sprite[] LoadStoreSheet(string name, int frames)
    {
        if (string.IsNullOrEmpty(name)) return null;
        Texture2D t = Resources.Load<Texture2D>(StoreResourceDir + name);
        if (t == null) return null;
        t.filterMode = FilterMode.Point;
        int fw = t.width / frames;
        Sprite[] list = new Sprite[frames];
        for (int i = 0; i < frames; i++)
            list[i] = Sprite.Create(t, new Rect(i * fw, 0, fw, t.height), new Vector2(.5f, .5f), 16f);
        return list;
    }

    void ClosePurchaseStore()
    {
        CloseCheckoutLinkOverlay();
        if (midtransPollRoutine != null) { StopCoroutine(midtransPollRoutine); midtransPollRoutine = null; }
        if (storeConfirmRoot != null) { Destroy(storeConfirmRoot); storeConfirmRoot = null; }
        if (storeRoot != null) { Destroy(storeRoot); storeRoot = null; }
        storeNoticeText = null;
        midtransStatusLabel = null;
        storeHeroAnims.Clear();
    }

    void UpdateStore()
    {
        if (storeRoot == null || !storeRoot.activeInHierarchy) return;
        float now = Time.time;
        for (int i = 0; i < storeHeroAnims.Count; i++)
        {
            StoreHeroAnim a = storeHeroAnims[i];
            if (a.image == null || a.frames == null || a.frames.Length == 0) continue;
            int idx = (int)((now + a.phase) * StoreHeroFps) % a.frames.Length;
            if (a.frames[idx] != null) a.image.sprite = a.frames[idx];
        }
    }

    void ShowPurchaseStore()
    {
        ClosePurchaseStore();

        storeRoot = new GameObject("PurchaseStoreOverlay", typeof(RectTransform));
        RectTransform root = (RectTransform)storeRoot.transform;
        root.SetParent(canvas.transform, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        root.SetAsLastSibling();

        // Deep starry-purple backdrop matching preview_topup_x4.png
        Image dim = storeRoot.AddComponent<Image>();
        dim.color = new Color(.11f, .07f, .22f, .96f);
        dim.raycastTarget = true;

        // Header + Close button
        Text header = MakeText(root, "TOP UP", 48, TextAnchor.MiddleCenter, new Vector2(.25f, .88f), new Vector2(.75f, .98f), new Color(1f, .88f, .36f, 1f));
        header.fontStyle = FontStyle.Bold;
        Outline hdrOut = header.gameObject.AddComponent<Outline>();
        hdrOut.effectColor = new Color(.06f, .03f, .14f, 1f);
        hdrOut.effectDistance = new Vector2(3, -3);

        Button closeBtn = MakeStyledLoginButton(root, "CLOSE", new Vector2(.86f, .89f), new Vector2(.96f, .96f), new Color(.72f, .22f, .28f, 1f), Color.white, null);
        closeBtn.onClick.AddListener(ClosePurchaseStore);

        // 3 Bundle Panels Row (each keeps exact 80:144 aspect ratio)
        RectTransform row = AlbumArea(root, "BundleRow", .08f, .12f, .92f, .86f);
        HorizontalLayoutGroup hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 28f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        PurchaseBundle[] activeBundles = GetActiveStoreBundles();
        for (int i = 0; i < activeBundles.Length; i++)
            BuildBundleCard(row, activeBundles[i], i * 0.35f);

        // Bottom status / receipt notice
        storeNoticeText = MakeText(root, "Click a bundle's green price button to top up.", 18, TextAnchor.MiddleCenter, new Vector2(.08f, .02f), new Vector2(.92f, .10f), new Color(.92f, .90f, .98f, 1f));
        storeNoticeText.fontStyle = FontStyle.Bold;

        // Pulihkan order pending milik user aktif jika sebelumnya halaman sempat di-refresh
        RestorePendingOrderIfAny(true);
    }

    PurchaseBundle[] GetActiveStoreBundles()
    {
        if (config == null || config.bundles == null || config.bundles.Length == 0) return StoreBundles;
        PurchaseBundle[] list = new PurchaseBundle[config.bundles.Length];
        for (int i = 0; i < config.bundles.Length; i++)
        {
            BundleData b = config.bundles[i];
            Color accent = i == 0 ? new Color(.84f, .52f, .24f, 1f) : i == 1 ? new Color(.76f, .84f, .94f, 1f) : new Color(1f, .82f, .22f, 1f);
            list[i] = new PurchaseBundle
            {
                id = b.id, name = b.name, priceLabel = b.priceLabel, priceIdr = b.priceIdr,
                panelSprite = b.panelSprite, heroSheet = b.heroSheet,
                badgeSprite = string.IsNullOrEmpty(b.badgeSprite) ? null : b.badgeSprite,
                badgeW = b.badgeW, badgeH = b.badgeH,
                coins = b.coins, fragments = b.fragments,
                bonusPackId = b.bonusPackId, bonusPackCount = b.bonusPackCount,
                accentColor = accent
            };
        }
        return list;
    }

    void BuildBundleCard(Transform parent, PurchaseBundle bundle, float animPhase)
    {
        GameObject slotObj = new GameObject("Slot_" + bundle.id, typeof(RectTransform));
        slotObj.transform.SetParent(parent, false);
        RectTransform slot = (RectTransform)slotObj.transform;

        // Aspect-locked 80x144 pixel-art panel
        RectTransform panel = AlbumAspect(slot, "Panel_" + bundle.id, BundlePanelW / BundlePanelH, AspectRatioFitter.AspectMode.FitInParent);
        Sprite panelSprite = LoadStoreSprite(bundle.panelSprite);
        Image panelImg = AlbumImage(panel, panelSprite, false);
        if (panelSprite == null) panelImg.color = new Color(.20f, .16f, .32f, 1f);

        // Animated 64x64 hero at (8, 19) inside the 80x144 panel
        Sprite[] heroFrames = LoadStoreSheet(bundle.heroSheet, 4);
        Image heroImg = AlbumImage(AlbumChild(panel, "Hero", 8f, 19f, 64f, 64f, BundlePanelW, BundlePanelH), heroFrames != null ? heroFrames[0] : null, false);
        if (heroFrames != null && heroFrames.Length > 0)
            storeHeroAnims.Add(new StoreHeroAnim { image = heroImg, frames = heroFrames, phase = animPhase });

        // Top-right badge (POPULAR / BEST VALUE) slightly overhanging top edge like preview_topup_x4.png
        if (!string.IsNullOrEmpty(bundle.badgeSprite))
        {
            Sprite badge = LoadStoreSprite(bundle.badgeSprite);
            if (badge != null)
            {
                float bx = BundlePanelW - bundle.badgeW + 1f;
                AlbumImage(AlbumChild(panel, "Badge", bx, -4f, bundle.badgeW, bundle.badgeH, BundlePanelW, BundlePanelH), badge, false);
            }
        }

        // Dynamic reward counts at exact topup_layout.json text_pos rows: (26,90), (26,103), (26,116)
        BuildBundleRowText(panel, "RowCash", "RP " + bundle.coins.ToString("N0"), 25f, 88f, 48f, 10f);
        BuildBundleRowText(panel, "RowFrag", bundle.fragments.ToString("N0"), 25f, 101f, 48f, 10f);
        BuildBundleRowText(panel, "RowCard", "X" + bundle.bonusPackCount + " CARD", 25f, 114f, 48f, 10f);

        // Transparent interactive hit area over the baked green price button at (7, 125, 66, 15)
        RectTransform buyRect = AlbumChild(panel, "BuyHitArea", 7f, 125f, 66f, 15f, BundlePanelW, BundlePanelH);
        Image buyHit = buyRect.gameObject.AddComponent<Image>();
        buyHit.color = new Color(1f, 1f, 1f, 0f);
        buyHit.raycastTarget = true;
        Button buyBtn = buyRect.gameObject.AddComponent<Button>();
        buyBtn.targetGraphic = buyHit;
        ColorBlock cb = buyBtn.colors;
        cb.normalColor = new Color(1f, 1f, 1f, 0f);
        cb.highlightedColor = new Color(1f, 1f, 1f, .16f);
        cb.pressedColor = new Color(0f, 0f, 0f, .22f);
        cb.fadeDuration = .08f;
        buyBtn.colors = cb;

        PurchaseBundle captured = bundle;
        buyBtn.onClick.AddListener(() => ShowPurchaseConfirm(captured));
    }

    void BuildBundleRowText(RectTransform panel, string name, string label, float x, float y, float w, float h)
    {
        RectTransform r = AlbumChild(panel, name, x, y, w, h, BundlePanelW, BundlePanelH);
        Text t = MakeText(r, label, 20, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, Color.white);
        t.fontStyle = FontStyle.Bold;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = 8;
        t.resizeTextMaxSize = 24;
    }

    void ShowPurchaseConfirm(PurchaseBundle bundle)
    {
        if (midtransPollRoutine != null) { StopCoroutine(midtransPollRoutine); midtransPollRoutine = null; }
        if (storeConfirmRoot != null) Destroy(storeConfirmRoot);

        storeConfirmRoot = new GameObject("StoreConfirmDialog", typeof(RectTransform));
        RectTransform root = (RectTransform)storeConfirmRoot.transform;
        root.SetParent(storeRoot.transform, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        root.SetAsLastSibling();

        Image dim = storeConfirmRoot.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, .70f);
        dim.raycastTarget = true;

        RectTransform box = AlbumArea(root, "ConfirmBox", .27f, .24f, .73f, .76f);
        Image boxImg = box.gameObject.AddComponent<Image>();
        boxImg.color = new Color(.16f, .12f, .28f, 1f);
        Outline boxOut = box.gameObject.AddComponent<Outline>();
        boxOut.effectColor = bundle.accentColor;
        boxOut.effectDistance = new Vector2(3, -3);

        Text hdr = MakeText(box, "CONFIRM TOP UP", 24, TextAnchor.MiddleCenter, new Vector2(.06f, .80f), new Vector2(.94f, .94f), new Color(1f, .88f, .38f, 1f));
        hdr.fontStyle = FontStyle.Bold;

        bool hasBackend = HasMidtransConfig();
        bool isGuest = string.IsNullOrEmpty(currentUser);
        string gatewayNote = hasBackend
            ? "Account (Local): " + (isGuest ? "Guest" : currentUser) + "  |  Gateway: Midtrans Sandbox via Worker"
            : "Payment Backend URL not set on NCGGreybox Inspector (Demo Mode ready)";

        string msg = bundle.name + "  (" + bundle.priceLabel + ")\n\n"
            + "+ Rp " + bundle.coins.ToString("N0") + " Coins\n"
            + "+ " + bundle.fragments + " Fragments\n"
            + "+ " + bundle.bonusPackCount + "x Rongawi Secret Card(s)\n\n"
            + gatewayNote;
        MakeText(box, msg, 16, TextAnchor.MiddleCenter, new Vector2(.06f, .28f), new Vector2(.94f, .78f), Color.white);

        Button cancelBtn = MakeStyledLoginButton(box, "CANCEL", new Vector2(.06f, .07f), new Vector2(.34f, .22f), new Color(.35f, .33f, .44f, 1f), Color.white, null);
        cancelBtn.onClick.AddListener(() => { if (storeConfirmRoot != null) { Destroy(storeConfirmRoot); storeConfirmRoot = null; } });

        if (hasBackend)
        {
            Button midtransBtn = MakeStyledLoginButton(box, "PAY VIA MIDTRANS " + bundle.priceLabel, new Vector2(.38f, .07f), new Vector2(.94f, .22f), new Color(.14f, .58f, .88f, 1f), Color.white, null);
            midtransBtn.onClick.AddListener(() => StartCoroutine(StartMidtransCheckout(bundle)));
        }
        else
        {
            Button demoBtn = MakeStyledLoginButton(box, "DEMO TEST BUY", new Vector2(.38f, .07f), new Vector2(.94f, .22f), new Color(.24f, .72f, .42f, 1f), Color.white, null);
            demoBtn.onClick.AddListener(() => ExecuteBundlePurchase(bundle, "DEMO-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss")));
        }
    }

    string NormalizedBackendUrl()
    {
        return string.IsNullOrEmpty(paymentBackendUrl) ? "" : paymentBackendUrl.Trim().TrimEnd('/');
    }

    string PendingOrderKeyFor(string ownerSaveKey)
    {
        return PendingOrderPrefKey + "_" + ownerSaveKey;
    }

    void SavePendingOrder(string orderId, string orderToken, string bundleId, string redirectUrl, string ownerSaveKey, string ownerUsername)
    {
        PendingOrderLocal p = new PendingOrderLocal
        {
            order_id = orderId,
            order_token = orderToken,
            bundle_id = bundleId,
            redirect_url = redirectUrl,
            owner_save_key = ownerSaveKey,
            owner_username = ownerUsername ?? ""
        };
        PlayerPrefs.SetString(PendingOrderKeyFor(ownerSaveKey), JsonUtility.ToJson(p));
        PlayerPrefs.Save();
    }

    PendingOrderLocal LoadPendingOrder(string ownerSaveKey)
    {
        string key = PendingOrderKeyFor(ownerSaveKey);
        if (!PlayerPrefs.HasKey(key)) return null;
        try
        {
            PendingOrderLocal p = JsonUtility.FromJson<PendingOrderLocal>(PlayerPrefs.GetString(key));
            if (p == null || string.IsNullOrEmpty(p.order_id) || string.IsNullOrEmpty(p.order_token)) return null;
            if (string.IsNullOrEmpty(p.owner_save_key)) p.owner_save_key = ownerSaveKey;
            return p;
        }
        catch (Exception) { return null; }
    }

    void ClearPendingOrder(string ownerSaveKey)
    {
        PlayerPrefs.DeleteKey(PendingOrderKeyFor(ownerSaveKey));
        PlayerPrefs.Save();
    }

    PurchaseBundle FindBundleById(string bundleId)
    {
        PurchaseBundle[] list = GetActiveStoreBundles();
        for (int i = 0; i < list.Length; i++)
            if (string.Equals(list[i].id, bundleId, StringComparison.OrdinalIgnoreCase)) return list[i];
        return list.Length > 0 ? list[0] : StoreBundles[0];
    }

    void RestorePendingOrderIfAny(bool showDialog)
    {
        if (!HasMidtransConfig()) return;
        string ownerKey = ActiveSaveKey();
        PendingOrderLocal p = LoadPendingOrder(ownerKey);
        if (p == null) return;

        // Jika sudah tercatat di purchasedBundles milik user ini, bersihkan pending order.
        if (purchasedBundles.Contains(p.order_id))
        {
            ClearPendingOrder(ownerKey);
            return;
        }

        PurchaseBundle bundle = FindBundleById(p.bundle_id);
        if (showDialog && storeRoot != null)
        {
            ShowMidtransWaitingDialog(bundle, p.order_id, p.order_token, p.redirect_url, p.owner_save_key,
                "Pending order restored after reload!\nClick OPEN CHECKOUT to pay, or CHECK & CLAIM if already paid.");
            if (midtransPollRoutine != null) StopCoroutine(midtransPollRoutine);
            midtransPollRoutine = StartCoroutine(PollMidtransStatusLoop(bundle, p.order_id, p.order_token, p.owner_save_key));
        }
        else
        {
            // Cek diam-diam setelah login/refresh untuk langsung klaim jika sudah dibayar
            StartCoroutine(CheckAndClaimOrderOnce(bundle, p.order_id, p.order_token, p.owner_save_key));
        }
    }

    IEnumerator StartMidtransCheckout(PurchaseBundle bundle)
    {
        string ownerSaveKey = ActiveSaveKey();
        string ownerUser = currentUser ?? "";
        ShowMidtransWaitingDialog(bundle, "...", null, null, ownerSaveKey, "Creating Midtrans Sandbox order via server...");

        string url = NormalizedBackendUrl() + "/api/orders";
        string acctName = string.IsNullOrEmpty(ownerUser) ? "Guest" : ownerUser.Replace("\"", "");
        string payload = "{\"bundle_id\":\"" + bundle.id + "\",\"player_name\":\"" + acctName + "\"}";

        using (UnityWebRequest req = new UnityWebRequest(url, "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(payload));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("Accept", "application/json");

            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                string err = "Order create failed (" + req.responseCode + "): " + req.error;
                if (midtransStatusLabel != null) midtransStatusLabel.text = err;
                if (storeNoticeText != null) storeNoticeText.text = err;
                yield break;
            }

            CreateOrderResponse resp = JsonUtility.FromJson<CreateOrderResponse>(req.downloadHandler.text);
            if (resp == null || !resp.ok || string.IsNullOrEmpty(resp.redirect_url) || string.IsNullOrEmpty(resp.order_id) || string.IsNullOrEmpty(resp.order_token))
            {
                if (midtransStatusLabel != null) midtransStatusLabel.text = "Server did not return a valid order.\n" + req.downloadHandler.text;
                yield break;
            }

            SavePendingOrder(resp.order_id, resp.order_token, bundle.id, resp.redirect_url, ownerSaveKey, ownerUser);
            ShowMidtransWaitingDialog(bundle, resp.order_id, resp.order_token, resp.redirect_url, ownerSaveKey,
                "Order ready! Click OPEN CHECKOUT (or the blue link below in WebGL) to pay,\nthen click CHECK & CLAIM (or wait for auto-check).");
            midtransPollRoutine = StartCoroutine(PollMidtransStatusLoop(bundle, resp.order_id, resp.order_token, ownerSaveKey));
        }
    }

    void ShowMidtransWaitingDialog(PurchaseBundle bundle, string orderId, string orderToken, string redirectUrl, string ownerSaveKey, string statusText)
    {
        CloseCheckoutLinkOverlay();
        if (storeConfirmRoot != null) Destroy(storeConfirmRoot);

        storeConfirmRoot = new GameObject("MidtransWaitDialog", typeof(RectTransform));
        RectTransform root = (RectTransform)storeConfirmRoot.transform;
        root.SetParent(storeRoot.transform, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        root.SetAsLastSibling();

        Image dim = storeConfirmRoot.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, .76f);
        dim.raycastTarget = true;

        RectTransform box = AlbumArea(root, "WaitBox", .24f, .24f, .76f, .76f);
        Image boxImg = box.gameObject.AddComponent<Image>();
        boxImg.color = new Color(.12f, .14f, .26f, 1f);
        Outline boxOut = box.gameObject.AddComponent<Outline>();
        boxOut.effectColor = new Color(.22f, .72f, 1f, 1f);
        boxOut.effectDistance = new Vector2(3, -3);

        Text hdr = MakeText(box, "MIDTRANS PAYMENT", 24, TextAnchor.MiddleCenter, new Vector2(.06f, .80f), new Vector2(.94f, .94f), new Color(.45f, .88f, 1f, 1f));
        hdr.fontStyle = FontStyle.Bold;

        MakeText(box, "Order ID: " + orderId + "   (" + bundle.priceLabel + ")", 14, TextAnchor.MiddleCenter, new Vector2(.06f, .68f), new Vector2(.94f, .79f), new Color(1f, .92f, .52f, 1f));
        midtransStatusLabel = MakeText(box, statusText, 16, TextAnchor.MiddleCenter, new Vector2(.08f, .32f), new Vector2(.92f, .66f), Color.white);

        Button cancelBtn = MakeStyledLoginButton(box, "CLOSE", new Vector2(.05f, .07f), new Vector2(.28f, .22f), new Color(.46f, .24f, .30f, 1f), Color.white, null);
        cancelBtn.onClick.AddListener(() =>
        {
            CloseCheckoutLinkOverlay();
            if (midtransPollRoutine != null) { StopCoroutine(midtransPollRoutine); midtransPollRoutine = null; }
            if (storeConfirmRoot != null) { Destroy(storeConfirmRoot); storeConfirmRoot = null; }
        });

        if (!string.IsNullOrEmpty(redirectUrl) && !string.IsNullOrEmpty(orderToken))
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // Tampilkan tautan HTML native <a target="_blank"> agar klik menjadi direct browser gesture
            NCG_OpenCheckoutOverlay(redirectUrl, "OPEN MIDTRANS CHECKOUT (" + bundle.priceLabel + ")");
#endif
            Button openBtn = MakeStyledLoginButton(box, "OPEN CHECKOUT", new Vector2(.31f, .07f), new Vector2(.63f, .22f), new Color(.18f, .52f, .84f, 1f), Color.white, null);
            openBtn.onClick.AddListener(() => OpenCheckoutLink(redirectUrl, "OPEN MIDTRANS CHECKOUT (" + bundle.priceLabel + ")"));

            Button checkBtn = MakeStyledLoginButton(box, "CHECK & CLAIM", new Vector2(.66f, .07f), new Vector2(.95f, .22f), new Color(.24f, .72f, .42f, 1f), Color.white, null);
            checkBtn.onClick.AddListener(() => StartCoroutine(CheckAndClaimOrderOnce(bundle, orderId, orderToken, ownerSaveKey)));
        }
    }

    IEnumerator PollMidtransStatusLoop(PurchaseBundle bundle, string orderId, string orderToken, string ownerSaveKey)
    {
        for (int attempt = 0; attempt < 40; attempt++)
        {
            yield return new WaitForSecondsRealtime(3f);
            if (storeConfirmRoot == null) yield break;
            yield return CheckAndClaimOrderOnce(bundle, orderId, orderToken, ownerSaveKey);
            if (storeConfirmRoot == null) yield break;
        }
    }

    IEnumerator CheckAndClaimOrderOnce(PurchaseBundle bundle, string orderId, string orderToken, string ownerSaveKey)
    {
        string statusUrl = NormalizedBackendUrl() + "/api/orders/" + UnityWebRequest.EscapeURL(orderId) + "/status";
        using (UnityWebRequest req = UnityWebRequest.Get(statusUrl))
        {
            req.SetRequestHeader("Accept", "application/json");
            req.SetRequestHeader("X-Order-Token", orderToken);
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success) yield break;
            OrderStatusResponse st = JsonUtility.FromJson<OrderStatusResponse>(req.downloadHandler.text);
            if (st == null || !st.ok) yield break;

            if (st.status == "paid")
            {
                yield return ClaimRewardFromServer(bundle, orderId, orderToken, ownerSaveKey);
            }
            else if (st.status == "failed" || st.status == "expired" || st.status == "cancelled")
            {
                CloseCheckoutLinkOverlay();
                if (midtransPollRoutine != null) { StopCoroutine(midtransPollRoutine); midtransPollRoutine = null; }
                ClearPendingOrder(ownerSaveKey);
                if (midtransStatusLabel != null) midtransStatusLabel.text = "Payment " + st.status.ToUpperInvariant() + ". No charges applied.";
            }
            else
            {
                if (midtransStatusLabel != null) midtransStatusLabel.text = "Status: " + st.status.ToUpperInvariant() + "...\nComplete payment in browser, then click CHECK & CLAIM.";
            }
        }
    }

    IEnumerator ClaimRewardFromServer(PurchaseBundle bundle, string orderId, string orderToken, string ownerSaveKey)
    {
        string claimUrl = NormalizedBackendUrl() + "/api/orders/" + UnityWebRequest.EscapeURL(orderId) + "/claim";
        using (UnityWebRequest req = new UnityWebRequest(claimUrl, "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes("{}"));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("Accept", "application/json");
            req.SetRequestHeader("X-Order-Token", orderToken);
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success) yield break;
            ClaimOrderResponse claim = JsonUtility.FromJson<ClaimOrderResponse>(req.downloadHandler.text);
            if (claim == null || !claim.ok || claim.reward == null) yield break;

            PurchaseBundle serverBundle = new PurchaseBundle
            {
                id = claim.reward.bundle_id,
                name = bundle.name,
                priceLabel = bundle.priceLabel,
                priceIdr = bundle.priceIdr,
                coins = claim.reward.coins,
                fragments = claim.reward.fragments,
                bonusPackId = claim.reward.bonus_pack_id,
                bonusPackCount = claim.reward.bonus_pack_count,
                accentColor = bundle.accentColor
            };

            CloseCheckoutLinkOverlay();
            ApplyClaimedRewardToOwner(serverBundle, orderId, ownerSaveKey);
            ClearPendingOrder(ownerSaveKey);
        }
    }

    void ApplyClaimedRewardToOwner(PurchaseBundle serverBundle, string orderId, string ownerSaveKey)
    {
        // Kasus A: user yang memulai pembayaran masih login aktif -> simpan reward + order_id bersamaan lewat SaveGame()
        if (isLoggedIn && string.Equals(ActiveSaveKey(), ownerSaveKey, StringComparison.Ordinal))
        {
            ExecuteBundlePurchase(serverBundle, orderId);
            return;
        }

        // Kasus B: user berganti akun atau logout saat pembayaran berjalan ->
        // terapkan reward + order_id langsung ke SaveData milik ownerSaveKey secara atomik (tidak bocor ke user lain!).
        SaveData targetSave = null;
        if (PlayerPrefs.HasKey(ownerSaveKey))
        {
            try { targetSave = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(ownerSaveKey)); }
            catch (Exception) { targetSave = null; }
        }
        if (targetSave == null) targetSave = new SaveData();
        if (targetSave.collection == null) targetSave.collection = new List<string>();
        if (targetSave.purchasedBundles == null) targetSave.purchasedBundles = new List<string>();

        if (!string.IsNullOrEmpty(orderId) && targetSave.purchasedBundles.Contains(orderId)) return;

        targetSave.money += serverBundle.coins;
        targetSave.fragments += serverBundle.fragments;
        PackData bonusPack = FindShopPack(serverBundle.bonusPackId, 0);
        if (bonusPack != null)
        {
            for (int i = 0; i < serverBundle.bonusPackCount; i++)
            {
                string rarity = RollRarity(bonusPack);
                List<Card> pool = cards.FindAll(c => c.rarity == rarity);
                if (pool.Count == 0 && cards.Count > 0) pool = cards;
                if (pool.Count > 0)
                    targetSave.collection.Add(pool[UnityEngine.Random.Range(0, pool.Count)].id);
            }
        }
        if (!string.IsNullOrEmpty(orderId)) targetSave.purchasedBundles.Add(orderId);
        PlayerPrefs.SetString(ownerSaveKey, JsonUtility.ToJson(targetSave));
        PlayerPrefs.Save();
    }

    void ExecuteBundlePurchase(PurchaseBundle bundle, string orderId = null)
    {
        if (midtransPollRoutine != null) { StopCoroutine(midtransPollRoutine); midtransPollRoutine = null; }
        if (storeConfirmRoot != null) { Destroy(storeConfirmRoot); storeConfirmRoot = null; }
        if (!string.IsNullOrEmpty(orderId) && purchasedBundles.Contains(orderId)) return;

        money += bundle.coins;
        fragments += bundle.fragments;

        PackData bonusPack = FindShopPack(bundle.bonusPackId, 0);
        int grantedCards = 0;
        if (bonusPack != null)
        {
            for (int i = 0; i < bundle.bonusPackCount; i++)
            {
                string rarity = RollRarity(bonusPack);
                List<Card> pool = cards.FindAll(c => c.rarity == rarity);
                if (pool.Count == 0 && cards.Count > 0) pool = cards;
                if (pool.Count > 0)
                {
                    Card src = pool[UnityEngine.Random.Range(0, pool.Count)];
                    collection.Add(new Card { id = src.id, displayName = src.displayName, rarity = src.rarity, synergy = src.synergy, atk = src.atk, defense = src.defense });
                    grantedCards++;
                }
            }
        }

        string receipt = !string.IsNullOrEmpty(orderId) ? orderId : (bundle.id + "@" + DateTime.UtcNow.ToString("yyyyMMddHHmmss"));
        purchasedBundles.Add(receipt);

        CheckStageProgress();
        CheckStage3();
        RefreshHud();
        RefreshShopUI();
        SaveGame();

        string summary = "Top Up Success (" + receipt + "): " + bundle.name + "! +Rp " + bundle.coins.ToString("N0")
            + ", +" + bundle.fragments + " Fragments, +" + grantedCards + " Card(s).";
        if (storeNoticeText != null) storeNoticeText.text = summary;
        SetNotice(summary);
    }
}
