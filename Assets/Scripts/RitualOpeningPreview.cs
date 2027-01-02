using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

// Attached only to the opening-flow diagnostic copy.
public class RitualOpeningPreview : MonoBehaviour
{
    public RitualSpaceBindings Space { get; internal set; }
    public Transform male, female, maleSeat, femaleSeat, tableApproach, maleEntrance, femaleEntrance;
    public Animator maleVisible, femaleVisible;
    public GameObject carriedBasin, tableBasin, playerChair;
    public AudioClip reminderClip;
    public UnityEvent greetingReady = new UnityEvent();
    public string Stage { get; private set; } = "Preparing";
    public float GazeSeconds { get; private set; }
    public int ReminderCount => 0;
    public bool EntryGlanceShown { get; private set; }
    public bool FirstAttentionObserved { get; private set; }
    public float FirstExchangeSeconds { get; private set; }
    public Transform GazeTarget { get; private set; }
    public bool MaleSeated { get; private set; }
    public bool FemaleSeated { get; private set; }
    public string Failure { get; private set; }
    private PlayerController player;
    private bool isMale, carry, reachingForBasin;
    private float basinCarryWeight = 1f, basinLean, basinReach, basinGripError;
    private Vector3 basinLeftStart, basinRightStart;
    private Vector3 BasinTableCenter => Space.Props.BasinDock.position;
    // Keep the turning legs outside the projecting stone step. The dock
    // stays fixed. Use the same clearance when collecting and replacing the basin.
    public Vector3 BasinTablePosition
    {
        get
        {
            var stand = RitualTableTransfer.PositionNear(this, BasinTableCenter);
            var towardGuest = Space.Anchor("PlayerMaleSeat").position - Space.NavigationCollider.transform.position;
            return stand + Vector3.ProjectOnPlane(towardGuest,Vector3.up).normalized * .275f;
        }
    }
    public bool BasinPickupSucceeded { get; private set; }
    // Each silent exchange keeps its own attention state.
    private readonly RitualAttentionState firstAttention = new RitualAttentionState();
    private const float NoticeSeconds = .45f, AttendedExchange = 2.4f, QuietExchange = 3f;
    private Transform previousHeadTarget;
    private bool previousHeadEnabled;
    private Transform lookTarget, carryLeft, carryRight;
    private UniversalIKController femaleIK, hostIK;
    private bool Alive => string.IsNullOrEmpty(Failure);
    private void Fail(string message) { Failure=message; Stage="Blocked"; Debug.LogError("[OpeningPreview] "+message,this); }
    private void SetStage(string stage) { Stage=stage; Debug.Log("[OpeningPreview] "+stage,this); }
    private readonly List<Renderer> hiddenHostRenderers = new List<Renderer>();

    private void Awake()
    {
        if (!Space) { Fail("Missing or invalid RitualArea bindings"); return; }
        if (gameObject.scene.name == "OpeningRitualPreview" && !GetComponent<RitualSkyTime>())
            gameObject.AddComponent<RitualSkyTime>();
        HideHostUntilPlaced(male);
        HideHostUntilPlaced(female);
    }

