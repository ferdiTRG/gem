using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;
using System.Collections.Generic;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

public class NCGGreybox : MonoBehaviour
{
    [Serializable] class SaveData { public int money, tapLevel, vanLevel, stage; public List<string> collection = new List<string>(); public List<string> deck = new List<string>(); public int fragments; public List<string> defeated = new List<string>(); }
    class Card { public string id, name, rarity; public int atk, def; public Card(string i, string n, string r, int a, int d) { id=i; name=n; rarity=r; atk=a; def=d; } }
    readonly List<Card> cards = new List<Card> {
        new Card("gate", "Gerbang Kampus", "Common", 90, 80), new Card("kantin", "Kantin Senja", "Common", 100, 95),
        new Card("lab", "Lab Eksperimen", "Rare", 150, 120), new Card("wifi", "Wi-Fi Fakultas", "Rare", 125, 145),
        new Card("perpus", "Perpustakaan-chan", "Super Rare", 210, 190), new Card("rektorat", "Rektorat-chan", "Ultra Rare", 300, 260),
        new Card("server", "Server Abadi", "Super Rare", 235, 180), new Card("acc", "The Last ACC", "Ultra Rare", 330, 300)
    };
    List<Card> collection = new List<Card>();
    List<Card> deck = new List<Card>();
    Text hud, title, content, notice;
    Transform actionRoot;
    int money, tapLevel = 1, vanLevel, stage = 1, fragments;
    readonly List<string> defeated = new List<string>();
    int actionIndex;
    float lastPassive, lastTrade;
    readonly Color background = new Color(0.22f, 0.23f, 0.25f);
    readonly Color panel = new Color(0.94f, 0.94f, 0.94f);
    readonly Color ink = new Color(0.12f, 0.13f, 0.15f);
    readonly Color button = new Color(0.78f, 0.79f, 0.81f);

    void Start() { BuildUI(); LoadGame(); ShowSell(); }
    void Update() { if (vanLevel > 0 && Time.time - lastPassive > 1f) { money += vanLevel * 12; lastPassive = Time.time; RefreshHud(); SaveGame(); } }

        void EnsureInputModule(){EventSystem es=FindObjectOfType<EventSystem>();if(es==null)es=new GameObject("EventSystem").AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        if(es.GetComponent<InputSystemUIInputModule>()==null)es.gameObject.AddComponent<InputSystemUIInputModule>();
        StandaloneInputModule old=es.GetComponent<StandaloneInputModule>();if(old!=null)Destroy(old);
#else
        if(es.GetComponent<StandaloneInputModule>()==null)es.gameObject.AddComponent<StandaloneInputModule>();
#endif
    }

