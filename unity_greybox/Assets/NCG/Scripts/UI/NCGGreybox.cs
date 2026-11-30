using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;
using System.Collections.Generic;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

public partial class NCGGreybox : MonoBehaviour
{
    const string SaveKey = "NCG_Save_v3";
    const string ConfigResource = "NCGConfig";

    [Serializable] class CardData { public string id, displayName, rarity, synergy; public int atk, defense; }
    [Serializable] class PackData { public string id, name; public int cost; public float[] weights; }
    [Serializable] class BossData { public string id, name, portrait; public int stageRequired, lp, attack, defense, reward, unlocksStage; public bool triggersStage3Check, unlocksEnding, unlocksSecretStage; }
    [Serializable] class BundleData { public string id, name, priceLabel, panelSprite, heroSheet, badgeSprite, bonusPackId; public int priceIdr, coins, fragments, bonusPackCount; public float badgeW, badgeH; }
    [Serializable] class ConfigData
    {
        public int stage2Money = 1000000, stage3RequiredSuperRares = 2;
        public int tapBaseValue = 10, tapUpgradeBaseCost = 100, vanBaseCost = 1000, vanRpsPerLevel = 12;
        public int deckSize = 15, playerDuelLp = 4000;
        public int tradeMinSeconds = 30, tradeMaxSeconds = 60, tradeExpirySeconds = 15, fragmentCraftCost = 10;
        public float fragmentDropChance = .2f;
        public DuelRulesConfig duelRules;
        public CardData[] cards; public PackData[] packs; public BossData[] bosses; public BundleData[] bundles;
    }
    [Serializable] class SaveData { public int version = 3, money, tapLevel = 1, vanLevel, stage = 1, fragments; public float tradeDueAt = -1, tradeExpiresAt = -1; public bool ending, secretStage; public List<string> collection = new List<string>(), deck = new List<string>(), defeated = new List<string>(), traded = new List<string>(), purchasedBundles = new List<string>(); }
    class Card { public string id, displayName, rarity, synergy; public int atk, defense; }

    ConfigData config; readonly List<Card> cards = new List<Card>(); readonly List<Card> collection = new List<Card>(); readonly List<Card> deck = new List<Card>();
    readonly HashSet<string> defeated = new HashSet<string>(); readonly HashSet<string> traded = new HashSet<string>();
    // Saved card ids the current config doesn't know about. Kept so a bad/fallback config can't erase them on the next save.
    readonly List<string> orphanIds = new List<string>();
    Text hud, title, content, notice; Text moneyHud, rpsHud, fragmentsHud, stageHud, cardsHud, upgradeCostLabel;
    Transform actionRoot; Canvas canvas; GameObject artRoot; Image screenPanel; Button sellTap, upgradeButton; Transform navButtonsRoot; Text tapFeedback; ScrollRect actionScroll; readonly List<GameObject> activeOverlays = new List<GameObject>();
    NCGDuelController duelController; NCGTapCustomerAnimator customerAnim;
    Image actionViewportImage; GameObject dayBg;
    Image vendorImg, stallImg, stallInteriorImg; Sprite[] vendorSprites, stallSprites; Sprite[][] stallAnimFrames; float tapUntil; int stallKey = -1, stallFrame = -1; Vector2 vendorBasePos, interiorBasePos;
    int money, tapLevel = 1, vanLevel, stage = 1, fragments, actionIndex; float lastPassive, lastAutoSave, tradeDueAt = -1, tradeExpiresAt = -1; bool saveDirty;
    bool ending, secretStage;
    readonly Color background = new Color(.22f, .23f, .25f), panel = new Color(.94f, .94f, .94f), ink = new Color(.12f, .13f, .15f), button = new Color(.78f, .79f, .81f);

    void Start() { StartWithLoadingScreen(); }
    void Update()
    {
        if (isLoading || !isLoggedIn) return;
        if (vendorImg != null && vendorSprites != null && dayBg != null && dayBg.activeSelf) { bool tap = Time.time < tapUntil; int vi = tap ? 2 + ((int)(Time.time * 12f) & 1) : ((int)(Time.time * 2f) & 1); if (vendorSprites[vi] != null) vendorImg.sprite = vendorSprites[vi]; }
        if (stallImg != null && stallAnimFrames != null && stallKey >= 0 && stallKey < stallAnimFrames.Length && dayBg != null && dayBg.activeSelf) { Sprite[] sf = stallAnimFrames[stallKey]; if (sf != null && sf.Length > 0) { float fps = Time.time < tapUntil ? 3.5f : 2.2f; int fi = ((int)(Time.time * fps)) % sf.Length; if (fi != stallFrame && sf[fi] != null) { stallFrame = fi; stallImg.sprite = sf[fi]; float bobY = (stallKey > 0 && (fi == 1 || fi == 2)) ? 6f : 0f; if (vendorImg != null) vendorImg.rectTransform.anchoredPosition = vendorBasePos + new Vector2(0f, bobY); if (stallInteriorImg != null && stallInteriorImg.gameObject.activeSelf) stallInteriorImg.rectTransform.anchoredPosition = interiorBasePos + new Vector2(0f, bobY); } } }
        UpdateDayBackground();
        UpdateShop();
        UpdatePackOpen();
        UpdateAlbumFlip();
        UpdateStore();
        if (vanLevel > 0 && Time.time - lastPassive >= 1f) { money += vanLevel * VanRpsPerLevel(); lastPassive = Time.time; saveDirty = true; RefreshHud(); }
        if (saveDirty && Time.time - lastAutoSave >= 15f) { SaveGame(); }
        if (tradeDueAt >= 0 && Time.time >= tradeDueAt) { tradeDueAt = -1; tradeExpiresAt = Time.time + config.tradeExpirySeconds; SaveGame(); if (title != null) SetNotice("A customer trade is available for " + config.tradeExpirySeconds + " seconds."); RefreshTradeButton(); }
        if (tradeExpiresAt >= 0 && Time.time >= tradeExpiresAt) { tradeExpiresAt = -1; SaveGame(); if (title != null) SetNotice("Customer trade expired."); RefreshTradeButton(); }
    }

