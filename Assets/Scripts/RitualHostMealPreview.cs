using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

[DefaultExecutionOrder(120)]
public partial class RitualHostMealPreview : MonoBehaviour
{
    public RitualOpeningPreview opening;
    public RitualFirstBowPreview firstRitual;
    [HideInInspector] public GameObject tableFood;
    public AudioClip responseClip, femaleResponseClip;
    public RitualMealResponse response;
    public UnityEvent readyForParticipant = new UnityEvent();
    [SerializeField] Vector3 playerMouthOffset = new Vector3(0,-.09f,.035f);
    [SerializeField] float lipClearance = .02f;
    public Vector3 ParticipantMouthTarget => EstimateMouth(player.controlledCamera.position,
        player.controlledCamera.rotation,playerMouthOffset,lipClearance);
    public static Vector3 EstimateMouth(Vector3 head,Quaternion rotation,Vector3 offset,float clearance)
        => head + rotation * (offset + Vector3.forward * clearance);
    public Vector3 FoodCenter => pick ? pick.position : Vector3.zero;
    public bool FoodHeld => carrying;
    public bool participantTarget { get; private set; }
    public int PlayerResponses { get; private set; }
    public string Stage { get; private set; } = "WaitingForFirstRitual";
    public string Failure { get; private set; }
    public int CompletionCount { get; private set; }
    public int ResponsePlayCount { get; private set; }
    public int FemaleResponsePlayCount { get; private set; }
    public double ResponseStartedDsp { get; private set; }
    public double ResponseEndedDsp { get; private set; }
    public double RetractionStartedDsp { get; private set; }
    public AudioSource Voice { get; private set; }
    public AudioSource FemaleVoice { get; private set; }
    public float HandError { get; private set; }
    public int CrunchCount => eating ? eating.CrunchCount : 0;
    public int NutCount { get; private set; }
    public bool UsedLeftHand { get; private set; }
    public bool ResponsesEnabled => eating && eating.playHostResponses;
    public Transform Focus => nut != null && nut.Piece && nut.Piece.gameObject.activeInHierarchy ? nut.Piece : pick;

    PlayerController player;
    RitualPropSet props;
    RitualNutInteraction nut;
    RitualEatingAudio eating;
    Animator hostess;
    UniversalIKController ik;
    Transform look, previousLook;
    bool previousHeadIK;
    Transform actor, bowl, pick, leftHandle, rightHandle, leftGoal, rightGoal;
    Vector3 leftStart, rightStart, offerPosition;
    float lift, lean, reach, presentation, oldSmooth, previousBodyWeight;
    bool reaching, carrying, ownsHands;
    void SetStage(string value) { Stage=value; Debug.Log("[HostMealPreview] "+value,this); }
    void Block(string reason)
    {
        if (Failure != null) return;
        Failure = reason;
        SetStage("Blocked");
        Cleanup();
        Debug.LogError("[HostMealPreview] " + reason,this);
    }

