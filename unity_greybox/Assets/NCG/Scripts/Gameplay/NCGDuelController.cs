using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class NCGDuelController : MonoBehaviour
{
    public System.Action<bool> Completed;
    bool completionSent;
    CardDuel duel;
    DuelBot bot;
    readonly List<string> log = new List<string>();
    GameObject rootObject, handRoot;
    RectTransform root;
    Text stateText, logText, handText;
    Button playButton, battleButton, endButton, surrenderButton;
    Image playerLpFill, enemyLpFill;
    int playerMaxLp = 4000, enemyMaxLp = 3000;
    string activeBossName = "BOSS";
    int selectedHand = -1;

    static Sprite LoadDuelArt(string name)
    {
        Texture2D t = Resources.Load<Texture2D>("NCGArt/" + name);
        if (t == null) return null;
        t.filterMode = FilterMode.Point;
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 16f);
    }

    public void Begin(List<DuelCard> playerDeck, string bossName, int bossLp, List<DuelCard> enemyDeck, Transform parent, int playerLp = 4000, DuelRulesConfig rulesConfig = null)
    {
        if (parent == null || !parent.gameObject.activeInHierarchy)
        {
            Debug.LogWarning("Duel start skipped: parent is invalid.");
            return;
        }

        if (rootObject != null) Destroy(rootObject);

        completionSent = false;
        selectedHand = -1;
        log.Clear();
        playerMaxLp = Mathf.Max(1, playerLp);
        enemyMaxLp = Mathf.Max(1, bossLp);
        activeBossName = string.IsNullOrEmpty(bossName) ? "BOSS" : bossName;

        rootObject = new GameObject("TurnBasedDuelUI", typeof(RectTransform));
        root = (RectTransform)rootObject.transform;
        root.SetParent(parent, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        Image bg = rootObject.AddComponent<Image>();
        Sprite arenaSpr = LoadDuelArt("duel_arena_bg");
        bg.sprite = arenaSpr;
        bg.color = arenaSpr != null ? Color.white : new Color(.12f, .14f, .16f, 1);
        bg.raycastTarget = true;
        root.SetAsLastSibling();

        duel = new CardDuel(playerDeck, enemyDeck, playerMaxLp, bossLp, rulesConfig ?? new DuelRulesConfig(), Random.Range(1, 999999));
        bot = new DuelBot(duel);
        BuildUI();
        Append(duel.BeginTurn().log);
        Refresh();
    }

    public void Close()
    {
        if (rootObject != null) Destroy(rootObject);
        rootObject = null;
        duel = null;
    }

    bool Over()
    {
        return duel == null || duel.phase == DuelPhase.Victory ||
               duel.phase == DuelPhase.Defeat || duel.phase == DuelPhase.Surrendered;
    }

    void BuildUI()
    {
        // Top VS HUD bar with pixel-art frame & LP bars
        GameObject hudBar = new GameObject("DuelHudBar", typeof(RectTransform));
        RectTransform hbr = (RectTransform)hudBar.transform;
        hbr.SetParent(root, false);
        hbr.anchorMin = new Vector2(.02f, .84f);
        hbr.anchorMax = new Vector2(.98f, .98f);
        hbr.offsetMin = Vector2.zero;
        hbr.offsetMax = Vector2.zero;
        Image hbImg = hudBar.AddComponent<Image>();
        Sprite hbSpr = LoadDuelArt("duel_hud_bar");
        hbImg.sprite = hbSpr;
        hbImg.color = hbSpr != null ? Color.white : new Color(.16f, .20f, .28f, .95f);
        hbImg.raycastTarget = false;

        playerLpFill = BuildLpBar(hbr, "PlayerLP", new Vector2(.03f, .14f), new Vector2(.42f, .42f), "hp_bar_fill_green", new Color(.25f, .82f, .42f, 1f));
        enemyLpFill = BuildLpBar(hbr, "EnemyLP", new Vector2(.58f, .14f), new Vector2(.97f, .42f), "hp_bar_fill_red", new Color(.90f, .28f, .32f, 1f));

        stateText = Label("CARD DUEL", new Vector2(.03f, .89f), new Vector2(.97f, .975f));
        stateText.alignment = TextAnchor.MiddleCenter;
        stateText.fontStyle = FontStyle.Bold;
        stateText.gameObject.AddComponent<Outline>().effectColor = Color.black;

        // Framed Battle Log Panel
        GameObject logPanel = new GameObject("DuelLogPanel", typeof(RectTransform));
        RectTransform lpr = (RectTransform)logPanel.transform;
        lpr.SetParent(root, false);
        lpr.anchorMin = new Vector2(.04f, .47f);
        lpr.anchorMax = new Vector2(.96f, .82f);
        lpr.offsetMin = Vector2.zero;
        lpr.offsetMax = Vector2.zero;
        Image lpImg = logPanel.AddComponent<Image>();
        Sprite lpSpr = LoadDuelArt("duel_panel_log");
        lpImg.sprite = lpSpr;
        lpImg.color = lpSpr != null ? Color.white : new Color(.08f, .11f, .18f, .88f);
        lpImg.raycastTarget = false;

        logText = Label("", new Vector2(.06f, .49f), new Vector2(.94f, .80f));
        handText = Label("", new Vector2(.04f, .38f), new Vector2(.96f, .46f));
        handText.fontStyle = FontStyle.Bold;
        handText.gameObject.AddComponent<Outline>().effectColor = Color.black;

        handRoot = new GameObject("HandButtons", typeof(RectTransform));
        RectTransform hr = (RectTransform)handRoot.transform;
        hr.SetParent(root, false);
        hr.anchorMin = new Vector2(.02f, .15f);
        hr.anchorMax = new Vector2(.98f, .37f);
        hr.offsetMin = Vector2.zero;
        hr.offsetMax = Vector2.zero;
        HorizontalLayoutGroup hg = handRoot.AddComponent<HorizontalLayoutGroup>();
        hg.spacing = 8;
        hg.childControlWidth = true;
        hg.childControlHeight = true;
        hg.childForceExpandWidth = true;
        hg.childForceExpandHeight = false;

        playButton = Action("PLAY SELECTED", 0, Play, "duel_btn_play");
        battleButton = Action("BATTLE PHASE", 1, Battle, "duel_btn_battle");
        endButton = Action("END TURN", 2, End, "duel_btn_end");
        surrenderButton = Action("SURRENDER", 3, Surrender, "duel_btn_surrender");
    }

    Image BuildLpBar(Transform parent, string name, Vector2 a, Vector2 b, string fillSprite, Color fallbackColor)
    {
        GameObject frame = new GameObject(name, typeof(RectTransform));
        RectTransform fr = (RectTransform)frame.transform;
        fr.SetParent(parent, false);
        fr.anchorMin = a;
        fr.anchorMax = b;
        fr.offsetMin = Vector2.zero;
        fr.offsetMax = Vector2.zero;
        Image fImg = frame.AddComponent<Image>();
        Sprite fSpr = LoadDuelArt("hp_bar_frame");
        fImg.sprite = fSpr;
        fImg.color = fSpr != null ? Color.white : new Color(.10f, .12f, .16f, 1f);
        fImg.raycastTarget = false;

        GameObject fill = new GameObject("Fill", typeof(RectTransform));
        RectTransform flr = (RectTransform)fill.transform;
        flr.SetParent(fr, false);
        flr.anchorMin = new Vector2(.02f, .15f);
        flr.anchorMax = new Vector2(.98f, .85f);
        flr.offsetMin = Vector2.zero;
        flr.offsetMax = Vector2.zero;
        Image flImg = fill.AddComponent<Image>();
        Sprite flSpr = LoadDuelArt(fillSprite);
        flImg.sprite = flSpr;
        flImg.color = flSpr != null ? Color.white : fallbackColor;
        flImg.type = Image.Type.Filled;
        flImg.fillMethod = Image.FillMethod.Horizontal;
        flImg.fillAmount = 1f;
        flImg.raycastTarget = false;
        return flImg;
    }

    Text Label(string text, Vector2 a, Vector2 b)
    {
        GameObject o = new GameObject("DuelText", typeof(RectTransform));
        RectTransform r = (RectTransform)o.transform;
        r.SetParent(root, false);
        r.anchorMin = a;
        r.anchorMax = b;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
        Text t = o.AddComponent<Text>();
        t.text = text;
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = 18;
        t.color = Color.white;
        t.alignment = TextAnchor.UpperLeft;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.raycastTarget = false;
        return t;
    }

    Button Action(string label, int index, UnityEngine.Events.UnityAction action, string spriteName)
    {
        GameObject o = new GameObject(label, typeof(RectTransform));
        RectTransform r = (RectTransform)o.transform;
        r.SetParent(root, false);
        float w = .235f, gap = .01f;
        float x = .02f + index * (w + gap);
        r.anchorMin = new Vector2(x, .02f);
        r.anchorMax = new Vector2(x + w, .13f);
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;

        Image i = o.AddComponent<Image>();
        Sprite spr = LoadDuelArt(spriteName);
        i.sprite = spr;
        i.color = spr != null ? Color.white : new Color(.25f, .3f, .35f, 1);
        i.raycastTarget = true;
        Button b = o.AddComponent<Button>();
        b.targetGraphic = i;
        b.onClick.AddListener(action);

        Text t = LabelOn(o.transform, label);
        t.fontSize = 16;
        t.fontStyle = FontStyle.Bold;
        t.gameObject.AddComponent<Outline>().effectColor = Color.black;
        return b;
    }

    void Play()
    {
        if (Over()) return;
        if (duel.phase != DuelPhase.Main)
        {
            Append(new List<string> { "Cannot play cards after entering Battle Phase. Click END TURN." });
            Refresh();
            return;
        }
        int index = selectedHand < 0 ? 0 : selectedHand;
        Append(duel.Play(DuelSide.Player, index).log);
        selectedHand = -1;
        Refresh();
    }

    void Battle()
    {
        if (Over()) return;
        if (duel.player.field.Count == 0)
        {
            Append(new List<string> { "No cards on your field! Play a card from your hand first." });
            Refresh();
            return;
        }
        if (!duel.HasReadyAttacker(DuelSide.Player))
        {
            Append(new List<string> { "No cards ready to attack (newly played cards can attack next turn)." });
            Refresh();
            return;
        }

        duel.BeginBattlePhase();
        // Attack with all ready cards on the player's field (targeting weakest enemy DEF first, or direct attack)
        for (int i = 0; i < duel.player.field.Count && !Over() && duel.phase == DuelPhase.Battle; i++)
        {
            if (!duel.CanCardAttack(DuelSide.Player, i)) continue;
            int target = PickBestTarget(i);
            DuelActionResult res = duel.Attack(DuelSide.Player, i, target);
            Append(res.log);
            if (res.attackerDestroyed) i--;
        }
        Refresh();
    }

    int PickBestTarget(int attackerIndex)
    {
        if (duel.enemy.field.Count == 0) return -1;
        // Prefer lowest-DEF enemy target so attacks break through cleanly
        int bestIdx = 0;
        int bestDef = duel.enemy.field[0].defense;
        for (int i = 1; i < duel.enemy.field.Count; i++)
        {
            if (duel.enemy.field[i].defense < bestDef)
            {
                bestDef = duel.enemy.field[i].defense;
                bestIdx = i;
            }
        }
        return bestIdx;
    }

    void End()
    {
        if (Over()) return;
        Append(new List<string>());
        duel.EndTurn(log);
        if (duel.activeSide == DuelSide.Enemy) Append(bot.TakeTurn());
        // The bot hands the turn back in the Draw phase; start the player's turn so they can act again.
        if (!Over() && duel.activeSide == DuelSide.Player && duel.phase == DuelPhase.Draw) Append(duel.BeginTurn().log);
        Refresh();
    }

    void Surrender()
    {
        if (Over()) return;
        duel.phase = DuelPhase.Surrendered;
        Append(new List<string> { "You surrendered. Defeat." });
        Refresh();
    }

    void Append(List<string> lines)
    {
        foreach (string s in lines) log.Add(s);
        while (log.Count > 8) log.RemoveAt(0);
    }

    void Refresh()
    {
        if (duel == null) return;

        stateText.text = "YOU: " + Mathf.Max(0, duel.player.lp) + " LP   |   TURN " + duel.turn + " (" + duel.phase + ")   |   "
                         + activeBossName.ToUpperInvariant() + ": " + Mathf.Max(0, duel.enemy.lp) + " LP";
        if (playerLpFill != null) playerLpFill.fillAmount = Mathf.Clamp01(Mathf.Max(0, duel.player.lp) / (float)playerMaxLp);
        if (enemyLpFill != null) enemyLpFill.fillAmount = Mathf.Clamp01(Mathf.Max(0, duel.enemy.lp) / (float)enemyMaxLp);
        string enemyFieldStr = FormatFieldSummary("ENEMY FIELD", duel.enemy, false);
        string playerFieldStr = FormatFieldSummary("YOUR FIELD", duel.player, true);
        logText.text = enemyFieldStr + "\n" + playerFieldStr + "\n---\n" + string.Join("\n", log);
        handText.text = "Hand: " + duel.player.hand.Count + "  |  Deck: " + duel.player.deck.Count +
                        "  |  Graveyard: " + duel.player.graveyard.Count +
                        "  |  Field: " + duel.player.field.Count + "/" + duel.rules.fieldSlots +
                        (selectedHand >= 0 ? "  |  Selected: #" + (selectedHand + 1) : "");

        if (playButton != null) playButton.interactable = !Over() && duel.phase == DuelPhase.Main && duel.player.hand.Count > 0 && duel.player.field.Count < duel.rules.fieldSlots;
        if (battleButton != null) battleButton.interactable = !Over() && duel.HasReadyAttacker(DuelSide.Player);
        if (endButton != null) endButton.interactable = !Over();

        foreach (Transform child in handRoot.transform) Destroy(child.gameObject);

        for (int i = 0; i < duel.player.hand.Count; i++)
        {
            int index = i;
            DuelCard c = duel.player.hand[i];
            Button b = ActionCard(c.displayName + "\nATK " + c.atk + " / DEF " + c.defense, () => { selectedHand = index; Refresh(); }, c.id, index == selectedHand);
            b.transform.SetParent(handRoot.transform, false);
        }

        if (!completionSent && (duel.phase == DuelPhase.Victory || duel.phase == DuelPhase.Defeat || duel.phase == DuelPhase.Surrendered))
        {
            completionSent = true;
            Completed?.Invoke(duel.phase == DuelPhase.Victory);
        }
    }

    Button ActionCard(string label, UnityEngine.Events.UnityAction action, string cardId, bool selected)
    {
        GameObject o = new GameObject("HandCard", typeof(RectTransform));
        Image i = o.AddComponent<Image>();
        i.raycastTarget = true;
        // Card art (Resources/NCGAlbum/c_<id>) when available; the old text button is the fallback.
        Sprite art = NCGCardArt.Full(cardId);
        if (art != null) { i.sprite = art; i.preserveAspect = true; i.color = selected ? Color.white : new Color(.8f, .8f, .8f, 1f); }
        else i.color = selected ? new Color(.3f, .4f, .5f, 1f) : new Color(.16f, .22f, .28f, 1f);
        Button b = o.AddComponent<Button>();
        b.targetGraphic = i;
        b.onClick.AddListener(action);
        if (art == null)
        {
            Text t = LabelOn(o.transform, label);
            t.alignment = TextAnchor.MiddleCenter;
            t.fontSize = 12;
        }
        return b;
    }

    Text LabelOn(Transform parent, string text)
    {
        GameObject o = new GameObject("CardLabel", typeof(RectTransform));
        RectTransform r = (RectTransform)o.transform;
        r.SetParent(parent, false);
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
        Text t = o.AddComponent<Text>();
        t.text = text;
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.color = Color.white;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.raycastTarget = false;
        return t;
    }

    string FormatFieldSummary(string label, Duelist d, bool showReady)
    {
        if (d.field.Count == 0) return label + ": (empty)";
        List<string> parts = new List<string>();
        for (int i = 0; i < d.field.Count; i++)
        {
            DuelCard c = d.field[i];
            int effAtk = c.atk + duel.SynergyBonus(d, c);
            string tag = "";
            if (showReady)
                tag = duel.CanCardAttack(DuelSide.Player, i) ? " [READY]" : (d.attackUsed[i] ? " [USED]" : " [WAIT]");
            parts.Add(c.displayName + " (" + effAtk + "/" + c.defense + ")" + tag);
        }
        return label + ": " + string.Join("  |  ", parts);
    }
}