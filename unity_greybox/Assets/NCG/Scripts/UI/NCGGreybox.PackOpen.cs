using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Interactive booster pack ripping & card reveal modal.
// Player can drag across the top tear line OR click/tap the pack to rip it open,
// watch the foil top fly off, and flip-reveal the newly pulled anime card.
public partial class NCGGreybox
{
    enum PackOpenPhase { None, ReadyToRip, Ripping, RisingFlip, Revealed }

    GameObject packOpenRoot;
    PackOpenPhase packOpenPhase = PackOpenPhase.None;
    float packOpenTimer;
    float packRipProgress; // 0..1 while dragging across the top crimp
    bool packDragging;
    float packDragStartX;

    RectTransform packContainerRt;
    RectTransform packTopRt;
    RectTransform packBottomRt;
    Image packTopImg;
    Image packBottomImg;
    Image packRipBarFill;
    GameObject packTearHintObj;

    RectTransform packGlowRt;
    Image packGlowImg;
    Image packFlashImg;

    RectTransform revealCardRt;
    Image revealCardImg;
    Sprite revealFrontSprite;
    Sprite revealBackSprite;
    bool revealFlipped;

    GameObject revealInfoObj;
    GameObject revealCollectBtnObj;
    Color revealRarityColor;
    AudioSource packSfxSource;
    AudioClip packTearClip;

    void PlayPackTearSfx()
    {
        if (packTearClip == null) packTearClip = Resources.Load<AudioClip>("NCGAudio/sfx_pack_tear");
        if (packTearClip == null) return;
        if (packSfxSource == null)
        {
            packSfxSource = GetComponent<AudioSource>();
            if (packSfxSource == null) packSfxSource = gameObject.AddComponent<AudioSource>();
            packSfxSource.playOnAwake = false;
        }
        packSfxSource.PlayOneShot(packTearClip, 1f);
    }

    static string PackSpritePrefix(PackData pack, bool freeCraft)
    {
        if (freeCraft) return "pack_free_craft";
        if (pack == null || string.IsNullOrEmpty(pack.id)) return "pack_starter_campus_origin";
        string id = pack.id.ToLowerInvariant();
        if (id.Contains("ultimate") || id.Contains("rongawi")) return "pack_ultimate_rongawi_secret";
        if (id.Contains("expansion") || id.Contains("lab")) return "pack_expansion_lab_vol1";
        return "pack_starter_campus_origin";
    }

    static Color RarityGlowColor(string rarity)
    {
        if (string.IsNullOrEmpty(rarity)) return new Color(.82f, .86f, .92f, 1f);
        switch (rarity)
        {
            case "Rare":        return new Color(.30f, .72f, 1.00f, 1f);
            case "Super Rare":  return new Color(.76f, .42f, 1.00f, 1f);
            case "Ultra Rare":  return new Color(1.00f, .82f, .22f, 1f);
            case "Secret Rare": return new Color(1.00f, .42f, .82f, 1f);
            default:            return new Color(.84f, .88f, .95f, 1f);
        }
    }

    void ClosePackOpen()
    {
        if (packOpenRoot != null) { Destroy(packOpenRoot); packOpenRoot = null; }
        packOpenPhase = PackOpenPhase.None;
        packDragging = false;
        packRipProgress = 0f;
        packContainerRt = null;
        packTopRt = null;
        packBottomRt = null;
        packTopImg = null;
        packBottomImg = null;
        packRipBarFill = null;
        packTearHintObj = null;
        packGlowRt = null;
        packGlowImg = null;
        packFlashImg = null;
        revealCardRt = null;
        revealCardImg = null;
        revealInfoObj = null;
        revealCollectBtnObj = null;
    }

