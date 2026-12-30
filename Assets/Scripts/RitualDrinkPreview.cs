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
    Vector3 receivedCupCenter;
    float sipRadius;
    // The circular cup stays upright in the guest's hand. Use the player-facing
    // edge even when the authored SipPoint faces away at the tray's dock yaw.
    Vector3 PlayerLipOffset => Vector3.up*halfHeight - RitualArrivalPlacement.SeatForward(player)*sipRadius;
    public Vector3 PlayerSipCenter => PlayerMouth - PlayerLipOffset;
    Quaternion hostGripToBone, hostCupWristRotation;
    bool hostCupWristActive;
    bool hasHostGripFrame, reachingForTableCup;
    float receivedAt;
    Transform trackedWrist;
    FemaleHandTrackingPreview receiverHands;
    float handLostAt = -1f;
    bool CupHandLost => handLostAt >= 0f && Time.unscaledTime - handLostAt >= 2f;
    bool reachingBack, chosenLeft;
    public float ReturnContact { get; private set; }
    public Vector3 CupReturnTarget { get; private set; }
    public int CompletionCount {get; private set;}
    public bool CupHeld => cup && carrying;
    public Vector3 CupCenter=>cup?cup.transform.TransformPoint(localCenter):Vector3.zero;
    public float HostHandError {get; private set;}
    public float RimError {get; private set;}
#if UNITY_EDITOR
    [System.NonSerialized] public bool editorReceiveInput;
