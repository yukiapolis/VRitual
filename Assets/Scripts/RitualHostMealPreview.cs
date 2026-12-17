using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using UnityEngine.XR;

// Diagnostic meal prototype: host demonstration followed by response-gated participation.
[DefaultExecutionOrder(120)]
public partial class RitualHostMealPreview : MonoBehaviour
{
    public RitualOpeningPreview opening;
    public RitualFirstBowPreview firstRitual;
    public GameObject tableFood;
    public AudioClip responseClip;
    public AudioClip femaleResponseClip;
    public RitualMealResponse response;
    public int PlayerResponses {get; private set;}
    public bool participantTarget;
    #if UNITY_EDITOR
    [System.NonSerialized] public bool editorReceiveInput;
#endif
    bool foodReceiveReady;
    Vector3 trayLocalCenter,spoonLocalTip,spoonLocalGrip,smoothedMouth;
    bool mouthInitialized;
    Vector3 seatedHeadForMeal;
    const float MealHeadReach = .28f;
    [SerializeField] Vector3 playerMouthOffset=new Vector3(0,-.09f,.035f);
    [SerializeField] float lipClearance=.02f;
    public Vector3 SpoonTipPosition=>spoon?spoon.transform.TransformPoint(spoonLocalTip):Vector3.zero;
    public float MouthError {get;private set;}
    public Vector3 ParticipantMouthTarget=>EstimateMouth(player.controlledCamera.position,player.controlledCamera.rotation,playerMouthOffset,lipClearance);
    public static Vector3 EstimateMouth(Vector3 head,Quaternion rotation,Vector3 offset,float clearance)=>head+rotation*(offset+Vector3.forward*clearance);
    public Vector3 FoodCenter=>tray?tray.transform.TransformPoint(trayLocalCenter):Vector3.zero;
    PlayerController player;
    bool choseLeft;
    public UnityEvent readyForParticipant=new UnityEvent();
    public string Stage { get; private set; }="WaitingForFirstRitual";
    public string Failure { get; private set; }
    public int ResponsePlayCount { get; private set; }
    public double ResponseStartedDsp { get; private set; }
    public double ResponseEndedDsp { get; private set; }
    public double RetractionStartedDsp { get; private set; }
    public int CompletionCount { get; private set; }
    public AudioSource Voice { get; private set; }
    public AudioSource FemaleVoice { get; private set; }
    public int FemaleResponsePlayCount { get; private set; }
    bool selfFeeding;
    static readonly Vector3 HostessMouthOffset = new Vector3(.004f, .033f, .103f);
    const float HostessSpoonClearance = .018f;
    Transform mealElbowL,mealElbowR;
    Vector3 leftPalmLocal,rightPalmLocal;
    Quaternion leftAnatomy,rightAnatomy,leftHeldRotation,rightHeldRotation;
    float previousSmooth, spoonRestBlend;bool mealPoseOwned;
    Vector3 trayCenter, trayCenterVelocity;
    bool trayCenterSet, reachingForFood, puttingDownFood;
    float pickupLean, pickupReach, pickupLift = 1f, pickupContactError;
    Vector3 tableTrayCenter, tableTrayGrip, tableSpoonTip, reachStartLeft, reachStartRight, pickupHandForward;
    const float WristReleaseSeconds = .4f;
    float wristReleaseRemaining;
    Transform previousElbowL,previousElbowR;
    Transform mealLookTarget, previousMealHeadTarget;
    bool previousMealHeadIK;
    float previousMealHeadWeight, previousMealBodyWeight;
    public float HandError { get; private set; }
    public bool FoodHeld => tray&&tray.activeInHierarchy;
    GameObject tray,spoon;Transform leftGoal,rightGoal,spoonTip;UniversalIKController ik;bool carrying,offering,responseStarted;float progress;Vector3 spoonAxis;Quaternion spoonRest;
    void SetStage(string s){Stage=s;Debug.Log("[HostMealPreview] "+s,this);}
    void Block(string s){Failure=s;SetStage("Blocked");Debug.LogError("[HostMealPreview] "+s,this);}
    IEnumerator Start(){player=FindFirstObjectByType<PlayerController>();while(firstRitual.Stage!="Complete"){if(firstRitual.Failure!=null){Block("First ritual failed");yield break;}yield return null;}if(!responseClip||!tableFood){Block("Missing approved MMM clip or food");yield break;}responseClip.LoadAudioData();float loadDeadline=Time.realtimeSinceStartup+5;while(responseClip.loadState!=AudioDataLoadState.Loaded){if(Time.realtimeSinceStartup>loadDeadline){Block("MMM audio data could not load");yield break;}yield return null;}
        if(!PrepareVisuals())yield break;
        tray.SetActive(false);
        spoon.SetActive(false);
        SetStage("CollectFood");
        if (RitualHostMotion.BeginStanding(opening.female))
            yield return new WaitForSeconds(1.2f);
        yield return PickUpMeal();
        if (Failure != null) yield break;
        var forward=Vector3.ProjectOnPlane(opening.male.forward,Vector3.up).normalized;var basinPoint=opening.male.position+forward*.38f;yield return Move(basinPoint-Vector3.Cross(Vector3.up,forward)*.56f);if(Failure!=null)yield break;yield return Face(basinPoint);SetStage("OfferingFood");offering=true;float t=0;while(t<2){t+=Time.deltaTime;progress=Mathf.SmoothStep(0,1,t/2);yield return null;}progress=1;float deadline=Time.time+8,held=0;while(held<.6f){held=HandError<.12f?held+Time.deltaTime:0;if(Time.time>deadline){Block("Host feeding hand cannot reach: "+HandError);yield break;}yield return null;}
        SetStage("HostEating");yield return new WaitForSeconds(.8f);SetStage("HostResponse");if(!TryPlayResponse()){Block("MMM could not start exactly once");yield break;}yield return null;while(Voice.isPlaying)yield return null;ResponseEndedDsp=AudioSettings.dspTime;
        if(ResponseEndedDsp-ResponseStartedDsp<responseClip.length-.08){Block("MMM stopped before the approved full clip finished");yield break;}
        SetStage("RetractingSpoon");RetractionStartedDsp=AudioSettings.dspTime;t=0;while(t<2){t+=Time.deltaTime;progress=1-Mathf.SmoothStep(0,1,t/2);yield return null;}progress=0;offering=false;CompletionCount++;SetStage("ReadyForParticipant");readyForParticipant.Invoke();
        bool femaleGuest = RitualSession.SelectedGender == Gender.Woman;
        if (femaleGuest)
        {
            yield return HostessEats();
            if (Failure != null) yield break;
            Bool("SitDown", false);
            yield return new WaitForSeconds(1.2f);
        }
        SetStage("PlayerApproach");
        var seat = RitualArrivalPlacement.SeatPosition(player);
        seat.y = 0;
        var forwardToHosts = Vector3.ProjectOnPlane(opening.male.position-seat, Vector3.up).normalized;
        yield return Move(seat + forwardToHosts * (femaleGuest ? .66f : .36f)
            + RitualArrivalPlacement.SeatRight(player) * (femaleGuest ? .32f : .34f));
        if (Failure != null) yield break;
        yield return Face(seat);
        if (!femaleGuest)
        {
            var arrival = opening.GetComponent<RitualArrivalPlacement>();
            seatedHeadForMeal = arrival && arrival.Ready
                ? arrival.CalibratedSeatedHeadPosition : player.controlledCamera.position;
        }
        participantTarget = true;
        if (femaleGuest)
        {
            yield return OfferPiece();
            participantTarget = false;
            if (Failure != null) yield break;
        }
        else
        {
            yield return WaitForParticipantSpoonContact(seat);
            if (Failure != null) yield break;
            SetStage("AwaitPlayerResponse");
            yield return response.Begin(useMealGuidance: true);
            while (!response.Accepted) yield return null;
            PlayerResponses++;
            SetStage("PlayerAcknowledged");
            yield return new WaitForSeconds(.7f);

            SetStage("PlayerRetracting");
            for (t = 0; t < 2; )
            {
                t += Time.deltaTime;
                progress = 1 - Mathf.SmoothStep(0, 1, t / 2);
                yield return null;
            }
            progress = 0;
            offering = false;
            response.ClearFeedback();
            yield return new WaitForSeconds(.5f);
            yield return HostessEats();
            if (Failure != null) yield break;
        }
        Bool("SitDown", false);
        yield return new WaitForSeconds(1.2f);
        SetStage("ReturnFood");
        yield return PutDownMeal();
        if (Failure != null) yield break;
        yield return Move(opening.femaleSeat.position);if(Failure!=null)yield break;yield return Face(RitualArrivalPlacement.SeatPosition(player));Bool("SitDown",true);yield return new WaitForSeconds(1);SetStage("Complete");}
    IEnumerator WaitForParticipantSpoonContact(Vector3 seat)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            SetStage("PlayerOffering");
            response.PrimeMicrophone();
            response.ShowInstruction("Should I sit comfortably and let her bring the spoon closer?");
            offering = true;
            float contact = 0f, extension = 0f, unableToReach = 0f;
            Vector3 steadyHead = seatedHeadForMeal;
            while (contact < .35f && unableToReach < 3f)
            {
                yield return null;
                if (RitualWatchAgain.SuppressInput) continue;
                var head = player.controlledCamera.position;
                bool headInRange = RitualXRInput.IsTracked(XRNode.Head)
                    && Vector3.Distance(head, seatedHeadForMeal) <= MealHeadReach;
                bool atFullReach = headInRange && extension >= 1f;
                bool spoonInPlace = atFullReach && MouthError <= .075f && HandError <= .14f;
                contact = spoonInPlace ? contact + Time.deltaTime : 0f;
                if (!atFullReach || spoonInPlace || Vector3.Distance(head, steadyHead) > .055f)
                {
                    unableToReach = 0f;
                    steadyHead = head;
                }
                else
                {
                    unableToReach += Time.deltaTime;
                }
                extension = Mathf.MoveTowards(extension, headInRange ? 1f : 0f,
                    Time.deltaTime / (headInRange ? 2f : .65f));
                progress = Mathf.SmoothStep(0f, 1f, extension);
            }
            if (contact >= .35f)
            {
                response.ClearFeedback();
                yield break;
            }

