using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Shop screen: pixel-art food-truck interior with animated booster packs, merch display,
// craftable free pack, hover outlines, disabled states, and dynamic price tags.
// Coordinates come from Assets/NCG/shop_assets/shop_layout.json (pixels inside 320x216 shop_bg_empty).
public partial class NCGGreybox
{
    const float ShopW = 320f, ShopH = 216f;
    const float ShopAnimFps = 8f;
    const float ShopAnimLoopPause = 1.8f;

    static readonly Dictionary<string, Sprite> shopSpriteCache = new Dictionary<string, Sprite>();
    static readonly Dictionary<string, Sprite[]> shopSheetCache = new Dictionary<string, Sprite[]>();

    class ShopSlotState
    {
        public string title;
        public string detail;
        public Image image;
        public Text priceText;
        public Sprite[] idleFrames;
        public Sprite hoverSprite;
        public Sprite disabledSprite;
        public bool isMerch;
        public bool hovered;
        public float phaseOffset;
        public System.Func<bool> canAfford;
        public System.Func<string> getPrice;
        public System.Func<string> getTooltip;
    }

    GameObject shopRoot;
    Text shopTooltip;
    readonly List<ShopSlotState> shopSlots = new List<ShopSlotState>();

    static Sprite LoadShopSprite(string name)
    {
        Sprite s;
        if (shopSpriteCache.TryGetValue(name, out s) && s != null) return s;
        Texture2D t = Resources.Load<Texture2D>("NCGShop/" + name);
        if (t == null) { Debug.LogWarning("NCGShop/" + name + " not found in Resources."); return null; }
        t.filterMode = FilterMode.Point;
        s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 16f);
        shopSpriteCache[name] = s;
        return s;
    }

    static Sprite[] LoadShopSheet(string name, int frames)
    {
        Sprite[] cached;
        if (shopSheetCache.TryGetValue(name, out cached) && cached != null && cached.Length == frames && cached[0] != null)
            return cached;
        Texture2D t = Resources.Load<Texture2D>("NCGShop/" + name);
        if (t == null) { Debug.LogWarning("NCGShop/" + name + " not found in Resources."); return null; }
        t.filterMode = FilterMode.Point;
        int fw = t.width / frames;
        Sprite[] list = new Sprite[frames];
        for (int i = 0; i < frames; i++)
            list[i] = Sprite.Create(t, new Rect(i * fw, 0, fw, t.height), new Vector2(.5f, .5f), 16f);
        shopSheetCache[name] = list;
        return list;
    }

    PackData FindShopPack(string id, int fallbackIndex)
    {
        if (config == null || config.packs == null || config.packs.Length == 0) return null;
        foreach (PackData p in config.packs)
            if (p != null && string.Equals(p.id, id, System.StringComparison.OrdinalIgnoreCase)) return p;
        return fallbackIndex >= 0 && fallbackIndex < config.packs.Length ? config.packs[fallbackIndex] : null;
    }

    void ClearShopUI()
    {
        if (shopRoot != null) { Destroy(shopRoot); shopRoot = null; }
        shopTooltip = null;
        shopSlots.Clear();
    }

    void ShowShopUI()
    {
        Prepare("SHOP / GACHA", "");
        content.gameObject.SetActive(false);

        shopRoot = new GameObject("ShopUI", typeof(RectTransform));
        RectTransform root = (RectTransform)shopRoot.transform;
        root.SetParent(screenPanel.transform, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;

        // Deep purple backdrop matching the interior walls so wider viewports blend cleanly.
        Image backdrop = shopRoot.AddComponent<Image>();
        backdrop.color = new Color(.21f, .13f, .36f, 1f);
        backdrop.raycastTarget = false;

        RectTransform sceneArea = AlbumArea(root, "ShopArea", 0f, 0f, 1f, 1f);
        RectTransform scene = AlbumAspect(sceneArea, "ShopScene", ShopW / ShopH, AspectRatioFitter.AspectMode.FitInParent);

        // Base empty shop interior (320x216).
        AlbumImage(AlbumChild(scene, "Background", 0f, 0f, ShopW, ShopH, ShopW, ShopH), LoadShopSprite("shop_bg_empty"), false);

        // Shelf 1: Booster packs
        PackData starter = FindShopPack("starter", 0);
        PackData expansion = FindShopPack("expansion", 1);
        PackData ultimate = FindShopPack("ultimate", 2);

        BuildShopPackSlot(scene, "StarterPack", starter, "pack_starter_campus_origin", 48f, 40f, 47f, 91f, 0.0f);
        BuildShopPackSlot(scene, "ExpansionPack", expansion, "pack_expansion_lab_vol1", 144f, 40f, 143f, 91f, 0.65f);
        BuildShopPackSlot(scene, "UltimatePack", ultimate, "pack_ultimate_rongawi_secret", 240f, 40f, 239f, 91f, 1.3f);

        // Badges on the Ultimate pack matching preview_x3.png
        Sprite limitedBadge = LoadShopSprite("badge_limited");
        if (limitedBadge != null)
            AlbumImage(AlbumChild(scene, "UltimateBadgeLimited", 230f, 38f, 13f, 13f, ShopW, ShopH), limitedBadge, false);
        Sprite newBadge = LoadShopSprite("badge_new");
        if (newBadge != null)
            AlbumImage(AlbumChild(scene, "UltimateBadgeNew", 266f, 34f, 18f, 9f, ShopW, ShopH), newBadge, false);

        // Shelf 2 left: Merchandise display (Merch Van passive RPS upgrade)
        BuildShopMerchSlot(scene, 64f, 106f, 79f, 159f, 0.35f);

        // Shelf 2 right: Craft Free Pack (fragments)
        BuildShopCraftSlot(scene, 208f, 108f, 207f, 159f, 1.0f);

        // Counter bar info (over the purple counter strip at y = 186..216 of the 320x216 scene)
        RectTransform counterBar = AlbumChild(scene, "CounterBar", 8f, 186f, 304f, 28f, ShopW, ShopH);
        shopTooltip = MakeText(counterBar, "Click a pack or item on the shelf to buy.", 16, TextAnchor.UpperCenter, new Vector2(0f, .50f), new Vector2(1f, 1f), new Color(1f, .96f, .78f, 1f));
        shopTooltip.fontStyle = FontStyle.Bold;
        shopTooltip.gameObject.AddComponent<Outline>().effectColor = new Color(.10f, .05f, .18f, .9f);

        // In-Game Purchase Bundles button (top-right corner of the shop panel)
        Button bundlesBtn = MakeStyledLoginButton(root, "BUNDLES / TOP UP", new Vector2(.80f, .89f), new Vector2(.98f, .98f), new Color(.95f, .72f, .18f, 1f), ink, null);
        bundlesBtn.onClick.AddListener(ShowPurchaseStore);

        // Position notice right below the tooltip on the counter strip and keep it on top.
        notice.rectTransform.anchorMin = new Vector2(.10f, .01f);
        notice.rectTransform.anchorMax = new Vector2(.90f, .075f);
        notice.rectTransform.offsetMin = Vector2.zero;
        notice.rectTransform.offsetMax = Vector2.zero;
        notice.alignment = TextAnchor.MiddleCenter;
        notice.fontSize = 15;
        notice.color = Color.white;
        notice.gameObject.SetActive(true);
        notice.transform.SetAsLastSibling();

        RefreshShopUI();
    }

    void BuildShopPackSlot(RectTransform scene, string name, PackData pack, string spritePrefix, float x, float y, float tagX, float tagY, float phase)
    {
        Sprite[] idle = LoadShopSheet(spritePrefix + "_idle", 8);
        Sprite hover = LoadShopSprite(spritePrefix + "_hover");
        Sprite disabled = LoadShopSprite(spritePrefix + "_disabled");
        Sprite staticBase = idle != null && idle.Length > 0 ? idle[0] : hover;

        // Subtle stacked pack silhouettes behind the front pack (matching preview_x3.png).
        if (staticBase != null)
        {
            Image backL = AlbumImage(AlbumChild(scene, name + "_BackL", x - 10f, y, 32f, 48f, ShopW, ShopH), staticBase, false);
            backL.color = new Color(.68f, .68f, .72f, 1f);
            Image backR = AlbumImage(AlbumChild(scene, name + "_BackR", x + 10f, y, 32f, 48f, ShopW, ShopH), staticBase, false);
            backR.color = new Color(.68f, .68f, .72f, 1f);
        }

        RectTransform slotRect = AlbumChild(scene, name, x, y, 32f, 48f, ShopW, ShopH);
        Image im = AlbumImage(slotRect, staticBase, true);

        Text priceText = BuildShopPriceLabel(scene, name + "_Price", tagX, tagY);

        PackData captured = pack;
        ShopSlotState state = new ShopSlotState
        {
            title = captured != null ? captured.name : name,
            image = im,
            priceText = priceText,
            idleFrames = idle,
            hoverSprite = hover,
            disabledSprite = disabled,
            phaseOffset = phase,
            canAfford = () => captured != null && money >= captured.cost,
            getPrice = () => captured != null ? "RP " + captured.cost : "---",
            getTooltip = () => captured != null
                ? captured.name + "  —  Rp " + captured.cost + (money >= captured.cost ? "  (Click to open)" : "  (Not enough coins)")
                : "Unavailable"
        };
        shopSlots.Add(state);

        AttachShopSlotHandlers(im, state, () =>
        {
            if (captured == null) { SetNotice("Pack not configured."); return; }
            OpenPack(captured);
            RefreshShopUI();
        });
    }

    void BuildShopMerchSlot(RectTransform scene, float x, float y, float tagX, float tagY, float phase)
    {
        Sprite[] idle = LoadShopSheet("merch_display_idle", 8);
        Sprite staticImg = LoadShopSprite("merch_display");

        RectTransform slotRect = AlbumChild(scene, "MerchDisplay", x, y, 64f, 50f, ShopW, ShopH);
        Image im = AlbumImage(slotRect, idle != null && idle.Length > 0 ? idle[0] : staticImg, true);

        Text priceText = BuildShopPriceLabel(scene, "Merch_Price", tagX, tagY);

        ShopSlotState state = new ShopSlotState
        {
            title = "Merchandise: Figure Collection",
            image = im,
            priceText = priceText,
            idleFrames = idle,
            hoverSprite = null,
            disabledSprite = staticImg,
            isMerch = true,
            phaseOffset = phase,
            canAfford = () => stage >= 2 && money >= VanCost(),
            getPrice = () => "RP " + VanCost(),
            getTooltip = () =>
            {
                int cost = VanCost();
                if (stage < 2) return "Merch Van (Lv " + vanLevel + ")  —  Unlocks at Stage 2 (Rp " + config.stage2Money.ToString("N0") + ")";
                return "Merch Van (Lv " + vanLevel + " -> " + (vanLevel + 1) + ")  —  Rp " + cost + "  (+Rp " + VanRpsPerLevel() + "/s)";
            }
        };
        shopSlots.Add(state);

        AttachShopSlotHandlers(im, state, () =>
        {
            BuyVan();
            RefreshShopUI();
        });
    }

    void BuildShopCraftSlot(RectTransform scene, float x, float y, float tagX, float tagY, float phase)
    {
        Sprite[] idle = LoadShopSheet("pack_free_craft_idle", 8);
        Sprite hover = LoadShopSprite("pack_free_craft_hover");
        Sprite disabled = LoadShopSprite("pack_free_craft_disabled");
        Sprite staticBase = idle != null && idle.Length > 0 ? idle[0] : hover;

        if (staticBase != null)
        {
            Image backL = AlbumImage(AlbumChild(scene, "CraftPack_BackL", x - 10f, y, 32f, 48f, ShopW, ShopH), staticBase, false);
            backL.color = new Color(.68f, .68f, .72f, 1f);
            Image backR = AlbumImage(AlbumChild(scene, "CraftPack_BackR", x + 10f, y, 32f, 48f, ShopW, ShopH), staticBase, false);
            backR.color = new Color(.68f, .68f, .72f, 1f);
        }

        RectTransform slotRect = AlbumChild(scene, "CraftFreePack", x, y, 32f, 48f, ShopW, ShopH);
        Image im = AlbumImage(slotRect, staticBase, true);

        Text priceText = BuildShopPriceLabel(scene, "Craft_Price", tagX, tagY);

        ShopSlotState state = new ShopSlotState
        {
            title = "Craft Free Pack",
            image = im,
            priceText = priceText,
            idleFrames = idle,
            hoverSprite = hover,
            disabledSprite = disabled,
            phaseOffset = phase,
            canAfford = () => fragments >= config.fragmentCraftCost,
            getPrice = () => config.fragmentCraftCost + " FRAG",
            getTooltip = () => "Craft Free Pack  —  " + fragments + "/" + config.fragmentCraftCost + " Fragments" +
                (fragments >= config.fragmentCraftCost ? "  (Click to craft)" : "  (Collect more fragments)")
        };
        shopSlots.Add(state);

        AttachShopSlotHandlers(im, state, () =>
        {
            if (fragments < config.fragmentCraftCost)
            {
                SetNotice("Need " + config.fragmentCraftCost + " fragments to craft a free pack.");
                return;
            }
            CraftPack();
            RefreshShopUI();
        });
    }

    Text BuildShopPriceLabel(RectTransform scene, string name, float tagX, float tagY)
    {
        // Plate is 34x11 at (tagX, tagY); inset 2px horizontally and 1px vertically for crisp fit.
        RectTransform rect = AlbumChild(scene, name, tagX + 2f, tagY + 1f, 30f, 9f, ShopW, ShopH);
        Text t = MakeText(rect, "", 16, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Color(.22f, .13f, .07f, 1f));
        t.fontStyle = FontStyle.Bold;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = 6;
        t.resizeTextMaxSize = 18;
        return t;
    }

    void AttachShopSlotHandlers(Image im, ShopSlotState state, UnityEngine.Events.UnityAction onClick)
    {
        AlbumClick(im, onClick);
        EventTrigger trigger = im.gameObject.AddComponent<EventTrigger>();

        EventTrigger.Entry enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ =>
        {
            state.hovered = true;
            if (shopTooltip != null && state.getTooltip != null) shopTooltip.text = state.getTooltip();
            UpdateShopSlotVisual(state, Time.time);
        });
        trigger.triggers.Add(enter);

        EventTrigger.Entry exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exit.callback.AddListener(_ =>
        {
            state.hovered = false;
            if (shopTooltip != null) shopTooltip.text = "Click a pack or item on the shelf to buy.";
            UpdateShopSlotVisual(state, Time.time);
        });
        trigger.triggers.Add(exit);
    }

    void RefreshShopUI()
    {
        if (shopRoot == null) return;
        float now = Time.time;
        for (int i = 0; i < shopSlots.Count; i++)
        {
            ShopSlotState s = shopSlots[i];
            if (s.priceText != null && s.getPrice != null)
                s.priceText.text = s.getPrice();
            if (s.hovered && shopTooltip != null && s.getTooltip != null)
                shopTooltip.text = s.getTooltip();
            UpdateShopSlotVisual(s, now);
        }
    }

    void UpdateShop()
    {
        if (shopRoot == null || !shopRoot.activeInHierarchy) return;
        float now = Time.time;
        for (int i = 0; i < shopSlots.Count; i++)
            UpdateShopSlotVisual(shopSlots[i], now);
    }

    void UpdateShopSlotVisual(ShopSlotState s, float now)
    {
        if (s == null || s.image == null) return;
        bool affordable = s.canAfford == null || s.canAfford();

        if (!affordable)
        {
            if (s.disabledSprite != null) s.image.sprite = s.disabledSprite;
            s.image.color = s.isMerch ? new Color(.55f, .55f, .60f, 1f) : Color.white;
            return;
        }

        if (s.hovered && s.hoverSprite != null)
        {
            s.image.sprite = s.hoverSprite;
            s.image.color = Color.white;
            return;
        }

        if (s.idleFrames != null && s.idleFrames.Length > 0)
        {
            float animDur = s.idleFrames.Length / ShopAnimFps;
            float cycle = animDur + ShopAnimLoopPause;
            float t = Mathf.Repeat(now + s.phaseOffset, cycle);
            int frame = t < animDur ? Mathf.Min(s.idleFrames.Length - 1, (int)(t * ShopAnimFps)) : 0;
            if (s.idleFrames[frame] != null) s.image.sprite = s.idleFrames[frame];
        }

        s.image.color = s.hovered && s.isMerch ? new Color(1f, .98f, .82f, 1f) : Color.white;
    }
}
