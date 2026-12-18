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
    public bool CarriedVisualsVisible=>(food&&food.activeInHierarchy)||(cup&&cup.activeInHierarchy);
    public float CarryHandError {get; private set;}
    public float MaximumCarryHandError {get; private set;}
    PlayerController player;UniversalIKController ik;
    GameObject food,cup;Vector3 foodOffset,cupOffset;Transform leftGrip,rightGrip;bool carrying, reachingForItems, foodInLeftHand;
    float itemLift = 1f, tableLean, reachWeight, pickupError;
    Vector3 foodAtTable, cupAtTable, leftStart, rightStart;
    void SetStage(string value){stage=value;Debug.Log("[DeparturePreview] "+value,this);}
    void Block(string text)
    {
        if (Failure != null) return;
        Failure = text;
        SetStage("Blocked");
        if (carrying)
        {
            carrying = false;
            Release();
            if (food) food.SetActive(false);
            if (cup) cup.SetActive(false);
            if (tableFood) tableFood.SetActive(true);
            if (tableCup) tableCup.SetActive(true);
        }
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
        food=CloneVisual(tableFood,"DepartureFood",out foodOffset);cup=CloneVisual(tableCup,"DepartureWater",out cupOffset);
        if(!food||!cup){Block("Missing departure prop visuals");yield break;}
        food.transform.SetParent(opening.female,true);cup.transform.SetParent(opening.female,true);
        foodAtTable = food.transform.TransformPoint(foodOffset);
        cupAtTable = cup.transform.TransformPoint(cupOffset);
        food.SetActive(false);cup.SetActive(false);
        leftGrip=Target("DepartureLeftGrip");rightGrip=Target("DepartureRightGrip");
        SetStage("HostsStanding");
        bool maleRising = RitualHostMotion.BeginStanding(opening.male);
        bool femaleRising = RitualHostMotion.BeginStanding(opening.female);
        if (maleRising || femaleRising) yield return new WaitForSeconds(1.2f);
        else yield return null;
        SetStage("CollectItems");StartCoroutine(MaleDeparture());
        yield return ApproachTable();
        if (Failure != null) yield break;
        yield return PickUpItems();
        if (Failure != null) yield break;
        SetStage("WaitingForMaleExit");while(!MaleExited){if(Failure!=null)yield break;yield return null;}
        SetStage("FemaleLeaving");yield return LeaveTable();if(Failure!=null)yield break;
        carrying=false;Release();opening.femaleVisible.gameObject.SetActive(false);opening.female.gameObject.SetActive(false);
        FemaleExited=true;FemaleExitTime=Time.realtimeSinceStartupAsDouble;
        SetStage("EndingPause");yield return new WaitForSeconds(3);
        CompletionCount++;SetStage("ExperienceComplete");experienceEnded.Invoke();
    }
    IEnumerator MaleDeparture()
    {
        yield return Move(opening.male, opening.Space.Anchor("HostMaleExit").position);
        if (Failure != null) yield break;
        opening.maleVisible.gameObject.SetActive(false);opening.male.gameObject.SetActive(false);
        MaleExited=true;MaleExitTime=Time.realtimeSinceStartupAsDouble;
    }
    static GameObject CloneVisual(GameObject source,string name,out Vector3 offset)
    {
        offset=Vector3.zero;var root=new GameObject(name);
        foreach(var mesh in source.GetComponentsInChildren<MeshFilter>(true))
        {
            var renderer=mesh.GetComponent<Renderer>();if(!renderer)continue;
            var go=new GameObject(mesh.name);go.transform.SetPositionAndRotation(mesh.transform.position,mesh.transform.rotation);
            go.transform.localScale=mesh.transform.lossyScale;go.transform.SetParent(root.transform,true);
            go.AddComponent<MeshFilter>().sharedMesh=mesh.sharedMesh;go.AddComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials;
        }
        var rs=root.GetComponentsInChildren<Renderer>();if(rs.Length==0){Destroy(root);return null;}
        offset=root.transform.InverseTransformPoint(rs.FirstBounds().center);return root;
    }
    IEnumerator PickUpItems()
    {
        var actor = opening.female;
        yield return RitualHostMotion.TurnTowards(actor, (foodAtTable + cupAtTable) * .5f - actor.position);
        foodInLeftHand = Vector3.Dot(foodAtTable - cupAtTable, actor.right) < 0f;
        itemLift = reachWeight = 0f;
        yield return RitualTableTransfer.Blend(.35f, weight => tableLean = weight);
        leftStart = RitualPropGrip.Center(opening.femaleVisible, true);
        rightStart = RitualPropGrip.Center(opening.femaleVisible, false);
        reachingForItems = true;
        yield return RitualTableTransfer.Blend(.55f, weight => reachWeight = weight);
        const float gripTolerance = .075f;
        yield return RitualTableTransfer.WaitForGrip(() => pickupError, gripTolerance);
        reachingForItems = false;
        if (pickupError > gripTolerance)
        {
            Release();
            yield return RitualTableTransfer.Blend(.4f, weight => tableLean = 1f - weight);
            Block("Host could not grip the departure props: " + pickupError);
            yield break;
        }

        tableFood.SetActive(false);
        tableCup.SetActive(false);
        food.SetActive(true);
        cup.SetActive(true);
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
        var rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(0, actor.eulerAngles.y, 0), itemLift);
        var baseCenter = actor.position + Vector3.up * 1.07f + actor.forward * .29f;
        var lateral = actor.right * (foodInLeftHand ? -.16f : .16f);
        var foodCenter = RitualTableTransfer.ClearTable(foodAtTable, baseCenter + lateral, itemLift);
        var cupCenter = RitualTableTransfer.ClearTable(cupAtTable, baseCenter - lateral, itemLift);
        if (carrying)
        {
            food.transform.SetPositionAndRotation(foodCenter - rotation * foodOffset, rotation);
            cup.transform.SetPositionAndRotation(cupCenter - rotation * cupOffset, rotation);
        }
        var foodGrip = foodCenter - Vector3.up * .025f
            - actor.forward * Mathf.Lerp(.05f, 0f, itemLift);
        var cupGrip = cupCenter - actor.forward * .04f;
        var left = foodInLeftHand ? foodGrip : cupGrip;
        var right = foodInLeftHand ? cupGrip : foodGrip;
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
        var midpoint = (foodAtTable + cupAtTable) * .5f;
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

    IEnumerator Move(Transform actor, Vector3 target, Action<string> onFailure = null)
    {
        onFailure ??= Block;
        var agent = actor.GetComponent<NavMeshAgent>();
        if (!agent || !agent.isOnNavMesh) { onFailure(actor.name + " departure navigation is not ready"); yield break; }
        var path = new NavMeshPath();
        if (!TryPath(agent, actor.position, target, path, out var destination) || !agent.SetPath(path))
        {
            onFailure(actor.name + " has no departure route");
            yield break;
        }
        agent.isStopped = false;
        Bool(actor, "Walk", true);
        float deadline = Time.time + 30f;
        string movementFailure = null;
        while (agent.pathPending || agent.remainingDistance > .08f)
        {
            if (Failure != null) break;
            if (Time.time > deadline)
            {
                movementFailure = actor.name + " departure timed out";
                break;
            }
            yield return null;
        }
        agent.isStopped = true;
        agent.ResetPath();
        Bool(actor, "Walk", false);
        if (Failure != null) yield break;
        if (movementFailure == null && Vector3.Distance(agent.nextPosition, destination) > .12f)
            movementFailure = actor.name + " stopped short of its departure waypoint";
        if (movementFailure != null) onFailure(movementFailure);
    }
    static void Bool(Transform host,string name,bool value){foreach(var a in host.GetComponentsInChildren<Animator>(true))foreach(var p in a.parameters)if(p.name==name&&p.type==AnimatorControllerParameterType.Bool){a.SetBool(name,value);break;}}
    Transform Target(string name){var t=new GameObject(name).transform;t.SetParent(transform,false);return t;}
    void Release(){if(ik){ik.SetHandTarget(true,null,false,0);ik.SetHandTarget(false,null,false,0);}}
    void OnDisable(){carrying=false;Release();if(food)food.SetActive(false);if(cup)cup.SetActive(false);}
}
