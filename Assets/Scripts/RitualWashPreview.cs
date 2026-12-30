using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR;
using TMPro;

[DefaultExecutionOrder(100)]
public partial class RitualWashPreview : MonoBehaviour
{
    public RitualOpeningPreview opening;
    public RitualGreetingPreview greeting;
    public string Stage { get; private set; }="WaitingForGreeting";
    public string Failure { get; private set; }
    public float GazeSeconds { get; private set; }
    public float PlayerHold { get; private set; }
    public float HostWashSeconds { get; private set; }
    public float HostDrySeconds { get; private set; }
    public float HostHandError { get; private set; }
    public bool PlayerWashed { get; private set; }
    public bool PlayerSkipped { get; private set; }
    public int ReminderCount { get; private set; }
    public int CompletionCount { get; private set; }
    public Transform GazeTarget { get; private set; }
    public Transform LeftGoal { get; private set; }
    public Transform RightGoal { get; private set; }
#if UNITY_EDITOR
    [System.NonSerialized] public bool editorHandInput;
#endif
    PlayerController player;
    FemaleHandTrackingPreview hands;
    UniversalIKController maleIK;
    Transform hostL, hostR, cloth, drape, elbow, wrist, guestHands;
    Vector3 wipePoint;
    bool maleMode, ownsBasin, hostHands, drying, towelReady;
    float idle, signalTime;
    public bool ReturnedToSeat { get; private set; }
    public int ClickCount { get; private set; }
    public bool AttentionObserved { get; private set; }
    public string SkipSource { get; private set; } = "None";
    readonly RitualAttentionState exchange = new RitualAttentionState();

    void SetStage(string stage)
    {
        ClearHelp();
        advanced=false;
        Stage=stage;
        Debug.Log("[WashPreview] "+stage,this);
    }

