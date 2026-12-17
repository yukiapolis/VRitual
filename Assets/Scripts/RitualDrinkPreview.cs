using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR;

[DefaultExecutionOrder(130)]
public sealed class RitualDrinkPreview : MonoBehaviour
{
    public RitualOpeningPreview opening;
    public RitualSecondBowPreview secondRitual;
    public RitualMealResponse response;
    public GameObject tableCup;
    public string Stage {get; private set;}="WaitingForSecondRitual";
    public string Failure {get; private set;}
    public int DrinkingCount {get; private set;}
    public bool PlayerSkippedDrink { get; private set; }
    public bool HasAudibleDrinkCue =>
        (hostSipAudio && hostSipAudio.isPlaying) || (cupWaterAudio && cupWaterAudio.isPlaying)
        || Stage == "PlayerDrinking" || (Stage == "AwaitCupAtMouth" && SipHold >= .35f);
    public float SipHold {get; private set;}
    public float DrinkingProgress {get;private set;}
    public float LowerHold {get; private set;}
    public Vector3 PlayerMouth=>Mouth(true);
    public float CupHalfHeight=>halfHeight;
    const float DrinkDuration = 2f;
    AudioSource hostSipAudio, cupWaterAudio;
    float sipHeight, trackedSipHeight, cupGripRadius;
    float hostCarryGripBlend, cupTableLean;
    bool placingCup;
    Transform carryElbow, previousCarryElbow;
    Vector3 trackedPalmOffset, receivedCupCenter;
    Quaternion hostGripToBone, hostCupWristRotation;
    bool hostCupWristActive;
    bool hasHostGripFrame, reachingForTableCup;
    float receivedAt;
    Transform trackedWrist;
    FemaleHandTrackingPreview receiverHands;
    float handLostAt = -1f;
    bool CupHandLost => handLostAt >= 0f && Time.unscaledTime - handLostAt >= 2f;
    bool reachingBack, sipReachBlocked;
    Transform drinkLook, previousHeadTarget;
    bool previousHeadIK;
    GameObject cupReturnMarker;
    public Vector3 CupReturnTarget { get; private set; }
    public int CompletionCount {get; private set;}
    public bool CupHeld=>cup&&cup.activeSelf;
    public Vector3 CupCenter=>cup?cup.transform.TransformPoint(localCenter):Vector3.zero;
    public float HostHandError {get; private set;}
    public float RimError {get; private set;}
#if UNITY_EDITOR
    [System.NonSerialized] public bool editorReceiveInput;
#endif
    PlayerController player;UniversalIKController ik;GameObject cup;Transform grip;
    Vector3 localCenter,center;float halfHeight;Quaternion restRotation;
    bool carrying,received,leftRecipient;Transform heldHand;
    void SetStage(string stage){Stage=stage;Debug.Log("[DrinkPreview] "+stage,this);}
    void Block(string text)
    {
        Failure = text;
        SetStage("Blocked");
        ResetCup();
        if (response)
        {
            response.Cancel();
            response.ShowInstruction("The host could not complete the drink. Please restart the experience.", immediate: true);
        }
        Debug.LogError("[DrinkPreview] " + text, this);
    }

