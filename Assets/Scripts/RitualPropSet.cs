using UnityEngine;

// Scene instances stay unique. Slots own resting vessels, the active stage owns lifted vessels.
[DisallowMultipleComponent]
public sealed class RitualPropSet : MonoBehaviour
{
    [Header("Scene instances (auto-resolved under RitualArea/Props when empty)")]
    public Transform tray, lunchBox, bowl, cup, basin, towel;
    [Header("Project asset, not a scene instance")]
    public GameObject nutPrefab;
    public Transform BowlSlot => tray.Find("SlotBowl");
    public Transform CupSlot => tray.Find("SlotCup");
    public Transform NutPick => bowl.Find("NutPick");
    public Transform WashCenter => basin.Find("WashCenter");
    public Transform BasinDock { get; private set; }
    public Quaternion BasinRotation { get; private set; }
    public Transform TrayDock { get; private set; }
    public bool BowlDocked => bowl && bowl.parent == BowlSlot;
    public bool CupDocked => cup && cup.parent == CupSlot;
    public bool BasinDocked => basin && basin.parent == BasinDock;
    public bool Packed => BowlDocked && CupDocked && lunchBox.parent == tray.Find("SlotLunchBox");

    public Transform Resolve(Transform assigned,string key) => assigned ? assigned : transform.Find("Props/" + key);

#if UNITY_EDITOR
    void Reset() => nutPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
        "Assets/Prefabs/RitualProps/RitualNut.prefab");
#endif

    public string Problem()
    {
        if (!enabled || !gameObject.activeInHierarchy) return "Enable RitualPropSet";
        var unique = new System.Collections.Generic.HashSet<Transform>();
        foreach (var item in new (Transform assigned,string key,string[] mounts)[] {
            (tray,"RitualTray",new[]{"GripLeft","GripRight","SlotLunchBox","SlotBowl","SlotCup","TableContact"}),
            (lunchBox,"RitualLunchBox",new[]{"BaseContact","LidPivot","NutSource"}),
            (bowl,"RitualNutBowl",new[]{"GripLeft","GripRight","NutPick","BaseContact","RimCenter"}),
            (cup,"RitualCup",new[]{"GripLeft","GripRight","SipPoint","RimCenter","BaseContact"}),
            (basin,"RitualBasin",new[]{"GripLeft","GripRight","TowelSlot","WashCenter","BaseContact"}),
            (towel,"RitualTowel",new[]{"Grip","DryContact"})
        })
        {
            var root = Resolve(item.assigned,item.key);
            if (!root || root.gameObject.scene != gameObject.scene || !root.IsChildOf(transform))
                return "Missing scene prop " + item.key;
            if (!unique.Add(root)) return "Duplicate prop binding for " + item.key;
            foreach (var key in item.mounts)
                if (!root.Find(key)) return item.key + " missing " + key;
        }
        if (!nutPrefab || nutPrefab.scene.IsValid() || !nutPrefab.transform.Find("Pinch") || !nutPrefab.transform.Find("BitePoint"))
            return "Assign RitualNut prefab with Pinch and BitePoint";
        return null;
    }

    public void Initialize(RitualSpaceBindings space)
    {
        tray = Resolve(tray,"RitualTray");
        lunchBox = Resolve(lunchBox,"RitualLunchBox");
        bowl = Resolve(bowl,"RitualNutBowl");
        cup = Resolve(cup,"RitualCup");
        basin = Resolve(basin,"RitualBasin");
        towel = Resolve(towel,"RitualTowel");
        BasinRotation = space.Altar("ApproachSide").rotation;
        TrayDock = space.Altar("TrayDock");
        BasinDock = space.Altar("BasinDock");

        var flow = space.opening;
        var meal = flow.GetComponent<RitualHostMealPreview>();
        var drink = flow.GetComponent<RitualDrinkPreview>();
        var departure = flow.GetComponent<RitualDeparturePreview>();
        // Disable the serialized western proxies once, before replacing their runtime references.
        foreach (var proxy in new[]{flow.carriedBasin,flow.tableBasin,meal.tableFood,drink.tableCup,
            departure.tableFood,departure.tableCup})
            if (proxy && !proxy.transform.IsChildOf(transform)) proxy.SetActive(false);

        Dock(tray,TrayDock);
        Dock(lunchBox,tray.Find("SlotLunchBox"));
        Dock(bowl,BowlSlot);
        Dock(cup,CupSlot);
        Dock(basin,BasinDock);
        basin.rotation = BasinRotation;
        Dock(towel,basin.Find("TowelSlot"));
        // A loose towel at the authored side slot has no support while walking.
        // Lay it across the near rim during transport, restore the side slot on the ledge.
        basin.gameObject.SetActive(false);
        flow.carriedBasin = flow.tableBasin = basin.gameObject;
        meal.tableFood = departure.tableFood = bowl.gameObject;
        drink.tableCup = departure.tableCup = cup.gameObject;
    }

    public static void Dock(Transform item, Transform slot)
    {
        item.SetParent(slot,true);
        item.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
        item.gameObject.SetActive(true);
    }

    public void CarryBasin(bool held)
    {
        if (held)
        {
            basin.SetParent(transform,true);
            basin.gameObject.SetActive(true);
            towel.SetParent(basin,true);
            towel.SetLocalPositionAndRotation(new Vector3(0,.1f,-.102f),Quaternion.identity);
        }
        else
        {
            Dock(basin,BasinDock);
            basin.rotation = BasinRotation;
            Dock(towel,basin.Find("TowelSlot"));
        }
    }
}