    void Block(string s)
    {
        Failure = s;
        StopContactAudio();
        SetStage("Blocked");
        ReleaseOffer();
        if (ownsBasin)
        {
            opening.SetBasinCarried(false);
            ownsBasin = false;
        }
        if (opening && opening.female)
        {
            var agent = opening.female.GetComponent<NavMeshAgent>();
            if (agent && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }
            Bool("Walk", false);
        }
        Debug.LogError("[WashPreview] " + s, this);
    }
    IEnumerator Start()
    {
        if (!opening || !opening.Space) yield break;
        player = opening.Space.player;
        if (!player || !greeting) { Block("Missing player or greeting"); yield break; }
        maleMode = RitualSession.SelectedGender == Gender.Male;
        hands = player.playerAnimator.GetComponent<FemaleHandTrackingPreview>();
        maleIK = opening.maleVisible.GetComponent<UniversalIKController>();
        hostL=Target("HostWashLeft");
        hostR=Target("HostWashRight");
        LeftGoal=Target("PlayerWashLeft");
        RightGoal=Target("PlayerWashRight");
        guestHands=Target("GuestHandsFocus");
        cloth=opening.Space.Props.towel;
        if (!cloth || !hands || !maleIK) { Block("Missing towel, hand tracking or host IK"); yield break; }
        washingAudio = CreateContactLoop("BasinHandWash", opening.Space.Props.basin);
        var prefab = Resources.Load<GameObject>("Interaction/ForearmTowel");
        if (!prefab) { Block("Missing forearm towel"); yield break; }
        elbow = opening.femaleVisible.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        wrist = opening.femaleVisible.GetBoneTransform(HumanBodyBones.LeftHand);
        drape = Instantiate(prefab).transform;
        drape.SetParent(elbow,true);
        drape.gameObject.SetActive(false);
        cloth.gameObject.SetActive(false);
        dryingAudio = CreateContactLoop("TowelHandDry", drape);
        while (greeting.Stage!="Complete")
        {
            if (greeting.Failure!=null) { Block("Greeting failed"); yield break; }
            yield return null;
        }
        GazeTarget=(maleMode ? opening.maleVisible : opening.femaleVisible).GetBoneTransform(HumanBodyBones.Head);
        var click = Resources.Load<AudioClip>("FirstGreeting/Albatross_AttentionClick");
        if (!GazeTarget || !click || !washingAudio || !dryingAudio)
        { Block("Missing exchange target or wash audio"); yield break; }
        SetStage("Conversation2");
        while (exchange.Elapsed < (AttentionObserved ? 2.4f : 3f)) yield return null;
        SetStage("WashSignal");
        signalTime=Time.time;
        yield return new WaitForSeconds(.45f);
        var voice=RitualEatingAudio.Source(opening.Space.maleRig.Mouth,"WashClick",true);
        voice.PlayOneShot(click,.46f);
        ClickCount++;
        yield return new WaitForSeconds(1.35f);

        SetStage("CollectBasin");
        Seat(opening.female,false);
        yield return AwaitHostPosture(false);
        if (Failure!=null) yield break;
        yield return Move(opening.BasinTablePosition);
        if (Failure != null) yield break;
        yield return opening.TransferBasin(true);
        if (!opening.BasinPickupSucceeded)
        {
            Block("Female host could not grip the basin at the table");
            yield break;
        }
        ownsBasin = true;
        UpdateDrape();
        var hostPoint = opening.male.position + opening.male.forward * .38f;
        yield return Move(opening.Space.HostServicePoint);
        if (Failure!=null) yield break;
        yield return Face(hostPoint);
        yield return Demonstrate();
        if (Failure!=null) yield break;
        if (maleMode)
        {
            SetStage("PlayerApproach");
            var p=RitualArrivalPlacement.SeatPosition(player);
            var dir=Vector3.ProjectOnPlane((opening.maleSeat.position+opening.femaleSeat.position)*.5f-p,Vector3.up).normalized;
            yield return Move(opening.Space.ServePlayer.position);
            if (Failure!=null) yield break;
            yield return Face(p+dir*.40f);
            yield return PlayerWashAndDry();
        }
        else
        {
            // Observation is the authored route, not a refusal.
            PlayerSkipped=true;
            Debug.Log("[WashPreview] Female observer, no invitation");
        }
        SetStage("ReturnBasin");
        yield return Move(opening.BasinTablePosition);
        if (Failure!=null) yield break;
        yield return opening.TransferBasin(false);
        ownsBasin = false;
        drape.gameObject.SetActive(false);
        if (!opening.Space.Props.BasinDocked) { Block("Basin not docked after washing"); yield break; }

        SetStage("ReturnSeat");
        yield return Move(opening.femaleSeat.position);
        if (Failure != null) yield break;
        yield return RitualHostMotion.TurnTowards(opening.female, opening.femaleSeat.forward);
        // TurnTowards can play a walking step. Finish that motion before sitting down.
        yield return AwaitHostPosture(false);
        if (Failure != null) yield break;
        SetStage("Reseat");
        Seat(opening.female, true);
        RitualFloorSeat.Begin(opening.femaleVisible);
        yield return AwaitHostPosture(true);
        if (Failure != null) yield break;

        SetStage("SeatedPause");
        yield return new WaitForSeconds(1.2f);
        if (!opening.maleVisible.GetBool("Sit") || !opening.femaleVisible.GetBool("SitDown"))
        {
            Block("Hosts left their seats before the wash handoff");
            yield break;
        }
        ReturnedToSeat=true;
        CompletionCount++;
        SetStage("Complete");

    }

    // Wait for the settled pose, not just the animation parameter.
    // Host_R2 passes through CrossSeat_Up/Down and two transition blends.
    IEnumerator AwaitHostPosture(bool seated)
    {
        Animator body = opening.femaleVisible;
        int target = Animator.StringToHash(seated ? "SitDown" : "idle");
        float until = Time.time + 4f;
        yield return null;
        while (body && body.isActiveAndEnabled && Time.time < until)
        {
            if (!body.IsInTransition(0) && body.GetCurrentAnimatorStateInfo(0).shortNameHash == target)
                yield break;
            yield return null;
        }
        Block(seated ? "Female host did not settle on the floor" : "Female host did not return to standing idle");
    }