    void ResetCup()
    {
        reachingForTableCup = reachingBack = carrying = false;
        hostCarryGripBlend = cupTableLean = 0f;
        placingCup = false;
        hostCupWristActive = false;
        UpdateCarryArm(false);
        EndDrinkLook();
        if (hostSipAudio) hostSipAudio.Stop();
        if (cupWaterAudio) cupWaterAudio.Stop();
        heldHand = trackedWrist = null;
        if (ik) ik.SetHandTarget(false, null, false, 0);
        if (cup) cup.SetActive(false);
        if (cupReturnMarker) cupReturnMarker.SetActive(false);
        if (tableCup) tableCup.SetActive(true);
    }
    IEnumerator Start()
    {
        while(secondRitual.Stage!="Complete")
        {
            if(secondRitual.Failure!=null){Block("Second ritual failed");yield break;}
            yield return null;
        }
        yield return RunDrink();
    }
#if UNITY_EDITOR
    public void BeginLocalTest(){StopAllCoroutines();StartCoroutine(RunDrink());}
#endif
    IEnumerator RunDrink()
    {
        player=FindFirstObjectByType<PlayerController>();
        if(!player||!tableCup||!response){Block("Missing cup, player or response gate");yield break;}
        response.Cancel();
        ik=opening.femaleVisible.GetComponent<UniversalIKController>();
        cup=new GameObject("DrinkCup_VisualOnly");
        foreach(var mesh in tableCup.GetComponentsInChildren<MeshFilter>(true))
        {
            var renderer=mesh.GetComponent<Renderer>();if(!renderer)continue;
            var go=new GameObject(mesh.name);go.transform.SetPositionAndRotation(mesh.transform.position,mesh.transform.rotation);
            go.transform.localScale=mesh.transform.lossyScale;go.transform.SetParent(cup.transform,true);
            go.AddComponent<MeshFilter>().sharedMesh=mesh.sharedMesh;go.AddComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials;
        }
        var renderers=cup.GetComponentsInChildren<Renderer>();
        if(renderers.Length==0){Block("Cup has no mesh visual");yield break;}
        var bounds=renderers.FirstBounds();localCenter=cup.transform.InverseTransformPoint(bounds.center);halfHeight=bounds.extents.y;
        cupGripRadius = Mathf.Clamp(Mathf.Min(bounds.extents.x, bounds.extents.z), .025f, .09f);
        hasHostGripFrame = FemaleHandTrackingPreview.TryGripToBone(opening.femaleVisible, false, out hostGripToBone);
        PrepareDrinkingAudio();
        restRotation=cup.transform.rotation;cup.SetActive(false);grip=new GameObject("DrinkCupGrip").transform;grip.SetParent(opening.female, false);
        carryElbow = new GameObject("DrinkCarryElbow").transform;
        carryElbow.SetParent(opening.female, false);
        carryElbow.localPosition = new Vector3(.44f, .86f, .11f);
        SetStage("CollectCup");
        if (RitualHostMotion.BeginStanding(opening.female))
            yield return new WaitForSeconds(1.2f);
        center = bounds.center;
        yield return PickUpFromTable(center);
        if (Failure != null) yield break;
        tableCup.SetActive(false);
        cup.SetActive(true);
        carrying = true;
        var pickupCenter = center;
        yield return RitualTableTransfer.Blend(.65f, weight =>
        {
            cupTableLean = 1f - weight;
            center = RitualTableTransfer.ClearTable(pickupCenter, CarryCenter(), weight);
        });
        SetStage("CarryingCup");
        var forward=Vector3.ProjectOnPlane(opening.male.forward,Vector3.up).normalized;
        var hostPoint=opening.male.position+forward*.38f;
        yield return Move(hostPoint-Vector3.Cross(Vector3.up,forward)*.56f);if(Failure!=null)yield break;
        yield return Face(hostPoint);SetStage("HostOffering");
        yield return Present(false);if(Failure!=null)yield break;
        SetStage("HostDrinking");
        if (hostSipAudio) hostSipAudio.Play();
        yield return TiltAndHold(false, DrinkDuration);
        SetStage("HostRetracting");yield return Retract();
        var seat=RitualArrivalPlacement.SeatPosition(player);seat.y=0;
        var toHosts=Vector3.ProjectOnPlane(opening.male.position-seat,Vector3.up).normalized;
        var seatRight = RitualArrivalPlacement.SeatRight(player);
        var approach = RitualSession.SelectedGender == Gender.Male
            ? seat + toHosts * .36f + seatRight * .34f
            : seat + toHosts * .60f + seatRight * .55f;
        SetStage("PlayerApproach");yield return Move(approach);if(Failure!=null)yield break;
        yield return Face(seat);
        if(RitualSession.SelectedGender==Gender.Male)
        {
            yield return OfferMaleGuest();
        }
        else
        {
            yield return OfferFemaleGuest(approach, seat);
            if (Failure != null) yield break;
        }
        PlayerSkippedDrink = RitualSession.SelectedGender == Gender.Male && DrinkingProgress < 1f;
        response.ClearFeedback();
        if (PlayerSkippedDrink)
        {
            SetStage("PlayerDrinkSkipped");
            response.ShowInstruction("I can let her take the cup back and keep watching.", immediate: true);
            yield return new WaitForSecondsRealtime(2.4f);
        }
        else
        {
            DrinkingCount++;
            SetStage("PlayerFinished");
            yield return new WaitForSeconds(.4f);
        }
        SetStage("PlayerRetracting");heldHand=null;
        if (RitualSession.SelectedGender != Gender.Male) yield return Retract();
        response.ClearFeedback();
        Bool("DunXia",false);yield return new WaitForSeconds(.8f);
        SetStage("ReturnCup");
        yield return PutDownCup(bounds.center);
        if (Failure != null) yield break;
        yield return Move(opening.femaleSeat.position);if(Failure!=null)yield break;
        yield return Face(seat);Bool("SitDown",true);yield return new WaitForSeconds(1);
        CompletionCount++;SetStage("Complete");
    }
    IEnumerator OfferFemaleGuest(Vector3 approach, Vector3 seat)
    {
        receiverHands = player.playerAnimator.GetComponent<FemaleHandTrackingPreview>();
        if (!receiverHands) { Block("Missing player hand tracking for the drink"); yield break; }

        // Reoffer below the mouth. If the sip already counted, resume at the return.
        var offeredCenter = new Vector3(seat.x, Mathf.Max(.22f, Mouth(true).y - halfHeight - .28f), seat.z)
            + RitualArrivalPlacement.SeatForward(player) * .32f
            + RitualArrivalPlacement.SeatRight(player) * .06f;
        bool reoffering = false, sipped = false, lowered = false;
        while (true)
        {
            bool returningAfterRecovery = reoffering && sipped;
            yield return PresentFemaleCup(offeredCenter, reoffering);
            if (Failure != null) yield break;
            if (returningAfterRecovery) lowered = true;

            if (!sipped)
            {
                Bool("DunXia", false);
                yield return new WaitForSeconds(.55f);
                var away = Vector3.ProjectOnPlane(opening.female.position - seat, Vector3.up).normalized;
                yield return Move(approach + away * .32f);
                if (Failure != null) yield break;
                yield return Face(seat);
                SetStage("AwaitCupAtMouth");
                yield return WaitForCupGesture(() => SipHold >= .6f, "Should I lift the cup to my lips?", recoverSip: true);
                sipped = SipHold >= .6f;
                if (sipped)
                {
                    if (cupWaterAudio) cupWaterAudio.Play();
                    sipHeight = center.y;
                    trackedSipHeight = TrackedCupCenter().y;
                }
            }

            if (sipped && !CupHandLost && !lowered)
            {
                SetStage("AwaitCupLowered");
                yield return WaitForCupGesture(() => LowerHold >= .35f, "Should I lower the cup now?");
                lowered = LowerHold >= .35f;
            }

            if (sipped && lowered && !CupHandLost)
            {
                yield return TakeBackCup(approach, seat, offeredCenter);
                if (Failure != null || !heldHand) yield break;
            }

            heldHand = trackedWrist = null;
            reachingBack = false;
            handLostAt = -1f;
            if (cupReturnMarker) cupReturnMarker.SetActive(false);
            SetStage("RecoveringCupTracking");
            response.ShowInstruction(sipReachBlocked
                ? "Could I try taking the cup with my other hand?"
                : "Should I take the cup when she offers it again?", immediate: true);
            sipReachBlocked = false;
            Bool("DunXia", false);
            yield return Retract();
            SetStage("PlayerApproach");
            yield return Move(approach);
            if (Failure != null) yield break;
            yield return Face(seat);
            reoffering = true;
        }
    }