    void LoadConfig()
    {
        TextAsset asset = Resources.Load<TextAsset>(ConfigResource);
        if (asset != null) config = JsonUtility.FromJson<ConfigData>(asset.text);
        if (config == null || config.cards == null || config.packs == null || config.bosses == null) config = FallbackConfig();
        cards.Clear(); foreach (CardData d in config.cards) cards.Add(new Card { id=d.id, displayName=d.displayName, rarity=d.rarity, synergy=d.synergy, atk=d.atk, defense=d.defense });
    }
    ConfigData FallbackConfig()
    {
        return JsonUtility.FromJson<ConfigData>("{\"stage2Money\":1000000,\"tradeMinSeconds\":30,\"tradeMaxSeconds\":60,\"tradeExpirySeconds\":15,\"fragmentDropChance\":0.2,\"fragmentCraftCost\":10,\"cards\":[{\"id\":\"gate\",\"displayName\":\"Gerbang Kampus\",\"rarity\":\"Common\",\"atk\":90,\"defense\":80,\"synergy\":\"Campus\"},{\"id\":\"acc\",\"displayName\":\"The Last ACC\",\"rarity\":\"Secret Rare\",\"atk\":420,\"defense\":380,\"synergy\":\"Legend\"}],\"packs\":[{\"id\":\"starter\",\"name\":\"Campus Origin\",\"cost\":250,\"weights\":[70,20,8,2,0]}],\"bosses\":[]}");
    }