    private void HideHostUntilPlaced(Transform host)
    {
        if (!host) return;
        foreach (var renderer in host.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.forceRenderingOff) continue;
            renderer.forceRenderingOff = true;
            hiddenHostRenderers.Add(renderer);
        }
    }

    private IEnumerator Start()
    {
        if (!Alive) yield break;
        var arrival = GetComponent<RitualArrivalPlacement>();
        isMale = RitualSession.SelectedGender == Gender.Male;
        if (arrival)
        {
            while (isMale ? !arrival.StandingPlacementReady : !arrival.Ready)
            {
                if (arrival.Failure != null) { Fail(arrival.Failure); yield break; }
                yield return null;
            }
        }
        player=Space.player;
        if(!player || !RitualSession.HasSelection) { Fail("Choose a role through the test courtyard first."); yield break; }
        if (maleVisible.TryGetComponent<B37SeatedWardrobe>(out var man))
            man.SetSupport(Space.HostStool.Find("SeatSurface"), .120f);
        if (femaleVisible.TryGetComponent<B37SeatedWardrobe>(out var woman))
        {
            // The approved folded pose has a 174 mm hip height. Leave 1 mm for skinning.
            woman.SetSupport(femaleSeat, RitualSpaceBindings.FrontTile + .175f);
            if (femaleVisible.TryGetComponent<B37SeatVisual>(out var visual)) visual.BindFloor(this);
        }
        if (!arrival) RitualGuestFeet.Bind(player.playerAnimator, RitualArrivalPlacement.Seat(player));
        var seatedHands=maleVisible.GetComponent<RitualSeatedHostHands>();if(!seatedHands)seatedHands=maleVisible.gameObject.AddComponent<RitualSeatedHostHands>();seatedHands.Configure(maleVisible);
        var femaleSeatedHands=femaleVisible.GetComponent<RitualSeatedHostHands>();if(!femaleSeatedHands)femaleSeatedHands=femaleVisible.gameObject.AddComponent<RitualSeatedHostHands>();femaleSeatedHands.Configure(femaleVisible, true);
        if(playerChair) playerChair.SetActive(true);
        player.locomotionLock.SetMovementLocked(true);
        if (!arrival)
        {
            if (isMale) player.poseController.ApplyPose(PlayerPoseController.PlayerPose.Sit);
            else RitualArrivalPlacement.ApplyFloorSeat(player);
        }
        foreach(var host in new[]{male,female})
        {
            var nav=host.GetComponent<NPCNavController>(); if(nav)nav.enabled=false;
            var agent=host.GetComponent<NavMeshAgent>();agent.enabled=false;
            foreach(var a in host.GetComponentsInChildren<Animator>(true)) { a.applyRootMotion=false; Bool(a,"Walk",false);Bool(a,"Sit",false);Bool(a,"SitDown",false); }
        }
        RitualContactShadows.Bind(this);
        RitualNavigationClearance.Prepare(this);yield return new WaitForSeconds(.3f);
        if(!Place(male,maleEntrance.position)||!Place(female,femaleEntrance.position))yield break;
        femaleIK=femaleVisible.GetComponent<UniversalIKController>();
        lookTarget=new GameObject("OpeningHostLookTarget").transform;lookTarget.SetParent(transform,false);
        carryLeft=new GameObject("CarryLeftGrip").transform;carryLeft.SetParent(transform,false);
        carryRight=new GameObject("CarryRightGrip").transform;carryRight.SetParent(transform,false);
        SetBasinCarried(true);
        foreach (var renderer in hiddenHostRenderers)
            if (renderer) renderer.forceRenderingOff = false;
        hiddenHostRenderers.Clear();

        SetStage("Entering");
        StartCoroutine(MaleEntry());
        StartCoroutine(FemaleEntry());
        while(Alive&&(!MaleSeated||!FemaleSeated))yield return null;
        if (!Alive) yield break;
        if (arrival)
        {
            while (!arrival.Ready)
            {
                if (arrival.Failure != null) { Fail(arrival.Failure); yield break; }
                yield return null;
            }
        }
        GazeTarget=(isMale?maleVisible:femaleVisible).GetBoneTransform(HumanBodyBones.Head);
        yield return new WaitForSeconds(1);
        if (!GazeTarget || !BeginLook(isMale ? maleVisible : femaleVisible))
        {
            Fail("Missing visible host head, headset or head IK for first exchange.");
            yield break;
        }
        SetStage("Conversation");
    }
    private bool Place(Transform host,Vector3 position)
    {
        NavMeshHit hit; if(!NavMesh.SamplePosition(position,out hit,.4f,NavMesh.AllAreas)){Fail(host.name+" entrance is outside navigation.");return false;}
        host.position=hit.position;host.rotation=(host == male ? maleEntrance : femaleEntrance).rotation;
        var agent=host.GetComponent<NavMeshAgent>();agent.enabled=true;agent.Warp(hit.position);agent.speed=1.16f;agent.acceleration=3.2f;agent.angularSpeed=210;agent.autoBraking=true;agent.stoppingDistance=.06f;return true;
    }
    private IEnumerator Walk(Transform host, Transform target, Vector3? approach = null, bool allowOwnStool = false)
    {
        yield return RitualNavigationClearance.MoveSafe(
            this,
            host,
            approach ?? target.position,
            Fail,
            () => !Alive,
            allowOwnStool: allowOwnStool);
    }
    private IEnumerator Turn(Transform host) =>
        RitualHostMotion.TurnTowards(host, (host == male ? maleSeat : femaleSeat).forward);
    private IEnumerator ApproachAltar(Transform host)
    {
        var agent=host.GetComponent<NavMeshAgent>();
        var guest=Space.Anchor("PlayerMaleSeat");
        // Follow the same paved lane. Split before the stool so the basin
        // approaches the front of the altar instead of crossing the planter.
        var lane=Space.EntrySplit - guest.right*(host==male ? 2.25f : 2.04f);
        agent.speed=1.58f;
        agent.acceleration=5f;
        agent.angularSpeed=230f;
        try
        {
            yield return Walk(host,tableApproach,lane);
            if (!Alive) yield break;
            agent.speed=1.18f;
            agent.acceleration=2.8f;
            if (host == male)
                yield return Walk(male,maleSeat,maleSeat.position+maleSeat.forward*.44f);
            else
                yield return Walk(female,tableApproach,BasinTablePosition);
        }
        finally
        {
            agent.speed=1.16f;
            agent.acceleration=3.2f;
            agent.angularSpeed=210f;
        }
    }

    private IEnumerator MaleEntry()
    {
        yield return ApproachAltar(male);
        if (!Alive) yield break;
        yield return Turn(male);
        if (!Alive) yield break;
        // Brief acknowledgment while standing at his stool. No sound or response required.
        if (BeginLook(maleVisible))
        {
            EntryGlanceShown = true;
            yield return new WaitForSeconds(.72f);
            var head = maleVisible.GetBoneTransform(HumanBodyBones.Head);
            Vector3 from = lookTarget.position;
            for (float t = 0f; head && t < 1f;)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / .42f);
                lookTarget.position = Vector3.Lerp(from, head.position + male.forward * 1.5f,
                    Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            EndLook();
        }
        foreach (var a in male.GetComponentsInChildren<Animator>(true)) Bool(a, "Sit", true);
        RitualNavigationClearance.SetSeatedPriority(male, true);
        yield return RitualHostMotion.SettleOnStool(male, maleVisible, maleSeat, 2f);
        MaleSeated = true;
        Debug.Log("[OpeningPreview] Male seated");
    }
    private IEnumerator FemaleEntry()
    {
        yield return ApproachAltar(female);
        if (!Alive) yield break;
        yield return TransferBasin(false);
        yield return Walk(female, femaleSeat);
        if (!Alive) yield break;
        yield return Turn(female);
        foreach (var a in female.GetComponentsInChildren<Animator>(true)) Bool(a, "SitDown", true);
        RitualFloorSeat.Begin(femaleVisible);
        RitualNavigationClearance.SetSeatedPriority(female, true);
        yield return new WaitForSeconds(2);
        FemaleSeated = true;
        Debug.Log("[OpeningPreview] Female seated; basin placed");
    }
    private static void Bool(Animator a,string name,bool value){foreach(var p in a.parameters)if(p.name==name&&p.type==AnimatorControllerParameterType.Bool){a.SetBool(name,value);return;}}
    public float TowelOffer;
    public float BasinAdvance;
    public void SetBasinCarried(bool held)
    {
        carry=held;
        if (!held) reachingForBasin = false;
        Space.Props.CarryBasin(held);
        if(!held&&femaleIK){femaleIK.SetHandTarget(true,null,false,0);femaleIK.SetHandTarget(false,null,false,0);}
    }
    public IEnumerator TransferBasin(bool pickUp)
    {
        BasinPickupSucceeded = false;
        if (!carriedBasin || !tableBasin || !femaleIK) yield break;
        yield return RitualHostMotion.TurnTowards(female, BasinTableCenter - female.position);
        if (pickUp)
        {
            basinCarryWeight = basinReach = 0f;
            yield return RitualTableTransfer.Blend(.35f, weight => basinLean = weight);
            basinLeftStart = RitualPropGrip.Center(femaleVisible, true);
            basinRightStart = RitualPropGrip.Center(femaleVisible, false);
            reachingForBasin = true;
            yield return RitualTableTransfer.Blend(.55f, weight => basinReach = weight);
            yield return RitualTableTransfer.WaitForGrip(() => basinGripError, .11f);
            reachingForBasin = false;
            if (basinGripError > .11f)
            {
                SetBasinCarried(false);
                yield return RitualTableTransfer.Blend(.4f, weight => basinLean = 1f - weight);
                basinCarryWeight = 1f;
                yield break;
            }
            BasinPickupSucceeded = true;
            SetBasinCarried(true);
            yield return RitualTableTransfer.Blend(.85f, weight =>
            {
                basinCarryWeight = weight;
                basinLean = 1f - weight;
            });
        }
        else
        {
            yield return RitualTableTransfer.Blend(.85f, weight =>
            {
                basinCarryWeight = 1f - weight;
                basinLean = weight;
            });
            SetBasinCarried(false);
            yield return RitualTableTransfer.Blend(.4f, weight => basinLean = 1f - weight);
            basinCarryWeight = 1f;
        }
    }

    RitualPoseLimb basinArmL, basinArmR;
    bool posedBasinArms;

    void Update()
    {
        if (!posedBasinArms) return;
        basinArmL?.Restore();
        basinArmR?.Restore();
        posedBasinArms = false;
    }

    void SupportRim(bool left, Transform basin, Vector3 grip, ref RitualPoseLimb arm)
    {
        var hand = femaleVisible.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        var index = femaleVisible.GetBoneTransform(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
        var little = femaleVisible.GetBoneTransform(left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);
        if (!hand || !index || !little) return;
        Vector3 outside = basin.right * (left ? -1f : 1f);
        Vector3 fingers = (index.position + little.position)*.5f - hand.position;
        Vector3 normal = Vector3.Cross(index.position-hand.position,little.position-hand.position)*(left?1f:-1f);
        if (normal.sqrMagnitude < 1e-10f) return;
        // Fingers run along the rim, palm faces inward and wrist stays outside the wall.
        Quaternion turn = Quaternion.LookRotation(basin.forward - basin.up*.12f - outside*.09f, -outside)
                        * Quaternion.Inverse(Quaternion.LookRotation(fingers,normal));
        Vector3 wrist = grip + outside*.021f - turn*fingers;
        if (arm == null) arm = new RitualPoseLimb(femaleVisible,
            left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm,
            left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm,
            left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand, Vector3.down);
        arm.Pole = Vector3.down + outside*.55f;
        arm.Capture();
        arm.Reach(wrist,turn*hand.rotation,Mathf.SmoothStep(0f,1f,basinCarryWeight));
        posedBasinArms = true;
    }

    private void PoseBasin()
    {
        var lean = new RitualTableTransfer.Lean(this, basinLean, atBasin:true);
        if (!carry && !reachingForBasin) return;

        var props = Space.Props;
        var dock = props.BasinDock;
        var visual = props.basin;
        var center = female.position + Vector3.up * .885f + female.forward * .38f;
        // Draw the level basin in before the turn. The towel rides the forearm.
        center += female.forward * (BasinAdvance - .11f * TowelOffer) + (Vector3.up*.095f + female.right*.07f)*TowelOffer;
        // Lift the bowl while it passes the lip, then lower to the fixed dock.
        float distance = Vector3.ProjectOnPlane(female.position-dock.position,Vector3.up).magnitude;
        center.y += .105f * Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.98f,.69f,distance));
        var facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(female.forward,Vector3.up));
        // Align both handles to the approaching actor, even when the ledge dock faces across the path.
        var leftGrip = visual.Find("GripLeft");
        var rightGrip = visual.Find("GripRight");
        if (carry)
            visual.SetPositionAndRotation(RitualTableTransfer.ClearTable(dock.position,center,basinCarryWeight),
                Quaternion.Slerp(props.BasinRotation,facing,basinCarryWeight));
        // Lift the fingertips over the stone lip during pickup, with
        // zero added height at either endpoint of the reach.
        var clearance = Vector3.up * (.115f * Mathf.Sin(Mathf.PI * basinReach));
        var left = leftGrip.position;
        var right = rightGrip.position;
        RitualTableTransfer.SetPalm(femaleVisible, femaleIK, carryLeft, true,
            reachingForBasin ? Vector3.Lerp(basinLeftStart, left, basinReach) + clearance : left, lean);
        RitualTableTransfer.SetPalm(femaleVisible, femaleIK, carryRight, false,
                reachingForBasin ? Vector3.Lerp(basinRightStart, right, basinReach) + clearance : right, lean);
        if (carry && basinCarryWeight > 0f)
        {
            SupportRim(true, visual, left, ref basinArmL);
            SupportRim(false, visual, right, ref basinArmR);
        }
        basinGripError = Mathf.Max(Vector3.Distance(RitualPropGrip.Center(femaleVisible, true), left),
            Vector3.Distance(RitualPropGrip.Center(femaleVisible, false), right));
    }

    private bool BeginLook(Animator host)
    {
        if (!host || !player.controlledCamera || !host.TryGetComponent(out hostIK)) return false;
        previousHeadTarget = hostIK.headTarget;
        previousHeadEnabled = hostIK.enableHeadIK;
        lookTarget.position = player.controlledCamera.position;
        hostIK.enableIK = true;
        hostIK.SetHeadTarget(lookTarget);
        return true;
    }

    private void EndLook()
    {
        if (hostIK && hostIK.headTarget == lookTarget)
            hostIK.SetHeadTarget(previousHeadTarget, previousHeadEnabled);
        hostIK = null;
    }

    private void LateUpdate()
    {
        if (basinLean > 0f || ((carry || reachingForBasin) && carriedBasin && femaleIK))
            PoseBasin();
        if (Stage != "Conversation" || !GazeTarget || RitualWatchAgain.SuppressInput) return;
        if (!RitualXRInput.IsTracked(UnityEngine.XR.XRNode.Head)) return;
        var eye = player.controlledCamera;
        lookTarget.position = eye.position;
        var toward = GazeTarget.position + Vector3.up * .06f - eye.position;
        float angle = toward.sqrMagnitude > .001f ? Vector3.Angle(eye.forward, toward) : 180f;
        firstAttention.Sample(Mathf.Min(Time.deltaTime, .1f), true, angle);
        FirstExchangeSeconds = firstAttention.Elapsed;
        GazeSeconds = firstAttention.GazeSeconds;
        // A brief shared look can shorten the pause. It never substitutes for
        // rising, touching or consent. Averted gaze still leads to a demonstration.
        FirstAttentionObserved |= GazeSeconds >= NoticeSeconds;
        if (FirstExchangeSeconds < (FirstAttentionObserved ? AttendedExchange : QuietExchange)) return;
        EndLook();
        SetStage("GreetingReady");
        greetingReady.Invoke();
    }
    private void OnDisable() => EndLook();
}
