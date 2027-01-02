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
    public Vector3 EntrySplit { get; private set; }
    public Vector3 HostServicePoint => Anchor("ServeHost").position;

    // Guest-relative metres. Rotate the paired bow with the stool, including its approach.
    void ArrangeGuestSeats()
    {
        var guest = Anchor("PlayerMaleSeat");
        var front = Vector3.ProjectOnPlane(guest.forward,Vector3.up).normalized;
        var right = Vector3.Cross(Vector3.up,front);
        // Keep the entry lane and altar fixed while moving the whole seated
        // group onto the front slab. All guest-relative targets follow the seat.
        var original=guest.position;
        EntrySplit=original+front*3.65f;
        guest.position-=front*.98f;
        Anchor("PlayerFemaleFloor").position-=front*.98f;
        Vector3 Point(float x,float z) => guest.position + right*x + front*z;
        void Set(string key,float x,float z,Vector3 gaze)
        {
            Anchor(key).SetPositionAndRotation(Point(x,z),Quaternion.LookRotation(gaze));
        }
        var man = Anchor("HostMaleSeat");
        var bow = Bow;
        var local = Quaternion.Inverse(man.rotation) * (bow.position-man.position);
        var facing = Quaternion.Inverse(man.rotation) * bow.rotation;
        // Keep the serving and paired bow marks in the seated host's frame.
        var oldFacing = Quaternion.LookRotation(right*.75f-front*1.30f);
        var servingOffset = Quaternion.Inverse(oldFacing) * (right*.60f - front*.185f);
        var servingFacing = Quaternion.Inverse(oldFacing) * Quaternion.LookRotation(-right);
        Set("HostMaleSeat",-1.00f,1.82f,right*1.00f-front*1.82f);
        Set("HostFemaleSeat",1.135f,1.78f,-right*1.135f-front*1.78f);
        bow.SetPositionAndRotation(man.position+man.rotation*local,man.rotation*facing);
        Anchor("ServeHost").SetPositionAndRotation(man.position+man.rotation*servingOffset,
            man.rotation*servingFacing);
        Set("ServePlayerMale",.32f,.48f,-front);
        Set("ServePlayerFemale",.36f,.59f,-front);
        // Existing raised portico and its central opening.
        foreach (var key in new[]{"HostMaleEntrance","HostFemaleEntrance"})
        {
            var start = original + right*(key=="HostMaleEntrance" ? -1.86f : -1.65f) + front*(key=="HostMaleEntrance" ? 18.85f : 20.25f);
            start.y+=1.2f;
            Anchor(key).SetPositionAndRotation(start, Quaternion.LookRotation(-front));
        }
    }

    public static System.Collections.IEnumerator WaitForView(PlayerController guest, Vector3 focus)
    {
        var eye = guest ? guest.controlledCamera : null;
        float deadline = Time.unscaledTime + 1.6f;
        while (eye && Time.unscaledTime < deadline && Vector3.Angle(eye.forward,focus-eye.position)>32f)
            yield return null;
    }
    // Cache the rendered head pose. Animator restores the neutral neck before
    // the next IK pass, but the server needs the lip position throughout it.
    public Vector3 HostLip { get; internal set; }
    public Vector3 HostFacing { get; internal set; }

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
        ArrangeGuestSeats();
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
        PlaceStool(HostStool, opening.maleSeat, FrontTile, .554f);
        PlaceStool(PlayerStool, player.playerMaleSeatPoint, FrontTile, .536f);

        Props = GetComponent<RitualPropSet>();
        Eating = GetComponent<RitualEatingAudio>();
        Props.Initialize(this);
        Eating.Initialize(this);
        maleRig.FitSleeves();
        femaleRig.FitSleeves();
        RitualHostGazeController.Bind(this, maleRig);
        RitualHostGazeController.Bind(this, femaleRig);
    }

    // Rendered stone levels in anchor space. The navigation surface bridges the seam.
    public const float FrontTile = .043f, RearTile = -.010f;

    static void PlaceStool(Transform stool, Transform seat, float floor, float surface)
    {
        stool.rotation = seat.rotation;
        var bottom = stool.Find("FloorCenter");
        float height = stool.Find("SeatSurface").position.y - bottom.position.y;
        var scale = stool.localScale;
        scale.y *= (surface - floor) / height;
        stool.localScale = scale;
        stool.position += seat.position + Vector3.up * floor - bottom.position;
        if (!stool.GetComponent<RitualFurnitureContact>()) stool.gameObject.AddComponent<RitualFurnitureContact>();
    }

}