    IEnumerator PresentFemaleCup(Vector3 offeredCenter, bool reoffering)
    {
        received = false;
        SipHold = LowerHold = 0f;
        Bool("DunXia", true);
        yield return new WaitForSeconds(1);
        var carriedCenter = center;
        SetStage("PresentPlayerCup");
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / .45f);
            center = Vector3.Lerp(carriedCenter, offeredCenter, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        SetStage("AwaitCupReceive");
        response.ShowInstruction(reoffering
            ? "Should I take the cup again?" : "Should I reach out and take the cup?");
        while (!received)
        {
#if UNITY_EDITOR
            if (!editorReceiveInput)
#endif
            ReadHands();
            yield return null;
        }
        heldHand = player.playerAnimator.GetBoneTransform(leftRecipient ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        trackedWrist = leftRecipient ? receiverHands.LeftTarget : receiverHands.RightTarget;
        if (!heldHand || !trackedWrist) { Block("Missing wrist for the selected cup hand"); yield break; }
        receivedCupCenter = CupCenter;
        receivedAt = Time.unscaledTime;
        handLostAt = -1f;
        var palm = RitualPropGrip.Center(player.playerAnimator, leftRecipient);
        trackedPalmOffset = Quaternion.Inverse(heldHand.rotation) * (palm - heldHand.position);
        SetStage("PlayerHoldingCup");
        response.ClearFeedback();
    }

    IEnumerator WaitForCupGesture(System.Func<bool> complete, string instruction, bool recoverSip = false)
    {
        response.ShowInstruction(instruction);
        string lastTrackingHint = "";
        float waited = 0f, blockedReach = 0f, headLost = 0f;
        while (!complete() && !CupHandLost)
        {
            if (recoverSip && !RitualWatchAgain.SuppressInput && ReceivingHandTracked() && Tracked(XRNode.Head))
            {
                float dt = Time.unscaledDeltaTime;
                waited += dt;
                var mouth = Mouth(true);
                bool controllerNear = Vector3.Distance(TrackedCupCenter() + Vector3.up * halfHeight, mouth) < .12f;
                bool cupOutOfReach = Vector3.Distance(CupCenter + Vector3.up * halfHeight, mouth) >= .25f;
                blockedReach = controllerNear && cupOutOfReach ? blockedReach + dt : 0f;
                if (blockedReach >= 1.2f || waited >= 14f)
                {
                    sipReachBlocked = blockedReach >= 1.2f;
                    break;
                }
            }
            else blockedReach = 0f;

            bool needsHead = Stage == "AwaitCupAtMouth" || Stage == "AwaitCupLowered";
            headLost = needsHead && !Tracked(XRNode.Head) ? headLost + Time.unscaledDeltaTime : 0f;
            bool lostHand = handLostAt >= 0f && Time.unscaledTime - handLostAt >= .35f;
            string trackingHint = lostHand ? "Should I bring the hand holding the cup back into view?"
                : headLost >= .35f ? "Can I wait for my headset tracking to return?" : "";
            if (trackingHint != lastTrackingHint)
            {
                lastTrackingHint = trackingHint;
                response.ShowInstruction(trackingHint.Length > 0 ? trackingHint : instruction,
                    immediate: trackingHint.Length > 0);
            }
            yield return null;
        }
        response.ClearFeedback();
    }

    IEnumerator PutDownCup(Vector3 tableCenter)
    {
        yield return Move(RitualTableTransfer.PositionNear(opening, tableCenter));
        if (Failure != null) yield break;
        yield return Face(tableCenter);
        Vector3 start = CupCenter;
        Quaternion startRotation = cup.transform.rotation;
        placingCup = true;
        hostCarryGripBlend = 0f;
        SetStage("LowerCup");
        yield return RitualTableTransfer.Blend(.85f, weight =>
        {
            cupTableLean = weight;
            center = RitualTableTransfer.ClearTable(tableCenter, start, 1f - weight);
            cup.transform.rotation = Quaternion.Slerp(startRotation, restRotation, weight);
        });
        carrying = false;
        placingCup = false;
        cup.SetActive(false);
        tableCup.SetActive(true);
        ik.SetHandTarget(false, null, false, 0);
        hostCupWristActive = false;
        yield return RitualTableTransfer.Blend(.4f, weight => cupTableLean = 1f - weight);
    }

    IEnumerator PickUpFromTable(Vector3 target)
    {
        Vector3? previousStand = null;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            if (attempt > 0) SetStage("RepositionForTableCup");
            if (!RitualTableTransfer.TryPositionNear(opening, target, previousStand, out var stand))
            {
                Block("No reachable new position for picking up the cup");
                yield break;
            }
            yield return Move(stand);
            if (Failure != null) yield break;
            if (!RitualTableTransfer.MovedToAnotherStand(opening.female.position, previousStand))
            {
                Block("Host returned to the previous cup pickup position");
                yield break;
            }
            previousStand = opening.female.position;
            yield return Face(target);
            SetStage("GraspTableCup");
            reachingForTableCup = true;
            yield return RitualTableTransfer.Blend(.55f, weight => cupTableLean = weight);
            float deadline = Time.time + 4f, contact = 0f;
            while (Time.time < deadline && contact < .2f)
            {
                yield return null;
                contact = HostHandError <= .08f ? contact + Time.deltaTime : 0f;
            }
            reachingForTableCup = false;
            if (contact >= .2f) yield break;

            ik.SetHandTarget(false, null, false, 0);
            hostCupWristActive = false;
            yield return RitualTableTransfer.Blend(.35f, weight => cupTableLean = 1f - weight);
        }
        Block("Host could not grip the table cup after repositioning");
    }

