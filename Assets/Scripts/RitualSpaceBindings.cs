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
    public RitualPropSet Props { get; private set; }
    public RitualEatingAudio Eating { get; private set; }

    public Transform Anchor(string key) => transform.Find("Anchors/" + key);
    public Transform Altar(string key) => transform.Find("Furniture/FountainAltar/" + key);
    public Transform HostStool => transform.Find("Furniture/RitualStool_HostMale");
    public Transform PlayerStool => transform.Find("Furniture/RitualStool_PlayerMale");
    public Transform ServePlayer => Anchor(RitualSession.SelectedGender == Gender.Male ? "ServePlayerMale" : "ServePlayerFemale");
    // Approach the seated host from his right so his knees and the player's
    // view of his face stay clear. Keep the authored stand as the fallback.
    public Vector3 HostServicePoint
    {
        get
        {
            var stand = Anchor("ServeHost").position;
            var seat = Anchor("HostMaleSeat");
            var point = stand + seat.right*.205f - seat.forward*.095f;
            var agent = opening.female.GetComponent<NavMeshAgent>();
            var filter = new NavMeshQueryFilter {agentTypeID=agent.agentTypeID,areaMask=agent.areaMask};
            var path = new NavMeshPath();
            return agent.isOnNavMesh && NavMesh.SamplePosition(point,out var hit,.09f,filter)
                && NavMesh.CalculatePath(agent.nextPosition,hit.position,filter,path)
                && path.status==NavMeshPathStatus.PathComplete ? hit.position : stand;
        }
    }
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
        if (!TryGetComponent<RitualPropSet>(out var props) || !TryGetComponent<RitualEatingAudio>(out var eating))
            return "Add RitualPropSet and RitualEatingAudio on RitualArea";
        if (!opening.GetComponent<RitualHostMealPreview>() || !opening.GetComponent<RitualDrinkPreview>() ||
            !opening.GetComponent<RitualDeparturePreview>()) return "Missing meal, drink or departure stage";
        return maleRig.Problem() ?? femaleRig.Problem() ?? props.Problem() ?? eating.Problem();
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

        Props = GetComponent<RitualPropSet>();
        Eating = GetComponent<RitualEatingAudio>();
        Props.Initialize(this);
        Eating.Initialize(this);
        maleRig.FitSleeves();
        femaleRig.FitSleeves();
        RitualHostGazeController.Bind(this, maleRig);
        RitualHostGazeController.Bind(this, femaleRig);
    }

    static void PlaceStool(Transform stool, Transform seat)
    {
        stool.rotation = seat.rotation;
        stool.position += seat.position - stool.Find("FloorCenter").position;
        if (!stool.GetComponent<RitualFurnitureContact>()) stool.gameObject.AddComponent<RitualFurnitureContact>();
    }

}