    IEnumerator Start()
    {
        if (!opening || !opening.Space || !response || !firstRitual) { Block("Missing meal bindings"); yield break; }
        while (firstRitual.Stage != "Complete")
        {
            if (firstRitual.Failure != null) { Block("First ritual failed"); yield break; }
            yield return null;
        }
        player = opening.Space.player;
        props = opening.Space.Props;
        eating = opening.Space.Eating;
        actor = opening.female;
        hostess = opening.femaleVisible;
        ik = hostess.GetComponent<UniversalIKController>();
        bowl = props.bowl;
        pick = props.NutPick;
        leftHandle = bowl.Find("GripLeft");
        rightHandle = bowl.Find("GripRight");
        leftGoal = Target("MealLeftGrip");
        rightGoal = Target("MealRightGrip");
        Voice = RitualEatingAudio.Source(opening.Space.maleRig.Mouth,"HostMealResponse",true);
        Voice.clip = responseClip;
        FemaleVoice = RitualEatingAudio.Source(opening.Space.femaleRig.Mouth,"HostessMealResponse",true);
        FemaleVoice.clip = femaleResponseClip;
        nut = new RitualNutInteraction(props);
        response.Cancel();
        SetStage("CollectFood");
        if (RitualHostMotion.BeginStanding(actor)) yield return new WaitForSeconds(1.2f);
        yield return PickUpMeal();
        if (Failure != null) yield break;

        yield return Move(opening.Space.Anchor("ServeHost").position);
        if (Failure != null) yield break;
        yield return Face(opening.male.position);
        yield return Demonstrate(false);
        if (Failure != null) yield break;
        SetStage("ReadyForParticipant");
        readyForParticipant.Invoke();
        yield return null;
        if (RitualSession.SelectedGender == Gender.Woman)
        {
            SetStage("HostessReturnToSeat");
            yield return Move(opening.femaleSeat.position);
            if (Failure != null) yield break;
            yield return Face(RitualArrivalPlacement.SeatPosition(player));
            Bool("SitDown",true);
            yield return new WaitForSeconds(1.2f);
            yield return Demonstrate(true);
            if (Failure != null) yield break;
            Bool("SitDown",false);
            yield return new WaitForSeconds(1.2f);
        }
        SetStage("PlayerApproach");
        yield return Move(opening.Space.ServePlayer.position);
        if (Failure != null) yield break;
        yield return Face(RitualArrivalPlacement.SeatPosition(player));
        participantTarget = true;
        yield return OfferPiece();
        if (Failure != null) yield break;
        participantTarget = false;
        SetStage("ReturnFood");
        yield return PutDownMeal();
        if (Failure != null) yield break;
        Cleanup();
        yield return Move(opening.femaleSeat.position);
        if (Failure != null) yield break;
        yield return Face(RitualArrivalPlacement.SeatPosition(player));
        Bool("SitDown",true);
        yield return new WaitForSeconds(1f);
        CompletionCount++;
        SetStage("Complete");
    }

    IEnumerator PickUpMeal()
    {
        Vector3? last = null;
        oldSmooth = ik.ikSmoothDuration;
        ownsHands = true;
        previousLook = ik.headTarget;
        previousHeadIK = ik.enableHeadIK;
        // The procedural lean owns the torso while MealLook drives head IK.
        previousBodyWeight = ik.lookAtBodyWeight;
        ik.lookAtBodyWeight = 0f;
        look = Target("MealLook");
        look.position = pick.position;
        ik.SetHeadTarget(look);
        ik.SetSmoothDuration(.09f);
        for (int attempt=0;attempt<2;attempt++)
        {
            if (!RitualTableTransfer.TryPositionNear(opening,bowl.position,last,out var stand)) break;
            yield return Move(stand);
            if (Failure != null) yield break;
            last = actor.position;
            yield return Face(bowl.position);
            SetStage("ReachForFood");
            leftStart = RitualPropGrip.Center(hostess,true);
            rightStart = RitualPropGrip.Center(hostess,false);
            reaching = true;
            HandError = float.PositiveInfinity;
            yield return RitualTableTransfer.Blend(.85f,w => { lean=w; reach=w; });
            // Require a sample at full extension. A small initial error during the reach is not a grip.
            yield return null;
            yield return RitualTableTransfer.WaitForGrip(() => HandError,.085f);
            var leftDelta = RitualPropGrip.Center(hostess,true)-leftHandle.position;
            var rightDelta = RitualPropGrip.Center(hostess,false)-rightHandle.position;
            Debug.Log($"[Meal] Reach {attempt+1} palm minus grip (m) L={leftDelta:F3} R={rightDelta:F3} max={HandError:F3}",this);
            if (HandError <= .085f)
            {
                reaching = false;
                carrying = true;
                bowl.SetParent(props.transform,true);
                SetStage("LiftFood");
                yield return RitualTableTransfer.Blend(.85f,w => { lift=w; lean=1-w; });
                yield break;
            }
            Debug.LogWarning($"[Meal] Grip error {HandError:F3}m from {actor.position} at {bowl.position}",this);
            SetStage("RepositionForFood");
            reaching = false;
            ReleaseHands();
            yield return RitualTableTransfer.Blend(.4f,w => lean=1-w);
        }
        Block($"No reachable bowl grip at ledge, last error {HandError:F3}m");
    }

    IEnumerator PutDownMeal()
    {
        var slot = props.BowlSlot;
        yield return Move(RitualTableTransfer.PositionNear(opening,slot.position));
        if (Failure != null) yield break;
        yield return Face(slot.position);
        SetStage("LowerFood");
        yield return RitualTableTransfer.Blend(.85f,w => { lift=1-w; lean=w; });
        carrying = false;
        RitualPropSet.Dock(bowl,slot);
        ReleaseHands();
        yield return RitualTableTransfer.Blend(.4f,w => lean=1-w);
    }