            response.Cancel();
            SetStage("RepositionForPlayerSpoon");
            yield return RitualTableTransfer.Blend(.65f, amount => progress = 1f - amount);
            offering = false;
            if (attempt > 0 || !TrySpoonRetryPosition(seat, out var retry))
            {
                Block("Host could not bring the spoon within reach of the seated participant");
                yield break;
            }
            yield return Move(retry);
            if (Failure != null) yield break;
            yield return Face(seat);
        }
    }

    bool TrySpoonRetryPosition(Vector3 seat, out Vector3 position)
    {
        position = default;
        var actor = opening.female;
        var agent = actor.GetComponent<NavMeshAgent>();
        if (!agent || !agent.isOnNavMesh) return false;
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        var step = Vector3.ProjectOnPlane(seat - actor.position, Vector3.up);
        var side = Vector3.Cross(Vector3.up, step.normalized);
        var path = new NavMeshPath();
        foreach (float lateral in new[] { 0f, .12f, -.12f })
        {
            var target = actor.position + Vector3.ClampMagnitude(step, .14f) + side * lateral;
            if (!NavMesh.SamplePosition(target, out var hit, .11f, filter)) continue;
            if (Vector3.Distance(hit.position, actor.position) < .08f
                || Vector3.ProjectOnPlane(hit.position - seat, Vector3.up).magnitude < .30f) continue;
            if (!NavMesh.CalculatePath(actor.position, hit.position, filter, path)
                || path.status != NavMeshPathStatus.PathComplete) continue;
            position = hit.position;
            return true;
        }
        return false;
    }

    bool PrepareVisuals(){var sourceFilters=tableFood.GetComponentsInChildren<MeshFilter>(true);MeshFilter spoonSource=null;foreach(var f in sourceFilters)if(f.name.Contains("勺")||f.name.ToLowerInvariant().Contains("spoon"))spoonSource=f;
        if(!spoonSource){Block("Existing food has no spoon visual");return false;}tray=new GameObject("HostMealTray_VisualOnly");foreach(var f in sourceFilters)if(f!=spoonSource)CloneMesh(f,tray.transform);spoon=new GameObject("HostMealSpoon_VisualOnly");CloneMesh(spoonSource,spoon.transform);trayLocalCenter=tray.transform.InverseTransformPoint(tray.GetComponentsInChildren<Renderer>().FirstBounds().center);spoonRest=spoon.transform.rotation;if(!RitualSpoonGeometry.FindBaked(spoon.GetComponentInChildren<MeshFilter>(),spoon.transform,out spoonLocalTip,out spoonLocalGrip,out spoonAxis)){Block("Cannot identify spoon bowl and handle geometry");return false;}
        leftGoal=Target("MealLeftGrip");rightGoal=Target("MealRightGrip");spoonTip=Target("MealSpoonTip");ik=opening.femaleVisible.GetComponent<UniversalIKController>();var voiceGo=new GameObject("MaleHost_MMM_SpatialAudio");voiceGo.transform.SetParent(opening.maleVisible.GetBoneTransform(HumanBodyBones.Head),false);Voice=voiceGo.AddComponent<AudioSource>();Voice.clip=responseClip;Voice.playOnAwake=false;Voice.loop=false;Voice.spatialBlend=1;Voice.dopplerLevel=0;Voice.minDistance=1;Voice.maxDistance=8;Voice.rolloffMode=AudioRolloffMode.Linear;Voice.volume=.8f;
        var femaleVoiceGo=new GameObject("FemaleHost_MMM_SpatialAudio");femaleVoiceGo.transform.SetParent(opening.femaleVisible.GetBoneTransform(HumanBodyBones.Head),false);
        FemaleVoice=femaleVoiceGo.AddComponent<AudioSource>();FemaleVoice.clip=femaleResponseClip ? femaleResponseClip : responseClip;FemaleVoice.playOnAwake=false;FemaleVoice.loop=false;FemaleVoice.spatialBlend=1;FemaleVoice.dopplerLevel=0;FemaleVoice.minDistance=1;FemaleVoice.maxDistance=8;FemaleVoice.rolloffMode=AudioRolloffMode.Linear;FemaleVoice.volume=.8f;return true;}
    public bool TryPlayResponse(){if(Stage!="HostResponse"||responseStarted||!Voice||!responseClip)return false;responseStarted=true;ResponsePlayCount++;ResponseStartedDsp=AudioSettings.dspTime;Voice.Play();return true;}
    public void EvaluateFoodReceive(bool tracked, Vector3 left, Vector3 right)
    {
        SelectHand(tracked, left, tracked, right);
    }

    void SelectHand(bool leftTracked, Vector3 left, bool rightTracked, Vector3 right)
    {
        if (Stage != "AwaitFoodReceive" || foodReceiveReady) return;
        var pickup = FoodCenter + Vector3.up * .05f;
        float leftDistance = leftTracked ? Vector3.Distance(left, pickup) : float.PositiveInfinity;
        float rightDistance = rightTracked ? Vector3.Distance(right, pickup) : float.PositiveInfinity;
        if (Mathf.Min(leftDistance, rightDistance) > .10f) return;
        choseLeft = leftDistance <= rightDistance;
        foodReceiveReady = true;
    }
    Vector3 Mouth()
    {
        if (participantTarget)
        {
            var camera = player.controlledCamera;
            var boundedHead = seatedHeadForMeal + Vector3.ClampMagnitude(camera.position - seatedHeadForMeal, MealHeadReach);
            var target = EstimateMouth(boundedHead, camera.rotation, playerMouthOffset, lipClearance);
            if (!mouthInitialized)
            {
                smoothedMouth = target;
                mouthInitialized = true;
            }
            smoothedMouth = Vector3.Lerp(smoothedMouth, target, 1f - Mathf.Exp(-12f * Time.deltaTime));
            return smoothedMouth;
        }

        mouthInitialized = false;
        var hostHead = opening.maleVisible.GetBoneTransform(HumanBodyBones.Head);
        return hostHead.position + Vector3.up * .07f + opening.male.forward * .13f;
    }

    IEnumerator PickUpMeal()
    {
        tableTrayCenter = tray.transform.TransformPoint(trayLocalCenter);
        tableSpoonTip = spoon.transform.TransformPoint(spoonLocalTip);
        float tableTrayBottom = tray.GetComponentsInChildren<Renderer>(true).FirstBounds().min.y;
        Vector3? tried = null;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            if (!RitualTableTransfer.TryPositionNear(opening, tableTrayCenter, tried, out var pickupPoint))
            {
                Block("No reachable new position for picking up the food");
                yield break;
            }
            yield return Move(pickupPoint);
            if (Failure != null) yield break;
            if (!RitualTableTransfer.MovedToAnotherStand(opening.female.position, tried))
            {
                Block("Host returned to the previous food pickup position");
                yield break;
            }
            tried = opening.female.position;
            yield return Face(tableTrayCenter);
            tableTrayGrip = new Vector3(tableTrayCenter.x, tableTrayBottom + .025f, tableTrayCenter.z)
                - opening.female.forward * .06f - opening.female.right * .065f;
            BeginMealPose();
            SetStage("ReachForFood");
            for (float t = 0f; t < .35f; t += Time.deltaTime)
            {
                pickupLean = Mathf.SmoothStep(0f, 1f, t / .35f);
                yield return null;
            }
            pickupLean = 1f;
            var animator = opening.femaleVisible;
            reachStartLeft = RitualPropGrip.Center(animator, true);
            reachStartRight = RitualPropGrip.Center(animator, false);
            reachingForFood = true;
            for (float t = 0f; t < .5f; t += Time.deltaTime)
            {
                pickupReach = Mathf.SmoothStep(0f, 1f, t / .5f);
                yield return null;
            }
            pickupReach = 1f;
            float deadline = Time.time + 1.8f;
            // Wait for the solved hands, rather than a fixed point in the animation.
            do { yield return null; }
            while (Time.time < deadline && pickupContactError > .09f);
            reachingForFood = false;
            if (pickupContactError <= .09f) break;

            ik.SetHandTarget(true, null, false, 0);
            ik.SetHandTarget(false, null, false, 0);
            ReleaseMealPose();
            for (; pickupLean > 0f; pickupLean = Mathf.MoveTowards(pickupLean, 0f, Time.deltaTime / .35f))
                yield return null;
            pickupReach = 0f;
            if (attempt == 1)
            {
                Block("Host could not grip the food at the table: " + pickupContactError);
                yield break;
            }
            SetStage("RepositionForFood");
        }

        // The carried copies start at the exact transforms occupied by the table props.
        pickupLift = 0f;
        trayCenterSet = false;
        carrying = true;
        SetStage("LiftFood");
        tableFood.SetActive(false);
        tray.SetActive(true);
        spoon.SetActive(true);
        for (float t = 0f; t < .9f; t += Time.deltaTime)
        {
            pickupLift = Mathf.SmoothStep(0f, 1f, t / .9f);
            pickupLean = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.08f, .8f, t));
            yield return null;
        }
        pickupLift = 1f;
        pickupLean = 0f;
    }

    IEnumerator PutDownMeal()
    {
        yield return Move(RitualTableTransfer.PositionNear(opening, tableTrayCenter));
        if (Failure != null) yield break;
        yield return Face(tableTrayCenter);
        float bottom = tableFood.GetComponentsInChildren<Renderer>(true).FirstBounds().min.y;
        tableTrayGrip = new Vector3(tableTrayCenter.x, bottom + .025f, tableTrayCenter.z)
            - opening.female.forward * .06f - opening.female.right * .065f;
        var tableHandle = tableSpoonTip + spoonRest * (spoonLocalGrip - spoonLocalTip);
        var shoulder = opening.femaleVisible.GetBoneTransform(HumanBodyBones.RightUpperArm);
        pickupHandForward = Vector3.ProjectOnPlane(tableHandle - shoulder.position, Vector3.up).normalized;
        puttingDownFood = true;
        SetStage("LowerFood");
        yield return RitualTableTransfer.Blend(.9f, weight =>
        {
            pickupLift = 1f - weight;
            pickupLean = weight;
        });
        carrying = puttingDownFood = false;
        tray.SetActive(false);
        spoon.SetActive(false);
        tableFood.SetActive(true);
        wristReleaseRemaining = WristReleaseSeconds;
        ik.SetSmoothDuration(.12f);
        ik.SetHandTarget(true, leftGoal, false, 0);
        ik.SetHandTarget(false, rightGoal, false, 0);
        yield return RitualTableTransfer.Blend(.45f, weight => pickupLean = 1f - weight);
        ReleaseMealPose();
    }

    void Update()
    {
        if (!ik || !player || !player.controlledCamera) return;
        bool servingPlayer = participantTarget && (Stage == "PlayerOffering" || Stage == "AwaitFoodReceive"
            || Stage == "AwaitPieceAtMouth" || Stage == "AwaitPlayerResponse" || Stage == "PlayerAcknowledged");
        bool lookAtPlayer = servingPlayer && RitualXRInput.IsTracked(XRNode.Head);
        if (!mealLookTarget)
        {
            if (!lookAtPlayer) return;
            previousMealHeadTarget = ik.headTarget;
            previousMealHeadIK = ik.enableHeadIK;
            previousMealHeadWeight = ik.headWeight;
            previousMealBodyWeight = ik.lookAtBodyWeight;
            mealLookTarget = Target("MealPlayerLook");
            ik.headWeight = 0f;
            ik.lookAtBodyWeight = 0f;
            ik.SetHeadTarget(mealLookTarget);
        }

        if (lookAtPlayer)
            mealLookTarget.position = player.controlledCamera.position - Vector3.up * .035f;
        ik.headWeight = Mathf.MoveTowards(ik.headWeight, lookAtPlayer ? .85f : 0f, Time.deltaTime * 2.5f);
        if (!lookAtPlayer && ik.headWeight <= 0f) EndMealLook();
    }

    void EndMealLook()
    {
        if (!mealLookTarget) return;
        if (ik && ik.headTarget == mealLookTarget)
        {
            ik.SetHeadTarget(previousMealHeadTarget, previousMealHeadIK);
            ik.headWeight = previousMealHeadWeight;
            ik.lookAtBodyWeight = previousMealBodyWeight;
        }
        Destroy(mealLookTarget.gameObject);
        mealLookTarget = null;
    }

    void LateUpdate()
    {
        Quaternion bend = Quaternion.identity;
        Vector3 pivot = Vector3.zero;
        if (pickupLean > 0f)
        {
            var spine = opening.femaleVisible.GetBoneTransform(HumanBodyBones.Spine);
            pivot = spine.position;
            bend = Quaternion.AngleAxis(28f * pickupLean, opening.female.right);
            spine.rotation = bend * spine.rotation;
        }

        if (reachingForFood)
        {
            var forward = opening.female.forward;
            var spoonGrip = spoon.transform.TransformPoint(spoonLocalGrip);
            var shoulder = opening.femaleVisible.GetBoneTransform(HumanBodyBones.RightUpperArm);
            pickupHandForward = Vector3.ProjectOnPlane(spoonGrip - shoulder.position, Vector3.up).normalized;
            if (pickupHandForward.sqrMagnitude < .0001f) pickupHandForward = forward;
            leftGoal.rotation = Quaternion.LookRotation(forward, Vector3.up) * leftAnatomy;
            rightGoal.rotation = Quaternion.LookRotation(pickupHandForward, Vector3.down) * rightAnatomy;
            leftGoal.position = Vector3.Lerp(reachStartLeft, tableTrayGrip, pickupReach) - leftGoal.rotation * leftPalmLocal;
            rightGoal.position = Vector3.Lerp(reachStartRight, spoonGrip, pickupReach) - rightGoal.rotation * rightPalmLocal;
            SetMealTargets(bend, pivot);
            ApplyMealWrists();
            pickupContactError = Mathf.Max(
                Vector3.Distance(RitualPropGrip.Center(opening.femaleVisible, true), tableTrayGrip),
                Vector3.Distance(RitualPropGrip.Center(opening.femaleVisible, false), spoonGrip));
            return;
        }

        if (!carrying || !tray)
        {
            if (wristReleaseRemaining > 0f) BlendReleasedWrists();
            return;
        }
        var direction=selfFeeding||!offering?opening.female.forward:Vector3.ProjectOnPlane((participantTarget?player.controlledCamera.position:opening.male.position)-opening.female.position,Vector3.up).normalized;var hips = opening.femaleVisible.GetBoneTransform(HumanBodyBones.Hips);
        var center = hips.position + Vector3.up * .16f + opening.female.forward * .42f - opening.female.right * .10f;
        if (participantTarget && RitualSession.SelectedGender == Gender.Woman)
        {
            var animator = opening.femaleVisible;
            var shoulder = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var kneeLeft = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg).position;
            var kneeRight = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg).position;
            var forward = opening.female.forward;
            float kneeReach = Mathf.Max(Vector3.Dot(kneeLeft - shoulder.position, forward),
                Vector3.Dot(kneeRight - shoulder.position, forward));
            float bowlReach = Mathf.Clamp(kneeReach + .09f, .43f, .52f);

            center = shoulder.position + forward * bowlReach + opening.female.right * .13f;
            center.y = Mathf.Max(shoulder.position.y - .04f, Mathf.Max(kneeLeft.y, kneeRight.y) + .13f);
        }
        if (!trayCenterSet)
        {
            trayCenter = center;
            trayCenterSet = true;
        }
        trayCenter = Vector3.SmoothDamp(trayCenter, center, ref trayCenterVelocity, .10f);
        center = puttingDownFood ? RitualTableTransfer.ClearTable(tableTrayCenter, trayCenter, pickupLift)
            : Vector3.Lerp(tableTrayCenter, trayCenter, pickupLift);
        tray.transform.position=center-tray.transform.TransformVector(trayLocalCenter);var palmRotation=Quaternion.LookRotation(opening.female.forward,Vector3.up)*leftAnatomy;
        leftGoal.rotation=palmRotation;
        var trayBounds=tray.GetComponentsInChildren<Renderer>().FirstBounds();
        var carrySupport = new Vector3(center.x, trayBounds.min.y - .012f, center.z);
        var support = Vector3.Lerp(tableTrayGrip, carrySupport, pickupLift);
        if (puttingDownFood)
            support = RitualTableTransfer.ClearTable(tableTrayGrip, carrySupport + trayCenter - center, pickupLift);
        leftGoal.position = support - palmRotation * leftPalmLocal;
        var start = center + opening.female.right * .17f + Vector3.up * .14f;
        float travel = offering ? progress : 0f;
        var selfHead = selfFeeding ? opening.femaleVisible.GetBoneTransform(HumanBodyBones.Head) : null;
        var end = selfHead
            ? selfHead.TransformPoint(HostessMouthOffset) + selfHead.forward * HostessSpoonClearance
            : participantTarget && RitualSession.SelectedGender == Gender.Woman ? start : Mouth();
        var tip = Vector3.Lerp(start, end, travel);
        if (selfHead)
        {
            var faceForward = Vector3.ProjectOnPlane(selfHead.forward, Vector3.up).normalized;
            if (faceForward.sqrMagnitude < .01f) faceForward = opening.female.forward;
            // The mesh axis runs from grip to bowl. Turn the bowl inward so the grip stays in front of her.
            float faceYaw = Vector3.SignedAngle(opening.female.forward, faceForward, Vector3.up);
            direction = Quaternion.AngleAxis((faceYaw - 180f) * Mathf.SmoothStep(0f, 1f, travel), Vector3.up)
                * opening.female.forward;
            var lift = (start + end) * .5f + faceForward * .14f
                + opening.female.right * .10f + Vector3.up * .15f;
            tip = Vector3.Lerp(Vector3.Lerp(start, lift, travel), Vector3.Lerp(lift, end, travel), travel);
        }
        else tip.y += Mathf.Sin(travel * Mathf.PI) * .04f;
        tip = puttingDownFood ? RitualTableTransfer.ClearTable(tableSpoonTip, tip + trayCenter - center, pickupLift)
            : Vector3.Lerp(tableSpoonTip, tip, pickupLift);
        spoonTip.position = tip;
        var carrySpoonRotation = Quaternion.FromToRotation(spoonRest * spoonAxis, direction) * spoonRest;
        spoon.transform.rotation = Quaternion.Slerp(spoonRest, carrySpoonRotation, pickupLift);
        if (pickupLift < 1f) direction = Vector3.Slerp(pickupHandForward, direction, pickupLift);
        spoon.transform.position = tip - spoon.transform.TransformVector(spoonLocalTip);
        // The right palm wraps over the handle. Only the supporting left palm faces up.
        rightGoal.rotation = Quaternion.LookRotation(direction, Vector3.down) * rightAnatomy;
        rightGoal.position=spoon.transform.TransformPoint(spoonLocalGrip)-rightGoal.rotation*rightPalmLocal;
        var shoulderR=opening.femaleVisible.GetBoneTransform(HumanBodyBones.RightUpperArm);
        bool keepSpoonWithHost = participantTarget && RitualSession.SelectedGender == Gender.Woman;
        spoonRestBlend = Mathf.MoveTowards(spoonRestBlend, keepSpoonWithHost ? 1f : 0f, Time.deltaTime / .25f);
        float restWeight = Mathf.SmoothStep(0f, 1f, spoonRestBlend);
        var restPosition = shoulderR.position + opening.female.forward * .27f
            + opening.female.right * .04f - Vector3.up * .26f;
        rightGoal.position = Vector3.Lerp(rightGoal.position, restPosition, restWeight);
        MouthError=participantTarget&&RitualSession.SelectedGender==Gender.Male?Vector3.Distance(SpoonTipPosition,ParticipantMouthTarget):0;
        var rightWristTarget = rightGoal.position;
        SetMealTargets(bend, pivot);
        ApplyMealWrists();
        if (restWeight > 0f)
        {
            var palmFrame = rightHeldRotation * Quaternion.Inverse(rightAnatomy);
            var grip = RitualPropGrip.Center(opening.femaleVisible, false);
            var heldRotation = Quaternion.FromToRotation(spoonRest * spoonAxis, palmFrame * Vector3.forward) * spoonRest;
            var plannedGrip = spoon.transform.TransformPoint(spoonLocalGrip);
            spoon.transform.rotation = Quaternion.Slerp(spoon.transform.rotation, heldRotation, restWeight);
            var desiredGrip = Vector3.Lerp(plannedGrip, grip, restWeight);
            spoon.transform.position += desiredGrip - spoon.transform.TransformPoint(spoonLocalGrip);
        }
        HandError = Vector3.Distance(opening.femaleVisible.GetBoneTransform(HumanBodyBones.RightHand).position, rightWristTarget);
    }

    void SetMealTargets(Quaternion bend, Vector3 pivot)
    {
        var animator = opening.femaleVisible;
        var actor = opening.female;
        var shoulderL = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        var shoulderR = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        mealElbowL.position = shoulderL.position - actor.right * .24f + actor.forward * .22f - Vector3.up * .28f;
        mealElbowR.position = shoulderR.position + actor.right * .24f + actor.forward * .22f - Vector3.up * .28f;
        if (pickupLean > 0f)
        {
            // The authored IK is evaluated before LateUpdate bends the torso.
            var inverse = Quaternion.Inverse(bend);
            leftGoal.position = pivot + inverse * (leftGoal.position - pivot);
            rightGoal.position = pivot + inverse * (rightGoal.position - pivot);
            mealElbowL.position = pivot + inverse * (mealElbowL.position - pivot);
            mealElbowR.position = pivot + inverse * (mealElbowR.position - pivot);
        }
        ik.enableIK = true;
        ik.SetHandTarget(true, leftGoal, true, 0);
        ik.SetHandTarget(false, rightGoal, true, 0);
    }

    void ApplyMealWrists()
    {
        float turn = 1f - Mathf.Exp(-Time.deltaTime / .08f);
        leftHeldRotation = Quaternion.Slerp(leftHeldRotation, leftGoal.rotation, turn);
        rightHeldRotation = Quaternion.Slerp(rightHeldRotation, rightGoal.rotation, turn);
        var animator = opening.femaleVisible;
        animator.GetBoneTransform(HumanBodyBones.LeftHand).rotation = leftHeldRotation;
        animator.GetBoneTransform(HumanBodyBones.RightHand).rotation = rightHeldRotation;
        PoseFoodFingers(true, leftHeldRotation * Quaternion.Inverse(leftAnatomy));
        PoseFoodFingers(false, rightHeldRotation * Quaternion.Inverse(rightAnatomy));
    }
    void BeginMealPose()
    {
        previousSmooth=ik.ikSmoothDuration;previousElbowL=ik.leftElbowHint;previousElbowR=ik.rightElbowHint;
        if (!mealElbowL) mealElbowL = Target("MealElbowLeft");
        if (!mealElbowR) mealElbowR = Target("MealElbowRight");
        CapturePalm(true,out leftPalmLocal,out leftAnatomy);CapturePalm(false,out rightPalmLocal,out rightAnatomy);
        leftHeldRotation=opening.femaleVisible.GetBoneTransform(HumanBodyBones.LeftHand).rotation;rightHeldRotation=opening.femaleVisible.GetBoneTransform(HumanBodyBones.RightHand).rotation;
        ik.SetSmoothDuration(Mathf.Min(previousSmooth,.06f));ik.SetHandElbowHint(true,mealElbowL);ik.SetHandElbowHint(false,mealElbowR);mealPoseOwned=true;
    }
    void CapturePalm(bool left,out Vector3 palm,out Quaternion anatomy)
    {
        var a=opening.femaleVisible;var hand=a.GetBoneTransform(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);
        var index=a.GetBoneTransform(left?HumanBodyBones.LeftIndexProximal:HumanBodyBones.RightIndexProximal);
        var little=a.GetBoneTransform(left?HumanBodyBones.LeftLittleProximal:HumanBodyBones.RightLittleProximal);
        palm=hand.InverseTransformPoint((index.position+little.position)*.5f);
        // Cross-product gives the back-of-hand normal on this rig; invert it for a palm-up support frame.
        var normal=Vector3.Cross(index.position-hand.position,little.position-hand.position);if(!left)normal=-normal;
        anatomy=Quaternion.Inverse(Quaternion.LookRotation(palm.normalized,hand.InverseTransformDirection(normal.normalized)));
    }
    void BlendReleasedWrists()
    {
        wristReleaseRemaining = Mathf.Max(0f, wristReleaseRemaining - Time.deltaTime);
        float weight = Mathf.SmoothStep(0f, 1f, wristReleaseRemaining / WristReleaseSeconds);
        var animator = opening.femaleVisible;
        var leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        var rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        leftHand.rotation = Quaternion.Slerp(leftHand.rotation, leftHeldRotation, weight);
        rightHand.rotation = Quaternion.Slerp(rightHand.rotation, rightHeldRotation, weight);
        PoseFoodFingers(true, leftHand.rotation * Quaternion.Inverse(leftAnatomy), weight);
        PoseFoodFingers(false, rightHand.rotation * Quaternion.Inverse(rightAnatomy), weight);
    }

    void PoseFoodFingers(bool left, Quaternion palmFrame, float weight = 1f)
    {
        var a=opening.femaleVisible;
        var first=left?HumanBodyBones.LeftIndexProximal:HumanBodyBones.RightIndexProximal;
        var forward=palmFrame*Vector3.forward;var axis=palmFrame*Vector3.right;
        for(int finger=0;finger<4;finger++)for(int joint=0;joint<2;joint++)
        {
            var bone=a.GetBoneTransform((HumanBodyBones)((int)first+finger*3+joint));
            var next=a.GetBoneTransform((HumanBodyBones)((int)first+finger*3+joint+1));
            if(!bone||!next)continue;
            float curl=left?(joint==0?0:6):(joint==0?55:135);
            var direction=Quaternion.AngleAxis(-curl,axis)*forward;
            var current=next.position-bone.position;
            if (current.sqrMagnitude > .000001f)
            {
                var grip = Quaternion.FromToRotation(current, direction) * bone.rotation;
                bone.rotation = Quaternion.Slerp(bone.rotation, grip, weight);
            }
        }
    }
    void ReleaseMealPose()
    {
        if(!mealPoseOwned||!ik)return;
        if(ik.leftElbowHint==mealElbowL)ik.SetHandElbowHint(true,previousElbowL);
        if(ik.rightElbowHint==mealElbowR)ik.SetHandElbowHint(false,previousElbowR);
        ik.SetSmoothDuration(previousSmooth);mealPoseOwned=false;
    }
    static void CloneMesh(MeshFilter from,Transform parent){var go=new GameObject(from.name);go.transform.SetPositionAndRotation(from.transform.position,from.transform.rotation);go.transform.localScale=from.transform.lossyScale;go.transform.SetParent(parent,true);go.AddComponent<MeshFilter>().sharedMesh=from.sharedMesh;go.AddComponent<MeshRenderer>().sharedMaterials=from.GetComponent<Renderer>().sharedMaterials;}
    Transform Target(string n){var t=new GameObject(n).transform;t.SetParent(transform,false);return t;}
    IEnumerator Move(Vector3 p){var a=opening.female.GetComponent<NavMeshAgent>();NavMeshHit h;var path=new NavMeshPath();if(!NavMesh.SamplePosition(p,out h,.35f,NavMesh.AllAreas)||!NavMesh.CalculatePath(opening.female.position,h.position,NavMesh.AllAreas,path)||path.status!=NavMeshPathStatus.PathComplete){Block("No host feeding route");yield break;}a.isStopped=false;a.SetPath(path);Bool("Walk",true);float limit=Time.time+25;while(a.pathPending||a.remainingDistance>.08f){if(Time.time>limit){Block("Host feeding movement timed out");yield break;}yield return null;}a.isStopped=true;a.ResetPath();Bool("Walk",false);}
    IEnumerator Face(Vector3 p) => RitualHostMotion.TurnTowards(opening.female, p - opening.female.position);
    void Bool(string name,bool v){foreach(var a in opening.female.GetComponentsInChildren<Animator>(true))foreach(var p in a.parameters)if(p.name==name&&p.type==AnimatorControllerParameterType.Bool){a.SetBool(name,v);break;}}
    void OnDisable(){EndMealLook();pickupLean=0f;reachingForFood=false;wristReleaseRemaining=0f;ReleaseMealPose();if(response)response.Cancel();if(Voice)Voice.Stop();if(FemaleVoice)FemaleVoice.Stop();if(ik){ik.SetHandTarget(true,null,false,0);ik.SetHandTarget(false,null,false,0);}}
}
