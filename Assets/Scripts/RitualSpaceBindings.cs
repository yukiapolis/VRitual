using UnityEngine;
using UnityEngine.AI;

// One instance on RitualArea. Bind before PlayerController configures its pose anchors.
[DefaultExecutionOrder(-2000), DisallowMultipleComponent]
public sealed class RitualSpaceBindings : MonoBehaviour
{
    public RitualOpeningPreview opening;
    public PlayerController player;
    public RitualHostRigBindings maleRig, femaleRig;
    public RitualSeatedAssist assist;

    public Transform Anchor(string key) => transform.Find("Anchors/" + key);
    public Transform Altar(string key) => transform.Find("Furniture/FountainAltar/" + key);
    public Transform HostStool => transform.Find("Furniture/RitualStool_HostMale");
    public Transform PlayerStool => transform.Find("Furniture/RitualStool_PlayerMale");
    public Transform ServePlayer => Anchor(RitualSession.SelectedGender == Gender.Male ? "ServePlayerMale" : "ServePlayerFemale");
    public Transform Bow => Anchor("HostFemaleBow");
    public BoxCollider NavigationCollider => Altar("NavigationCollider").GetComponent<BoxCollider>();

    static readonly string[] Anchors = {
        "PlayerMaleSeat", "PlayerFemaleFloor", "HostMaleSeat", "HostFemaleSeat", "HostFemaleBow",
        "HostMaleEntrance", "HostFemaleEntrance", "HostMaleExit", "HostFemaleExit", "TableApproach",
        "ServeHost", "ServePlayerMale", "ServePlayerFemale", "SpareChairStorage"
    };
    static readonly string[] Docks = {
        "TableSurface", "TrayDock", "BasinDock", "BowlDock", "CupDock",
        "ApproachFront", "ApproachSide", "NavigationCollider"
    };

    public string Problem()
    {
        if (!opening || !player || !maleRig || !femaleRig || !assist)
            return "Assign opening, player, both visible host rigs and seated assist";
        foreach (var component in new Component[]{opening, player, maleRig, femaleRig, assist})
            if (component.gameObject.scene != gameObject.scene) return "Cross-scene reference: " + component.name;
        if (!opening.male || !opening.female || maleRig == femaleRig ||
            !maleRig.transform.IsChildOf(opening.male) || !femaleRig.transform.IsChildOf(opening.female)
            || assist.transform != maleRig.transform) return "Check host roots and male assist owner";
        foreach (var host in new[]{opening.male,opening.female})
            if (!host.GetComponent<NavMeshAgent>()) return "Missing NavMeshAgent on " + host.name;
        foreach (var key in Anchors) if (!Anchor(key)) return "Missing Anchors/" + key;
        foreach (var key in Docks) if (!Altar(key)) return "Missing Furniture/FountainAltar/" + key;
        if (!NavigationCollider) return "NavigationCollider needs a BoxCollider";
        foreach (var stool in new[]{HostStool,PlayerStool})
        {
            if (!stool) return "Missing host or player stool in Furniture";
            foreach (var key in new[]{"FloorCenter","SeatSurface","GripLeft","GripRight","ContactVolumes/SeatContact","ContactVolumes/BodyContact"})
                if (!stool.Find(key)) return stool.name + " missing " + key;
            if (stool.Find("ContactVolumes").GetComponentsInChildren<BoxCollider>(true).Length < 2)
                return stool.name + " needs both contact boxes";
        }
        return maleRig.Problem() ?? femaleRig.Problem();
    }

    void Awake()
    {
        var problem = Problem();
        if (problem != null)
        {
            Debug.LogError("[RitualArea] " + problem, this);
            return;
        }
        opening.Space = this;
        maleRig.GetComponent<UniversalIKController>().lookAtEyesWeight = 0f;
        femaleRig.GetComponent<UniversalIKController>().lookAtEyesWeight = 0f;
        opening.maleVisible = maleRig.Body;
        opening.femaleVisible = femaleRig.Body;
        opening.maleSeat = Anchor("HostMaleSeat");
        opening.femaleSeat = Anchor("HostFemaleSeat");
        opening.maleEntrance = Anchor("HostMaleEntrance");
        opening.femaleEntrance = Anchor("HostFemaleEntrance");
        opening.tableApproach = Anchor("TableApproach");
        player.playerMaleSeatPoint = Anchor("PlayerMaleSeat");
        player.playerFemaleFloorPoint = Anchor("PlayerFemaleFloor");
        if (opening.TryGetComponent<RitualArrivalPlacement>(out var arrival)) arrival.player = player;
        opening.playerChair = PlayerStool.gameObject;
        PlaceStool(HostStool, opening.maleSeat);
        PlaceStool(PlayerStool, player.playerMaleSeatPoint);

        // Transitional visual proxies until the semantic prop lifecycle replaces these consumers.
        Dock(opening.tableBasin, Altar("BasinDock"));
        if (opening.TryGetComponent<RitualHostMealPreview>(out var meal))
            Dock(meal.tableFood, Altar("BowlDock"));
        if (opening.TryGetComponent<RitualDrinkPreview>(out var drink)) Dock(drink.tableCup, Altar("CupDock"));
        if (opening.TryGetComponent<RitualDeparturePreview>(out var departure))
        {
            if (meal) departure.tableFood = meal.tableFood;
            if (drink) departure.tableCup = drink.tableCup;
        }
    }

    static void PlaceStool(Transform stool, Transform seat)
    {
        stool.rotation = seat.rotation;
        stool.position += seat.position - stool.Find("FloorCenter").position;
        if (!stool.GetComponent<RitualFurnitureContact>()) stool.gameObject.AddComponent<RitualFurnitureContact>();
    }

    static void Dock(GameObject prop, Transform dock)
    {
        if (!prop) return;
        var contact = prop.transform.Find("BaseContact");
        if (contact)
        {
            prop.transform.rotation = dock.rotation;
            prop.transform.position += dock.position - contact.position;
            return;
        }
        var visuals = prop.GetComponentsInChildren<Renderer>(true);
        if (visuals.Length == 0) return;
        var bounds = visuals.FirstBounds();
        prop.transform.position += dock.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
    }
}