    void BuildUI()
    {
        var canvas = new GameObject("NCG Canvas").AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvas.gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1280, 720);
        canvas.gameObject.AddComponent<GraphicRaycaster>();
        EnsureInputModule();
        var root = MakePanel(canvas.transform, background, new Vector2(0, 0), new Vector2(1, 1));
        var top = MakePanel(root.transform, panel, new Vector2(0.04f, 0.84f), new Vector2(0.96f, 0.97f));
        title = MakeText(top.transform, "NCG  •  Ngawi Card Game", 26, TextAnchor.MiddleLeft, new Vector2(0.02f, 0.35f), new Vector2(0.43f, 0.85f), ink);
        hud = MakeText(top.transform, "", 17, TextAnchor.MiddleCenter, new Vector2(0.40f, 0.20f), new Vector2(0.82f, 0.82f), ink);
        var settings = MakeButton(top.transform, "SETTINGS", new Vector2(0.84f, 0.20f), new Vector2(0.98f, 0.82f), ink); settings.onClick.AddListener(() => SetNotice("Settings placeholder"));
        var main = MakePanel(root.transform, panel, new Vector2(0.04f, 0.24f), new Vector2(0.96f, 0.80f));
        content = MakeText(main.transform, "", 21, TextAnchor.UpperLeft, new Vector2(0.39f, 0.28f), new Vector2(0.96f, 0.92f), ink);
        notice = MakeText(main.transform, "", 16, TextAnchor.LowerLeft, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.20f), new Color(0.32f, 0.33f, 0.35f));
        var actionObject = new GameObject("Action Buttons");
        var actionRect = actionObject.AddComponent<RectTransform>();
        actionRect.SetParent(main.transform, false);
        actionRect.anchorMin = new Vector2(0, 0);
        actionRect.anchorMax = new Vector2(1, 1);
        actionRect.offsetMin = Vector2.zero;
        actionRect.offsetMax = Vector2.zero;
        actionRoot = actionObject.transform;
        string[] labels = { "JUALAN", "GACHA", "ALBUM", "BATTLE", "SETTINGS" };
        for (int i=0;i<labels.Length;i++) { int menu=i+1; var b=MakeButton(root.transform, labels[i], new Vector2(0.04f+i*0.184f,0.07f), new Vector2(0.216f+i*0.184f,0.19f), ink); b.onClick.AddListener(()=>Open(menu)); }
        RefreshHud();
    }
    void Open(int menu) { if(menu==1)ShowSell(); else if(menu==2)ShowShop(); else if(menu==3)ShowDeck(); else if(menu==4)ShowBattle(); else SetNotice("Settings placeholder"); }
    void Prepare(string heading,string body) { title.text=heading; content.text=body; notice.text=""; actionIndex=0; foreach(Transform child in actionRoot) Destroy(child.gameObject); }
    void ShowSell() { Prepare("NCG  •  CAMPUS GATE", "SELL MERCHANDISE\n\nTap to earn money and upgrade your business.\n\nTap Level: " + tapLevel + "   Tap Value: Rp " + (10 * tapLevel) + "\nStage 2 Goal: Rp 1.000.000\nFragments: " + fragments); AddAction("SELL  +Rp " + (10 * tapLevel), ()=>{ money += 10 * tapLevel; if(stage >= 2 && UnityEngine.Random.value < 0.05f) { fragments++; SetNotice("Customer dropped 1 Fragmen Pack."); } CheckStageProgress(); RefreshHud(); SaveGame(); }); AddAction("UPGRADE TAP  Rp " + UpgradeCost(), ()=>{ int cost=UpgradeCost(); if(money>=cost){ money-=cost; tapLevel++; RefreshHud(); SaveGame(); ShowSell(); SetNotice("Tap income upgraded to Level " + tapLevel + "."); } else SetNotice("Not enough coins."); }); if(stage >= 2) AddAction("CUSTOMER TRADE", ShowTrade); }
    void ShowShop() { Prepare("SHOP / GACHA", "BOOSTER PACKS\n\nStarter: 70% Common / 20% Rare / 8% Super Rare / 2% Ultra Rare\nExpansion: 60% Common / 25% Rare / 10% Super Rare / 4% Ultra Rare / 1% Secret Rare\nUltimate: 60% Common / 25% Rare / 10% Super Rare / 4% Ultra Rare / 1% Secret Rare\n\nDuplicate cards convert automatically into coins."); AddAction("OPEN STARTER PACK  Rp 250", ()=>OpenPack(250, "Starter")); AddAction("OPEN EXPANSION PACK  Rp 750", ()=>OpenPack(750, "Expansion")); AddAction("OPEN ULTIMATE PACK  Rp 2.000", ()=>OpenPack(2000, "Ultimate")); if (fragments >= 10) AddAction("CRAFT FREE PACK  (10 FRAGMENTS)", CraftPack); AddAction("BUY MERCH VAN  Rp " + (1000 * (vanLevel + 1)), BuyVan); }
    void ShowDeck() { string s="ALBUM / DECK BUILDING\n\nCollection: "+collection.Count+" cards    Deck: "+deck.Count+" / 5\n\n"; for(int i=0;i<collection.Count;i++)s+=(i+1)+".  "+collection[i].name+"  •  "+collection[i].rarity+"  •  ATK "+collection[i].atk+"  DEF "+collection[i].def+"\n"; Prepare("DECK / ALBUM",s); AddAction("ADD NEXT CARD",()=>{if(collection.Count>deck.Count&&deck.Count<5){deck.Add(collection[deck.Count]);ShowDeck();}else SetNotice("Collect more cards or deck is full.");}); }
    void ShowSettings() { Prepare("SETTINGS", "SAVE / LOAD\n\nProgress is stored locally in Unity PlayerPrefs."); AddAction("SAVE GAME", ()=>{SaveGame(); SetNotice("Game saved.");}); AddAction("LOAD GAME", ()=>{LoadGame(); RefreshHud(); SetNotice("Game loaded.");}); AddAction("PLAY INTRO CUTSCENE", ShowIntro); }
    void ShowTrade() { Prepare("CUSTOMER TRADE", "A customer offers a random card trade. Accept or reject."); AddAction("ACCEPT TRADE", ()=>{if(collection.Count==0){SetNotice("You need a card to trade.");return;} Card reward=cards[UnityEngine.Random.Range(0,cards.Count)]; collection.Add(reward); SaveGame(); SetNotice("Trade accepted: received " + reward.name + ".");}); AddAction("REJECT TRADE", ()=>SetNotice("Trade rejected.")); }
    void ShowIntro() { Prepare("STAGE 2 CUTSCENE", "Mas Anton melihat rute baru terbuka. Mobil keliling siap membawa bisnis dan koleksinya ke level berikutnya.\n\nStage 2: Rute Mobil Keliling."); AddAction("CONTINUE", ShowSell); }
    void ShowBattle() { Prepare("AUTO-BATTLE", "CHOOSE OPPONENT\n\nSelect a boss to battle. Locked bosses require progression.\n\nDeck power: " + DeckPower() + "   •   Deck: " + deck.Count + "/5"); AddAction("BATTLE: TENGKULAK KARTU LOKAL", ()=>StartBattle("Tengkulak Kartu Lokal", 2, 800, 1500)); AddAction("BATTLE: SUKI LIAR", ()=>StartBattle("Suki Liar", 3, 1250, 4000)); AddAction("BATTLE: THE LAST ACC", ()=>StartBattle("Dosen Pembimbing The Last ACC", 4, 1650, 7500)); }
    void StartBattle(string boss, int requiredStage, int bossHp, int reward) { if(stage < requiredStage) { SetNotice(boss + " is locked. Reach Stage " + requiredStage + "."); return; } if(deck.Count != 5) { SetNotice("Battle locked: build a 5-card deck first."); return; } int power=DeckPower(); if(power >= bossHp / 2) { money += reward; stage = Mathf.Max(stage, requiredStage + 1); RefreshHud(); SetNotice("VICTORY against " + boss + "! Reward: Rp " + reward + "."); } else SetNotice("DEFEAT against " + boss + ". Increase your deck power."); }
    void OpenPack(int cost, string packName) { if(money<cost){SetNotice("Not enough money for the "+packName+" Pack.");return;} money-=cost;string rarity=RollRarity(packName);List<Card> pool=cards.FindAll(c=>c.rarity==rarity);if(pool.Count==0)pool=cards.FindAll(c=>c.rarity=="Ultra Rare"||c.rarity=="Super Rare");Card c=pool[UnityEngine.Random.Range(0,pool.Count)];if(collection.Exists(existing=>existing.id==c.id)){int value=c.rarity=="Common"?40:c.rarity=="Rare"?100:c.rarity=="Super Rare"?250:600;money+=value;SetNotice("DUPLICATE: "+c.name+" converted to Rp "+value+".");}else{collection.Add(c);SetNotice(packName+" PACK: "+c.name+" ["+c.rarity+"]");}RefreshHud();SaveGame();}
    string RollRarity(string pack){float roll=UnityEngine.Random.value*100f;if(pack=="Starter"||pack=="Crafted"){if(roll<70)return"Common";if(roll<90)return"Rare";if(roll<98)return"Super Rare";return"Ultra Rare";}if(roll<60)return"Common";if(roll<85)return"Rare";if(roll<95)return"Super Rare";return"Ultra Rare";}

    void BuyVan(){if(stage<2){SetNotice("Merch Van unlocks after reaching Rp 1.000.000.");return;}int cost=1000*(vanLevel+1);if(money<cost){SetNotice("Not enough coins.");return;}money-=cost;vanLevel++;RefreshHud();SaveGame();SetNotice("Merch Van purchased. RPS increased.");}
    void CraftPack(){if(fragments<10)return;fragments-=10;OpenPack(0,"Crafted");}
    int UpgradeCost() { return 100 * tapLevel; }
    void CheckStageProgress(){if(stage==1&&money>=1000000){stage=2;SaveGame();ShowIntro();SetNotice("STAGE 2 UNLOCKED: Rute Mobil Keliling!");}}
    void SaveGame(){var d=new SaveData{money=money,tapLevel=tapLevel,vanLevel=vanLevel,stage=stage,fragments=fragments};foreach(Card c in collection)d.collection.Add(c.id);foreach(Card c in deck)d.deck.Add(c.id);d.defeated.AddRange(defeated);PlayerPrefs.SetString("NCG_Save_v2",JsonUtility.ToJson(d));PlayerPrefs.Save();}
    void LoadGame(){if(!PlayerPrefs.HasKey("NCG_Save_v2"))return;var d=JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString("NCG_Save_v2"));money=d.money;tapLevel=Mathf.Max(1,d.tapLevel);vanLevel=d.vanLevel;stage=Mathf.Max(1,d.stage);fragments=d.fragments;collection.Clear();deck.Clear();defeated.Clear();foreach(string id in d.collection){Card c=cards.Find(x=>x.id==id);if(c!=null)collection.Add(c);}foreach(string id in d.deck){Card c=cards.Find(x=>x.id==id);if(c!=null)deck.Add(c);}if(d.defeated!=null)defeated.AddRange(d.defeated);}
    int DeckPower(){int p=0;foreach(Card c in deck)p+=c.atk+c.def;return p;}
    void RefreshHud(){if(hud)hud.text="Coins: "+money+"     RPS: Rp "+(vanLevel*12)+"/s     Cards: "+collection.Count+"     Stage: "+stage;}
    void SetNotice(string message){if(notice)notice.text=message;}
    void AddAction(string label,UnityEngine.Events.UnityAction action){float y=0.56f-actionIndex*0.16f;actionIndex++;var b=MakeButton(actionRoot,label,new Vector2(0.04f,y),new Vector2(0.32f,y+0.12f),ink);b.onClick.AddListener(action);}
    GameObject MakePanel(Transform p,Color c,Vector2 a,Vector2 b){var o=new GameObject("Panel");o.transform.SetParent(p,false);var r=o.AddComponent<RectTransform>();r.anchorMin=a;r.anchorMax=b;r.offsetMin=Vector2.zero;r.offsetMax=Vector2.zero;var i=o.AddComponent<Image>();i.color=c;return o;}
    Text MakeText(Transform p,string s,int size,TextAnchor align,Vector2 a,Vector2 b,Color color){var o=new GameObject("Text");o.transform.SetParent(p,false);var r=o.AddComponent<RectTransform>();r.anchorMin=a;r.anchorMax=b;r.offsetMin=Vector2.zero;r.offsetMax=Vector2.zero;var t=o.AddComponent<Text>();t.text=s;t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.fontSize=size;t.alignment=align;t.color=color;return t;}
    Button MakeButton(Transform p,string label,Vector2 a,Vector2 b,Color textColor){var o=MakePanel(p,button,a,b);var bt=o.AddComponent<Button>();MakeText(o.transform,label,16,TextAnchor.MiddleCenter,new Vector2(0,0),new Vector2(1,1),textColor);return bt;}
}
