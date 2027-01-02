using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

[DefaultExecutionOrder(140)]
public sealed class RitualDeparturePreview : MonoBehaviour
{
    public RitualOpeningPreview opening;
    public RitualFarewellPreview farewell;
    public GameObject tableFood,tableCup;
    public UnityEvent experienceEnded=new UnityEvent();
    [SerializeField] string stage="WaitingForFarewell";
    public string Stage=>stage;
    public string Failure {get; private set;}
    public bool MaleExited {get; private set;}
    public bool FemaleExited {get; private set;}
    public int CompletionCount {get; private set;}
    public double MaleExitTime {get; private set;}
    public double FemaleExitTime {get; private set;}
    public bool ItemsCarried {get; private set;}
    public bool CarriedVisualsVisible => carrying && tray && tray.gameObject.activeInHierarchy;
    public float CarryHandError {get; private set;}
    public float MaximumCarryHandError {get; private set;}
    PlayerController player;UniversalIKController ik;
    Transform tray, leftGrip, rightGrip;
    bool carrying, reachingForItems;
    float itemLift, tableLean, reachWeight, pickupError;
    Vector3 leftStart, rightStart;
    void SetStage(string value){stage=value;Debug.Log("[DeparturePreview] "+value,this);}
    void Block(string text)
    {
        if (Failure != null) return;
        Failure = text;
        SetStage("Blocked");
        RestoreTray();
        Debug.LogError("[DeparturePreview] " + text, this);
    }
    IEnumerator Start()
    {
        if(!GetComponent<RitualEndPanel>())gameObject.AddComponent<RitualEndPanel>();
        if(!farewell){Block("Missing farewell");yield break;}
        while(farewell.Stage!="Complete")
        {
            if(farewell.Failure!=null){Block("Farewell failed");yield break;}
            yield return null;
        }
        yield return Depart();
    }
#if UNITY_EDITOR
    public void BeginLocalTest(){StopAllCoroutines();StartCoroutine(Depart());}
#endif
    IEnumerator Depart()
    {
        player=FindFirstObjectByType<PlayerController>();
        if(!player||!tableFood||!tableCup||!opening.Space){Block("Missing participant, props or exit route");yield break;}
        var expected=RitualSession.SelectedGender==Gender.Male?PlayerPoseController.PlayerPose.Sit:PlayerPoseController.PlayerPose.Crouch;
        if(player.poseController.CurrentPose!=expected){Block("Participant has not returned to the seated pose");yield break;}
        player.locomotionLock.SetMovementLocked(true);
        ik=opening.femaleVisible.GetComponent<UniversalIKController>();
        tray = opening.Space.Props.tray;
        if (!opening.Space.Props.Packed) { Block("Meal vessels have not returned to their tray slots"); yield break; }
        leftGrip=Target("DepartureLeftGrip");rightGrip=Target("DepartureRightGrip");
        SetStage("HostsStanding");
        bool maleRising = RitualHostMotion.BeginStanding(opening.male);
        bool femaleRising = RitualHostMotion.BeginStanding(opening.female);
        if (maleRising || femaleRising) yield return StandClearOfStool(maleRising);
        else yield return null;
        SetStage("CollectItems");
        StartCoroutine(MaleDeparture());
        // Let the male host clear the central seating/fountain corridor before the female host walks to the tray.
        float clearWait = Time.time + 2.2f;
        while (Failure == null && !MaleExited && Time.time < clearWait)
        {
            if (Vector3.Distance(opening.male.position, opening.female.position) > 1.65f &&
                Vector3.Distance(opening.male.position, tray.position) > 1.35f)
                break;
            yield return null;
        }
        if (Failure != null) yield break;
        yield return ApproachTable();
        if (Failure != null) yield break;
        yield return PickUpItems();
        if (Failure != null) yield break;
        SetStage("WaitingForMaleExit");while(!MaleExited){if(Failure!=null)yield break;yield return null;}
        SetStage("FemaleLeaving");yield return LeaveTable();if(Failure!=null)yield break;
        carrying=false;Release();tray.gameObject.SetActive(false);opening.femaleVisible.gameObject.SetActive(false);opening.female.gameObject.SetActive(false);
        FemaleExited=true;FemaleExitTime=Time.realtimeSinceStartupAsDouble;
        SetStage("EndingPause");yield return new WaitForSeconds(3);
        CompletionCount++;SetStage("ExperienceComplete");experienceEnded.Invoke();
    }
    IEnumerator StandClearOfStool(bool rising)
    {
        // Transfer weight over the feet during the rise. The seat anchor
        // is at the cushion centre and is unsafe as a pivot for the exit.
        var seat = opening.maleSeat;
        var agent = opening.male.GetComponent<NavMeshAgent>();
        if (!rising || !seat || !agent || !agent.isOnNavMesh ||
            Vector3.Distance(agent.transform.position, seat.position) > .25f)
        {
            yield return new WaitForSeconds(1.2f);
            yield break;
        }
        var start = agent.nextPosition;
        var exit = opening.Space.Anchor("HostMaleExit").position;
        float side = Mathf.Sign(Vector3.Dot(exit - start, seat.right));
        var goal = seat.position + seat.forward * .46f + seat.right * (side * .26f);
        var filter = new NavMeshQueryFilter {agentTypeID=agent.agentTypeID, areaMask=agent.areaMask};
        if (!NavMesh.SamplePosition(goal, out var hit, .18f, filter) ||
            NavMesh.Raycast(start, hit.position, out _, filter))
        {
            yield return new WaitForSeconds(1.2f);
            yield break;
        }
        for (float t = 0; t < 1.2f; t += Time.deltaTime)
        {
            float u = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.15f,1.08f,t));
            agent.Move(Vector3.Lerp(start,hit.position,u) - agent.nextPosition);
            yield return null;
        }
    }

    IEnumerator MaleDeparture()
    {
        yield return Move(opening.male, opening.Space.Anchor("HostMaleExit").position);
        if (Failure != null) yield break;
        opening.maleVisible.gameObject.SetActive(false);opening.male.gameObject.SetActive(false);
        MaleExited=true;MaleExitTime=Time.realtimeSinceStartupAsDouble;
    }
    IEnumerator PickUpItems()
    {
        var actor = opening.female;
        yield return RitualHostMotion.TurnTowards(actor, tray.position - actor.position);
        itemLift = reachWeight = 0f;
        yield return RitualTableTransfer.Blend(.35f, weight => tableLean = weight);
        leftStart = RitualPropGrip.Center(opening.femaleVisible, true);
        rightStart = RitualPropGrip.Center(opening.femaleVisible, false);
        reachingForItems = true;
        yield return RitualTableTransfer.Blend(.55f, weight => reachWeight = weight);
        const float gripTolerance = .075f;
        yield return RitualTableTransfer.WaitForGrip(() => pickupError, gripTolerance);
        reachingForItems = false;
        if (Failure != null) yield break;
        if (pickupError > gripTolerance)
        {
            Release();
            yield return RitualTableTransfer.Blend(.4f, weight => tableLean = 1f - weight);
            Block("Host could not grip the departure props: " + pickupError);
            yield break;
        }

        tray.SetParent(opening.Space.transform,true);
        carrying = ItemsCarried = true;
        yield return RitualTableTransfer.Blend(.9f, weight =>
        {
            itemLift = weight;
            tableLean = 1f - weight;
        });
    }

    void LateUpdate()
    {
        if (!reachingForItems && !carrying && tableLean <= 0f) return;
        var lean = new RitualTableTransfer.Lean(opening, tableLean);
        if (!reachingForItems && !carrying) return;
        var actor = opening.female;
        var dock = opening.Space.Props.TrayDock;
        if (carrying)
        {
            var target = actor.position + Vector3.up * .94f + actor.forward * .33f;
            tray.SetPositionAndRotation(RitualTableTransfer.ClearTable(dock.position,target,itemLift),
                Quaternion.Slerp(dock.rotation,actor.rotation,itemLift));
        }
        var left = tray.Find("GripLeft").position;
        var right = tray.Find("GripRight").position;
        RitualTableTransfer.SetPalm(opening.femaleVisible, ik, leftGrip, true,
            reachingForItems ? Vector3.Lerp(leftStart, left, reachWeight) : left, lean);
        RitualTableTransfer.SetPalm(opening.femaleVisible, ik, rightGrip, false,
            reachingForItems ? Vector3.Lerp(rightStart, right, reachWeight) : right, lean);
        CarryHandError = Mathf.Max(
            Vector3.Distance(RitualPropGrip.Center(opening.femaleVisible, true), left),
            Vector3.Distance(RitualPropGrip.Center(opening.femaleVisible, false), right));
        if (reachingForItems) pickupError = CarryHandError;
        if (carrying) MaximumCarryHandError = Mathf.Max(MaximumCarryHandError, CarryHandError);
    }
    IEnumerator ApproachTable()
    {
        var midpoint = tray.position;
        if (!RitualTableTransfer.TryPositionNear(opening, midpoint, null, out var stand))
        {
            Block("No reachable fountain approach for departure");
            yield break;
        }
        yield return Move(opening.female, stand);
    }

    IEnumerator LeaveTable()
    {
        yield return Move(opening.female, opening.Space.Anchor("HostFemaleExit").position);
    }

    static bool TryPath(NavMeshAgent agent, Vector3 from, Vector3 target, NavMeshPath path, out Vector3 destination)
    {
        destination = default;
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        if (!NavMesh.SamplePosition(target, out var hit, .35f, filter)
            || !NavMesh.CalculatePath(from, hit.position, filter, path)
            || path.status != NavMeshPathStatus.PathComplete) return false;
        destination = hit.position;
        return true;
    }

    IEnumerator Move(Transform actor, Vector3 target, Action<string> onFailure = null) =>
        RitualNavigationClearance.MoveSafe(opening, actor, target, onFailure ?? Block, () => Failure != null, timeoutSeconds: 30f);
    static void Bool(Transform host,string name,bool value){foreach(var a in host.GetComponentsInChildren<Animator>(true))foreach(var p in a.parameters)if(p.name==name&&p.type==AnimatorControllerParameterType.Bool){a.SetBool(name,value);break;}}
    Transform Target(string name){var t=new GameObject(name).transform;t.SetParent(transform,false);return t;}
    void Release(){if(ik){ik.SetHandTarget(true,null,false,0);ik.SetHandTarget(false,null,false,0);}}
    void RestoreTray()
    {
        if (carrying && tray && opening && opening.Space && opening.Space.Props)
            RitualPropSet.Dock(tray,opening.Space.Props.TrayDock);
        if (carrying || reachingForItems || tableLean > 0) Release();
        reachingForItems = carrying = false;
        tableLean = 0;
    }
    void OnDisable() => RestoreTray();
}