    void ShowPackOpen(PackData pack, Card pulled, bool freeCraft, bool isNew)
    {
        if (canvas == null || pulled == null) return;
        ClosePackOpen();

        string prefix = PackSpritePrefix(pack, freeCraft);
        Sprite topSpr = LoadShopSprite(prefix + "_top");
        Sprite botSpr = LoadShopSprite(prefix + "_bottom");
        Sprite glowSpr = LoadShopSprite("pack_rip_glow");

        revealFrontSprite = NCGCardArt.Full(pulled.id);
        revealBackSprite = NCGCardArt.Get("card_back");
        revealRarityColor = RarityGlowColor(pulled.rarity);
        revealFlipped = false;

        // Full-screen dark modal above all UI
        packOpenRoot = new GameObject("PackOpenOverlay", typeof(RectTransform));
        RectTransform root = (RectTransform)packOpenRoot.transform;
        root.SetParent(canvas.transform, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        root.SetAsLastSibling();

        Image backdrop = packOpenRoot.AddComponent<Image>();
        backdrop.color = new Color(.05f, .04f, .10f, .90f);
        backdrop.raycastTarget = true;

        // Clicking backdrop after reveal closes the overlay
        Button bgBtn = packOpenRoot.AddComponent<Button>();
        bgBtn.transition = Selectable.Transition.None;
        bgBtn.onClick.AddListener(() => { if (packOpenPhase == PackOpenPhase.Revealed) ClosePackOpen(); });

        // Header title
        string packTitle = freeCraft ? "FREE CRAFT PACK" : (pack != null ? pack.name.ToUpperInvariant() : "BOOSTER PACK");
        Text header = MakeText(root, packTitle, 28, TextAnchor.MiddleCenter, new Vector2(.15f, .88f), new Vector2(.85f, .96f), new Color(1f, .95f, .76f, 1f));
        header.fontStyle = FontStyle.Bold;
        header.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, .85f);

        // Starburst rarity glow behind pack/card
        GameObject glowGo = new GameObject("RarityGlow", typeof(RectTransform));
        packGlowRt = (RectTransform)glowGo.transform;
        packGlowRt.SetParent(root, false);
        packGlowRt.anchorMin = packGlowRt.anchorMax = new Vector2(.5f, .52f);
        packGlowRt.pivot = new Vector2(.5f, .5f);
        packGlowRt.sizeDelta = new Vector2(620f, 620f);
        packGlowImg = glowGo.AddComponent<Image>();
        packGlowImg.sprite = glowSpr;
        packGlowImg.color = new Color(revealRarityColor.r, revealRarityColor.g, revealRarityColor.b, 0f);
        packGlowImg.raycastTarget = false;

        // Revealed Card (starts tucked behind the pack, slides up and flips when ripped!)
        GameObject cardGo = new GameObject("RevealCard", typeof(RectTransform));
        revealCardRt = (RectTransform)cardGo.transform;
        revealCardRt.SetParent(root, false);
        revealCardRt.anchorMin = revealCardRt.anchorMax = new Vector2(.5f, .50f);
        revealCardRt.pivot = new Vector2(.5f, .5f);
        revealCardRt.sizeDelta = new Vector2(260f, 364f);
        revealCardRt.anchoredPosition = new Vector2(0f, -20f);
        revealCardImg = cardGo.AddComponent<Image>();
        revealCardImg.sprite = revealBackSprite != null ? revealBackSprite : revealFrontSprite;
        revealCardImg.preserveAspect = true;
        revealCardImg.raycastTarget = false;
        cardGo.SetActive(false);

        // Pack Container (holds bottom pouch + tear-off top strip)
        GameObject packGo = new GameObject("PackContainer", typeof(RectTransform));
        packContainerRt = (RectTransform)packGo.transform;
        packContainerRt.SetParent(root, false);
        packContainerRt.anchorMin = packContainerRt.anchorMax = new Vector2(.5f, .50f);
        packContainerRt.pivot = new Vector2(.5f, .5f);
        packContainerRt.sizeDelta = new Vector2(300f, 450f);

        // Bottom pouch
        GameObject botGo = new GameObject("PackBottom", typeof(RectTransform));
        packBottomRt = (RectTransform)botGo.transform;
        packBottomRt.SetParent(packContainerRt, false);
        packBottomRt.anchorMin = Vector2.zero;
        packBottomRt.anchorMax = Vector2.one;
        packBottomRt.offsetMin = Vector2.zero;
        packBottomRt.offsetMax = Vector2.zero;
        packBottomImg = botGo.AddComponent<Image>();
        packBottomImg.sprite = botSpr;
        packBottomImg.preserveAspect = true;
        packBottomImg.raycastTarget = false;

        // Tear-off top foil strip
        GameObject topGo = new GameObject("PackTop", typeof(RectTransform));
        packTopRt = (RectTransform)topGo.transform;
        packTopRt.SetParent(packContainerRt, false);
        packTopRt.anchorMin = Vector2.zero;
        packTopRt.anchorMax = Vector2.one;
        packTopRt.offsetMin = Vector2.zero;
        packTopRt.offsetMax = Vector2.zero;
        packTopImg = topGo.AddComponent<Image>();
        packTopImg.sprite = topSpr;
        packTopImg.preserveAspect = true;
        packTopImg.raycastTarget = false;

        // Tear-line guide bar across top crimp (y ~ 13% from top of 64x96 pack)
        packTearHintObj = new GameObject("TearGuide", typeof(RectTransform));
        RectTransform guideRt = (RectTransform)packTearHintObj.transform;
        guideRt.SetParent(packContainerRt, false);
        guideRt.anchorMin = new Vector2(.04f, .85f);
        guideRt.anchorMax = new Vector2(.96f, .885f);
        guideRt.offsetMin = Vector2.zero;
        guideRt.offsetMax = Vector2.zero;
        Image guideBg = packTearHintObj.AddComponent<Image>();
        guideBg.color = new Color(1f, 1f, 1f, .28f);
        guideBg.raycastTarget = false;

        GameObject fillGo = new GameObject("RipFill", typeof(RectTransform));
        RectTransform fillRt = (RectTransform)fillGo.transform;
        fillRt.SetParent(guideRt, false);
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = new Vector2(0f, 1f);
        fillRt.offsetMin = Vector2.zero;
        fillRt.offsetMax = Vector2.zero;
        packRipBarFill = fillGo.AddComponent<Image>();
        packRipBarFill.color = new Color(1f, .90f, .32f, .95f);
        packRipBarFill.raycastTarget = false;

        Text hintTxt = MakeText(packTearHintObj.transform, ">>> SLIDE TO RIP OR CLICK >>>", 16, TextAnchor.MiddleCenter, new Vector2(-.25f, 1.4f), new Vector2(1.25f, 3.6f), new Color(1f, .96f, .72f, 1f));
        hintTxt.fontStyle = FontStyle.Bold;
        hintTxt.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, .9f);