    IEnumerator TakeBackCup(Vector3 approach, Vector3 seat, Vector3 target)
    {
        CupReturnTarget = target;
        SetStage("ReturningForPlayerCup");
        BeginDrinkLook();
        yield return Move(approach);
        if (Failure != null) yield break;
        yield return Face(seat);
        EndDrinkLook();

        if (!cupReturnMarker)
        {
            cupReturnMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cupReturnMarker.name = "Cup return target";
            Destroy(cupReturnMarker.GetComponent<Collider>());
            cupReturnMarker.transform.SetParent(transform, true);
            cupReturnMarker.transform.localScale = Vector3.one * .045f;
        }
        cupReturnMarker.transform.position = target;
        cupReturnMarker.SetActive(true);

        for (int attempt = 0; attempt < 2; attempt++)
        {
            Bool("DunXia", true);
            float reachTime = 0f;
            while (reachTime < 3f)
            {
                SetStage("AwaitCupReturnPose");
                yield return WaitForCupGesture(CupAtReturnTarget, "Should I hold the cup at the marker so she can take it?");
                if (CupHandLost) yield break;

                SetStage("TakingCupBack");
                reachingBack = true;
                float contact = 0f, outsideTime = 0f;
                while (reachTime < 3f && outsideTime < .25f && contact < .25f && !CupHandLost)
                {
                    yield return null;
                    if (CupAtReturnTarget(.14f))
                    {
                        outsideTime = 0f;
                        reachTime += Time.deltaTime;
                        contact = HostHandError <= .10f ? contact + Time.deltaTime : 0f;
                    }
                    else outsideTime += Time.deltaTime;
                }
                reachingBack = false;
                if (CupAtReturnTarget(.14f) && contact >= .25f)
                {
                    heldHand = trackedWrist = null;
                    cupReturnMarker.SetActive(false);
                    response.ClearFeedback();
                    yield break;
                }

                ik.SetHandTarget(false, null, false, 0);
                if (CupHandLost) yield break;
            }

            if (attempt == 0)
            {
                SetStage("RepositionForCupReturn");
                Bool("DunXia", false);
                yield return Move(StepTowardCup(target));
                if (Failure != null) yield break;
                yield return Face(seat);
            }
        }
        Block("Host could not take back the cup after repositioning");
    }

