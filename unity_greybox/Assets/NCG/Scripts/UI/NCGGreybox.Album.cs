using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Album screen: book spread with card slots, synergy tabs, page buttons and a card detail panel.
// Partial class so it can use NCGGreybox's private game state (cards, collection, deck, ...).
// Slot positions come from Assets/NCG/album/album_layout.json (pixels inside the 304x168 spread image).
public partial class NCGGreybox
{
    const int AlbumSlotsPerSpread = 12;
    const float SpreadW = 304f, SpreadH = 168f;
    static readonly Vector2[] AlbumSlotPos =
    {
        new Vector2(13, 28), new Vector2(59, 28), new Vector2(105, 28), new Vector2(13, 90), new Vector2(59, 90), new Vector2(105, 90),
        new Vector2(159, 28), new Vector2(205, 28), new Vector2(251, 28), new Vector2(159, 90), new Vector2(205, 90), new Vector2(251, 90)
    };
    static readonly string[] AlbumTabNames = { "semua", "campus", "science", "legend" };

    GameObject albumRoot;
    int albumTab, albumPage;
    string albumSel;
    Image albumSpreadImg;
    GameObject albumSlotsLayer;
    static Sprite[] albumFlipFrames;
    bool albumFlipping;
    int albumFlipDir; // +1 = next, -1 = prev
    int albumTargetPage;
    float albumFlipTimer;

    static Sprite[] LoadAlbumFlipFrames()
    {
        if (albumFlipFrames != null && albumFlipFrames.Length == 7 && albumFlipFrames[0] != null) return albumFlipFrames;
        Texture2D t = Resources.Load<Texture2D>("NCGAlbum/flip_next_spritesheet_7f");
        if (t == null) return null;
        t.filterMode = FilterMode.Point;
        float fw = t.width / 7f;
        albumFlipFrames = new Sprite[7];
        for (int i = 0; i < 7; i++)
            albumFlipFrames[i] = Sprite.Create(t, new Rect(i * fw, 0, fw, t.height), new Vector2(.5f, .5f), 16f);
        return albumFlipFrames;
    }

    void StartAlbumPageFlip(int targetPage, int dir)
    {
        if (albumFlipping) return;
        Sprite[] frames = LoadAlbumFlipFrames();
        if (frames == null || albumSpreadImg == null)
        {
            albumPage = targetPage;
            ShowAlbum();
            return;
        }
        albumFlipping = true;
        albumFlipDir = dir >= 0 ? 1 : -1;
        albumTargetPage = targetPage;
        albumFlipTimer = 0f;
        if (albumSlotsLayer != null) albumSlotsLayer.SetActive(false);
        albumSpreadImg.sprite = frames[albumFlipDir > 0 ? 0 : frames.Length - 1];
    }

    void UpdateAlbumFlip()
    {
        if (!albumFlipping || albumRoot == null || albumSpreadImg == null) { albumFlipping = false; return; }
        Sprite[] frames = LoadAlbumFlipFrames();
        if (frames == null || frames.Length == 0) { albumFlipping = false; return; }
        albumFlipTimer += Time.unscaledDeltaTime;
        const float fps = 22f;
        int step = (int)(albumFlipTimer * fps);
        if (step >= frames.Length)
        {
            albumFlipping = false;
            albumPage = albumTargetPage;
            ShowAlbum();
            return;
        }
        int idx = albumFlipDir > 0 ? step : (frames.Length - 1 - step);
        if (frames[idx] != null) albumSpreadImg.sprite = frames[idx];
    }