    void LateUpdate()
    {
        if (!ownsHands) return;
        var attention = participantTarget ? player.controlledCamera :
            demonstrating && !selfFeeding && toMouth>.25f ? opening.Space.maleRig.Mouth : pick;
        look.position = Vector3.Lerp(look.position,attention.position,1f-Mathf.Exp(-Time.deltaTime*6f));
        var bend = new RitualTableTransfer.Lean(opening,lean,servingHost: demonstrating && !selfFeeding);
        if (!carrying && !reaching) return;
        if (carrying)
        {
            var slot = props.BowlSlot;
            var hips = hostess.GetBoneTransform(HumanBodyBones.Hips);
            var center = hips.position + actor.forward*.32f + Vector3.up*.14f;
            center = Vector3.Lerp(center,offerPosition,presentation);
            bowl.SetPositionAndRotation(RitualTableTransfer.ClearTable(slot.position,center,lift),
                Quaternion.Slerp(slot.rotation,actor.rotation,lift));
        }
        var left = leftHandle.position;
        var right = rightHandle.position;
        if (reaching)
        {
            left = Vector3.Lerp(leftStart,left,reach);
            right = Vector3.Lerp(rightStart,right,reach);
        }
        if (demonstrating) right = DemonstrationGrip(right);
        RitualTableTransfer.SetPalm(hostess,ik,leftGoal,true,left,bend);
        RitualTableTransfer.SetPalm(hostess,ik,rightGoal,false,right,bend);
        HandError = Mathf.Max(Vector3.Distance(RitualPropGrip.Center(hostess,true),left),
            Vector3.Distance(RitualPropGrip.Center(hostess,false),right));
    }

    void ReleaseHands()
    {
        if (ik.leftHandTarget == leftGoal) ik.SetHandTarget(true,null,false,0);
        if (ik.rightHandTarget == rightGoal) ik.SetHandTarget(false,null,false,0);
    }

    void Cleanup()
    {
        if (nut != null) { nut.Dispose(); nut=null; }
        if (carrying && props && bowl) RitualPropSet.Dock(bowl,props.BowlSlot);
        carrying = reaching = demonstrating = participantTarget = false;
        if (!ownsHands) return;
        ownsHands = false;
        if (ik) ik.lookAtBodyWeight = previousBodyWeight;
        if (ik && ik.headTarget==look) ik.SetHeadTarget(previousLook,previousHeadIK);
        if (ik) { ReleaseHands(); ik.SetSmoothDuration(oldSmooth); }
        if (Voice) Voice.Stop();
        if (FemaleVoice) FemaleVoice.Stop();
        if (eating) eating.StopEating();
        if (response) response.Cancel();
    }
    void OnDisable() { StopAllCoroutines(); Cleanup(); }
    Transform Target(string n){var t=new GameObject(n).transform;t.SetParent(transform,false);return t;}
    IEnumerator Face(Vector3 p) => RitualHostMotion.TurnTowards(opening.female, p - opening.female.position);
    void Bool(string name,bool v){foreach(var a in opening.female.GetComponentsInChildren<Animator>(true))foreach(var p in a.parameters)if(p.name==name&&p.type==AnimatorControllerParameterType.Bool){a.SetBool(name,v);break;}}
    IEnumerator Move(Vector3 target)
    {
        var agent = actor.GetComponent<NavMeshAgent>();
        var filter = new NavMeshQueryFilter {agentTypeID=agent.agentTypeID,areaMask=agent.areaMask};
        var path = new NavMeshPath();
        if (!agent.isOnNavMesh || !NavMesh.SamplePosition(target,out var hit,.3f,filter) ||
            !NavMesh.CalculatePath(actor.position,hit.position,filter,path) ||
            path.status!=NavMeshPathStatus.PathComplete || !agent.SetPath(path))
        { Block("No meal route to " + target); yield break; }
        agent.isStopped=false;
        Bool("Walk",true);
        try
        {
            float deadline=Time.time+25f;
            while (agent.pathPending || agent.remainingDistance>.08f)
            {
                if (Time.time>deadline) { Block("Meal movement timed out"); yield break; }
                yield return null;
            }
        }
        finally
        {
            if (agent && agent.isOnNavMesh) { agent.isStopped=true; agent.ResetPath(); }
            Bool("Walk",false);
        }
    }
}