    bool CupAtReturnTarget() => CupAtReturnTarget(.10f);

    bool CupAtReturnTarget(float radius) => !RitualWatchAgain.SuppressInput && ReceivingHandTracked()
        && Vector3.Distance(CupCenter, CupReturnTarget) <= radius;

    Vector3 StepTowardCup(Vector3 target) => opening.female.position
        + Vector3.ClampMagnitude(Vector3.ProjectOnPlane(target - opening.female.position, Vector3.up), .16f);

    bool ReceivingHandTracked()
    {
#if UNITY_EDITOR
        if (editorReceiveInput) return true;
#endif
        return receiverHands && Tracked(leftRecipient ? XRNode.LeftHand : XRNode.RightHand)
            && (leftRecipient ? receiverHands.TracksLeftWrist : receiverHands.TracksRightWrist);
    }

    IEnumerator OfferMaleGuest()
    {
        const float followRadius = .22f;
        var arrival = opening.GetComponent<RitualArrivalPlacement>();
        var seatedHead = arrival && arrival.Ready
            ? arrival.CalibratedSeatedHeadPosition
            : RitualArrivalPlacement.SeatPosition(player) + Vector3.up * RitualBodyCalibration.SeatedHeight;
        // Keep the offer within the space around the original seated position.
        for (int attempt = 0; attempt < 2; attempt++)
        {
            SetStage("PlayerOffering");
            const float trackingGrace = .65f;
            float elapsed = 0, contact = 0, sip = 0, trackingLost = 0;
            DrinkingProgress = 0;
            while (elapsed < 6f)
            {
                yield return null;
                if(RitualWatchAgain.SuppressInput) continue;
                if (!Tracked(XRNode.Head))
                {
                    trackingLost += Time.unscaledDeltaTime;
                    if (trackingLost >= trackingGrace) break;
                    continue;
                }

                trackingLost = 0f;
                float dt = Time.deltaTime;
                elapsed += dt;
                var mouth = Mouth(true);
                if (Vector3.Distance(player.controlledCamera.position, seatedHead) > followRadius) break;

                var up = cup.transform.rotation * Quaternion.Inverse(restRotation) * Vector3.up;
                center = Vector3.MoveTowards(center, mouth - up * halfHeight, .38f * dt);
                RimError = Vector3.Distance(center + up * halfHeight, mouth);
                if (RimError > .065f || HostHandError > .15f)
                {
                    if (sip > 0) break;
                    contact = 0;
                    continue;
                }
                contact += dt;
                if (contact < .4f) continue;
                if (sip == 0)
                {
                    response.ClearFeedback();
                    SetStage("PlayerDrinking");
                }
                sip += dt;
                DrinkingProgress = Mathf.Clamp01(sip / DrinkDuration);
                var axis = Vector3.Cross(Vector3.up, RecipientForward(true));
                float tilt = 18f * Mathf.Sin(Mathf.PI * DrinkingProgress);
                cup.transform.rotation = Quaternion.AngleAxis(tilt, axis) * restRotation;
                if (DrinkingProgress >= 1f) break;
            }
            if (DrinkingProgress >= 1f)
            {
                if (cupWaterAudio) cupWaterAudio.Play();
                BeginDrinkLook();
            }
            response.ClearFeedback();
            SetStage("WithdrawingPlayerCup");
            // Move the cup away before waiting for a reaction or offering it again.
            var startCenter = center;
            var startRotation = cup.transform.rotation;
            for (float t = 0; t < 1f; )
            {
                t = Mathf.Min(1f, t + Time.deltaTime);
                float blend = Mathf.SmoothStep(0, 1, t);
                center = Vector3.Lerp(startCenter, CarryCenter(), blend);
                cup.transform.rotation = Quaternion.Slerp(startRotation, restRotation, blend);
                yield return null;
            }
            if (DrinkingProgress >= 1f)
            {
                yield return AcknowledgeMaleDrink();
                yield break;
            }
            if (attempt == 0)
            {
                SetStage("WaitingToReoffer");
                response.ShowInstruction("Should I sit back and wait for her to offer the cup again?");
                float stable = 0;
                float reofferWindow = RitualDelayedHint.DefaultDelaySeconds + 5f;
                for (float t = 0; t < reofferWindow; t += RitualWatchAgain.SuppressInput ? 0f : Time.unscaledDeltaTime)
                {
                    if(RitualWatchAgain.SuppressInput){yield return null;continue;}
                    if (Tracked(XRNode.Head) && Vector3.Distance(player.controlledCamera.position, seatedHead) < .16f)
                        stable += Time.deltaTime;
                    else stable = 0;
                    if (stable >= .5f) break;
                    yield return null;
                }
                response.ClearFeedback();
                if (stable < .5f) yield break;
            }
        }
    }