    Button MakeAlbumButton(Transform parent, string label, string spriteName, Vector2 a, Vector2 b, Color fallbackColor, UnityEngine.Events.UnityAction onClick)
    {
        GameObject o = new GameObject("AlbumBtn_" + label, typeof(RectTransform));
        RectTransform r = (RectTransform)o.transform;
        r.SetParent(parent, false);
        r.anchorMin = a;
        r.anchorMax = b;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;

        Image im = o.AddComponent<Image>();
        Sprite s = NCGCardArt.Get(spriteName);
        im.sprite = s;
        im.color = s != null ? Color.white : fallbackColor;
        im.preserveAspect = false;
        im.raycastTarget = true;

        Button bt = o.AddComponent<Button>();
        bt.targetGraphic = im;
        ColorBlock cb = bt.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
        cb.pressedColor = new Color(.78f, .78f, .78f, 1f);
        cb.fadeDuration = .08f;
        bt.colors = cb;
        bt.onClick.AddListener(onClick);

        Text t = MakeText(o.transform, label, 17, TextAnchor.MiddleCenter, new Vector2(.05f, .06f), new Vector2(.95f, .94f), Color.white);
        t.fontStyle = FontStyle.Bold;
        Outline ol = t.gameObject.AddComponent<Outline>();
        ol.effectColor = new Color(.08f, .05f, .04f, .95f);
        ol.effectDistance = new Vector2(1.5f, -1.5f);
        return bt;
    }

    int OwnedCount(string id) { return collection.FindAll(x => x.id == id).Count; }
    int DeckCount(string id) { return deck.FindAll(x => x.id == id).Count; }

    List<Card> AlbumList()
    {
        List<Card> list = new List<Card>();
        string want = albumTab == 1 ? "Campus" : albumTab == 2 ? "Science" : albumTab == 3 ? "Legend" : null;
        foreach (Card c in cards)
            if (want == null || string.Equals(c.synergy, want, System.StringComparison.OrdinalIgnoreCase)) list.Add(c);
        return list;
    }

    // Child positioned by pixel rectangle (x, y from the top-left) inside a W x H reference area.
    RectTransform AlbumChild(Transform parent, string name, float x, float y, float w, float h, float W, float H)
    {
        GameObject o = new GameObject(name, typeof(RectTransform));
        RectTransform r = (RectTransform)o.transform;
        r.SetParent(parent, false);
        r.anchorMin = new Vector2(x / W, 1f - (y + h) / H);
        r.anchorMax = new Vector2((x + w) / W, 1f - y / H);
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
        return r;
    }

    Image AlbumImage(RectTransform r, Sprite s, bool raycast)
    {
        Image im = r.gameObject.AddComponent<Image>();
        im.sprite = s;
        im.preserveAspect = true;
        if (s == null) im.color = new Color(.3f, .3f, .3f, 1f);
        im.raycastTarget = raycast;
        return im;
    }

    // Container that keeps a W:H aspect inside its parent (FitInParent) or covers it (EnvelopeParent).
    RectTransform AlbumAspect(Transform parent, string name, float aspect, AspectRatioFitter.AspectMode mode)
    {
        GameObject o = new GameObject(name, typeof(RectTransform));
        RectTransform r = (RectTransform)o.transform;
        r.SetParent(parent, false);
        r.anchorMin = new Vector2(.5f, .5f);
        r.anchorMax = new Vector2(.5f, .5f);
        r.pivot = new Vector2(.5f, .5f);
        AspectRatioFitter f = o.AddComponent<AspectRatioFitter>();
        f.aspectMode = mode;
        f.aspectRatio = aspect;
        return r;
    }

    RectTransform AlbumArea(Transform parent, string name, float x0, float y0, float x1, float y1)
    {
        GameObject o = new GameObject(name, typeof(RectTransform));
        RectTransform r = (RectTransform)o.transform;
        r.SetParent(parent, false);
        r.anchorMin = new Vector2(x0, y0);
        r.anchorMax = new Vector2(x1, y1);
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
        return r;
    }

    void AlbumClick(Image im, UnityEngine.Events.UnityAction action)
    {
        im.raycastTarget = true;
        Button b = im.gameObject.AddComponent<Button>();
        b.targetGraphic = im;
        b.onClick.AddListener(action);
    }

