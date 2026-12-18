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
    public int ReminderCount { get; private set; }
    public Transform GazeTarget { get; private set; }
    public bool MaleSeated { get; private set; }
    public bool FemaleSeated { get; private set; }
    public string Failure { get; private set; }
    private PlayerController player;
    private bool isMale, carry, reachingForBasin;
    private float basinCarryWeight = 1f, basinLean, basinReach, basinGripError;
    private Vector3 basinLeftStart, basinRightStart;
    private Transform basinTowel, tableTowel;
    private Vector3 carriedTowelPosition;
    private Quaternion carriedTowelRotation, basinCarryRotation;
    private Vector3 BasinTableCenter => tableBasin.GetComponent<Renderer>().bounds.center;
    public Vector3 BasinTablePosition => RitualTableTransfer.PositionNear(this, BasinTableCenter);
    public bool BasinPickupSucceeded { get; private set; }
    private RitualConversationAttention attention;
    private AudioSource reminder;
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
        if(playerChair) playerChair.SetActive(true);
        player.locomotionLock.SetMovementLocked(true);
        if (!arrival) player.poseController.ApplyPose(PlayerPoseController.PlayerPose.Sit);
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
        if(tableBasin)tableBasin.SetActive(false);
        if (carriedBasin && tableBasin)
        {
            carriedBasin.transform.SetParent(female, true);
            basinCarryRotation = carriedBasin.transform.localRotation;
            basinTowel = carriedBasin.transform.Find("毛巾");
            tableTowel = tableBasin.transform.Find("毛巾");
            if (basinTowel)
            {
                carriedTowelPosition = basinTowel.localPosition;
                carriedTowelRotation = basinTowel.localRotation;
            }
            SetBasinCarried(true);
        }
        foreach (var renderer in hiddenHostRenderers)
            if (renderer) renderer.forceRenderingOff = false;
        hiddenHostRenderers.Clear();

        SetStage("Entering");StartCoroutine(MaleEntry());yield return new WaitForSeconds(1.5f);StartCoroutine(FemaleEntry());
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
        hostIK=(isMale?maleVisible:femaleVisible).GetComponent<UniversalIKController>();
        if(!GazeTarget||!player.controlledCamera||!hostIK||!reminderClip){Fail("Missing visible head, camera, head IK or reminder audio; conversation cannot skip.");yield break;}
        yield return new WaitForSeconds(1);
        attention=gameObject.AddComponent<RitualConversationAttention>();if(!attention.Begin(this, player)){Fail("Missing conversation host setup");yield break;}reminder=attention.Reminder;SetStage("Conversation");
    }
    private bool Place(Transform host,Vector3 position)
    {
        NavMeshHit hit; if(!NavMesh.SamplePosition(position,out hit,.4f,NavMesh.AllAreas)){Fail(host.name+" entrance is outside navigation.");return false;}
        host.position=hit.position;host.rotation=(host == male ? maleEntrance : femaleEntrance).rotation;
        var agent=host.GetComponent<NavMeshAgent>();agent.enabled=true;agent.Warp(hit.position);agent.speed=.7f;agent.acceleration=1.2f;agent.angularSpeed=100;agent.autoBraking=true;agent.stoppingDistance=.06f;return true;
    }
    private IEnumerator Walk(Transform host, Transform target, Vector3? approach = null)
    {
        var agent=host.GetComponent<NavMeshAgent>();NavMeshHit hit;var path=new NavMeshPath();
        if(!NavMesh.SamplePosition(approach ?? target.position,out hit,.35f,NavMesh.AllAreas)||!NavMesh.CalculatePath(host.position,hit.position,NavMesh.AllAreas,path)||path.status!=NavMeshPathStatus.PathComplete){Fail(host.name+" has no complete path to "+target.name);yield break;}
        foreach(var a in host.GetComponentsInChildren<Animator>(true))Bool(a,"Walk",true);
        agent.updateRotation=true;agent.isStopped=false;agent.SetPath(path);float deadline=Time.time+30;
        while(Alive&&(agent.pathPending||agent.remainingDistance>.09f)){if(Time.time>deadline){Fail(host.name+" movement timed out.");yield break;}yield return null;}
        agent.isStopped=true;agent.ResetPath();foreach(var a in host.GetComponentsInChildren<Animator>(true))Bool(a,"Walk",false);
    }
    private IEnumerator Turn(Transform host) =>
        RitualHostMotion.TurnTowards(host, (host == male ? maleSeat : femaleSeat).forward);
    private IEnumerator MaleEntry(){yield return Walk(male,maleSeat);if(!Alive)yield break;yield return Turn(male);foreach(var a in male.GetComponentsInChildren<Animator>(true))Bool(a,"Sit",true);yield return new WaitForSeconds(2);MaleSeated=true;Debug.Log("[OpeningPreview] Male seated");}
    private IEnumerator FemaleEntry()
    {
        yield return Walk(female, tableApproach, BasinTablePosition);
        if (!Alive) yield break;
        yield return TransferBasin(false);
        yield return Walk(female, femaleSeat);
        if (!Alive) yield break;
        yield return Turn(female);
        foreach (var a in female.GetComponentsInChildren<Animator>(true)) Bool(a, "SitDown", true);
        yield return new WaitForSeconds(2);
        FemaleSeated = true;
        Debug.Log("[OpeningPreview] Female seated; basin placed");
    }
    private static void Bool(Animator a,string name,bool value){foreach(var p in a.parameters)if(p.name==name&&p.type==AnimatorControllerParameterType.Bool){a.SetBool(name,value);return;}}
    public bool BasinRightHandFree;
    public void SetBasinCarried(bool held)
    {
        carry=held;
        if (!held) reachingForBasin = false;
        if(carriedBasin)carriedBasin.SetActive(held);
        if(tableBasin)tableBasin.SetActive(!held);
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
            if (basinTowel)
            {
                basinTowel.localPosition = carriedTowelPosition;
                basinTowel.localRotation = carriedTowelRotation;
            }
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

        var visual = carriedBasin.transform;
        var carryCenter = female.position + Vector3.up * .95f + female.forward * .38f;
        // Keep the existing carried origin and towel pose used by the washing sequence.
        visual.localRotation = basinCarryRotation;
        if (basinTowel && !BasinRightHandFree && (basinCarryWeight < 1f || basinLean > 0f))
        {
            basinTowel.localPosition = carriedTowelPosition;
            basinTowel.localRotation = carriedTowelRotation;
        }
        var body = carriedBasin.GetComponent<Renderer>();
        var carryPosition = visual.position + carryCenter - body.bounds.center;
        visual.SetPositionAndRotation(
            RitualTableTransfer.ClearTable(tableBasin.transform.position, carryPosition, basinCarryWeight),
            Quaternion.Slerp(tableBasin.transform.rotation, visual.rotation, basinCarryWeight));
        if (basinTowel && tableTowel && !BasinRightHandFree && basinCarryWeight < 1f)
        {
            basinTowel.localPosition = Vector3.Lerp(visual.InverseTransformPoint(tableTowel.position),
                carriedTowelPosition, basinCarryWeight);
            basinTowel.localRotation = Quaternion.Slerp(
                Quaternion.Inverse(visual.rotation) * tableTowel.rotation, carriedTowelRotation, basinCarryWeight);
        }

        var rim = tableBasin.GetComponent<Renderer>().bounds;
        float halfWidth = Mathf.Min(rim.extents.x, rim.extents.z) * .85f;
        var tableGrip = rim.center + Vector3.up * .025f - female.forward * .065f;
        var left = RitualTableTransfer.ClearTable(tableGrip - female.right * halfWidth,
            carryCenter - female.right * .20f, basinCarryWeight);
        var right = RitualTableTransfer.ClearTable(tableGrip + female.right * halfWidth,
            carryCenter + female.right * .20f, basinCarryWeight);
        RitualTableTransfer.SetPalm(femaleVisible, femaleIK, carryLeft, true,
            reachingForBasin ? Vector3.Lerp(basinLeftStart, left, basinReach) : left, lean);
        if (!BasinRightHandFree)
            RitualTableTransfer.SetPalm(femaleVisible, femaleIK, carryRight, false,
                reachingForBasin ? Vector3.Lerp(basinRightStart, right, basinReach) : right, lean);
        basinGripError = Mathf.Max(Vector3.Distance(RitualPropGrip.Center(femaleVisible, true), left),
            Vector3.Distance(RitualPropGrip.Center(femaleVisible, false), right));
    }

    private void LateUpdate()
    {
        if (basinLean > 0f || ((carry || reachingForBasin) && carriedBasin && femaleIK))
            PoseBasin();
        if(Stage!="Conversation"||!GazeTarget)return;
        attention.Tick(RitualXRInput.IsTracked(UnityEngine.XR.XRNode.Head),player.controlledCamera.position,player.controlledCamera.forward);
        GazeSeconds=attention.State.GazeSeconds;ReminderCount=attention.ReminderCount;
        if(GazeSeconds>=RitualAttentionState.RequiredSeconds){attention.End();attention=null;SetStage("GreetingReady");greetingReady.Invoke();}
    }
    private void OnDisable(){if(attention)attention.End();if(reminder)reminder.Stop();}
}
