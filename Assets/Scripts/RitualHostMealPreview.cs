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
    public bool ClickPlayed { get; private set; }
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
        // The man's attention click precedes the serving order, separately from
        // the chewing / MMM pair. Never open the participant's gate here.
        var click = Resources.Load<AudioClip>("FirstGreeting/Albatross_AttentionClick");
        if (!click || (ResponsesEnabled && (!responseClip ||
            (RitualSession.SelectedGender == Gender.Woman && !femaleResponseClip))))
        { Block("Missing meal voice binding"); yield break; }
        SetStage("MealClick");
        Voice.PlayOneShot(click,.46f);
        ClickPlayed = true;
        yield return new WaitForSeconds(.45f);
        while (Voice.isPlaying) yield return null;
        SetStage("CollectFood");
        if (RitualHostMotion.BeginStanding(actor)) yield return new WaitForSeconds(1.2f);
        yield return PickUpMeal();
        if (Failure != null) yield break;

        yield return RitualNavigationClearance.MoveSafe(opening, opening.female, opening.Space.HostServicePoint,
            Block, () => Failure != null, serviceFocus: opening.male.position);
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
        yield return RitualNavigationClearance.MoveSafe(opening, opening.female, opening.Space.ServePlayer.position, Block, () => Failure != null, sampleRadius: .30f, serviceFocus: RitualArrivalPlacement.SeatPosition(player));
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
        CompletionCount++;
        SetStage("Complete");
        Debug.Log($"[Meal63] role={RitualSession.SelectedGender} click={ClickPlayed} nuts={NutCount} " +
            $"crunch={CrunchCount} host={ResponsePlayCount} hostess={FemaleResponsePlayCount} " +
            $"reoffers={ReofferCount} skip={SkipSource ?? "None"} method={response.Method} device={response.MicrophoneStatus}", this);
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

    // Keep the vessel ahead of the chest as the squat folds the torso.
    // Arms stay outside the knees and the guest has the whole rim free.
    RitualPoseLimb leftSupport, rightSupport;
    float supportWeight;
    bool supportWritten;

    Vector3 SupportedCenter(Vector3 carry)
    {
        Vector3 Bone(HumanBodyBones id) => hostess.GetBoneTransform(id).position;
        var shoulders=(Bone(HumanBodyBones.LeftUpperArm)+Bone(HumanBodyBones.RightUpperArm))*.5f;
        var knee=Mathf.Max(Bone(HumanBodyBones.LeftLowerLeg).y,Bone(HumanBodyBones.RightLowerLeg).y);
        var center=shoulders+actor.forward*.33f-Vector3.up*.25f;
        center=Vector3.Lerp(center,offerPosition,presentation);
        float forward=Vector3.Dot(center-shoulders,actor.forward);
        center+=actor.forward*Mathf.Max(0,.29f-forward);
        center.y=Mathf.Max(center.y,knee+.145f);
        return Vector3.Lerp(carry,center,supportWeight);
    }

    Vector3 SupportBowl(ref RitualPoseLimb arm, bool left)
    {
        var hand=hostess.GetBoneTransform(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);
        var index=hostess.GetBoneTransform(left?HumanBodyBones.LeftIndexProximal:HumanBodyBones.RightIndexProximal);
        var little=hostess.GetBoneTransform(left?HumanBodyBones.LeftLittleProximal:HumanBodyBones.RightLittleProximal);
        var upper=hostess.GetBoneTransform(left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm);
        var lower=hostess.GetBoneTransform(left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm);
        var side=actor.right*(left?-1:1);
        var palm=(index.position+little.position)*.5f-hand.position;
        var normal=Vector3.Cross(index.position-little.position,palm)*(left?1:-1);
        var bind=Quaternion.Inverse(hand.rotation)*Quaternion.LookRotation(palm,normal);
        // Contact the sloped wall on each side. The thumb stays above
        // the fingers and the knuckles clear the 75 mm rim.
        var aim=actor.forward-side*.08f-Vector3.up*.16f;
        var rotation=Quaternion.LookRotation(aim,Vector3.up*.63f-side)*Quaternion.Inverse(bind);
        var grip=bowl.position+side*.081f-actor.forward*.012f+Vector3.up*.024f;
        var wrist=grip-rotation*(Quaternion.Inverse(hand.rotation)*palm);
        arm ??= new RitualPoseLimb(upper,lower,hand,side);
        arm.Pole=side*.82f+actor.forward*.26f-Vector3.up*.78f;
        arm.Capture();
        arm.Reach(wrist,rotation,supportWeight);
        WrapBowl(left);
        return grip;
    }

    readonly Quaternion[] savedDigits=new Quaternion[30];
    readonly Transform[] digits=new Transform[30];

    // Outer radii sampled from CeremonialNutBowl, in metres above BaseContact.
    static float WallRadius(float y)
    {
        if(y<.025f) return Mathf.Lerp(.035f,.064f,y/.025f);
        if(y<.040f) return Mathf.Lerp(.064f,.071f,(y-.025f)/.015f);
        return Mathf.Lerp(.071f,.075f,(y-.040f)/.020f);
    }

    void WrapBowl(bool left)
    {
        var first=left?HumanBodyBones.LeftThumbProximal:HumanBodyBones.RightThumbProximal;
        for(int i=0;i<15;i++)
        {
            int k=left?i:i+15;
            var joint=digits[k]=hostess.GetBoneTransform(first+i);
            if(!joint) continue;
            savedDigits[k]=joint.localRotation;
            if(joint.childCount==0) continue;
            var bone=joint.GetChild(0).position-joint.position;
            var local=joint.position-bowl.position;
            var radial=Vector3.ProjectOnPlane(local,Vector3.up);
            bool thumb=i<3;
            // Each finger follows its own ring on the sloped wall, with
            // the thumb opposing the fingers on the server's side.
            float y=thumb ? Mathf.Lerp(local.y,.057f,.52f) :
                Mathf.Lerp(local.y,.049f-.014f*(i/3-1),.6f);
            float radius=WallRadius(y)+(thumb?.012f:.0105f);
            float chord=Mathf.Sqrt(Mathf.Max(0,bone.sqrMagnitude-(y-local.y)*(y-local.y)));
            float arc=2*Mathf.Asin(Mathf.Clamp01(chord/(2*radius)))*Mathf.Rad2Deg;
            var next=Quaternion.AngleAxis(arc*(left?1:-1)*(thumb?-1:1),Vector3.up)*radial.normalized*radius;
            var goal=next+Vector3.up*y-local;
            joint.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(bone,goal),supportWeight)*joint.rotation;
        }
    }

    void RestoreBowlPose()
    {
        if (!supportWritten) return;
        supportWritten = false;
        if (!hostess) return;
        leftSupport.Restore();
        rightSupport.Restore();
        for(int i=0;i<digits.Length;i++)
            if(digits[i]) digits[i].localRotation=savedDigits[i];
    }

    void LateUpdate()
    {
        if (!ownsHands) return;
        var attention = participantTarget ? (Stage == "AwaitFoodReceive" ? Focus : player.controlledCamera) :
            demonstrating && !selfFeeding && toMouth>.25f ? opening.Space.maleRig.Mouth : Focus;
        look.position = Vector3.Lerp(look.position,attention.position,1f-Mathf.Exp(-Time.deltaTime*6f));
        var bend = new RitualTableTransfer.Lean(opening,lean,servingHost: demonstrating && !selfFeeding);
        if (!carrying && !reaching) return;
        if (carrying)
        {
            var slot = props.BowlSlot;
            var hips = hostess.GetBoneTransform(HumanBodyBones.Hips);
            var center = hips.position + actor.forward*.32f + Vector3.up*.14f;
            if (participantTarget) center=SupportedCenter(center);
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
        if (participantTarget && supportWeight > 0f)
        {
            left=SupportBowl(ref leftSupport,true);
            right=SupportBowl(ref rightSupport,false);
            supportWritten = true;
        }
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
        RestoreBowlPose();
        supportWeight=0f;
        if (nut != null) { nut.Dispose(); nut=null; }
        if (carrying && props && bowl) RitualPropSet.Dock(bowl,props.BowlSlot);
        carrying = reaching = demonstrating = participantTarget = false;
        if (Voice) Voice.Stop();
        if (FemaleVoice) FemaleVoice.Stop();
        if (eating) eating.StopEating();
        if (response) response.Cancel();
        if (!ownsHands) return;
        ownsHands = false;
        if (ik) ik.lookAtBodyWeight = previousBodyWeight;
        if (ik && ik.headTarget==look) ik.SetHeadTarget(previousLook,previousHeadIK);
        if (ik) { ReleaseHands(); ik.SetSmoothDuration(oldSmooth); }
    }
    void OnDisable() { StopAllCoroutines(); Cleanup(); }
    Transform Target(string n){var t=new GameObject(n).transform;t.SetParent(transform,false);return t;}
    IEnumerator Face(Vector3 p) => RitualHostMotion.TurnTowards(opening.female, p - opening.female.position);
    void Bool(string name,bool v){foreach(var a in opening.female.GetComponentsInChildren<Animator>(true))foreach(var p in a.parameters)if(p.name==name&&p.type==AnimatorControllerParameterType.Bool){a.SetBool(name,v);break;}}
    IEnumerator Move(Vector3 target) =>
        RitualNavigationClearance.MoveSafe(opening, actor, target, Block, () => Failure != null, sampleRadius: 0.30f);
}
