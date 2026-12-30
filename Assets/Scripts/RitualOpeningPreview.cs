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
    [SerializeField] private bool enableWatchAgain;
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
    public Vector3 BasinTablePosition => RitualTableTransfer.PositionNear(this, BasinTableCenter);
    public bool BasinPickupSucceeded { get; private set; }
    // Only the opening uses a silent exchange. Later conversations keep their own gates.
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
        if (enableWatchAgain && !TryGetComponent<RitualWatchAgain>(out _))
            gameObject.AddComponent<RitualWatchAgain>();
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
        // Let the male host clear the shared entrance corridor before the female host enters.
        float entryWaitEnd = Time.time + 3.4f;
        while (Alive && Time.time < entryWaitEnd && !MaleSeated) yield return null;
        if (!Alive) yield break;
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
        var agent=host.GetComponent<NavMeshAgent>();agent.enabled=true;agent.Warp(hit.position);agent.speed=.7f;agent.acceleration=1.2f;agent.angularSpeed=100;agent.autoBraking=true;agent.stoppingDistance=.06f;return true;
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
    private IEnumerator MaleEntry()
    {
        // Approach the stool from the front instead of walking through it from behind or the side.
        Vector3 frontOfStool = maleSeat.position + Vector3.ProjectOnPlane(maleSeat.forward, Vector3.up).normalized * 0.44f;
        yield return Walk(male, maleSeat, frontOfStool);
        if (!Alive) yield break;
        yield return Walk(male, maleSeat, maleSeat.position, allowOwnStool: true);
        if (!Alive) yield break;
        yield return Turn(male);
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
        yield return new WaitForSeconds(2);
        MaleSeated = true;
        Debug.Log("[OpeningPreview] Male seated");
    }
    private IEnumerator FemaleEntry()
    {
        yield return Walk(female, tableApproach, BasinTablePosition);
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

    private void PoseBasin()
    {
        var lean = new RitualTableTransfer.Lean(this, basinLean);
        if (!carry && !reachingForBasin) return;

        var props = Space.Props;
        var dock = props.BasinDock;
        var visual = props.basin;
        var center = female.position + Vector3.up * .885f + female.forward * .38f;
        // Shift the basin to the supporting right arm as the left forearm comes forward.
        center += (female.right * .19f - female.forward * .105f) * TowelOffer;
        var facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(female.forward,Vector3.up));
        // Align both handles to the approaching actor, even when the ledge dock faces across the path.
        var leftGrip = visual.Find("GripLeft");
        var rightGrip = visual.Find("GripRight");
        if (carry)
            visual.SetPositionAndRotation(RitualTableTransfer.ClearTable(dock.position,center,basinCarryWeight),
                Quaternion.Slerp(props.BasinRotation,facing,basinCarryWeight));
        var offer = female.position + female.forward * .50f - female.right * .045f + Vector3.up * 1.13f;
        var left = Vector3.Lerp(leftGrip.position, offer, TowelOffer);
        var right = rightGrip.position;
        RitualTableTransfer.SetPalm(femaleVisible, femaleIK, carryLeft, true,
            reachingForBasin ? Vector3.Lerp(basinLeftStart, left, basinReach) : left, lean);
        RitualTableTransfer.SetPalm(femaleVisible, femaleIK, carryRight, false,
                reachingForBasin ? Vector3.Lerp(basinRightStart, right, basinReach) : right, lean);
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