    public Transform FocusFor(bool male)
    {
        var space=opening.Space;
        switch (Stage)
        {
            case "Conversation2":
                return male==maleMode ? player.controlledCamera : null;
            case "WashSignal":
                float t=Time.time-signalTime;
                if (male) return t<1.38f ? space.femaleRig.GazeOrigin : space.Props.WashCenter;
                return t<.50f ? player.controlledCamera : t<1.08f ? space.maleRig.GazeOrigin : space.Props.WashCenter;
            case "CollectBasin":
            case "HostWashing": return space.Props.WashCenter;
            case "HostDrying": return towelReady ? cloth : drape;
            case "PlayerApproach": return male ? space.Props.WashCenter : player.controlledCamera;
            case "PlayerWashing":
            case "PlayerDrying":
                if (!male && idle>=5 && idle<6.65f)
                    return idle<5.85f ? player.controlledCamera : guestHands;
                return drying ? (towelReady ? cloth : drape) : space.Props.WashCenter;
            case "ReturnBasin": return space.Props.BasinDock;
            default: return null;
        }
    }

    IEnumerator PlayerWashAndDry()
    {
        gesture.Reset();
        BeginWaterContact();
        SetStage("PlayerWashing");
        while (!gesture.Washed && !PlayerSkipped) yield return null;
        gesture.Pause();
        if (!PlayerSkipped)
        {
            SetStage("PlayerDrying");
            // Leave time to lift wet palms over the lip before moving the bowl.
            yield return new WaitForSeconds(.65f);
            if (!PlayerSkipped) yield return PresentTowel();
            while (!gesture.Dried && !PlayerSkipped) yield return null;
            PlayerWashed=gesture.Dried && !PlayerSkipped;
        }
        SetStage("Withdraw");
        EndWaterContact();
        gesture.Pause();
        if (drying) yield return StowTowel();
        else yield return new WaitForSeconds(.35f);
    }

    IEnumerator Move(Vector3 p) =>
        RitualNavigationClearance.MoveSafe(opening, opening.female, p, Block, () => Failure != null);
    IEnumerator Face(Vector3 p) => RitualHostMotion.TurnTowards(opening.female, p - opening.female.position);
    void Bool(string name,bool v){foreach(var a in opening.female.GetComponentsInChildren<Animator>(true))foreach(var p in a.parameters)if(p.name==name&&p.type==AnimatorControllerParameterType.Bool){a.SetBool(name,v);break;}}
    void Seat(Transform host,bool sit){Bool("SitDown",sit);if(!sit){Bool("DunXia",false);Bool("Sit",false);}RitualNavigationClearance.SetSeatedPriority(host,sit);}
    Vector3 BasinCenter() => opening.Space.Props.WashCenter.position;

    Quaternion serveRotation;
    IEnumerator PresentTowel()
    {
        drying=true;
        serveRotation=opening.female.rotation;
        // First make room for the guest to lift their hands, then turn the left forearm forward.
        yield return RitualTableTransfer.Blend(.45f, weight => opening.TowelOffer=weight);
        yield return RitualTableTransfer.Blend(.58f, weight =>
            opening.female.rotation=Quaternion.AngleAxis(30f*weight, Vector3.up)*serveRotation);
        towelReady=true;
    }

    IEnumerator StowTowel()
    {
        towelReady=false;
        yield return RitualTableTransfer.Blend(.56f, weight =>
            opening.female.rotation=Quaternion.AngleAxis(30f*(1-weight),Vector3.up)*serveRotation);
        yield return RitualTableTransfer.Blend(.42f, weight => opening.TowelOffer=1f-weight);
        drying=false;
    }

    void ReleaseOffer()
    {
        EndWaterContact();
        if (hostHands) Release(maleIK);
        hostHands=false;
        if (opening && (ownsBasin || drying))
        {
            opening.TowelOffer=opening.BasinAdvance=0;
            if (drying && opening.female) opening.female.rotation=serveRotation;
        }
        drying=towelReady=false;
        if (drape) drape.gameObject.SetActive(false);
    }

    Transform Target(string name){var t=new GameObject(name).transform;t.SetParent(transform,false);return t;}
    static void Release(UniversalIKController c){if(c){c.SetHandTarget(true,null,false,0);c.SetHandTarget(false,null,false,0);}}

    void OnDisable()
    {
        ReleaseOffer();
        StopContactAudio();
        if (ui) ui.gameObject.SetActive(false);
    }
}