    void ShowAlbum()
    {
        Prepare("DECK / ALBUM", "");
        content.gameObject.SetActive(false);

        List<Card> list = AlbumList();
        int spreads = Mathf.Max(1, Mathf.CeilToInt(list.Count / (float)AlbumSlotsPerSpread));
        albumPage = Mathf.Clamp(albumPage, 0, spreads - 1);
        if (albumSel == null || !list.Exists(c => c.id == albumSel)) albumSel = list.Count > 0 ? list[0].id : null;

        albumRoot = new GameObject("AlbumUI", typeof(RectTransform));
        RectTransform root = (RectTransform)albumRoot.transform;
        root.SetParent(screenPanel.transform, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;

        // Wooden table background, cropped (not stretched) to fill the screen.
        RectTransform tableMask = AlbumArea(root, "Table", 0f, 0f, 1f, 1f);
        tableMask.gameObject.AddComponent<RectMask2D>();
        RectTransform table = AlbumAspect(tableMask, "TableImage", 384f / 180f, AspectRatioFitter.AspectMode.EnvelopeParent);
        AlbumImage(table, NCGCardArt.Get("bg_meja_coklat_terang"), false);

        BuildAlbumBook(root, list, spreads);
        BuildAlbumTabs(root);
        BuildAlbumDetail(root, list);
        BuildAlbumBottomBar(root);

        // Notices ("Deck is full", ...) must stay visible above the album.
        notice.rectTransform.anchorMin = new Vector2(.42f, .89f);
        notice.rectTransform.anchorMax = new Vector2(.98f, .99f);
        notice.rectTransform.offsetMin = Vector2.zero;
        notice.rectTransform.offsetMax = Vector2.zero;
        notice.alignment = TextAnchor.MiddleLeft;
        notice.fontSize = 16;
        notice.color = Color.white;
        notice.transform.SetAsLastSibling();
    }

    void BuildAlbumBook(RectTransform root, List<Card> list, int spreads)
    {
        RectTransform area = AlbumArea(root, "BookArea", .02f, .14f, .62f, .87f);
        RectTransform book = AlbumAspect(area, "Book", SpreadW / SpreadH, AspectRatioFitter.AspectMode.FitInParent);

        AlbumImage(AlbumChild(book, "Shadow", -10f, -8f, 324f, 184f, SpreadW, SpreadH), NCGCardArt.Get("book_shadow"), false);
        albumSpreadImg = AlbumImage(AlbumChild(book, "Spread", 0f, 0f, SpreadW, SpreadH, SpreadW, SpreadH), NCGCardArt.Get("book_open_spread"), false);
        albumSpreadImg.preserveAspect = false;

        // Slots container hidden briefly during page-flip animation so cards don't float over turning pages
        RectTransform slotsRt = AlbumArea(book, "SlotsLayer", 0f, 0f, 1f, 1f);
        albumSlotsLayer = slotsRt.gameObject;

        for (int i = 0; i < AlbumSlotsPerSpread; i++)
        {
            Vector2 p = AlbumSlotPos[i];
            int g = albumPage * AlbumSlotsPerSpread + i;
            RectTransform slot = AlbumChild(slotsRt, "Slot" + i, p.x, p.y, 40f, 56f, SpreadW, SpreadH);
            if (g >= list.Count)
            {
                AlbumImage(slot, NCGCardArt.Get("slot_empty"), false);
                continue;
            }
            Card c = list[g];
            int owned = OwnedCount(c.id);
            Image im = AlbumImage(slot, NCGCardArt.Thumb(c.id, owned == 0), false);
            string id = c.id;
            AlbumClick(im, () => { if (!albumFlipping) { albumSel = id; ShowAlbum(); } });
            if (owned > 1)
            {
                Text badge = MakeText(slot, "x" + owned, 15, TextAnchor.LowerRight, new Vector2(.15f, 0f), new Vector2(.96f, .34f), new Color(1f, .95f, .55f, 1f));
                badge.fontStyle = FontStyle.Bold;
                Outline bo = badge.gameObject.AddComponent<Outline>();
                bo.effectColor = Color.black;
                bo.effectDistance = new Vector2(1.5f, -1.5f);
            }
            if (c.id == albumSel)
                AlbumImage(AlbumChild(slotsRt, "Selected", p.x - 2f, p.y - 2f, 44f, 60f, SpreadW, SpreadH), NCGCardArt.Get("slot_selected"), false);
        }

        // Page numbers on the plates under each page.
        for (int side = 0; side < 2; side++)
        {
            float cx = side == 0 ? 79f : 225f;
            RectTransform plate = AlbumChild(slotsRt, "Plate" + side, cx - 20f, 154f, 40f, 12f, SpreadW, SpreadH);
            AlbumImage(plate, NCGCardArt.Get("page_number_plate"), false);
            Text n = MakeText(plate, (albumPage * 2 + side + 1).ToString(), 13, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Color.white);
            n.fontStyle = FontStyle.Bold;
            n.resizeTextForBestFit = true;
            n.gameObject.AddComponent<Outline>().effectColor = Color.black;
        }

        // Page turn arrows (always trigger the 7-frame page-flip animation!)
        Image prev = AlbumImage(AlbumChild(book, "Prev", 4f, 140f, 22f, 22f, SpreadW, SpreadH), NCGCardArt.Get("btn_prev"), true);
        prev.color = albumPage > 0 ? Color.white : new Color(.55f, .55f, .55f, .65f);
        AlbumClick(prev, () =>
        {
            if (albumPage > 0) StartAlbumPageFlip(albumPage - 1, -1);
            else if (spreads > 1) StartAlbumPageFlip(spreads - 1, -1);
            else StartAlbumPageFlip(0, -1);
        });

        Image next = AlbumImage(AlbumChild(book, "Next", 278f, 140f, 22f, 22f, SpreadW, SpreadH), NCGCardArt.Get("btn_next"), true);
        next.color = albumPage < spreads - 1 ? Color.white : new Color(.55f, .55f, .55f, .65f);
        AlbumClick(next, () =>
        {
            if (albumPage < spreads - 1) StartAlbumPageFlip(albumPage + 1, +1);
            else if (spreads > 1) StartAlbumPageFlip(0, +1);
            else StartAlbumPageFlip(0, +1);
        });
    }

    void BuildAlbumTabs(RectTransform root)
    {
        RectTransform row = AlbumArea(root, "Tabs", .02f, .89f, .40f, .98f);
        HorizontalLayoutGroup h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 8f;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;
        for (int i = 0; i < AlbumTabNames.Length; i++)
        {
            int tab = i;
            GameObject o = new GameObject("Tab_" + AlbumTabNames[i], typeof(RectTransform));
            o.transform.SetParent(row, false);
            Image im = o.AddComponent<Image>();
            im.sprite = NCGCardArt.Get("tab_" + AlbumTabNames[i]);
            im.preserveAspect = true;
            im.color = i == albumTab ? Color.white : new Color(.6f, .6f, .6f, 1f);
            AlbumClick(im, () => { albumTab = tab; albumPage = 0; albumSel = null; ShowAlbum(); });
        }
    }

    void BuildAlbumDetail(RectTransform root, List<Card> list)
    {
        RectTransform area = AlbumArea(root, "DetailArea", .65f, .30f, .98f, .87f);
        RectTransform panel = AlbumAspect(area, "Panel", 150f / 140f, AspectRatioFitter.AspectMode.FitInParent);
        AlbumImage(panel, NCGCardArt.Get("panel_card_detail"), false);

        Card c = albumSel == null ? null : list.Find(x => x.id == albumSel);
        if (c == null)
        {
            MakeText(panel, "No card selected", 14, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Color.white);
            return;
        }

        int owned = OwnedCount(c.id), inDeck = DeckCount(c.id);
        RectTransform art = AlbumChild(panel, "CardArt", 6f, 14f, 80f, 112f, 150f, 140f);
        AlbumImage(art, owned > 0 ? NCGCardArt.Full(c.id) : NCGCardArt.Thumb(c.id, true), false);

        // Subtle dark backing behind right-side stats so every word & number is super readable
        RectTransform statBg = AlbumArea(panel, "StatReadabilityBg", .575f, .08f, .965f, .86f);
        Image sbImg = statBg.gameObject.AddComponent<Image>();
        sbImg.color = new Color(.08f, .06f, .12f, .72f);
        sbImg.raycastTarget = false;

        if (owned > 0)
        {
            Text titleTxt = MakeText(panel, c.displayName, 21, TextAnchor.MiddleCenter, new Vector2(.04f, .88f), new Vector2(.96f, .99f), new Color(1f, .92f, .48f, 1f));
            titleTxt.fontStyle = FontStyle.Bold;
            Outline to = titleTxt.gameObject.AddComponent<Outline>();
            to.effectColor = Color.black;
            to.effectDistance = new Vector2(1.5f, -1.5f);

            string info = c.rarity.ToUpperInvariant() + "\n\nATK:  " + c.atk + "\nDEF:  " + c.defense + "\n\nSynergy:\n" + c.synergy + "\n\nOwned: x" + owned + "\nIn Deck: " + inDeck;
            Text infoTxt = MakeText(panel, info, 17, TextAnchor.UpperLeft, new Vector2(.60f, .10f), new Vector2(.95f, .84f), Color.white);
            infoTxt.fontStyle = FontStyle.Bold;
            infoTxt.lineSpacing = 1.12f;
            infoTxt.gameObject.AddComponent<Outline>().effectColor = Color.black;
        }
        else
        {
            Text titleTxt = MakeText(panel, "???", 21, TextAnchor.MiddleCenter, new Vector2(.04f, .88f), new Vector2(.96f, .99f), new Color(.82f, .82f, .88f, 1f));
            titleTxt.fontStyle = FontStyle.Bold;
            titleTxt.gameObject.AddComponent<Outline>().effectColor = Color.black;

            Text lockedTxt = MakeText(panel, "Not collected yet.\n\nOpen booster packs in the Shop to unlock!", 16, TextAnchor.UpperLeft, new Vector2(.60f, .10f), new Vector2(.95f, .84f), new Color(.92f, .92f, .96f, 1f));
            lockedTxt.fontStyle = FontStyle.Bold;
            lockedTxt.gameObject.AddComponent<Outline>().effectColor = Color.black;
        }

        if (owned > 0)
        {
            RectTransform acts = AlbumArea(root, "DetailActions", .65f, .15f, .98f, .28f);
            string id = c.id;
            MakeAlbumButton(acts, "ADD TO DECK", "album_btn_add", new Vector2(0f, 0f), new Vector2(.49f, 1f), new Color(.18f, .66f, .34f, 1f), () => AddToDeck(id));
            if (inDeck > 0)
                MakeAlbumButton(acts, "REMOVE", "album_btn_remove", new Vector2(.51f, 0f), new Vector2(1f, 1f), new Color(.72f, .22f, .26f, 1f), () => RemoveFromDeck(id));
        }
    }

    void BuildAlbumBottomBar(RectTransform root)
    {
        RectTransform bar = AlbumArea(root, "DeckBar", .02f, .02f, .62f, .12f);

        // Dark warm-wood plaque behind Deck/Cards counter for high contrast on the wooden table
        RectTransform counterBg = AlbumArea(bar, "DeckCounterPlaque", 0f, .04f, .46f, .96f);
        Image cbImg = counterBg.gameObject.AddComponent<Image>();
        Sprite cbSpr = NCGCardArt.Get("album_deckbar_bg");
        cbImg.sprite = cbSpr;
        cbImg.color = cbSpr != null ? Color.white : new Color(.18f, .12f, .08f, .92f);
        cbImg.raycastTarget = false;

        Text deckTxt = MakeText(counterBg, "Deck: " + deck.Count + " / " + DeckSize() + "   |   Cards: " + collection.Count, 19, TextAnchor.MiddleCenter, new Vector2(.04f, .08f), new Vector2(.96f, .92f), new Color(1f, .96f, .84f, 1f));
        deckTxt.fontStyle = FontStyle.Bold;
        Outline dOut = deckTxt.gameObject.AddComponent<Outline>();
        dOut.effectColor = Color.black;
        dOut.effectDistance = new Vector2(1.5f, -1.5f);

        MakeAlbumButton(bar, "CLEAR DECK", "album_btn_clear", new Vector2(.48f, .04f), new Vector2(.72f, .96f), new Color(.48f, .32f, .20f, 1f), ClearDeck);
        MakeAlbumButton(bar, "AUTO FILL", "album_btn_autofill", new Vector2(.74f, .04f), new Vector2(1f, .96f), new Color(.86f, .64f, .16f, 1f), ReplaceDeck);
    }
}
