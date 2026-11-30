using UnityEngine;
using UnityEngine.UI;

// Styled pixel-art Settings screen and Duel Boss-Select screen.
// Uses generated assets from Assets/Resources/NCGArt/ (settings_* and duel_* + boss portraits).
public partial class NCGGreybox
{
    GameObject settingsUiRoot;
    GameObject battleSelectRoot;
    GameObject mainMenuUiRoot;
    GameObject celebrationModalRoot;

    void ClearSettingsAndBattleUI()
    {
        if (settingsUiRoot != null) { Destroy(settingsUiRoot); settingsUiRoot = null; }
        if (battleSelectRoot != null) { Destroy(battleSelectRoot); battleSelectRoot = null; }
        if (mainMenuUiRoot != null) { Destroy(mainMenuUiRoot); mainMenuUiRoot = null; }
        CloseCelebrationModal();
    }

    void CloseCelebrationModal()
    {
        if (celebrationModalRoot != null) { Destroy(celebrationModalRoot); celebrationModalRoot = null; }
    }

    static Sprite LoadUiArtSprite(string name)
    {
        Texture2D t = Resources.Load<Texture2D>("NCGArt/" + name);
        if (t == null) return null;
        t.filterMode = FilterMode.Point;
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 16f);
    }

    Button MakePixelArtButton(Transform parent, string label, string spriteName, Color fallbackColor, Color textColor, UnityEngine.Events.UnityAction onClick)
    {
        GameObject o = new GameObject("Btn_" + label, typeof(RectTransform));
        o.transform.SetParent(parent, false);
        Image im = o.AddComponent<Image>();
        Sprite s = LoadUiArtSprite(spriteName);
        im.sprite = s;
        im.color = s != null ? Color.white : fallbackColor;
        im.preserveAspect = false;
        im.raycastTarget = true;

        Button b = o.AddComponent<Button>();
        b.targetGraphic = im;
        ColorBlock cb = b.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
        cb.pressedColor = new Color(.78f, .78f, .78f, 1f);
        cb.fadeDuration = .08f;
        b.colors = cb;
        b.onClick.AddListener(onClick);

        Text t = MakeText(o.transform, label, 18, TextAnchor.MiddleCenter, new Vector2(.06f, .08f), new Vector2(.94f, .92f), textColor);
        t.fontStyle = FontStyle.Bold;
        Outline ol = t.gameObject.AddComponent<Outline>();
        ol.effectColor = new Color(.08f, .08f, .14f, .9f);
        return b;
    }

    void ShowStyledSettings()
    {
        string acct = string.IsNullOrEmpty(currentUser) ? "Guest" : currentUser;
        Prepare("SETTINGS", "");
        content.gameObject.SetActive(false);

        settingsUiRoot = new GameObject("SettingsUI", typeof(RectTransform));
        RectTransform root = (RectTransform)settingsUiRoot.transform;
        root.SetParent(screenPanel.transform, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;

        // Pixel-art workshop backdrop
        Image bg = settingsUiRoot.AddComponent<Image>();
        Sprite bgSpr = LoadUiArtSprite("settings_bg");
        bg.sprite = bgSpr;
        bg.color = bgSpr != null ? Color.white : new Color(.10f, .12f, .18f, 1f);
        bg.raycastTarget = false;

        // Centered framed settings panel
        RectTransform panel = AlbumArea(root, "SettingsPanel", .24f, .07f, .76f, .93f);
        Image panelImg = panel.gameObject.AddComponent<Image>();
        Sprite panelSpr = LoadUiArtSprite("settings_panel");
        panelImg.sprite = panelSpr;
        panelImg.color = panelSpr != null ? Color.white : new Color(.18f, .21f, .30f, 1f);
        panelImg.raycastTarget = false;

        // Header row with gear icon
        Sprite gearSpr = LoadUiArtSprite("settings_gear_icon");
        if (gearSpr != null)
        {
            RectTransform gearRt = AlbumArea(panel, "GearIcon", .07f, .84f, .15f, .94f);
            Image gImg = gearRt.gameObject.AddComponent<Image>();
            gImg.sprite = gearSpr;
            gImg.preserveAspect = true;
            gImg.raycastTarget = false;
        }
        Text hdr = MakeText(panel, "SETTINGS", 28, TextAnchor.MiddleLeft, new Vector2(.17f, .84f), new Vector2(.92f, .94f), new Color(1f, .92f, .52f, 1f));
        hdr.fontStyle = FontStyle.Bold;
        hdr.gameObject.AddComponent<Outline>().effectColor = new Color(.06f, .06f, .12f, 1f);

        string payMode = HasMidtransConfig() ? "Midtrans Sandbox (Worker Backend)" : "Demo Mode (Set Payment Backend URL)";
        string subInfo = "Account: " + acct + "   |   Payment: " + payMode;
        MakeText(panel, subInfo, 14, TextAnchor.MiddleCenter, new Vector2(.06f, .76f), new Vector2(.94f, .83f), new Color(.78f, .84f, .96f, 1f));

        // Vertical button stack
        RectTransform list = AlbumArea(panel, "ButtonList", .14f, .10f, .86f, .74f);
        VerticalLayoutGroup vlg = list.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 12f;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = true;

        MakePixelArtButton(list, "BUNDLES / TOP UP (MIDTRANS)", "settings_btn_gold", new Color(.92f, .68f, .16f, 1f), Color.white, ShowPurchaseStore);
        MakePixelArtButton(list, IsBgmMuted() ? "MUSIC (BGM): OFF" : "MUSIC (BGM): ON", "settings_btn", new Color(.24f, .36f, .54f, 1f), Color.white, () => { ToggleBgmMute(); ShowSettings(); });
        MakePixelArtButton(list, "SAVE GAME", "settings_btn", new Color(.24f, .36f, .54f, 1f), Color.white, () => { SaveGame(); SetNotice("Game saved."); });
        MakePixelArtButton(list, "LOAD GAME", "settings_btn", new Color(.24f, .36f, .54f, 1f), Color.white, () => { LoadGame(); RefreshHud(); ShowSettings(); SetNotice("Game loaded."); });
        MakePixelArtButton(list, "LOGOUT / SWITCH ACCOUNT", "settings_btn", new Color(.24f, .36f, .54f, 1f), Color.white, LogoutAccount);
        MakePixelArtButton(list, "MAIN MENU", "settings_btn", new Color(.24f, .36f, .54f, 1f), Color.white, ShowMainMenu);
#if !UNITY_WEBGL
        MakePixelArtButton(list, "QUIT GAME", "settings_btn_danger", new Color(.72f, .20f, .26f, 1f), Color.white, QuitGame);
#endif

        // Keep notice visible at bottom
        notice.rectTransform.anchorMin = new Vector2(.18f, .01f);
        notice.rectTransform.anchorMax = new Vector2(.82f, .07f);
        notice.rectTransform.offsetMin = Vector2.zero;
        notice.rectTransform.offsetMax = Vector2.zero;
        notice.alignment = TextAnchor.MiddleCenter;
        notice.color = new Color(1f, .95f, .70f, 1f);
        notice.transform.SetAsLastSibling();
    }

    static string BossPortraitName(BossData boss)
    {
        if (boss != null && !string.IsNullOrEmpty(boss.portrait)) return boss.portrait;
        if (boss != null && boss.id == "tengkulak") return "portrait_tengkulak_kartu_lokal";
        if (boss != null && boss.id == "suki") return "portrait_suki_liar";
        return "portrait_dosen_the_last_acc";
    }

    void ShowStyledBattleSelect()
    {
        Prepare("CARD DUEL", "");
        content.gameObject.SetActive(false);

        battleSelectRoot = new GameObject("BattleSelectUI", typeof(RectTransform));
        RectTransform root = (RectTransform)battleSelectRoot.transform;
        root.SetParent(screenPanel.transform, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;

        // Duel arena playmat backdrop
        Image bg = battleSelectRoot.AddComponent<Image>();
        Sprite bgSpr = LoadUiArtSprite("duel_arena_bg");
        bg.sprite = bgSpr;
        bg.color = bgSpr != null ? Color.white : new Color(.10f, .12f, .20f, 1f);
        bg.raycastTarget = false;

        // Header banner
        Text hdr = MakeText(root, "CHOOSE DUEL OPPONENT", 32, TextAnchor.MiddleCenter, new Vector2(.15f, .86f), new Vector2(.85f, .96f), new Color(1f, .88f, .36f, 1f));
        hdr.fontStyle = FontStyle.Bold;
        hdr.gameObject.AddComponent<Outline>().effectColor = new Color(.06f, .04f, .12f, 1f);

        int reqDeck = DeckSize();
        string deckStatus = deck.Count < reqDeck
            ? "Deck: " + deck.Count + " / " + reqDeck + "  (Build a " + reqDeck + "-card deck in Album to duel!)"
            : "Deck Ready: " + deck.Count + " / " + reqDeck + "  —  Select a Boss to Duel!";
        if (ending) deckStatus += "   |   ENDING UNLOCKED: The Last ACC";
        Text sub = MakeText(root, deckStatus, 16, TextAnchor.MiddleCenter, new Vector2(.10f, .78f), new Vector2(.90f, .86f), deck.Count == reqDeck ? new Color(.55f, 1f, .70f, 1f) : new Color(1f, .78f, .52f, 1f));
        sub.fontStyle = FontStyle.Bold;
        sub.gameObject.AddComponent<Outline>().effectColor = Color.black;

        // Boss challenge cards list
        RectTransform list = AlbumArea(root, "BossList", .16f, .14f, .84f, .75f);
        VerticalLayoutGroup vlg = list.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 18f;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = true;

        Sprite cardBgSpr = LoadUiArtSprite("duel_boss_card");
        foreach (BossData boss in config.bosses)
        {
            BossData b = boss;
            bool locked = stage < b.stageRequired;
            bool beaten = defeated.Contains(b.id);
            int bossLp = BossLp(b);

            GameObject row = new GameObject("Boss_" + b.id, typeof(RectTransform));
            row.transform.SetParent(list, false);
            Image rowImg = row.AddComponent<Image>();
            rowImg.sprite = cardBgSpr;
            rowImg.color = locked ? new Color(.55f, .55f, .60f, 1f) : Color.white;
            rowImg.raycastTarget = true;

            Button btn = row.AddComponent<Button>();
            btn.targetGraphic = rowImg;
            btn.onClick.AddListener(() => StartBattle(b));

            // Portrait on left
            Sprite pSpr = LoadUiArtSprite(BossPortraitName(b));
            if (pSpr != null)
            {
                RectTransform pRt = AlbumArea(row.transform, "Portrait", .03f, .12f, .17f, .88f);
                Image pImg = pRt.gameObject.AddComponent<Image>();
                pImg.sprite = pSpr;
                pImg.preserveAspect = true;
                pImg.color = locked ? new Color(.5f, .5f, .5f, 1f) : Color.white;
                pImg.raycastTarget = false;
            }

            // Boss info in middle
            string statusTag = beaten ? "  [DEFEATED]" : (locked ? "  [LOCKED - STAGE " + b.stageRequired + "]" : "  [READY]");
            Text bName = MakeText(row.transform, b.name + statusTag, 22, TextAnchor.MiddleLeft, new Vector2(.20f, .52f), new Vector2(.76f, .88f), locked ? new Color(.7f, .7f, .75f, 1f) : new Color(1f, .92f, .55f, 1f));
            bName.fontStyle = FontStyle.Bold;
            bName.gameObject.AddComponent<Outline>().effectColor = Color.black;

            string bMeta = "Boss LP: " + bossLp + "   |   Stage Req: " + b.stageRequired + "   |   Reward: Rp " + b.reward.ToString("N0");
            MakeText(row.transform, bMeta, 15, TextAnchor.MiddleLeft, new Vector2(.20f, .14f), new Vector2(.76f, .48f), Color.white);

            // Action badge on right
            RectTransform tagRt = AlbumArea(row.transform, "DuelTag", .78f, .22f, .96f, .78f);
            Image tagImg = tagRt.gameObject.AddComponent<Image>();
            tagImg.sprite = LoadUiArtSprite(locked ? "settings_btn" : "duel_btn_battle");
            tagImg.color = locked ? new Color(.5f, .5f, .55f, 1f) : Color.white;
            tagImg.raycastTarget = false;
            Text tagTxt = MakeText(tagRt, locked ? "LOCKED" : (beaten ? "CLAIMED" : "DUEL!"), 17, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Color.white);
            tagTxt.fontStyle = FontStyle.Bold;
            tagTxt.gameObject.AddComponent<Outline>().effectColor = Color.black;
        }

        // Keep notice visible at bottom
        notice.rectTransform.anchorMin = new Vector2(.12f, .02f);
        notice.rectTransform.anchorMax = new Vector2(.88f, .11f);
        notice.rectTransform.offsetMin = Vector2.zero;
        notice.rectTransform.offsetMax = Vector2.zero;
        notice.alignment = TextAnchor.MiddleCenter;
        notice.color = new Color(1f, .95f, .70f, 1f);
        notice.transform.SetAsLastSibling();
    }

    void ShowStyledMainMenu()
    {
        Prepare("MAIN MENU", "");
        content.gameObject.SetActive(false);

        mainMenuUiRoot = new GameObject("MainMenuUI", typeof(RectTransform));
        RectTransform root = (RectTransform)mainMenuUiRoot.transform;
        root.SetParent(screenPanel.transform, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;

        // Twilight campus pixel-art backdrop
        Image bg = mainMenuUiRoot.AddComponent<Image>();
        Sprite bgSpr = LoadUiArtSprite("mainmenu_bg");
        bg.sprite = bgSpr;
        bg.color = bgSpr != null ? Color.white : new Color(.10f, .09f, .18f, 1f);
        bg.raycastTarget = false;

        // Ornate center title panel
        RectTransform panel = AlbumArea(root, "MainMenuPanel", .25f, .10f, .75f, .90f);
        Image panelImg = panel.gameObject.AddComponent<Image>();
        Sprite panelSpr = LoadUiArtSprite("mainmenu_panel");
        panelImg.sprite = panelSpr;
        panelImg.color = panelSpr != null ? Color.white : new Color(.14f, .12f, .24f, .96f);
        panelImg.raycastTarget = false;

        Text hdr = MakeText(panel, "NGAWI CARD GAME", 30, TextAnchor.MiddleCenter, new Vector2(.14f, .76f), new Vector2(.86f, .91f), new Color(1f, .92f, .46f, 1f));
        hdr.fontStyle = FontStyle.Bold;
        Outline hdrOut = hdr.gameObject.AddComponent<Outline>();
        hdrOut.effectColor = new Color(.06f, .04f, .14f, 1f);
        hdrOut.effectDistance = new Vector2(2f, -2f);

        string acct = string.IsNullOrEmpty(currentUser) ? "Guest" : currentUser;
        Text sub = MakeText(panel, "Signed in as " + acct + "  |  Stage " + stage + "  |  Cards " + collection.Count, 15, TextAnchor.MiddleCenter, new Vector2(.08f, .64f), new Vector2(.92f, .74f), new Color(.84f, .88f, .98f, 1f));
        sub.fontStyle = FontStyle.Bold;
        sub.gameObject.AddComponent<Outline>().effectColor = Color.black;

        RectTransform list = AlbumArea(panel, "MainMenuButtons", .16f, .12f, .84f, .60f);
        VerticalLayoutGroup vlg = list.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 16f;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = true;

        MakePixelArtButton(list, "CONTINUE GAME", "mainmenu_btn_continue", new Color(.18f, .66f, .34f, 1f), Color.white, () => Open(1));
        MakePixelArtButton(list, "NEW GAME", "mainmenu_btn_newgame", new Color(.20f, .46f, .80f, 1f), Color.white, NewGame);
#if !UNITY_WEBGL
        MakePixelArtButton(list, "QUIT GAME", "mainmenu_btn_quit", new Color(.72f, .20f, .26f, 1f), Color.white, QuitGame);
#endif

        notice.rectTransform.anchorMin = new Vector2(.16f, .01f);
        notice.rectTransform.anchorMax = new Vector2(.84f, .09f);
        notice.rectTransform.offsetMin = Vector2.zero;
        notice.rectTransform.offsetMax = Vector2.zero;
        notice.alignment = TextAnchor.MiddleCenter;
        notice.color = new Color(1f, .95f, .70f, 1f);
        notice.transform.SetAsLastSibling();
    }

    static Sprite LoadSmoothArtSprite(string resourcePath)
    {
        Texture2D t = Resources.Load<Texture2D>(resourcePath);
        if (t == null) return null;
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 100f);
    }

    void ShowBossVictoryPopup(BossData boss, string unlockNote)
    {
        if (canvas == null || boss == null) return;
        CloseCelebrationModal();

        celebrationModalRoot = new GameObject("BossVictoryOverlay", typeof(RectTransform));
        RectTransform root = (RectTransform)celebrationModalRoot.transform;
        root.SetParent(canvas.transform, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        root.SetAsLastSibling();

        Image dim = celebrationModalRoot.AddComponent<Image>();
        dim.color = new Color(.05f, .03f, .10f, .86f);
        dim.raycastTarget = true;

        // Golden starburst glow behind modal
        Sprite glowSpr = LoadShopSprite("pack_rip_glow");
        if (glowSpr != null)
        {
            RectTransform gr = AlbumArea(root, "VictoryGlow", .22f, .12f, .78f, .90f);
            Image gImg = gr.gameObject.AddComponent<Image>();
            gImg.sprite = glowSpr;
            gImg.color = new Color(1f, .84f, .24f, .42f);
            gImg.preserveAspect = true;
            gImg.raycastTarget = false;
        }

        // Main gold-framed victory panel
        RectTransform panel = AlbumArea(root, "VictoryPanel", .26f, .16f, .74f, .84f);
        Image pImg = panel.gameObject.AddComponent<Image>();
        Sprite panelSpr = LoadUiArtSprite("mainmenu_panel");
        pImg.sprite = panelSpr;
        pImg.color = panelSpr != null ? Color.white : new Color(.14f, .10f, .24f, .98f);
        pImg.raycastTarget = false;

        // Top crimson-and-gold VICTORY ribbon banner
        RectTransform banRt = AlbumArea(root, "VictoryBanner", .28f, .78f, .72f, .92f);
        Image banImg = banRt.gameObject.AddComponent<Image>();
        banImg.sprite = LoadUiArtSprite("boss_victory_banner");
        banImg.preserveAspect = true;
        banImg.raycastTarget = false;
        Text vTxt = MakeText(banRt, "BOSS DEFEATED!", 28, TextAnchor.MiddleCenter, new Vector2(.14f, .16f), new Vector2(.86f, .88f), new Color(1f, .95f, .55f, 1f));
        vTxt.fontStyle = FontStyle.Bold;
        vTxt.gameObject.AddComponent<Outline>().effectColor = Color.black;

        // Trophy + Defeated Boss Portrait side by side
        Sprite trophySpr = LoadUiArtSprite("boss_victory_trophy");
        if (trophySpr != null)
        {
            RectTransform tr = AlbumArea(panel, "Trophy", .16f, .50f, .44f, .82f);
            Image ti = tr.gameObject.AddComponent<Image>();
            ti.sprite = trophySpr;
            ti.preserveAspect = true;
            ti.raycastTarget = false;
        }
        Sprite bossSpr = LoadUiArtSprite(BossPortraitName(boss));
        if (bossSpr != null)
        {
            RectTransform br = AlbumArea(panel, "BossPortrait", .56f, .50f, .84f, .82f);
            Image bi = br.gameObject.AddComponent<Image>();
            bi.sprite = bossSpr;
            bi.preserveAspect = true;
            bi.raycastTarget = false;
        }

        string details = "Defeated: " + boss.name + "\n\nREWARD:  +Rp " + boss.reward.ToString("N0")
            + (string.IsNullOrEmpty(unlockNote) ? "" : "\n" + unlockNote);
        Text dTxt = MakeText(panel, details, 20, TextAnchor.MiddleCenter, new Vector2(.08f, .22f), new Vector2(.92f, .48f), Color.white);
        dTxt.fontStyle = FontStyle.Bold;
        dTxt.gameObject.AddComponent<Outline>().effectColor = Color.black;

        RectTransform btnArea = AlbumArea(panel, "ClaimArea", .24f, .07f, .76f, .20f);
        Button claimBtn = MakePixelArtButton(btnArea, "CLAIM REWARD", "mainmenu_btn_continue", new Color(.20f, .72f, .38f, 1f), Color.white, CloseCelebrationModal);
        RectTransform cbr = (RectTransform)claimBtn.transform;
        cbr.anchorMin = Vector2.zero; cbr.anchorMax = Vector2.one; cbr.offsetMin = Vector2.zero; cbr.offsetMax = Vector2.zero;
    }

    void ShowMerchBoughtPopup(int newVanLevel, int rpsPerLevel)
    {
        if (canvas == null) return;
        CloseCelebrationModal();

        celebrationModalRoot = new GameObject("MerchBoughtOverlay", typeof(RectTransform));
        RectTransform root = (RectTransform)celebrationModalRoot.transform;
        root.SetParent(canvas.transform, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        root.SetAsLastSibling();

        Image dim = celebrationModalRoot.AddComponent<Image>();
        dim.color = new Color(.07f, .03f, .12f, .88f);
        dim.raycastTarget = true;

        // Pink/gold collectible spotlight glow
        Sprite glowSpr = LoadShopSprite("pack_rip_glow");
        if (glowSpr != null)
        {
            RectTransform gr = AlbumArea(root, "MerchGlow", .22f, .14f, .78f, .90f);
            Image gImg = gr.gameObject.AddComponent<Image>();
            gImg.sprite = glowSpr;
            gImg.color = new Color(1f, .48f, .82f, .48f);
            gImg.preserveAspect = true;
            gImg.raycastTarget = false;
        }

        RectTransform panel = AlbumArea(root, "MerchPanel", .27f, .10f, .73f, .90f);
        Image pImg = panel.gameObject.AddComponent<Image>();
        Sprite panelSpr = LoadUiArtSprite("mainmenu_panel");
        pImg.sprite = panelSpr;
        pImg.color = panelSpr != null ? Color.white : new Color(.18f, .10f, .26f, .98f);
        pImg.raycastTarget = false;

        Text hdr = MakeText(panel, "NEW FIGURE COLLECTED!", 26, TextAnchor.MiddleCenter, new Vector2(.10f, .82f), new Vector2(.90f, .93f), new Color(1f, .86f, .96f, 1f));
        hdr.fontStyle = FontStyle.Bold;
        hdr.gameObject.AddComponent<Outline>().effectColor = Color.black;

        // Showcase the high-res cheeky anime catgirl collectible figure (falls back to pixel merch_display if missing)
        Sprite figSpr = LoadSmoothArtSprite("NCGShop/merch_catgirl_figure") ?? LoadShopSprite("merch_display");
        if (figSpr != null)
        {
            RectTransform fr = AlbumArea(panel, "FigureArt", .16f, .34f, .84f, .81f);
            Image fImg = fr.gameObject.AddComponent<Image>();
            fImg.sprite = figSpr;
            fImg.preserveAspect = true;
            fImg.raycastTarget = false;
        }

        string info = "Cheeky Neko Collectible  —  Merch Lv " + newVanLevel + "\n"
            + "Passive Income: +Rp " + rpsPerLevel + "/s   (Total: Rp " + (newVanLevel * rpsPerLevel) + "/s)";
        Text iTxt = MakeText(panel, info, 18, TextAnchor.MiddleCenter, new Vector2(.08f, .19f), new Vector2(.92f, .33f), new Color(1f, .95f, .68f, 1f));
        iTxt.fontStyle = FontStyle.Bold;
        iTxt.gameObject.AddComponent<Outline>().effectColor = Color.black;

        RectTransform btnArea = AlbumArea(panel, "AwesomeArea", .24f, .06f, .76f, .17f);
        Button okBtn = MakePixelArtButton(btnArea, "AWESOME!", "settings_btn_gold", new Color(.92f, .68f, .18f, 1f), Color.white, CloseCelebrationModal);
        RectTransform obr = (RectTransform)okBtn.transform;
        obr.anchorMin = Vector2.zero; obr.anchorMax = Vector2.one; obr.offsetMin = Vector2.zero; obr.offsetMax = Vector2.zero;
    }
}