        // Interactive hit zone over the whole pack (supports BOTH drag-to-rip AND click-to-rip!)
        GameObject hitGo = new GameObject("PackRipHitZone", typeof(RectTransform));
        RectTransform hitRt = (RectTransform)hitGo.transform;
        hitRt.SetParent(packContainerRt, false);
        hitRt.anchorMin = new Vector2(-.15f, -.05f);
        hitRt.anchorMax = new Vector2(1.15f, 1.15f);
        hitRt.offsetMin = Vector2.zero;
        hitRt.offsetMax = Vector2.zero;
        Image hitImg = hitGo.AddComponent<Image>();
        hitImg.color = new Color(1f, 1f, 1f, 0f);
        hitImg.raycastTarget = true;

        EventTrigger trig = hitGo.AddComponent<EventTrigger>();
        EventTrigger.Entry onDown = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
        onDown.callback.AddListener(ev =>
        {
            if (packOpenPhase != PackOpenPhase.ReadyToRip) return;
            PointerEventData pe = (PointerEventData)ev;
            packDragging = true;
            packDragStartX = pe.position.x;
        });
        trig.triggers.Add(onDown);

        EventTrigger.Entry onDrag = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
        onDrag.callback.AddListener(ev =>
        {
            if (packOpenPhase != PackOpenPhase.ReadyToRip || !packDragging) return;
            PointerEventData pe = (PointerEventData)ev;
            float dist = Mathf.Abs(pe.position.x - packDragStartX);
            packRipProgress = Mathf.Clamp01(dist / 160f);
            if (packRipProgress >= 0.85f) BeginPackRipAnimation();
        });
        trig.triggers.Add(onDrag);

        EventTrigger.Entry onUp = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        onUp.callback.AddListener(ev =>
        {
            if (packOpenPhase != PackOpenPhase.ReadyToRip) return;
            PointerEventData pe = (PointerEventData)ev;
            float dist = Mathf.Abs(pe.position.x - packDragStartX);
            packDragging = false;
            // Simple click/tap (or dragged > 45% of the way) triggers the full rip!
            if (dist < 18f || packRipProgress >= 0.45f) BeginPackRipAnimation();
            else packRipProgress = 0f;
        });
        trig.triggers.Add(onUp);