    void BuildUI()
    {
        GameObject existing = GameObject.Find("NCG Canvas");
        if (existing != null) { canvas = existing.GetComponent<Canvas>(); if (canvas != null) Destroy(existing); }
        canvas = new GameObject("NCG Canvas").AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvas.gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f; GraphicRaycaster raycaster=canvas.gameObject.AddComponent<GraphicRaycaster>(); raycaster.enabled=true; EnsureInputModule();
        GameObject root = MakePanel(canvas.transform, background, Vector2.zero, Vector2.one); root.name = "SafeAreaRoot"; root.GetComponent<Image>().raycastTarget=false;
        // Fixed reference-space heights avoid the zero-height/late-rebuild behavior of
        // WidthControlsHeight when a bar has equal vertical anchors.
        const float topBarHeight=81f, navBarHeight=211f;
        GameObject contentArea=MakePanel(root.transform,background,new Vector2(0,navBarHeight/1080f),new Vector2(1,1f-topBarHeight/1080f)); contentArea.name="ContentArea"; contentArea.GetComponent<Image>().raycastTarget=false;
        GameObject top = MakePanel(root.transform, new Color(.16f,.19f,.22f,1), new Vector2(0,1), new Vector2(1,1)); top.name="TopBarHUD"; RectTransform topRect=top.GetComponent<RectTransform>(); topRect.pivot=new Vector2(.5f,1); topRect.anchoredPosition=Vector2.zero; topRect.sizeDelta=new Vector2(0,topBarHeight); top.GetComponent<Image>().raycastTarget=false;
        title = MakeText(top.transform, "", 18, TextAnchor.MiddleLeft, Vector2.zero, Vector2.zero, Color.white); title.gameObject.SetActive(false);
        HorizontalLayoutGroup hudLayout=top.AddComponent<HorizontalLayoutGroup>(); hudLayout.padding=new RectOffset(24,24,10,10); hudLayout.spacing=14; hudLayout.childAlignment=TextAnchor.MiddleCenter; hudLayout.childControlWidth=true; hudLayout.childControlHeight=true; hudLayout.childForceExpandWidth=true; hudLayout.childForceExpandHeight=true;
        moneyHud=MakeHudBox(top.transform,"Money",16); rpsHud=MakeHudBox(top.transform,"RPS",14); fragmentsHud=MakeHudBox(top.transform,"Fragments",14); stageHud=MakeHudBox(top.transform,"Stage",14); cardsHud=MakeHudBox(top.transform,"Cards",14); hud=cardsHud;
        GameObject main = MakePanel(contentArea.transform, new Color(.12f,.14f,.16f,1), Vector2.zero, Vector2.one); main.name="Panel_Jualan"; screenPanel=main.GetComponent<Image>(); screenPanel.raycastTarget=false;

        content = MakeText(main.transform, "", 21, TextAnchor.UpperLeft, new Vector2(.39f,.28f), new Vector2(.96f,.92f), ink); content.gameObject.SetActive(false); notice = MakeText(main.transform, "", 16, TextAnchor.LowerLeft, new Vector2(.04f,.04f), new Vector2(.96f,.20f), new Color(.32f,.33f,.35f)); notice.gameObject.SetActive(false);
        sellTap = MakeInvisibleButton(main.transform, new Vector2(0,0), new Vector2(1,1)); sellTap.name="SellTapArea"; sellTap.onClick.AddListener(Sell);
        customerAnim=GetComponent<NCGTapCustomerAnimator>(); if(customerAnim==null)customerAnim=gameObject.AddComponent<NCGTapCustomerAnimator>(); customerAnim.Init((RectTransform)main.transform); BuildDayBackground(main.transform);
        GameObject actionViewport=new GameObject("ActionViewport"); actionViewport.transform.SetParent(main.transform,false); RectTransform avr=actionViewport.AddComponent<RectTransform>(); avr.anchorMin=new Vector2(.06f,.16f); avr.anchorMax=new Vector2(.94f,.78f); avr.offsetMin=Vector2.zero; avr.offsetMax=Vector2.zero; Image avi=actionViewport.AddComponent<Image>(); avi.color=new Color(.08f,.10f,.12f,.18f); avi.raycastTarget=true; actionViewportImage=avi; Mask mask=actionViewport.AddComponent<Mask>(); mask.showMaskGraphic=false;
        GameObject actions = new GameObject("Action Buttons"); RectTransform ar = actions.AddComponent<RectTransform>(); ar.SetParent(actionViewport.transform, false); ar.anchorMin=new Vector2(0,1); ar.anchorMax=new Vector2(1,1); ar.pivot=new Vector2(.5f,1); ar.anchoredPosition=Vector2.zero; ar.sizeDelta=Vector2.zero; VerticalLayoutGroup actionLayout=actions.AddComponent<VerticalLayoutGroup>(); actionLayout.spacing=12; actionLayout.padding=new RectOffset(0,8,0,8); actionLayout.childAlignment=TextAnchor.UpperCenter; actionLayout.childControlWidth=true; actionLayout.childControlHeight=false; actionLayout.childForceExpandWidth=false; actionLayout.childForceExpandHeight=false; ContentSizeFitter actionSize=actions.AddComponent<ContentSizeFitter>(); actionSize.horizontalFit=ContentSizeFitter.FitMode.Unconstrained; actionSize.verticalFit=ContentSizeFitter.FitMode.PreferredSize; actionRoot=actions.transform; actionScroll=actionViewport.AddComponent<ScrollRect>(); actionScroll.content=ar; actionScroll.viewport=avr; actionScroll.horizontal=false; actionScroll.vertical=true; actionScroll.movementType=ScrollRect.MovementType.Clamped; actionScroll.scrollSensitivity=35f; actionScroll.verticalNormalizedPosition=1f;
        GameObject nav=MakePanel(root.transform,new Color(.22f,.25f,.28f,1),new Vector2(0,0),new Vector2(1,0)); nav.name="NavMenu"; RectTransform navRect=nav.GetComponent<RectTransform>(); navRect.pivot=new Vector2(.5f,0); navRect.anchoredPosition=Vector2.zero; navRect.sizeDelta=new Vector2(0,navBarHeight); Image navImage=nav.GetComponent<Image>(); navImage.raycastTarget=false;
        GameObject navButtons=new GameObject("NavButtons"); navButtons.transform.SetParent(nav.transform,false); RectTransform nbr=navButtons.AddComponent<RectTransform>(); nbr.anchorMin=new Vector2(.035f,.05f); nbr.anchorMax=new Vector2(.965f,.95f); nbr.offsetMin=Vector2.zero; nbr.offsetMax=Vector2.zero; HorizontalLayoutGroup hlg=navButtons.AddComponent<HorizontalLayoutGroup>(); hlg.spacing=18f; hlg.childAlignment=TextAnchor.MiddleCenter; hlg.childControlWidth=false; hlg.childControlHeight=false; hlg.childForceExpandWidth=false; hlg.childForceExpandHeight=false; navButtonsRoot=navButtons.transform;
        string[] names={"Sell","Shop","Upgrade","Album","Deck","Setting"}; for(int i=0;i<6;i++){int menu=i;UnityEngine.Events.UnityAction action=i==2?new UnityEngine.Events.UnityAction(Upgrade):new UnityEngine.Events.UnityAction(()=>Open(menu==0?1:menu==1?2:menu==3?3:menu==4?4:5));Button nb=MakeIconButton(navButtons.transform,names[i],action);if(i==2){upgradeCostLabel=MakeText(nb.transform,"",12,TextAnchor.MiddleCenter,new Vector2(.05f,.02f),new Vector2(.95f,.22f),Color.white);}}

        top.transform.SetAsLastSibling();
        nav.transform.SetAsLastSibling();
        RefreshHud();
    }
    Sprite LoadArtSprite(Rect crop)
    {
        Texture2D tex=Resources.Load<Texture2D>("NCG_MainHub");
        if(tex==null)return null;
        // Design coordinates use a top-left origin; Sprite.Create uses bottom-left.
        float sx=tex.width/1376f, sy=tex.height/768f;
        Rect r=new Rect(crop.x*sx,(768f-crop.y-crop.height)*sy,crop.width*sx,crop.height*sy);
        r.x=Mathf.Clamp(r.x,0,tex.width-1); r.y=Mathf.Clamp(r.y,0,tex.height-1);
        r.width=Mathf.Clamp(r.width,1,tex.width-r.x); r.height=Mathf.Clamp(r.height,1,tex.height-r.y);
        return Sprite.Create(tex,r,new Vector2(.5f,.5f),1f);
    }
    void AddAspectFitter(GameObject o,float ratio){AspectRatioFitter f=o.AddComponent<AspectRatioFitter>();f.aspectMode=AspectRatioFitter.AspectMode.WidthControlsHeight;f.aspectRatio=ratio;}
    Button MakeInvisibleButton(Transform p,Vector2 a,Vector2 b){GameObject o=new GameObject("InvisibleButton");o.transform.SetParent(p,false);RectTransform r=o.AddComponent<RectTransform>();r.anchorMin=a;r.anchorMax=b;r.offsetMin=Vector2.zero;r.offsetMax=Vector2.zero;Image i=o.AddComponent<Image>();i.color=new Color(1,1,1,0);i.raycastTarget=true;Button bt=o.AddComponent<Button>();ColorBlock cb=bt.colors;cb.normalColor=Color.white;cb.highlightedColor=Color.white;cb.pressedColor=new Color(.7f,.7f,.7f,.7f);cb.fadeDuration=.1f;bt.colors=cb;return bt;}
    void EnsureInputModule() { EventSystem es=FindObjectOfType<EventSystem>(); if(es==null) es=new GameObject("EventSystem").AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        if(es.GetComponent<InputSystemUIInputModule>()==null) es.gameObject.AddComponent<InputSystemUIInputModule>(); StandaloneInputModule old=es.GetComponent<StandaloneInputModule>(); if(old!=null) Destroy(old);
#else
        if(es.GetComponent<StandaloneInputModule>()==null) es.gameObject.AddComponent<StandaloneInputModule>();
#endif
    }
    // Daytime street background for the Sell screen. Sits behind the customers; uses the new animated layered campus background with fallback to NCG_bg_day.
    void BuildDayBackground(Transform parent){dayBg=new GameObject("DayBackground",typeof(RectTransform),typeof(RectMask2D));RectTransform rt=(RectTransform)dayBg.transform;rt.SetParent(parent,false);rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;rt.offsetMin=Vector2.zero;rt.offsetMax=Vector2.zero;if(!TryBuildLayeredDayBackground(rt)){Texture2D tex=Resources.Load<Texture2D>("NCGUI/NCG_bg_day");if(tex!=null){GameObject img=new GameObject("Image",typeof(RectTransform));RectTransform ir=(RectTransform)img.transform;ir.SetParent(rt,false);ir.anchorMin=ir.anchorMax=new Vector2(.5f,.5f);ir.pivot=new Vector2(.5f,.5f);Image im=img.AddComponent<Image>();im.sprite=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f),100f);im.raycastTarget=false;AspectRatioFitter f=img.AddComponent<AspectRatioFitter>();f.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;f.aspectRatio=(float)tex.width/tex.height;}}dayBg.transform.SetAsFirstSibling();BuildSellActors(rt);}
    // Mas Anton (vendor) and the stall sit on the daytime background, under the customers. Sprites live in Resources/NCGArt.
    Sprite LoadArt(string n){Texture2D t=Resources.Load<Texture2D>("NCGArt/"+n);if(t==null){Debug.LogWarning("NCGArt/"+n+" not found.");return null;}t.filterMode=FilterMode.Point;return Sprite.Create(t,new Rect(0,0,t.width,t.height),new Vector2(.5f,0f),16f);}
    Sprite[] LoadArtSheet(string n,int frames,Sprite fallback){Texture2D t=Resources.Load<Texture2D>("NCGArt/"+n);if(t==null||frames<=1)return fallback!=null?new Sprite[]{fallback}:null;t.filterMode=FilterMode.Point;float fw=t.width/(float)frames;Sprite[] list=new Sprite[frames];for(int i=0;i<frames;i++)list[i]=Sprite.Create(t,new Rect(i*fw,0,fw,t.height),new Vector2(.5f,0f),16f);return list;}
    Image MakeActor(RectTransform parent,string n,Sprite s,Vector2 anchor,float scale){if(s==null)return null;GameObject o=new GameObject(n,typeof(RectTransform));RectTransform r=(RectTransform)o.transform;r.SetParent(parent,false);r.anchorMin=r.anchorMax=anchor;r.pivot=new Vector2(.5f,0f);r.anchoredPosition=Vector2.zero;r.sizeDelta=new Vector2(s.rect.width*scale,s.rect.height*scale);Image im=o.AddComponent<Image>();im.sprite=s;im.preserveAspect=true;im.raycastTarget=false;return im;}
    void BuildSellActors(RectTransform parent){vendorSprites=new Sprite[]{LoadArt("mas_anton_idle0"),LoadArt("mas_anton_idle1"),LoadArt("mas_anton_tap0"),LoadArt("mas_anton_tap1")};stallSprites=new Sprite[]{LoadArt("lapak_tenda_stage1"),LoadArt("merch_van_stage2"),LoadArt("merch_van_upgrade1"),LoadArt("mobil_keliling_super_stage3")};stallAnimFrames=new Sprite[][]{LoadArtSheet("lapak_tenda_stage1_idle",4,stallSprites[0]),LoadArtSheet("merch_van_stage2_idle",4,stallSprites[1]),LoadArtSheet("merch_van_upgrade1_idle",4,stallSprites[2]),LoadArtSheet("mobil_keliling_super_stage3_idle",4,stallSprites[3])};GameObject io=new GameObject("StallInterior",typeof(RectTransform));RectTransform ir=(RectTransform)io.transform;ir.SetParent(parent,false);ir.anchorMin=ir.anchorMax=new Vector2(.5f,.34f);ir.pivot=new Vector2(.5f,0f);ir.sizeDelta=new Vector2(246f,66f);stallInteriorImg=io.AddComponent<Image>();stallInteriorImg.color=new Color(.15f,.13f,.20f,1f);stallInteriorImg.raycastTarget=false;vendorImg=MakeActor(parent,"Vendor",vendorSprites[0],new Vector2(.5f,.34f),2.5f);stallImg=MakeActor(parent,"Stall",stallSprites[0],new Vector2(.5f,.34f),6f);stallKey=-1;stallFrame=-1;RefreshStall();if(customerAnim!=null)customerAnim.counterAnchor=new Vector2(.5f,.28f);}
    // Stall follows progress: tent (stage 1), van (stage 2), upgraded van once a Merch Van is owned, super car (stage 3+).
    void RefreshStall(){if(stallImg==null||stallSprites==null)return;int k=stage>=3?3:stage==2?(vanLevel>0?2:1):0;if(k==stallKey)return;Sprite s=(stallAnimFrames!=null&&stallAnimFrames[k]!=null&&stallAnimFrames[k].Length>0&&stallAnimFrames[k][0]!=null)?stallAnimFrames[k][0]:stallSprites[k];if(s==null)return;stallKey=k;stallFrame=0;stallImg.sprite=s;stallImg.rectTransform.sizeDelta=new Vector2(s.rect.width*6f,s.rect.height*6f);
        // The vendor is drawn BEHIND the stall and IN FRONT of StallInterior (for vans) so he reads as standing inside the car/tent.
        // Van window = x 14..54, y 19..28 of 96x56 (scaled 6x: width 246, height 60, center x -84, bottom y 162).
        // Tent opening = x 19..30 gap between display boxes, counter top at y=120 of 64x48*6; vendor legs stay hidden behind the counter.
        if(stallInteriorImg!=null){stallInteriorImg.gameObject.SetActive(k>0);interiorBasePos=new Vector2(-84f,160f);stallInteriorImg.rectTransform.anchoredPosition=interiorBasePos;}
        if(vendorImg!=null){float vs=k==0?2.5f:2.75f;vendorImg.rectTransform.sizeDelta=new Vector2(24f*vs,32f*vs);vendorBasePos=k==0?new Vector2(-45f,96f):new Vector2(-84f,134f);vendorImg.rectTransform.anchoredPosition=vendorBasePos;}}
    void SetScreenArt(bool visible){if(dayBg!=null)dayBg.SetActive(visible);if(customerAnim!=null)customerAnim.SetVisible(visible);if(actionViewportImage!=null)actionViewportImage.raycastTarget=!visible;if(artRoot!=null)artRoot.SetActive(false);if(sellTap!=null){sellTap.gameObject.SetActive(visible);Image tapImage=sellTap.GetComponent<Image>();if(tapImage!=null)tapImage.raycastTarget=visible;}if(screenPanel!=null)screenPanel.color=new Color(.12f,.14f,.16f,1);if(upgradeButton!=null){CanvasGroup cg=upgradeButton.GetComponent<CanvasGroup>();if(cg!=null){cg.blocksRaycasts=false;cg.interactable=false;}}}
    void CloseDuel() { if (duelController != null) duelController.Close(); if (isLoggedIn) PlaySellBgm(); }
    void Open(int menu) { if (saveDirty) SaveGame(); CloseDuel(); if(menu==1){ShowSell();SetScreenArt(true);SetNavActive("Sell");} else if(menu==2){ShowShop();SetScreenArt(false);SetNavActive("Shop");} else if(menu==3){ShowDeck();SetScreenArt(false);SetNavActive("Album");} else if(menu==4){ShowBattle();SetScreenArt(false);SetNavActive("Deck");} else {ShowSettings();SetScreenArt(false);SetNavActive("Setting");} }
    void Prepare(string heading,string body) { if(albumRoot!=null){Destroy(albumRoot);albumRoot=null;} ClearShopUI(); ClosePackOpen(); ClosePurchaseStore(); ClearSettingsAndBattleUI(); SetScreenArt(false); if(upgradeButton!=null){Destroy(upgradeButton.gameObject);upgradeButton=null;} title.text=heading; content.text=body; content.rectTransform.anchorMin=new Vector2(0,0.18f); content.rectTransform.anchorMax=new Vector2(.76f,.84f); content.rectTransform.offsetMin=new Vector2(25,0); content.rectTransform.offsetMax=Vector2.zero; content.alignment=TextAnchor.UpperLeft; notice.text=""; notice.rectTransform.anchorMin=new Vector2(.34f,.82f); notice.rectTransform.anchorMax=new Vector2(.66f,.95f); notice.rectTransform.offsetMin=Vector2.zero; notice.rectTransform.offsetMax=Vector2.zero; notice.alignment=TextAnchor.MiddleCenter; content.gameObject.SetActive(true); notice.gameObject.SetActive(true); actionIndex=0; foreach(Transform child in actionRoot) Destroy(child.gameObject); }
    void ShowSell() { string goal=stage<2?"Stage 2 Goal: Rp "+config.stage2Money.ToString("N0"):"Stage 3: defeat Tengkulak and collect "+Stage3SuperRares()+" Super Rare"; Prepare("", "Tap Level: "+tapLevel+"   Tap Value: Rp "+TapIncome()); SetScreenArt(true); content.rectTransform.anchorMin=new Vector2(0.03f,.03f); content.rectTransform.anchorMax=new Vector2(.40f,.13f); content.rectTransform.offsetMin=new Vector2(20,0); content.rectTransform.offsetMax=new Vector2(0,0); content.fontSize=15; content.alignment=TextAnchor.MiddleLeft; content.color=Color.white; notice.rectTransform.anchorMin=new Vector2(.40f,.03f); notice.rectTransform.anchorMax=new Vector2(.68f,.13f); notice.rectTransform.offsetMin=Vector2.zero; notice.rectTransform.offsetMax=Vector2.zero; notice.fontSize=14; notice.alignment=TextAnchor.MiddleCenter; notice.color=Color.white; notice.gameObject.SetActive(true); Button upgrade=MakeButton(screenPanel.transform,"UPGRADE TAP  Rp "+UpgradeCost(),new Vector2(.78f,.03f),new Vector2(.98f,.13f),Color.white); upgradeButton=upgrade; LayoutElement ule=upgrade.gameObject.AddComponent<LayoutElement>(); ule.minWidth=300; ule.minHeight=80; ule.preferredWidth=300; ule.preferredHeight=80; upgrade.onClick.AddListener(Upgrade); CanvasGroup hidden=upgrade.gameObject.AddComponent<CanvasGroup>(); hidden.alpha=0; hidden.interactable=false; hidden.blocksRaycasts=false; if(stage>=2 && tradeExpiresAt>=0) AddAction("CUSTOMER TRADE", ShowTrade); }
    void Sell() { UnlockBgmOnFirstTap(); tapUntil=Time.time+.25f; int gain=TapIncome(); money+=gain; saveDirty=true; if(customerAnim!=null)customerAnim.Spawn(gain); if(stage>=2 && UnityEngine.Random.value<config.fragmentDropChance) { fragments++; SetNotice("Customer dropped 1 fragment."); SaveGame(); } CheckStageProgress(); RefreshHud(); SetNotice("+Rp "+gain); }
    void Upgrade() { int cost=UpgradeCost(); if(money<cost){SetNotice("Not enough coins.");return;} money-=cost; tapLevel++; RefreshHud(); SaveGame(); ShowSell(); SetNotice("Tap income upgraded to Level "+tapLevel+"."); }
    void ShowShop() { ShowShopUI(); }
    void ShowDeck() { ShowAlbum(); }
    void AddToDeck(string id) { if(deck.Count>=DeckSize()){SetNotice("Deck is full; remove a card first.");return;} Card c=collection.Find(x=>x.id==id&&!deck.Contains(x)); if(c==null){SetNotice("All copies are already in the deck.");return;} deck.Add(c); SaveGame(); ShowDeck(); }
    void RemoveFromDeck(string id) { for(int i=deck.Count-1;i>=0;i--) if(deck[i].id==id){deck.RemoveAt(i);break;} SaveGame(); ShowDeck(); }
    void ClearDeck(){deck.Clear();SaveGame();ShowDeck();} void ReplaceDeck(){deck.Clear();for(int i=0;i<collection.Count&&deck.Count<DeckSize();i++)deck.Add(collection[i]);SaveGame();ShowDeck();}
    void ShowSettings() { ShowStyledSettings(); }
    void ShowMainMenu(){ ShowStyledMainMenu(); }
    void NewGame(){PlayerPrefs.DeleteKey(ActiveSaveKey());ResetRuntimeState();SaveGame();ShowSell();}
    void QuitGame(){SaveGame();SetNotice("Game saved. Quit requested.");Application.Quit();}
    void ShowTrade(){ if(tradeExpiresAt<0){SetNotice(tradeDueAt>=0?"No trade is ready yet.":"No customer trade is active.");return;} Prepare("CUSTOMER TRADE","One-for-one trade: choose one owned card to exchange for the customer's reward.\nThe offer expires in "+config.tradeExpirySeconds+" seconds."); for(int i=0;i<collection.Count;i++){int index=i;AddAction("TRADE "+collection[i].displayName,()=>AcceptTrade(index));} AddAction("REJECT TRADE",RejectTrade); }
    void AcceptTrade(int index){if(tradeExpiresAt<0){SetNotice("Trade expired.");return;} Card offered=collection[index]; Card reward=cards[UnityEngine.Random.Range(0,cards.Count)]; collection.RemoveAt(index); deck.Remove(offered); if(!collection.Exists(c=>c.id==reward.id)) collection.Add(reward); traded.Add(offered.id+"->"+reward.id+"@"+Time.time); tradeExpiresAt=-1; ScheduleTrade(); SaveGame(); ShowSell(); SetNotice("Trade accepted: "+offered.displayName+" for "+reward.displayName+".");}
    void RejectTrade(){tradeExpiresAt=-1;ScheduleTrade();SaveGame();ShowSell();SetNotice("Trade rejected; a new customer will arrive later.");}
    // Sell screen only: the action list holds nothing but the trade button there, so it is safe to rebuild.
    void RefreshTradeButton(){if(actionRoot==null||sellTap==null||!sellTap.gameObject.activeSelf)return;foreach(Transform child in actionRoot)Destroy(child.gameObject);actionIndex=0;if(stage>=2&&tradeExpiresAt>=0)AddAction("CUSTOMER TRADE",ShowTrade);}
    void ScheduleTrade(){tradeDueAt=Time.time+UnityEngine.Random.Range(config.tradeMinSeconds,config.tradeMaxSeconds+1);}
    void ShowBattle(){ ShowStyledBattleSelect(); }
    void StartBattle(BossData boss)
    {
        if(stage<boss.stageRequired){SetNotice(boss.name+" is locked; reach Stage "+boss.stageRequired+".");return;}
        if(defeated.Contains(boss.id)){SetNotice("Boss reward already claimed.");return;}
        if(deck.Count!=DeckSize()){SetNotice("You need "+DeckSize()+" cards in your deck.");return;}
        List<DuelCard> pd=new List<DuelCard>();
        foreach(Card c in deck)pd.Add(new DuelCard{id=c.id,displayName=c.displayName,rarity=c.rarity,synergy=c.synergy,atk=c.atk,defense=c.defense});
        List<DuelCard> ed=new List<DuelCard>();
        foreach(Card c in cards){for(int i=0;i<2&&ed.Count<DeckSize();i++)ed.Add(new DuelCard{id=c.id,displayName=c.displayName,rarity=c.rarity,synergy=c.synergy,atk=c.atk,defense=c.defense});}
        NCGDuelController controller=GetComponent<NCGDuelController>();
        if(controller==null)controller=gameObject.AddComponent<NCGDuelController>();
        duelController=controller;
        controller.Completed=won=>{
            string unlockNote = "";
            if(won){
                defeated.Add(boss.id);money+=boss.reward;
                if(boss.triggersStage3Check)CheckStage3();
                if(boss.unlocksStage>0){stage=Mathf.Max(stage,boss.unlocksStage);unlockNote="Stage "+boss.unlocksStage+" Unlocked!";}
                if(boss.unlocksSecretStage)secretStage=true;
                if(boss.unlocksEnding){ending=true;unlockNote=string.IsNullOrEmpty(unlockNote)?"Ending Unlocked: The Last ACC!":unlockNote+"  Ending Unlocked!";}
                RefreshHud();SaveGame();
            }
            controller.Close();
            ShowBattle();
            SetNotice(won?"Victory! Reward: Rp "+boss.reward:"Defeat.");
            if(won) ShowBossVictoryPopup(boss, unlockNote);
        };
        Transform area=canvas.transform.Find("SafeAreaRoot/ContentArea");
        PlayBattleBgm();
        controller.Begin(pd,boss.name,BossLp(boss),ed,area,PlayerDuelLp(),config!=null?config.duelRules:null);
    }
    int DeckAttack(){int sum=0;foreach(Card c in deck)sum+=c.atk;for(int i=0;i<deck.Count;i++)for(int j=i+1;j<deck.Count;j++)if(deck[i].synergy==deck[j].synergy)sum+=25;return sum;}
    int DeckDefense(){int sum=0;foreach(Card c in deck)sum+=c.defense;return sum;}
    int TapIncome(){return (config!=null&&config.tapBaseValue>0?config.tapBaseValue:10)*tapLevel;}
    int VanCost(){return (config!=null&&config.vanBaseCost>0?config.vanBaseCost:1000)*(vanLevel+1);}
    int VanRpsPerLevel(){return config!=null&&config.vanRpsPerLevel>0?config.vanRpsPerLevel:12;}
    int DeckSize(){return config!=null&&config.deckSize>0?config.deckSize:15;}
    int PlayerDuelLp(){return config!=null&&config.playerDuelLp>0?config.playerDuelLp:4000;}
    int Stage3SuperRares(){return config!=null&&config.stage3RequiredSuperRares>0?config.stage3RequiredSuperRares:2;}
    int BossLp(BossData b){if(b!=null&&b.lp>0)return b.lp;return b!=null&&b.id=="tengkulak"?3000:(b!=null&&b.id=="suki"?4000:5000);}
    void CheckStageProgress(){if(stage==1&&money>=config.stage2Money){stage=2;ScheduleTrade();SaveGame();ShowSell();SetNotice("STAGE 2 UNLOCKED: Merch Van and customer trades.");}}
    void CheckStage3(){int sr=0;foreach(Card c in collection)if(c.rarity=="Super Rare")sr++;if(stage==2&&sr>=Stage3SuperRares())stage=3;}
    void OpenPack(PackData pack, bool free = false){if(!free && money<pack.cost){SetNotice("Not enough money for "+pack.name+".");return;}if(!free)money-=pack.cost;string rarity=RollRarity(pack);List<Card> pool=cards.FindAll(c=>c.rarity==rarity);if(pool.Count==0){SetNotice("No card configured for rarity "+rarity+".");if(!free)money+=pack.cost;return;}Card src=pool[UnityEngine.Random.Range(0,pool.Count)];bool isNew=!collection.Exists(x=>x.id==src.id);Card c=new Card{id=src.id,displayName=src.displayName,rarity=src.rarity,synergy=src.synergy,atk=src.atk,defense=src.defense};collection.Add(c);SetNotice(pack.name+": "+c.displayName+" ["+c.rarity+"] added to collection.");CheckStage3();RefreshHud();SaveGame();ShowPackOpen(pack,c,free,isNew);}
    void CraftPack(){if(fragments<config.fragmentCraftCost)return;fragments-=config.fragmentCraftCost;PackData p=config.packs[0];OpenPack(p, true);}
    string RollRarity(PackData pack){float roll=UnityEngine.Random.value*100f;float cumulative=0;string[] rarities={"Common","Rare","Super Rare","Ultra Rare","Secret Rare"};for(int i=0;i<rarities.Length&&i<pack.weights.Length;i++){cumulative+=pack.weights[i];if(roll<cumulative)return rarities[i];}return rarities[Mathf.Min(pack.weights.Length-1,rarities.Length-1)];}
    void BuyVan(){if(stage<2){SetNotice("Merch Van unlocks after reaching Rp "+config.stage2Money.ToString("N0")+".");return;}int cost=VanCost();if(money<cost){SetNotice("Not enough coins.");return;}money-=cost;vanLevel++;RefreshHud();SaveGame();SetNotice("Merch purchased! Passive RPS increased to Rp "+(vanLevel*VanRpsPerLevel())+"/s.");ShowMerchBoughtPopup(vanLevel,VanRpsPerLevel());}
    int UpgradeCost(){return (config!=null&&config.tapUpgradeBaseCost>0?config.tapUpgradeBaseCost:100)*tapLevel;}
    void SaveGame(){saveDirty=false;lastAutoSave=Time.time;SaveData d=new SaveData{money=money,tapLevel=tapLevel,vanLevel=vanLevel,stage=stage,fragments=fragments,ending=ending,secretStage=secretStage,tradeDueAt=tradeDueAt,tradeExpiresAt=tradeExpiresAt};foreach(Card c in collection)d.collection.Add(c.id);d.collection.AddRange(orphanIds);foreach(Card c in deck)d.deck.Add(c.id);d.defeated.AddRange(defeated);d.traded.AddRange(traded);d.purchasedBundles.AddRange(purchasedBundles);PlayerPrefs.SetString(ActiveSaveKey(),JsonUtility.ToJson(d));PlayerPrefs.Save();}
    void OnApplicationPause(bool paused){if(paused && isLoggedIn && saveDirty)SaveGame();}
    void OnApplicationFocus(bool focused){if(!focused && isLoggedIn && saveDirty)SaveGame();}
    void LoadGame(){string key=ActiveSaveKey();if(!PlayerPrefs.HasKey(key))return;try{SaveData d=JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(key));if(d==null||d.collection==null||d.deck==null)throw new Exception("Invalid save");money=d.money;tapLevel=Mathf.Max(1,d.tapLevel);vanLevel=Mathf.Max(0,d.vanLevel);stage=Mathf.Max(1,d.stage);fragments=Mathf.Max(0,d.fragments);ending=d.ending;secretStage=d.secretStage;tradeDueAt=d.tradeDueAt;tradeExpiresAt=d.tradeExpiresAt;collection.Clear();deck.Clear();defeated.Clear();traded.Clear();orphanIds.Clear();purchasedBundles.Clear();foreach(string id in d.collection){Card src=cards.Find(x=>x.id==id);if(src!=null)collection.Add(new Card{id=src.id,displayName=src.displayName,rarity=src.rarity,synergy=src.synergy,atk=src.atk,defense=src.defense});else orphanIds.Add(id);}foreach(string id in d.deck){Card c=collection.Find(x=>x.id==id&&!deck.Contains(x));if(c!=null)deck.Add(c);}if(d.defeated!=null)defeated.UnionWith(d.defeated);if(d.traded!=null)traded.UnionWith(d.traded);if(d.purchasedBundles!=null)purchasedBundles.AddRange(d.purchasedBundles);}catch(Exception){PlayerPrefs.SetString(key+"_corrupt_backup",PlayerPrefs.GetString(key));PlayerPrefs.DeleteKey(key);ResetRuntimeState();SetNotice("Corrupt save recovered; new game started.");}}
    void RefreshHud(){RefreshStall();if(hud){hud.text=collection.Count.ToString(); moneyHud.text=money.ToString("N0"); rpsHud.text="Rp "+(vanLevel*VanRpsPerLevel())+"/s"; fragmentsHud.text=fragments.ToString(); stageHud.text=stage.ToString(); cardsHud.text=collection.Count.ToString();}if(upgradeCostLabel)upgradeCostLabel.text="Upgrade Rp "+UpgradeCost();}
    void OnApplicationQuit(){if(isLoggedIn)SaveGame();}
    void SetNotice(string message){if(notice)notice.text=message;}
    void AddAction(string label,UnityEngine.Events.UnityAction action){actionIndex++;Button b=MakeButton(actionRoot,label,Vector2.zero,Vector2.one,ink);RectTransform r=b.GetComponent<RectTransform>();r.anchorMin=new Vector2(.5f,.5f);r.anchorMax=new Vector2(.5f,.5f);r.pivot=new Vector2(.5f,.5f);r.sizeDelta=new Vector2(500,80);LayoutElement le=b.gameObject.AddComponent<LayoutElement>();le.minWidth=500;le.preferredWidth=500;le.minHeight=80;le.preferredHeight=80;b.gameObject.SetActive(true);b.onClick.AddListener(action);}
    GameObject MakePanel(Transform p,Color c,Vector2 a,Vector2 b){GameObject o=new GameObject("Panel");o.transform.SetParent(p,false);RectTransform r=o.AddComponent<RectTransform>();r.anchorMin=a;r.anchorMax=b;r.offsetMin=Vector2.zero;r.offsetMax=Vector2.zero;Image im=o.AddComponent<Image>();im.color=c;im.raycastTarget=false;return o;}
    Text MakeHudBox(Transform p,string label,int size){GameObject box=MakePanel(p,new Color(.10f,.13f,.16f,1),Vector2.zero,Vector2.one);box.name="HUDBox_"+label;Outline outline=box.AddComponent<Outline>();outline.effectColor=new Color(.45f,.52f,.58f,1);outline.effectDistance=new Vector2(1,1);MakeText(box.transform,label,10,TextAnchor.UpperCenter,new Vector2(.02f,.58f),new Vector2(.98f,.98f),new Color(.65f,.72f,.78f,1));Text t=MakeHudText(box.transform,size,TextAnchor.MiddleCenter,new Vector2(.02f,.05f),new Vector2(.98f,.64f),Color.white);t.name=label+"Value";return t;}
    Text MakeHudText(Transform p,int size,TextAnchor align,Vector2 a,Vector2 b,Color color){Text t=MakeText(p,"",size,align,a,b,color);t.horizontalOverflow=HorizontalWrapMode.Overflow;t.verticalOverflow=VerticalWrapMode.Truncate;t.resizeTextForBestFit=true;t.resizeTextMinSize=10;t.resizeTextMaxSize=size;return t;}
    Text MakeText(Transform p,string s,int size,TextAnchor align,Vector2 a,Vector2 b,Color color){GameObject o=new GameObject("Text");o.transform.SetParent(p,false);RectTransform r=o.AddComponent<RectTransform>();r.anchorMin=a;r.anchorMax=b;r.offsetMin=Vector2.zero;r.offsetMax=Vector2.zero;Text t=o.AddComponent<Text>();t.text=s;t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.fontSize=size;t.alignment=align;t.color=color;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;t.resizeTextForBestFit=true;t.resizeTextMinSize=10;t.resizeTextMaxSize=size;t.raycastTarget=false;return t;}
    Sprite LoadNavIcon(string name){Texture2D tex=Resources.Load<Texture2D>("NCGUI/"+name);if(tex==null)return null;return Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f),1f);}
    Sprite LoadNavFrame(){Texture2D tex=Resources.Load<Texture2D>("NCGUI/NavPanelFrame");if(tex==null)return null;return Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f),1f);}
    Sprite LoadButtonFrame(){Texture2D tex=Resources.Load<Texture2D>("NCGUI/ButtonFrame");if(tex==null)return LoadNavFrame();return Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f),1f);}
    Button MakeIconButton(Transform p,string name,UnityEngine.Events.UnityAction action){GameObject o=new GameObject("Nav_"+name);o.transform.SetParent(p,false);LayoutElement le=o.AddComponent<LayoutElement>();le.minWidth=100;le.minHeight=100;le.preferredWidth=100;le.preferredHeight=100;Image frame=o.AddComponent<Image>();frame.sprite=LoadButtonFrame();frame.color=Color.white;frame.type=Image.Type.Simple;frame.preserveAspect=true;frame.raycastTarget=true;Button bt=o.AddComponent<Button>();bt.targetGraphic=frame;ColorBlock cb=bt.colors;cb.normalColor=Color.white;cb.highlightedColor=Color.white;cb.pressedColor=new Color(.7f,.7f,.7f,1);cb.selectedColor=new Color(.6f,.6f,.6f,1);cb.fadeDuration=.1f;bt.colors=cb;bt.onClick.AddListener(action);GameObject icon=new GameObject("Icon");icon.transform.SetParent(o.transform,false);RectTransform ir=icon.AddComponent<RectTransform>();ir.anchorMin=new Vector2(.15f,.15f);ir.anchorMax=new Vector2(.85f,.85f);ir.offsetMin=Vector2.zero;ir.offsetMax=Vector2.zero;Image ii=icon.AddComponent<Image>();ii.sprite=LoadNavIcon("Icon_"+name);ii.preserveAspect=true;ii.raycastTarget=false;return bt;}
    void SetNavActive(string active){if(canvas==null)return;foreach(string n in new[]{"Sell","Shop","Upgrade","Album","Deck","Setting"}){GameObject o=GameObject.Find("Nav_"+n);if(o!=null){Color c=n==active?new Color(.6f,.6f,.6f,1):Color.white;Image frame=o.GetComponent<Image>();if(frame!=null)frame.color=c;Transform icon=o.transform.Find("Icon");if(icon!=null){Image ii=icon.GetComponent<Image>();if(ii!=null)ii.color=c;}}}}
    Button MakeButton(Transform p,string label,Vector2 a,Vector2 b,Color textColor){GameObject o=new GameObject("Button");o.transform.SetParent(p,false);RectTransform r=o.AddComponent<RectTransform>();r.anchorMin=a;r.anchorMax=b;r.offsetMin=Vector2.zero;r.offsetMax=Vector2.zero;Image image=o.AddComponent<Image>();image.color=button;image.raycastTarget=true;Button bt=o.AddComponent<Button>();bt.targetGraphic=image;ColorBlock cb=bt.colors;cb.normalColor=button;cb.highlightedColor=new Color(.86f,.87f,.88f,1);cb.pressedColor=new Color(.7f,.7f,.7f,1);cb.fadeDuration=.1f;bt.colors=cb;MakeText(o.transform,label,16,TextAnchor.MiddleCenter,Vector2.zero,Vector2.one,textColor);return bt;}
}