    IEnumerator AcknowledgeMaleDrink()
    {
        const float minimumPause = .75f;
        const float responseWindow = 2.2f;
        const float gazeHold = .30f;
        var camera = player.controlledCamera;
        var hostHead = opening.femaleVisible.GetBoneTransform(HumanBodyBones.Head);
        SetStage("AwaitDrinkResponse");

        float elapsed = 0f, looking = 0f;
        float? restingPitch = null;
        bool dipped = false, responded = false;
        while (elapsed < responseWindow)
        {
            yield return null;
            if (RitualWatchAgain.SuppressInput) continue;
            float dt = Time.deltaTime;
            elapsed += dt;
            if (!Tracked(XRNode.Head))
            {
                looking = 0f;
                restingPitch = null;
                dipped = false;
                continue;
            }

            drinkLook.position = camera.position;
            var towardHost = hostHead.position + Vector3.up * .05f - camera.position;
            looking = Vector3.Angle(camera.forward, towardHost) <= 22f ? looking + dt : 0f;
            float pitch = Mathf.Asin(Mathf.Clamp(camera.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            restingPitch ??= pitch;
            float drop = restingPitch.Value - pitch;
            if (drop >= 12f) dipped = true;
            responded |= looking >= gazeHold || (dipped && Mathf.Abs(drop) <= 5f);
            if (responded && elapsed >= minimumPause) break;
        }

        if (responded)
        {
            SetStage("HostAcknowledgesDrink");
            const float nodDuration = .65f;
            float nodDepth = Vector3.Distance(hostHead.position, camera.position) * Mathf.Tan(12f * Mathf.Deg2Rad);
            for (float t = 0f; t < nodDuration;)
            {
                t = Mathf.Min(nodDuration, t + Time.deltaTime);
                drinkLook.position = camera.position - Vector3.up * (nodDepth * Mathf.Sin(Mathf.PI * t / nodDuration));
                yield return null;
            }
        }
        EndDrinkLook();
    }

    void BeginDrinkLook()
    {
        previousHeadTarget = ik.headTarget;
        previousHeadIK = ik.enableHeadIK;
        drinkLook = new GameObject("DrinkAcknowledgementLook").transform;
        drinkLook.SetParent(transform, false);
        drinkLook.position = player.controlledCamera.position;
        ik.SetHeadTarget(drinkLook);
    }

    void EndDrinkLook()
    {
        if (!drinkLook) return;
        if (ik && ik.headTarget == drinkLook) ik.SetHeadTarget(previousHeadTarget, previousHeadIK);
        Destroy(drinkLook.gameObject);
        drinkLook = null;
        previousHeadTarget = null;
    }

    void PrepareDrinkingAudio()
    {
        if (!hostSipAudio)
        {
            var hostClip = Resources.Load<AudioClip>("Interaction/Drinking");
            if (hostClip)
            {
                var hostHead = opening.maleVisible.GetBoneTransform(HumanBodyBones.Head);
                hostSipAudio = CreateSipSource(hostHead, "HostDrinkingAudio", hostClip, .65f);
            }
            else Debug.LogWarning("[DrinkPreview] Missing host drinking sound.", this);
        }

        var waterClip = Resources.Load<AudioClip>("Interaction/CupWaterSlosh");
        if (waterClip)
        {
            cupWaterAudio = CreateSipSource(cup.transform, "CupWaterAudio", waterClip, .28f);
            cupWaterAudio.transform.localPosition = localCenter;
        }
        else Debug.LogWarning("[DrinkPreview] Missing cup water sound.", this);
    }

    static AudioSource CreateSipSource(Transform parent, string sourceName, AudioClip clip, float volume)
    {
        var emitter = new GameObject(sourceName);
        emitter.transform.SetParent(parent, false);
        var source = emitter.AddComponent<AudioSource>();
        source.clip = clip;
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.volume = volume;
        return source;
    }

    Vector3 CarryCenter()
    {
        var host = opening.female;
        return host.position + host.forward * .36f + host.right * .22f + Vector3.up * .98f;
    }

    void UpdateCarryArm(bool carryingWhileMoving)
    {
        if (!ik) return;
        ik.SetRightHandPositionFrame(carryingWhileMoving ? opening.female : null);
        if (carryingWhileMoving && ik.rightElbowHint != carryElbow)
        {
            previousCarryElbow = ik.rightElbowHint;
            ik.SetHandElbowHint(false, carryElbow);
        }
        else if (!carryingWhileMoving && carryElbow && ik.rightElbowHint == carryElbow)
        {
            ik.SetHandElbowHint(false, previousCarryElbow);
            previousCarryElbow = null;
        }
    }
    Vector3 Mouth(bool participant)=>participant?player.controlledCamera.position+player.controlledCamera.forward*.10f-Vector3.up*.09f:opening.maleVisible.GetBoneTransform(HumanBodyBones.Head).position+Vector3.up*.07f+opening.male.forward*.12f;
    Vector3 RecipientForward(bool participant)=>participant?Vector3.ProjectOnPlane(player.controlledCamera.forward,Vector3.up).normalized:opening.male.forward;
    IEnumerator Present(bool participant)
    {
        var from=CarryCenter();float t=0;
        while(t<2){t+=Time.deltaTime;center=Vector3.Lerp(from,Mouth(participant)-Vector3.up*halfHeight,Mathf.SmoothStep(0,1,t/2));yield return null;}
        center=Mouth(participant)-Vector3.up*halfHeight;
        float deadline=Time.time+6,held=0;
        while(held<.4f){held=HostHandError<.15f?held+Time.deltaTime:0;if(Time.time>deadline){Block("Cup holding hand cannot reach: "+HostHandError);yield break;}yield return null;}
        RimError=Vector3.Distance(center+Vector3.up*halfHeight,Mouth(participant));
    }
    IEnumerator TiltAndHold(bool participant,float seconds)
    {
        var axis=Vector3.Cross(Vector3.up,RecipientForward(participant)).normalized;float t=0;
        while(t<seconds){t+=Time.deltaTime;if(participant)DrinkingProgress=Mathf.Clamp01(t/seconds);float tilt=Mathf.Sin(Mathf.Clamp01(t/seconds)*Mathf.PI)*18;cup.transform.rotation=Quaternion.AngleAxis(tilt,axis)*restRotation;yield return null;}
        cup.transform.rotation=restRotation;
    }
    IEnumerator Retract(){var from=center;float t=0;while(t<1.6f){t+=Time.deltaTime;center=Vector3.Lerp(from,CarryCenter(),Mathf.SmoothStep(0,1,t/1.6f));yield return null;}center=CarryCenter();}
    public void EvaluateCupReceive(bool leftTracked,bool rightTracked,Vector3 left,Vector3 right)
    {
        if(RitualWatchAgain.SuppressInput || Stage!="AwaitCupReceive")return;
        float rightDistance = rightTracked ? Vector3.Distance(right, CupPalmTarget(CupCenter, false)) : float.PositiveInfinity;
        float leftDistance = leftTracked ? Vector3.Distance(left, CupPalmTarget(CupCenter, true)) : float.PositiveInfinity;
        if (Mathf.Min(rightDistance, leftDistance) > .12f) return;
        received = true;
        leftRecipient = leftDistance < rightDistance;
    }
    public void EvaluateDrinkingPose(float dt,bool tracked,Vector3 cupPosition,Vector3 mouth)
    {
        if(RitualWatchAgain.SuppressInput)return;
        float distance=Vector3.Distance(cupPosition+Vector3.up*halfHeight,mouth);
        bool near = distance < .18f;
        bool lowered = cupPosition.y <= sipHeight-.12f && distance > .22f;
        if(trackedWrist)
        {
            var physicalCenter = TrackedCupCenter();
            float rimDistance = Vector3.Distance(physicalCenter+Vector3.up*halfHeight,mouth);
            near |= rimDistance < .12f && distance < .25f;
            lowered |= physicalCenter.y <= trackedSipHeight-.12f && rimDistance > .22f
                && cupPosition.y < sipHeight-.035f;
        }
        if(Stage=="AwaitCupAtMouth")SipHold=tracked && near ? SipHold+Mathf.Clamp(dt,0,.06f) : 0;
        if(Stage=="AwaitCupLowered")LowerHold=tracked && lowered ? LowerHold+Mathf.Clamp(dt,0,.06f) : 0;
    }
    public Vector3 CupPalmTarget(Vector3 cupCenter, bool left) => cupCenter - PlayerPalmToCup(left);
    Vector3 PlayerPalmToCup(bool left) => RitualArrivalPlacement.SeatRight(player) * (left ? cupGripRadius : -cupGripRadius);
    Vector3 TrackedCupCenter() => trackedWrist
        ? trackedWrist.position + trackedWrist.rotation * trackedPalmOffset + PlayerPalmToCup(leftRecipient)
        : CupCenter;
    void ReadHands()
    {
        var hands = player.playerAnimator.GetComponent<FemaleHandTrackingPreview>();
        if (!hands) return;
        EvaluateCupReceive(Tracked(XRNode.LeftHand) && hands.TracksLeftWrist,
            Tracked(XRNode.RightHand) && hands.TracksRightWrist,
            RitualPropGrip.Center(player.playerAnimator, true), RitualPropGrip.Center(player.playerAnimator, false));
    }
    static bool Tracked(XRNode side)=>RitualXRInput.IsTracked(side);
    void LateUpdate()
    {
        if (drinkLook && (Stage == "WithdrawingPlayerCup" || Stage == "ReturningForPlayerCup"))
            drinkLook.position = player.controlledCamera.position;
        var lean = cupTableLean > 0f ? new RitualTableTransfer.Lean(opening, cupTableLean) : default;
        if ((!carrying && !reachingForTableCup) || !cup) return;
        bool hostCarrying = carrying && !heldHand && !placingCup
            && (Stage == "CarryingCup" || Stage == "PlayerApproach" || Stage == "ReturnCup");
        if (hostCarrying) center = CarryCenter();
        else UpdateCarryArm(false);
        hostCarryGripBlend = heldHand ? 0f
            : Mathf.MoveTowards(hostCarryGripBlend, hostCarrying ? 1f : 0f, Time.deltaTime / .15f);
        bool handTracked = heldHand && ReceivingHandTracked();
        if (heldHand)
        {
            if (handTracked)
            {
                if (handLostAt >= 0f)
                {
                    receivedCupCenter = center;
                    receivedAt = Time.unscaledTime;
                }
                handLostAt = -1f;
                var palm = RitualPropGrip.Center(player.playerAnimator, leftRecipient);
                float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - receivedAt) / .16f));
                center = Vector3.Lerp(receivedCupCenter, palm + PlayerPalmToCup(leftRecipient), blend);
            }
            else if (handLostAt < 0f) handLostAt = Time.unscaledTime;
        }
        cup.transform.position=center-cup.transform.TransformVector(localCenter);
        if(heldHand){
            EvaluateDrinkingPose(Time.unscaledDeltaTime, handTracked && Tracked(XRNode.Head), CupCenter, Mouth(true));
            if (!reachingBack || !handTracked)
            {
                hostCupWristActive = false;
                ik.SetHandTarget(false, null, false, 0);
                return;
            }
        }
        var gripCenter = reachingBack
            ? CupReturnTarget + Vector3.ClampMagnitude(center - CupReturnTarget, .14f) : center;
        var direction = Vector3.ProjectOnPlane(gripCenter - opening.female.position, Vector3.up).normalized;
        if (direction.sqrMagnitude < .01f) direction = opening.female.forward;
        var cupTilt = cup.transform.rotation * Quaternion.Inverse(restRotation);
        var contact = gripCenter - cupTilt * direction * cupGripRadius;
        var hand = opening.femaleVisible.GetBoneTransform(HumanBodyBones.RightHand);
        if (hasHostGripFrame && hand)
        {
            if (!hostCupWristActive) hostCupWristRotation = hand.rotation;
            hostCupWristActive = true;
            var desired = Quaternion.LookRotation(Vector3.up, -direction) * hostGripToBone;
            // The carry animation supplies the arm posture; only correct its wrist within that reach.
            var gripRotation = Quaternion.RotateTowards(hand.rotation, desired, 35f);
            hostCupWristRotation = Quaternion.Slerp(hostCupWristRotation, gripRotation,
                1f - Mathf.Exp(-Time.deltaTime / .10f));
            hand.rotation = hostCupWristRotation;
        }
        grip.position = RitualPropGrip.WristForGrip(opening.femaleVisible, false, contact);
        if (cupTableLean > 0f) grip.position = lean.BeforeLean(grip.position);
        ik.enableIK = true;
        ik.SetHandTarget(false, grip, true, 0);
        if (hostCarrying) UpdateCarryArm(true);
        var hostPalm = RitualPropGrip.Center(opening.femaleVisible, false);
        HostHandError = Vector3.Distance(hostPalm, contact);
        // Small alignment corrections keep the cup against the palm without dragging it through the torso.
        cup.transform.position += Vector3.ClampMagnitude(hostPalm - contact, .035f) * hostCarryGripBlend;
    }
    IEnumerator Move(Vector3 target){var a=opening.female.GetComponent<NavMeshAgent>();NavMeshHit hit;var path=new NavMeshPath();if(!NavMesh.SamplePosition(target,out hit,.35f,NavMesh.AllAreas)||!NavMesh.CalculatePath(opening.female.position,hit.position,NavMesh.AllAreas,path)||path.status!=NavMeshPathStatus.PathComplete){Block("No drinking route");yield break;}a.isStopped=false;a.SetPath(path);Bool("Walk",true);float deadline=Time.time+25;while(a.pathPending||a.remainingDistance>.08f){if(Time.time>deadline){Block("Drinking route timed out");yield break;}yield return null;}a.isStopped=true;a.ResetPath();Bool("Walk",false);}
    IEnumerator Face(Vector3 target) => RitualHostMotion.TurnTowards(opening.female, target - opening.female.position);
    void Bool(string name,bool value){foreach(var a in opening.female.GetComponentsInChildren<Animator>(true))foreach(var p in a.parameters)if(p.name==name&&p.type==AnimatorControllerParameterType.Bool){a.SetBool(name,value);break;}}
    void OnDisable(){if(response)response.Cancel();ResetCup();}
}