        // Card Info Banner (shown once revealed)
        revealInfoObj = new GameObject("RevealInfo", typeof(RectTransform));
        RectTransform infoRt = (RectTransform)revealInfoObj.transform;
        infoRt.SetParent(root, false);
        infoRt.anchorMin = new Vector2(.20f, .12f);
        infoRt.anchorMax = new Vector2(.80f, .24f);
        infoRt.offsetMin = Vector2.zero;
        infoRt.offsetMax = Vector2.zero;

        string badge = (isNew ? "[NEW!]  " : "") + pulled.displayName + "  —  " + pulled.rarity.ToUpperInvariant();
        Text nameTxt = MakeText(infoRt, badge, 26, TextAnchor.UpperCenter, new Vector2(0f, .46f), new Vector2(1f, 1f), revealRarityColor);
        nameTxt.fontStyle = FontStyle.Bold;
        nameTxt.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, .95f);

        string stats = "ATK " + pulled.atk + "   |   DEF " + pulled.defense + "   |   Synergy: " + pulled.synergy;
        Text statTxt = MakeText(infoRt, stats, 18, TextAnchor.LowerCenter, new Vector2(0f, 0f), new Vector2(1f, .48f), Color.white);
        statTxt.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, .9f);
        revealInfoObj.SetActive(false);

        // Collect button (shown once revealed)
        Button collectBtn = MakeStyledLoginButton(root, "COLLECT CARD", new Vector2(.38f, .03f), new Vector2(.62f, .105f), new Color(.22f, .76f, .42f, 1f), Color.white, null);
        collectBtn.onClick.AddListener(ClosePackOpen);
        revealCollectBtnObj = collectBtn.gameObject;
        revealCollectBtnObj.SetActive(false);

        // Full-screen white rarity burst flash (above pack/card, fades out quickly)
        GameObject flashGo = new GameObject("RipFlash", typeof(RectTransform));
        RectTransform flashRt = (RectTransform)flashGo.transform;
        flashRt.SetParent(root, false);
        flashRt.anchorMin = Vector2.zero;
        flashRt.anchorMax = Vector2.one;
        flashRt.offsetMin = Vector2.zero;
        flashRt.offsetMax = Vector2.zero;
        packFlashImg = flashGo.AddComponent<Image>();
        packFlashImg.color = new Color(1f, 1f, 1f, 0f);
        packFlashImg.raycastTarget = false;

        packOpenPhase = PackOpenPhase.ReadyToRip;
        packOpenTimer = 0f;
        packRipProgress = 0f;
    }

    void BeginPackRipAnimation()
    {
        if (packOpenPhase != PackOpenPhase.ReadyToRip) return;
        packDragging = false;
        packOpenPhase = PackOpenPhase.Ripping;
        packOpenTimer = 0f;
        PlayPackTearSfx();
        if (packTearHintObj != null) packTearHintObj.SetActive(false);
        if (revealCardRt != null) revealCardRt.gameObject.SetActive(true);
    }

    void UpdatePackOpen()
    {
        if (packOpenRoot == null || packOpenPhase == PackOpenPhase.None) return;

        float dt = Time.unscaledDeltaTime;
        packOpenTimer += dt;

        // Slowly rotate starburst glow whenever visible
        if (packGlowRt != null)
            packGlowRt.Rotate(0f, 0f, dt * 28f);

        if (packOpenPhase == PackOpenPhase.ReadyToRip)
        {
            // Gentle floating bob + live tear preview while dragging
            float bob = Mathf.Sin(packOpenTimer * 3.2f) * 8f;
            float shake = packRipProgress > 0.05f ? Mathf.Sin(packOpenTimer * 48f) * (6f * packRipProgress) : 0f;
            if (packContainerRt != null)
                packContainerRt.anchoredPosition = new Vector2(shake, bob);

            if (packTopRt != null)
            {
                packTopRt.anchoredPosition = new Vector2(packRipProgress * 46f, packRipProgress * 22f);
                packTopRt.localRotation = Quaternion.Euler(0f, 0f, -packRipProgress * 14f);
            }
            if (packRipBarFill != null)
                packRipBarFill.rectTransform.anchorMax = new Vector2(Mathf.Max(packRipProgress, 0.02f), 1f);
            if (packGlowImg != null)
            {
                float a = 0.14f + 0.08f * Mathf.Sin(packOpenTimer * 4f) + packRipProgress * 0.35f;
                packGlowImg.color = new Color(revealRarityColor.r, revealRarityColor.g, revealRarityColor.b, a);
            }
        }
        else if (packOpenPhase == PackOpenPhase.Ripping)
        {
            // Top foil flies off & fades while flash pops
            const float dur = 0.42f;
            float t = Mathf.Clamp01(packOpenTimer / dur);
            float ease = 1f - (1f - t) * (1f - t);

            if (packTopRt != null)
            {
                packTopRt.anchoredPosition = new Vector2(46f + ease * 240f, 22f + ease * 210f);
                packTopRt.localRotation = Quaternion.Euler(0f, 0f, -14f - ease * 38f);
            }
            if (packTopImg != null)
                packTopImg.color = new Color(1f, 1f, 1f, 1f - t);

            if (packFlashImg != null)
            {
                float fa = t < 0.35f ? (t / 0.35f) * 0.72f : (1f - (t - 0.35f) / 0.65f) * 0.72f;
                packFlashImg.color = new Color(1f, 1f, 1f, Mathf.Clamp01(fa));
            }
            if (packGlowImg != null)
                packGlowImg.color = new Color(revealRarityColor.r, revealRarityColor.g, revealRarityColor.b, 0.45f + ease * 0.45f);

            // Card begins peeking up out of the opened pouch
            if (revealCardRt != null)
                revealCardRt.anchoredPosition = new Vector2(0f, Mathf.Lerp(-20f, 45f, ease));

            if (t >= 1f)
            {
                if (packTopRt != null) packTopRt.gameObject.SetActive(false);
                if (packFlashImg != null) packFlashImg.color = new Color(1f, 1f, 1f, 0f);
                packOpenPhase = PackOpenPhase.RisingFlip;
                packOpenTimer = 0f;
            }
        }
        else if (packOpenPhase == PackOpenPhase.RisingFlip)
        {
            // Bottom pouch drops away while card rises to center, scales up, and flips to show the anime art!
            const float dur = 0.58f;
            float t = Mathf.Clamp01(packOpenTimer / dur);
            float ease = 1f - (1f - t) * (1f - t) * (1f - t);

            if (packBottomRt != null)
                packBottomRt.anchoredPosition = new Vector2(0f, -ease * 340f);
            if (packBottomImg != null)
                packBottomImg.color = new Color(1f, 1f, 1f, 1f - t);

            if (revealCardRt != null)
            {
                revealCardRt.anchoredPosition = new Vector2(0f, Mathf.Lerp(45f, 32f, ease));
                revealCardRt.sizeDelta = Vector2.Lerp(new Vector2(260f, 364f), new Vector2(360f, 504f), ease);

                // Horizontal flip: 1 -> 0 (back) -> 1 (front)
                float sx;
                if (t < 0.5f)
                {
                    sx = Mathf.Lerp(1f, 0.02f, t / 0.5f);
                }
                else
                {
                    if (!revealFlipped)
                    {
                        revealFlipped = true;
                        if (revealCardImg != null && revealFrontSprite != null)
                            revealCardImg.sprite = revealFrontSprite;
                    }
                    sx = Mathf.Lerp(0.02f, 1f, (t - 0.5f) / 0.5f);
                }
                revealCardRt.localScale = new Vector3(sx, 1f, 1f);
            }

            if (t >= 1f)
            {
                if (packContainerRt != null) packContainerRt.gameObject.SetActive(false);
                if (revealCardRt != null) revealCardRt.localScale = Vector3.one;
                if (revealInfoObj != null) revealInfoObj.SetActive(true);
                if (revealCollectBtnObj != null) revealCollectBtnObj.SetActive(true);
                packOpenPhase = PackOpenPhase.Revealed;
                packOpenTimer = 0f;
            }
        }
        else if (packOpenPhase == PackOpenPhase.Revealed)
        {
            // Subtle celebratory float & pulsing rarity aura
            if (revealCardRt != null)
                revealCardRt.anchoredPosition = new Vector2(0f, 32f + Mathf.Sin(packOpenTimer * 2.5f) * 6f);
            if (packGlowImg != null)
            {
                float pulse = 0.65f + 0.18f * Mathf.Sin(packOpenTimer * 3.5f);
                packGlowImg.color = new Color(revealRarityColor.r, revealRarityColor.g, revealRarityColor.b, pulse);
            }
        }
    }
}
