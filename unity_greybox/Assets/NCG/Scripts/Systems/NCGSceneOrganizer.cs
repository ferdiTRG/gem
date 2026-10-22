using UnityEngine;

[ExecuteAlways]
public class NCGSceneOrganizer : MonoBehaviour
{
    void Awake() { EnsureHierarchy(); }

#if UNITY_EDITOR
    void OnValidate() { EnsureHierarchy(); }
#endif

    void EnsureHierarchy()
    {
        CreateRoot("Systems");
        string[] systems = { "TahuBulatEngine", "BoosterPackGacha", "CardCollectionManager", "TCGBattleEngine", "CustomerTradeManager", "LocationManager" };
        foreach (string systemName in systems) CreateChild("Systems", systemName);

        var canvas = CreateRoot("NCG Canvas");
        string[] ui = { "TopBarHUD", "NavMenu", "Panel_Jualan", "Panel_ShopGacha", "Panel_DeckAlbum", "Panel_Battle", "Popup_Unboxing", "Popup_CustomerTrade", "Popup_Cutscene", "Popup_QuitConfirm" };
        foreach (string uiName in ui) CreateChild("NCG Canvas", uiName);
        var eventSystem = CreateRoot("EventSystem");
        if (eventSystem.GetComponent<UnityEngine.EventSystems.EventSystem>() == null) eventSystem.AddComponent<UnityEngine.EventSystems.EventSystem>();
        if (eventSystem.GetComponent<UnityEngine.EventSystems.StandaloneInputModule>() == null) eventSystem.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
    }

    GameObject CreateRoot(string name)
    {
        var existing = GameObject.Find(name);
        if (existing != null) return existing;
        var obj = new GameObject(name);
        return obj;
    }

    GameObject CreateChild(string parentName, string name)
    {
        var parent = GameObject.Find(parentName).transform;
        var existing = parent.Find(name);
        if (existing != null) return existing.gameObject;
        var obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        return obj;
    }
}