#endif
    PlayerController player;UniversalIKController ik;GameObject cup;Transform grip;
    Vector3 localCenter,center;float halfHeight;Quaternion restRotation;
    bool carrying,received,leftRecipient;Transform heldHand;
    public bool OfferReady => Stage=="PlayerOffering" || Stage=="AwaitCupReceive";
    public bool HasSipped { get; private set; }
    public bool GuestHolding => heldHand;
    public bool GuestLeft => heldHand && leftRecipient;
    public int OfferCount { get; private set; }
    public int TransferCount { get; private set; }
    public int TrackingRecoveryCount { get; private set; }
    public int HandSwitchCount { get; private set; }
    public bool HintVisible { get; private set; }
    public string SkipSource { get; private set; } = "None";
    public bool CanSkip => inviting && !Declined && Failure==null;
    bool Declined => SkipSource!="None";
    bool inviting, recovering, collectingReleased, maleGuest;
    bool declineLeft, declineRight;
    float idle, pickupHeight;
    Reach leftReach, rightReach;

    // Arm independently for each invitation, hand and tracking interval.
    // Motion is measured in world space so a cup moving over a parked hand
    // cannot count as a new reach, including during a change of hands.
    struct Reach
    {
        bool outside, settling, buttonReady;
        Vector3 start, still;
        float hold;
        public bool Sample(bool tracked, bool button, bool male, Vector3 palm, Vector3 target)
        {
            if (!tracked) { this=default; return false; }
            bool pressed=buttonReady && button;
            buttonReady=!button;
            float gap=Vector3.Distance(palm,target);
            if (pressed && (male || gap<=.12f)) return true;
            if (gap>.12f)
            {
                if (!outside || gap>.16f && Vector3.Distance(start,target)<gap) start=palm;
                outside=true;
                settling=false;
                return false;
            }
            if (!outside || Vector3.Distance(start,palm)<.045f || Vector3.Distance(start,target)<gap+.025f ||
                male && palm.y-start.y<.03f)
            {
                settling=false;
                return false;
            }
            if (!settling || Vector3.Distance(still,palm)>.032f)
            {
                still=palm;
                settling=true;
                hold=0f;
            }
            hold+=Mathf.Min(.06f,Time.unscaledDeltaTime);
            return hold>=.30f;
        }
    }

    bool HeadTracked => Tracked(XRNode.Head) && RitualBodyCalibration.Height(player.controlledCamera,player.playerRigRoot)>.25f;
    bool TrackedHand(bool left) => receiverHands && Tracked(left?XRNode.LeftHand:XRNode.RightHand)
        && (left?receiverHands.TracksLeftWrist:receiverHands.TracksRightWrist);
    Vector3 Palm(bool left)
    {
        var target=left?receiverHands.LeftTarget:receiverHands.RightTarget;
        return target.position+RitualPropGrip.TrackedPalmOffset(player.playerAnimator,left,target);
    }
    static bool NewDecline(XRNode side, ref bool armed)
    {
        if (!RitualXRInput.TryGreetingDecline(side,out bool down)) { armed=false; return false; }
        bool edge=armed && down;
        armed=!down;
        return edge;
    }
    [ContextMenu("Phase 6.4/Skip the drink")]
    public void SkipByFacilitator() => Decline("Facilitator");
    void Decline(string source)
    {
        if (!CanSkip) return;
        SkipSource=source;
        ClearHint();
        Debug.Log($"[DrinkPreview] Skip={source} stage={Stage} sipped={HasSipped} offers={OfferCount}",this);
    }
    void ClearHint()
    {
        idle=0;
        if (HintVisible && response) response.ClearFeedback();
        HintVisible=false;
    }
    void Help(string text, bool progress=false)
    {
        if (progress || Declined || !HeadTracked || RitualWatchAgain.SuppressInput)
        {
            ClearHint();
            return;
        }
        idle+=Time.unscaledDeltaTime;
        if (HintVisible || idle<15f) return;
        response.ShowInstruction(text,immediate:true);
        HintVisible=true;
    }
    void SetStage(string stage)
    {
        ClearHint();
        leftReach=rightReach=default;
        Stage=stage;
        Debug.Log("[DrinkPreview] "+stage,this);
    }
    RitualPoseLimb servingArm;
    bool servingPose;
    float lowOffer;
    void RestoreServingArm()
    {
        if (!servingPose) return;
        servingArm.Restore();
        servingPose=false;
    }

    void Update()
    {
        RestoreServingArm();
        if (!CanSkip) return;
        if (RitualWatchAgain.SuppressInput)
        {
            declineLeft=declineRight=false;
            leftReach=rightReach=default;
            ClearHint();
            return;
        }
        bool left=NewDecline(XRNode.LeftHand,ref declineLeft);
        bool right=NewDecline(XRNode.RightHand,ref declineRight);
        if (left || right) Decline("Player");
#if ENABLE_INPUT_SYSTEM
        var keyboard=UnityEngine.InputSystem.Keyboard.current;
        if (keyboard!=null && keyboard.f8Key.wasPressedThisFrame) SkipByFacilitator();
#endif
        if (!CanSkip) return;
        if (!HeadTracked)
        {
            leftReach=rightReach=default;
            ClearHint();
            return;
        }
#if UNITY_EDITOR
        if (editorReceiveInput) return;
#endif
        if (OfferReady) ReadHands();
        else if (heldHand && !recovering && (!reachingBack || Stage=="AwaitCupReturnPose")) TrySwitch();
    }
    bool TryReach(bool left, bool tracked, Vector3 palm)
    {
        var side=left?XRNode.LeftHand:XRNode.RightHand;
        bool button=false;
        if (tracked)
        {
            if (maleGuest) button=RitualXRInput.PrimaryPressed(side);
            else RitualXRInput.TryGripPressed(side,out button);
        }
        var target=CupPalmTarget(CupCenter,left);
        return left?leftReach.Sample(tracked,button,maleGuest,palm,target)
            :rightReach.Sample(tracked,button,maleGuest,palm,target);
    }
    void TrySwitch()
    {
        bool next=!leftRecipient;
        bool tracked=TrackedHand(next);
        if (!TryReach(next,tracked,tracked?Palm(next):Vector3.zero)) return;
        if (ReceivingHandTracked() && RitualXRInput.TryGripPressed(leftRecipient?XRNode.LeftHand:XRNode.RightHand,out bool gripping)
            && gripping && (!RitualXRInput.TryGripPressed(next?XRNode.LeftHand:XRNode.RightHand,out bool newGrip) || !newGrip)) return;
        AssignHand(next);
    }
    void AssignHand(bool left)
    {
        if (!heldHand) pickupHeight=CupCenter.y;
        else if (leftRecipient!=left) HandSwitchCount++;
        leftRecipient=left;
        heldHand=player.playerAnimator.GetBoneTransform(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);
        trackedWrist=left?receiverHands.LeftTarget:receiverHands.RightTarget;
        if (!heldHand || !trackedWrist) { Block("Missing cup wrist"); return; }
        RitualHaptics.Pulse(left,RitualHaptics.Cue.CupGrip);
        ResetSlosh();
        receivedCupCenter=CupCenter;
        receivedAt=Time.unscaledTime;
        handLostAt=-1f;
        recovering=false;
        leftReach=rightReach=default;
        ClearHint();
    }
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
        ResetSlosh();
        reachingForTableCup = reachingBack = carrying = false;
        hostCarryGripBlend = cupTableLean = 0f;
        placingCup = false;
        hostCupWristActive = false;
        UpdateCarryArm(false);
        inviting=recovering=collectingReleased=false;
        ClearHint();
        if (hostSipAudio) hostSipAudio.Stop();
        if (cupWaterAudio) cupWaterAudio.Stop();
        heldHand = trackedWrist = null;
        if (ik) ik.SetHandTarget(false, null, false, 0);
        if (cup && opening && opening.Space && opening.Space.Props && !opening.Space.Props.CupDocked)
            RitualPropSet.Dock(cup.transform,opening.Space.Props.CupSlot);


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
        receiverHands=player.playerAnimator.GetComponent<FemaleHandTrackingPreview>();
        maleGuest=RitualSession.SelectedGender==Gender.Male;
        if (!receiverHands) { Block("Missing player hand tracking for the drink"); yield break; }
        ik=opening.femaleVisible.GetComponent<UniversalIKController>();
        cup = opening.Space.Props.cup.gameObject;
        var liquid=cup.transform.Find("Visual/DrinkLiquid");
        if (liquid && liquid.TryGetComponent<Renderer>(out var surface))
        {
            waterSurface=liquid;
            restSurfacePosition=liquid.localPosition;
            restSurfaceRotation=liquid.localRotation;
            surfacePivot=cup.transform.InverseTransformPoint(surface.bounds.center);
        }
        var rim = cup.transform.Find("RimCenter");
        var bottom = cup.transform.Find("BaseContact");
        var tableCenter = (rim.position + bottom.position) * .5f;
        localCenter = cup.transform.InverseTransformPoint(tableCenter);
        halfHeight = Vector3.Distance(rim.position,bottom.position) * .5f;
        sipRadius = Vector3.ProjectOnPlane(cup.transform.Find("SipPoint").position-rim.position,cup.transform.up).magnitude;
        cupGripRadius = Vector3.Distance(cup.transform.Find("GripLeft").position,cup.transform.Find("GripRight").position)*.5f;
        hasHostGripFrame = FemaleHandTrackingPreview.TryGripToBone(opening.femaleVisible, false, out hostGripToBone);
        PrepareDrinkingAudio();
        restRotation=cup.transform.rotation;grip=new GameObject("DrinkCupGrip").transform;grip.SetParent(opening.female, false);
        carryElbow = new GameObject("DrinkCarryElbow").transform;
        carryElbow.SetParent(opening.female, false);
        carryElbow.localPosition = new Vector3(.44f, .86f, .11f);
        SetStage("CollectCup");
        if (RitualHostMotion.BeginStanding(opening.female))
            yield return new WaitForSeconds(1.2f);
        center = tableCenter;
        yield return PickUpFromTable(center);
        if (Failure != null) yield break;
        cup.transform.SetParent(opening.Space.transform,true);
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
        yield return Move(opening.Space.HostServicePoint);if(Failure!=null)yield break;
        yield return Face(hostPoint);SetStage("HostOffering");
        yield return Present(false);if(Failure!=null)yield break;
        SetStage("HostDrinking");
        if (hostSipAudio) hostSipAudio.Play();
        yield return TiltAndHold(false, DrinkDuration);
        SetStage("HostRetracting");yield return Retract();
        var seat=RitualArrivalPlacement.SeatPosition(player);
        var approach = opening.Space.ServePlayer.position;
        inviting=true;
        SetStage("PlayerApproach");yield return Move(approach);if(Failure!=null)yield break;
        yield return Face(seat);
        if (maleGuest) yield return OfferMaleGuest();
        else if (!Declined) yield return OfferFemaleGuest(approach,seat);
        if (Failure!=null) yield break;
        inviting=false;
        PlayerSkippedDrink=!HasSipped;
        response.ClearFeedback();
        if (HasSipped) DrinkingCount++;
        SetStage(HasSipped?"PlayerFinished":"PlayerDrinkSkipped");
        Debug.Log($"[DrinkPreview] sipped={HasSipped} skipped={PlayerSkippedDrink} skip={SkipSource} offers={OfferCount} switches={HandSwitchCount} recoveries={TrackingRecoveryCount}",this);
        yield return new WaitForSeconds(.4f);
        SetStage("PlayerRetracting");heldHand=null;
        if (RitualSession.SelectedGender != Gender.Male) yield return Retract();
        response.ClearFeedback();
        Bool("DunXia",false);yield return new WaitForSeconds(.8f);
        SetStage("ReturnCup");
        yield return PutDownCup(tableCenter);
        if (Failure != null) yield break;
        yield return Move(opening.femaleSeat.position);if(Failure!=null)yield break;
        yield return Face(seat);Bool("SitDown",true);yield return new WaitForSeconds(1);
        CompletionCount++;SetStage("Complete");
    }
    IEnumerator OfferFemaleGuest(Vector3 approach, Vector3 seat)
    {
        var offeredCenter=new Vector3(seat.x,Mathf.Max(seat.y+.22f,Mouth(true).y-halfHeight-.145f),seat.z)
            + RitualArrivalPlacement.SeatForward(player)*.32f + RitualArrivalPlacement.SeatRight(player)*.06f;
        CupReturnTarget=offeredCenter;
        Bool("DunXia",true);
        yield return new WaitForSeconds(1);
        if (Declined) yield break;
        SetStage("PresentPlayerCup");
        var from=center;
        yield return RitualTableTransfer.Blend(.45f,t=>center=Vector3.Lerp(from,offeredCenter,t));
        if (Declined) yield break;
        OfferCount++;
        yield return WaitForReach();
        if (Failure!=null || !heldHand) yield break;

        Bool("DunXia",false);
        yield return new WaitForSeconds(.55f);
        var away=Vector3.ProjectOnPlane(opening.female.position-seat,Vector3.up).normalized;
        if (!Declined)
        {
            yield return Move(approach+away*.32f);
            if (Failure!=null) yield break;
            yield return Face(seat);
        }

        while (!HasSipped && !Declined)
        {
            if (CupHandLost)
            {
                yield return RecoverHand();
                if (Failure!=null || Declined) break;
            }
            SetStage("AwaitCupAtMouth");
            while (!Declined && !CupHandLost && SipHold<.6f)
            {
                Help("Lift the cup to your lips.",!ReceivingHandTracked() || SipHold>0);
                yield return null;
            }
            if (SipHold<.6f || Declined) continue;
            HasSipped=true;
            DrinkingProgress=1f;
            if (cupWaterAudio) cupWaterAudio.Play();
            sipHeight=center.y;
            trackedSipHeight=TrackedCupCenter().y;
        }
        // Losing a hand after the sip must not silently complete the lowering gesture.
        while (HasSipped && !Declined && LowerHold<.35f)
        {
            if (CupHandLost)
            {
                yield return RecoverHand();
                if (Failure!=null || Declined) break;
            }
            SetStage("AwaitCupLowered");
            while (!Declined && !CupHandLost && LowerHold<.35f)
            {
                Help("Lower the cup.",!ReceivingHandTracked() || LowerHold>0);
                yield return null;
            }
        }
        if (Failure!=null) yield break;
        if (Failure==null) yield return TakeBackCup(approach,seat,offeredCenter);
    }

    IEnumerator WaitForReach()
    {
        received=false;
        SetStage("AwaitCupReceive");
        while (!received && !Declined)
        {
            Help("Reach for the side of the cup.",!TrackedHand(true) && !TrackedHand(false));
            yield return null;
        }
        if (Declined) yield break;
        AssignHand(chosenLeft);
        if (Failure!=null) yield break;
        TransferCount++;
        SetStage("PlayerHoldingCup");
        yield return new WaitForSeconds(.18f);
    }

    // The original cup stays at its last tracked location. A long interruption
    // needs a fresh reach (either hand); previous sip and lowering events survive.
    IEnumerator RecoverHand()
    {
        TrackingRecoveryCount++;
        SetStage("RecoveringCupTracking");
        recovering=true;
        reachingBack=false;
        yield return null;
        yield return WaitForReach();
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
        RitualPropSet.Dock(cup.transform, opening.Space.Props.CupSlot);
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

    IEnumerator TakeBackCup(Vector3 approach,Vector3 seat,Vector3 target)
    {
        SetStage("ReturningForPlayerCup");
        yield return Move(approach);
        if (Failure!=null) yield break;
        yield return Face(seat);
        Bool("DunXia",true);
        yield return new WaitForSeconds(.7f);

        // Lowering a cup near the return anchor is not an offer. Wait for a
        // new motion after the empty hand appears, even on a short reach.
        var restingCup=TrackedCupCenter();
        bool presented=false;
        // First offer the empty hand at a stable spot. Follow the actual cup
        // only within reach. Ownership changes after sustained palm contact.
        for (int attempt=0;attempt<2;attempt++)
        {
            float reachTime=0f;
            while (reachTime<3f)
            {
                if (CupHandLost && !Declined)
                {
                    yield return RecoverHand();
                    if (Failure!=null) yield break;
                }
                SetStage("AwaitCupReturnPose");
                reachingBack=true;
                float near=0;
                while (!Declined && !CupHandLost && near<.12f)
                {
                    if (!ReceivingHandTracked()) { presented=false; restingCup=Vector3.zero; }
                    else
                    {
                        var now=TrackedCupCenter();
                        if (restingCup==Vector3.zero) restingCup=now;
                        presented |= (now-restingCup).sqrMagnitude>=.035f*.035f;
                    }
                    bool close=presented && CupAtReturnTarget(.078f);
                    near=close?near+Time.deltaTime:0;
                    Help("Offer the cup to her hand.",!ReceivingHandTracked() || close);
                    yield return null;
                }
                if (CupHandLost && !Declined) continue;
                SetStage("TakingCupBack");
                float contact=0f,outside=0f;
                while (reachTime<3f && outside<.25f && contact<.25f)
                {
                    if (Declined) collectingReleased=true;
                    else if (CupHandLost) break;
                    if (collectingReleased || CupAtReturnTarget(.14f))
                    {
                        outside=0f;
                        bool close=Vector3.Distance(CupCenter,target)<.14f;
                        if (close) reachTime+=Time.deltaTime;
                        contact=close && HostHandError<=.06f?contact+Time.deltaTime:0f;
                    }
                    else { outside+=Time.deltaTime; contact=0; }
                    yield return null;
                }
                if (contact>=.25f && (collectingReleased || CupAtReturnTarget(.14f)) && HostHandError<=.10f)
                {
                    if (!collectingReleased && !Declined && ReceivingHandTracked())
                        RitualHaptics.Pulse(leftRecipient,RitualHaptics.Cue.CupRelease);
                    ResetSlosh();
                    heldHand=trackedWrist=null;
                    inviting=reachingBack=recovering=collectingReleased=false;
                    ReturnContact=contact;
                    yield break;
                }
                reachingBack=false;
                ik.SetHandTarget(false,null,false,0);
            }
            if (attempt==0)
            {
                SetStage("RepositionForCupReturn");
                Bool("DunXia",false);
                yield return Move(StepTowardCup(target));
                if (Failure!=null) yield break;
                yield return Face(seat);
                Bool("DunXia",true);
                yield return new WaitForSeconds(.7f);
            }
        }
        Block("Host could not grip the returned cup");
    }

    bool CupAtReturnTarget(float radius) => !RitualWatchAgain.SuppressInput && HeadTracked
        && ReceivingHandTracked() && Vector3.Distance(CupCenter,CupReturnTarget)<=radius;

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

    bool CanRespond => !RitualWatchAgain.SuppressInput && HeadTracked && (TrackedHand(true)||TrackedHand(false));

    IEnumerator OfferMaleGuest()
    {
        var arrival=opening.GetComponent<RitualArrivalPlacement>();
        var seated=arrival && arrival.Ready?arrival.CalibratedSeatedHeadPosition:
            RitualArrivalPlacement.SeatPosition(player)+Vector3.up*RitualBodyCalibration.SeatedHeight;
        var forward=RitualArrivalPlacement.SeatForward(player);
        // Keep the rim in the lower field of view before the guest gives permission.
        var display=seated+forward*.355f-Vector3.up*(halfHeight+.105f);
        var eye=player.controlledCamera;
        bool repeatAfterLoss=false;
        while (!Declined && !HasSipped && (OfferCount<2 || repeatAfterLoss))
        {
            if (OfferCount>0)
            {
                SetStage("WaitingToReoffer");
                float stable=0,wait=0;
                while (stable<.5f && !Declined)
                {
                    yield return null;
                    if (!CanRespond) { stable=0; continue; }
                    bool seatedAgain=Vector3.Distance(eye.position,seated)<.16f;
                    stable=seatedAgain?stable+Time.deltaTime:0;
                    if ((wait+=Time.deltaTime)>20f) Decline("Withdrawn");
                }
            }
            if (Declined) break;
            SetStage("PresentPlayerCup");
            DrinkingProgress=0;
            received=false;
            var from=center;
            float t=0;
            while (t<1 && !Declined)
            {
                yield return null;
                if (!CanRespond) continue;
                t=Mathf.Min(1,t+Time.deltaTime/.85f);
                center=Vector3.Lerp(from,display,Mathf.SmoothStep(0,1,t));
            }
            if (!Declined)
            {
                if (!repeatAfterLoss) OfferCount++;
                SetStage("PlayerOffering");
            }
            repeatAfterLoss=false;
            var helpText = RitualXRInput.UsesViveControllers
                ? "Raise a hand to the cup or press the trigger."
                : "Raise a hand to the cup or press A / X.";
            float elapsed=0;
            while (!Declined && !received && elapsed<20f)
            {
                yield return null;
                if (!CanRespond) { ClearHint(); continue; }
                if (Vector3.Distance(eye.position,seated)>.22f) break;
                elapsed+=Time.unscaledDeltaTime;
                Help(helpText);
            }
            if (!Declined && received && CanRespond && Vector3.Distance(eye.position,seated)<=.22f)
            {
                var acceptedAt=eye.position;
                SetStage("ApproachPlayerLips");
                float contact=0,sip=0;
                for (float time=0;time<6f && !Declined && !HasSipped;)
                {
                    yield return null;
                    if (Declined) break;
                    if (!CanRespond || !TrackedHand(chosenLeft)) { repeatAfterLoss=true; break; }
                    var movement=eye.position-acceptedAt;
                    if (Vector3.Dot(movement,forward)<-.08f || movement.magnitude>.16f ||
                        Vector3.Distance(eye.position,seated)>.22f || Vector3.Dot(RecipientForward(true),forward)<.52f)
                        break;
                    float dt=Time.deltaTime;
                    time+=dt;
                    var mouth=Mouth(true);
                    var rim=cup.transform.rotation*Quaternion.Inverse(restRotation)*PlayerLipOffset;
                    center=Vector3.MoveTowards(center,mouth-rim,.38f*dt);
                    RimError=Vector3.Distance(center+rim,mouth);
                    if (RimError>.065f || HostHandError>.15f)
                    {
                        if (sip>0) break;
                        contact=0;
                        continue;
                    }
                    contact+=dt;
                    if (contact<.4f) continue;
                    if (sip==0) SetStage("PlayerDrinking");
                    sip+=dt;
                    DrinkingProgress=Mathf.Clamp01(sip/DrinkDuration);
                    var axis=Vector3.Cross(Vector3.up,forward);
                    var tilt=18f*Mathf.Sin(Mathf.PI*DrinkingProgress);
                    cup.transform.rotation=Quaternion.AngleAxis(tilt,axis)*restRotation;
                    HasSipped=DrinkingProgress>=1f;
                }
            }
            if (HasSipped)
            {
                inviting=false;
                if (cupWaterAudio) cupWaterAudio.Play();
            }
            else if (!Declined && OfferCount>=2 && !repeatAfterLoss)
                Decline(elapsed>=20f?"Timeout":"Withdrawn");
            if (repeatAfterLoss) TrackingRecoveryCount++;
            SetStage("WithdrawingPlayerCup");
            var startCenter=center;
            var startRotation=cup.transform.rotation;
            yield return RitualTableTransfer.Blend(1f,weight=>
            {
                center=Vector3.Lerp(startCenter,CarryCenter(),weight);
                cup.transform.rotation=Quaternion.Slerp(startRotation,restRotation,weight);
            });
        }
        if (HasSipped) yield return AcknowledgeMaleDrink();
    }

    IEnumerator AcknowledgeMaleDrink()
    {
        var eye=player.controlledCamera;
        var host=opening.femaleVisible.GetBoneTransform(HumanBodyBones.Head);
        SetStage("AwaitDrinkResponse");
        float looking=0;
        for (float elapsed=0;elapsed<2.2f;)
        {
            yield return null;
            if (RitualWatchAgain.SuppressInput) continue;
            elapsed+=Time.deltaTime;
            bool toward=HeadTracked && Vector3.Angle(eye.forward,host.position-eye.position)<=22f;
            looking=toward?looking+Time.deltaTime:0;
            if (elapsed<.75f || looking<.30f) continue;
            SetStage("DrinkPause");
            yield return new WaitForSeconds(.65f);
            yield break;
        }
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
    Vector3 Mouth(bool participant)=>participant?player.controlledCamera.position+player.controlledCamera.forward*.10f-Vector3.up*.09f:opening.Space.maleRig.Mouth.position;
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
        if (RitualWatchAgain.SuppressInput || !OfferReady || received || Declined) return;
        bool l=TryReach(true,leftTracked,left);
        bool r=TryReach(false,rightTracked,right);
        if (!l && !r) return;
        chosenLeft=l && (!r || Vector3.Distance(left,CupPalmTarget(CupCenter,true))<
            Vector3.Distance(right,CupPalmTarget(CupCenter,false)));
        received=true;
    }
    public void EvaluateDrinkingPose(float dt,bool tracked,Vector3 cupPosition,Vector3 mouth)
    {
        if(RitualWatchAgain.SuppressInput)return;
        float distance=Vector3.Distance(cupPosition+PlayerLipOffset,mouth);
        bool near = distance < .18f;
        bool lowered = cupPosition.y <= sipHeight-.12f && distance > .22f;
        if(trackedWrist)
        {
            var physicalCenter = TrackedCupCenter();
            float rimDistance = Vector3.Distance(physicalCenter+PlayerLipOffset,mouth);
            near |= rimDistance < .12f && distance < .25f;
            lowered |= physicalCenter.y <= trackedSipHeight-.12f && rimDistance > .22f
                && cupPosition.y < sipHeight-.035f;
        }
        if(Stage=="AwaitCupAtMouth" && !Declined)SipHold=tracked && near && cupPosition.y>=pickupHeight+.07f ? SipHold+Mathf.Clamp(dt,0,.06f) : 0;
        if(Stage=="AwaitCupLowered" && !Declined)LowerHold=tracked && lowered ? LowerHold+Mathf.Clamp(dt,0,.06f) : 0;
    }
    public Vector3 CupPalmTarget(Vector3 cupCenter, bool left) => cupCenter - PlayerPalmToCup(left);
    Vector3 PlayerPalmToCup(bool left) => RitualArrivalPlacement.SeatRight(player) * (left ? cupGripRadius : -cupGripRadius);
    Vector3 TrackedCupCenter() => trackedWrist
        ? trackedWrist.position + RitualPropGrip.TrackedPalmOffset(player.playerAnimator,leftRecipient,trackedWrist) + PlayerPalmToCup(leftRecipient)
        : CupCenter;
    void ReadHands()
    {
        bool left=TrackedHand(true),right=TrackedHand(false);
        EvaluateCupReceive(left,right,left?Palm(true):Vector3.zero,right?Palm(false):Vector3.zero);
    }
    static bool Tracked(XRNode side)=>RitualXRInput.IsTracked(side);
    // The cup stays anchored to the existing grip. Only the liquid child rocks
    // around its own centre. Re-grips and tracking discontinuities are not motion.
    Transform waterSurface;
    Vector3 restSurfacePosition,surfacePivot,previousCup,sloshAxis;
    Quaternion restSurfaceRotation,previousWrist;
    float waveAge,sloshAmount;
    bool sampling,rocking,armedSlosh;

    void ResetSlosh()
    {
        if (waterSurface)
        {
            waterSurface.localPosition=restSurfacePosition;
            waterSurface.localRotation=restSurfaceRotation;
        }
        sampling=rocking=false;
        armedSlosh=true;
    }

    void UpdateSlosh(bool usable)
    {
        float dt=Time.unscaledDeltaTime;
        if (!usable || !waterSurface || dt<=0 || dt>.10f || Time.unscaledTime-receivedAt<.18f)
        {
            ResetSlosh();
            return;
        }
        var move=center-previousCup;
        var turn=trackedWrist.rotation*Quaternion.Inverse(previousWrist);
        previousCup=center;
        previousWrist=trackedWrist.rotation;
        if (!sampling) { sampling=true; return; }
        // Ignore rotation around the cup's vertical axis.
        var tilt=turn*Vector3.up-Vector3.up;
        float speed=move.magnitude/dt, rate=tilt.magnitude/dt;
        if (speed>3.5f || rate>10f) { ResetSlosh(); return; }
        if (speed<.24f && rate<.9f) armedSlosh=true;
        if (!rocking && armedSlosh && (speed>.56f || rate>2.1f))
        {
            var direction=Vector3.ProjectOnPlane(speed>.56f?move:tilt,Vector3.up);
            if (direction.sqrMagnitude<.0000001f) direction=Vector3.forward;
            sloshAxis=Vector3.Cross(Vector3.up,direction).normalized;
            sloshAmount=Mathf.Clamp01(Mathf.Max(speed/1.35f,rate/5f));
            armedSlosh=false;
            rocking=true;
            waveAge=0;
            RitualHaptics.Pulse(leftRecipient,RitualHaptics.Cue.Slosh,sloshAmount);
            if (cupWaterAudio && !cupWaterAudio.isPlaying)
                cupWaterAudio.PlayOneShot(cupWaterAudio.clip,.26f);
        }
        if (!rocking) return;
        waveAge+=dt;
        waterSurface.localRotation=restSurfaceRotation;
        waterSurface.localPosition=restSurfacePosition;
        if (waveAge>=.50f) { rocking=false; return; }
        float degrees=6f*sloshAmount*Mathf.Sin(4f*Mathf.PI*waveAge)*Mathf.Exp(-6f*waveAge);
        waterSurface.RotateAround(cup.transform.TransformPoint(surfacePivot),sloshAxis,degrees);
    }

    void LateUpdate()
    {
        var lean = cupTableLean > 0f ? new RitualTableTransfer.Lean(opening, cupTableLean) : default;
        if ((!carrying && !reachingForTableCup) || !cup) return;
        bool hostCarrying = carrying && !heldHand && !placingCup
            && (Stage == "CarryingCup" || Stage == "PlayerApproach" || Stage == "ReturnCup");
        if (hostCarrying) center = CarryCenter();
        else UpdateCarryArm(false);
        hostCarryGripBlend = heldHand ? 0f
            : Mathf.MoveTowards(hostCarryGripBlend, hostCarrying ? 1f : 0f, Time.deltaTime / .15f);
        bool handTracked=heldHand && !recovering && !collectingReleased && ReceivingHandTracked();
        if (heldHand)
        {
            if (collectingReleased)
            {
                // Refusal releases the object, without pulling either tracked wrist.
                center=Vector3.MoveTowards(center,CupReturnTarget,.42f*Time.deltaTime);
            }
            else if (handTracked)
            {
                if (handLostAt >= 0f)
                {
                    receivedCupCenter = center;
                    receivedAt = Time.unscaledTime;
                }
                handLostAt = -1f;
                var palm = RitualPropGrip.Center(player.playerAnimator, leftRecipient);
                float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - receivedAt) / .16f));
                // Keep the grip anchored to XR when a seated arm is limited by the rig.
                var physical = TrackedCupCenter();
                var visual = palm + PlayerPalmToCup(leftRecipient);
                center = Vector3.Lerp(receivedCupCenter,physical + Vector3.ClampMagnitude(visual-physical,.04f),blend);
            }
            else if (handLostAt < 0f) handLostAt = Time.unscaledTime;
        }
        cup.transform.position=center-cup.transform.TransformVector(localCenter);
        if(heldHand){
            UpdateSlosh(handTracked && HeadTracked && !Declined && !reachingBack);
            EvaluateDrinkingPose(Time.unscaledDeltaTime, handTracked && HeadTracked, CupCenter, Mouth(true));
            if (!reachingBack || (!handTracked && !collectingReleased))
            {
                hostCupWristActive = false;
                ik.SetHandTarget(false, null, false, 0);
                return;
            }
        }
        var gripCenter = Stage=="AwaitCupReturnPose"?CupReturnTarget:
            reachingBack?CupReturnTarget+Vector3.ClampMagnitude(center-CupReturnTarget,.14f):center;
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
        // Keep the forearm outside the raised knee during the low handover.
        bool low=!maleGuest && opening.femaleVisible.GetBool("DunXia");
        lowOffer=Mathf.MoveTowards(lowOffer,low ? 1f : 0f,Time.deltaTime/.32f);
        if (lowOffer>0 && hand)
        {
            servingArm ??= new RitualPoseLimb(opening.femaleVisible,HumanBodyBones.RightUpperArm,
                HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand,opening.female.right);
            servingArm.Pole=opening.female.right + opening.female.forward*.42f+Vector3.up*.18f;
            servingArm.Capture();
            servingArm.Reach(grip.position,hand.rotation,Mathf.SmoothStep(0f,1f,lowOffer));
            servingPose=true;
        }
        var hostPalm = RitualPropGrip.Center(opening.femaleVisible, false);
        HostHandError = Vector3.Distance(hostPalm, contact);
        // Small alignment corrections keep the cup against the palm without dragging it through the torso.
        if (carrying) cup.transform.position += Vector3.ClampMagnitude(hostPalm - contact, .035f) * hostCarryGripBlend;
    }
    IEnumerator Move(Vector3 target) =>
        RitualNavigationClearance.MoveSafe(opening, opening.female, target, Block, () => Failure != null);
    IEnumerator Face(Vector3 target) => RitualHostMotion.TurnTowards(opening.female, target - opening.female.position);
    void Bool(string name,bool value){foreach(var a in opening.female.GetComponentsInChildren<Animator>(true))foreach(var p in a.parameters)if(p.name==name&&p.type==AnimatorControllerParameterType.Bool){a.SetBool(name,value);break;}}
    void OnDisable(){RestoreServingArm();if(response)response.Cancel();ResetCup();}
}
