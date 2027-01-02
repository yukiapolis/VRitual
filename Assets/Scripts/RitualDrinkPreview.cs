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
    float cupTableLean, servingLean, handover;
    const float PlayerPourAngle = 28f;
    bool placingCup;
    Transform carryElbow, previousCarryElbow;
    Vector3 receivedCupCenter;
    float sipRadius;
    // The controller targets an upright cup, independent of the animated sip angle.
    Vector3 PlayerLipOffset => Vector3.up*halfHeight - RecipientForward(true)*sipRadius;
    public Vector3 PlayerSipCenter => PlayerMouth - PlayerLipOffset;
    bool reachingForTableCup;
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
    RitualCupGrip server, guestLeft, guestRight;
    void RestoreDrinkPose()
    {
        server?.Restore();
        guestLeft?.Restore();
        guestRight?.Restore();
    }

    void Update()
    {
        RestoreDrinkPose();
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
        RestoreDrinkPose();
        server = guestLeft = guestRight = null;
        ResetSlosh();
        reachingForTableCup = reachingBack = carrying = false;
        cupTableLean = servingLean = handover = 0f;
        placingCup = false;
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
        server = new RitualCupGrip(opening.femaleVisible, false);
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
        yield return RitualNavigationClearance.MoveSafe(opening, opening.female, opening.Space.HostServicePoint,
            Block, () => Failure != null, serviceFocus: Mouth(false));
        if (Failure!=null) yield break;
        yield return Face(Mouth(false));
        yield return RitualSpaceBindings.WaitForView(player,Mouth(false));
        SetStage("HostOffering");
        yield return Present(false);if(Failure!=null)yield break;
        SetStage("HostDrinking");
        if (hostSipAudio) hostSipAudio.Play();
        yield return TiltAndHold(false, DrinkDuration);
        SetStage("HostRetracting");yield return Retract();
        var seat=RitualArrivalPlacement.SeatPosition(player);
        var approach = opening.Space.ServePlayer.position;
        inviting=true;
        SetStage("PlayerApproach");
        yield return RitualNavigationClearance.MoveSafe(opening, opening.female, approach, Block, () => Failure != null, serviceFocus: seat);if(Failure!=null)yield break;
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
        // Hold the final exchange beside the host, ready for the third bow.
        SetStage("ApproachBow");
        yield return RitualFirstBowPreview.ApproachBow(opening,Block,()=>Failure!=null);
        if (Failure!=null) yield break;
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
        var display=seated+forward*.355f-Vector3.up*(halfHeight+.055f);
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
                var approachStart = center;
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
                    servingLean = .54f*Mathf.SmoothStep(0,1,time/.5f);
                    var mouth=Mouth(true);
                    var rim=LipOffset(true);
                    // Ease into contact. Once touching, follow the tracked mouth directly.
                    float reach = Mathf.SmoothStep(0,1,time/.85f);
                    center = Vector3.Lerp(approachStart,mouth-rim,reach);
                    RimError=Vector3.Distance(center+rim,mouth);
                    if (RimError>.008f || HostHandError>.025f)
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
                    SetSipPose(true,PlayerPourAngle*PourWeight(DrinkingProgress));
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
            float startLean=servingLean;
            var startCenter=center;
            var startRotation=cup.transform.rotation;
            yield return RitualTableTransfer.Blend(1f,weight=>
            {
                servingLean=startLean*(1-weight);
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
    Vector3 Mouth(bool participant)
    {
        // The host marker is inside the lip mesh. Use the outer lip surface.
        if (!participant) return opening.Space.HostLip + opening.Space.HostFacing*.0146f;
        // Match the eating interaction when the local head mesh is hidden.
        var eye = player.controlledCamera;
        return RitualHostMealPreview.EstimateMouth(eye.position,eye.rotation,new Vector3(0,-.09f,.035f),.02f);
    }

    Vector3 RecipientForward(bool participant)
    {
        if (!participant) return opening.Space.HostFacing;
        var flat = Vector3.ProjectOnPlane(player.controlledCamera.forward,Vector3.up);
        return flat.sqrMagnitude > .01f ? flat.normalized : RitualArrivalPlacement.SeatForward(player);
    }

    // Pivot around the near edge of the rim, raising the base away from the chin.
    Vector3 LipOffset(bool participant) =>
        cup.transform.rotation * Quaternion.Inverse(restRotation) *
        (Vector3.up*halfHeight - RecipientForward(participant)*sipRadius);

    void SetSipPose(bool participant, float degrees)
    {
        var axis = Vector3.Cross(RecipientForward(participant),Vector3.up);
        cup.transform.rotation = Quaternion.AngleAxis(degrees,axis)*restRotation;
        center = Mouth(participant)-LipOffset(participant);
    }

    IEnumerator Present(bool participant)
    {
        var from = CarryCenter();
        yield return RitualTableTransfer.Blend(2f, weight =>
        {
            servingLean = weight * .56f;
            center = Vector3.Lerp(from,Mouth(participant)-LipOffset(participant),weight);
        });
        float deadline = Time.time+6, held = 0;
        while (held < .4f)
        {
            SetSipPose(participant,0);
            held = HostHandError < .012f ? held+Time.deltaTime : 0;
            if (Time.time > deadline)
            {
                Block("Cup holding hand cannot reach: "+HostHandError);
                yield break;
            }
            yield return null;
        }
        RimError = Vector3.Distance(center+LipOffset(participant),Mouth(participant));
    }

    // Zero angular velocity at lift, maximum tilt and return.
    static float PourWeight(float progress) => .5f-.5f*Mathf.Cos(2f*Mathf.PI*progress);

    IEnumerator TiltAndHold(bool participant,float seconds)
    {
        for (float t=0; t<seconds; t+=Time.deltaTime)
        {
            SetSipPose(participant,18f*PourWeight(t/seconds));
            yield return null;
        }
        SetSipPose(participant,0);
    }

    IEnumerator Retract()
    {
        var from = center;
        float startLean = servingLean;
        yield return RitualTableTransfer.Blend(1.6f, weight =>
        {
            servingLean = startLean*(1-weight);
            center = Vector3.Lerp(from,CarryCenter(),weight);
        });
    }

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
        float distance=Vector3.Distance(cupPosition+LipOffset(true),mouth);
        bool near = distance < .008f;
        bool lowered = cupPosition.y <= sipHeight-.12f && distance > .22f;
        if(trackedWrist)
        {
            var physicalCenter = TrackedCupCenter();
            float rimDistance = Vector3.Distance(physicalCenter+PlayerLipOffset,mouth);
            near &= rimDistance < .08f;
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
        var lean = servingLean > 0f ? new RitualTableTransfer.Lean(opening,servingLean,true)
            : cupTableLean > 0f ? new RitualTableTransfer.Lean(opening, cupTableLean) : default;
        if ((!carrying && !reachingForTableCup) || !cup)
        {
            server?.Release();
            guestLeft?.Release();
            guestRight?.Release();
            return;
        }
        bool hostCarrying = carrying && !heldHand && !placingCup
            && (Stage == "CarryingCup" || Stage == "PlayerApproach" || Stage == "ReturnCup");
        if (hostCarrying) center = CarryCenter();
        else UpdateCarryArm(false);
        // Leave the bottom of the cup for the server, including left-handed returns.
        bool low = !maleGuest && opening.femaleVisible.GetBool("DunXia");
        handover = Mathf.MoveTowards(handover,low ? 1f : 0f,Time.deltaTime/.32f);
        bool handTracked=heldHand && !recovering && !collectingReleased && ReceivingHandTracked();
        if (!handTracked || !leftRecipient) guestLeft?.Release();
        if (!handTracked || leftRecipient) guestRight?.Release();
        if (heldHand)
        {
            if (collectingReleased)
            {
                // Refusal releases the object, without pulling either tracked wrist.
                center=Vector3.MoveTowards(center,CupReturnTarget,.42f*Time.deltaTime);
                cup.transform.rotation=Quaternion.RotateTowards(cup.transform.rotation,restRotation,100f*Time.deltaTime);
            }
            else if (handTracked)
            {
                if (handLostAt >= 0f)
                {
                    receivedCupCenter = center;
                    receivedAt = Time.unscaledTime;
                }
                handLostAt = -1f;
                float blend = Mathf.SmoothStep(0f,1f,(Time.unscaledTime-receivedAt)/.16f);
                var physical = TrackedCupCenter();
                float distance = Vector3.Distance(physical,PlayerSipCenter);
                float assist = HeadTracked && !Declined && !reachingBack
                    ? Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.06f,distance)) : 0;
                SetSipPose(true,PlayerPourAngle*assist);
                center = Vector3.Lerp(receivedCupCenter,Vector3.Lerp(physical,center,assist),blend);
            }
            else if (handLostAt < 0f) handLostAt = Time.unscaledTime;
        }
        cup.transform.position=center-cup.transform.TransformVector(localCenter);
        if(heldHand){
            if (handTracked)
            {
                var guest = leftRecipient ? (guestLeft ??= new RitualCupGrip(player.playerAnimator,true))
                    : (guestRight ??= new RitualCupGrip(player.playerAnimator,false));
                var side = RitualArrivalPlacement.SeatRight(player)*(leftRecipient ? -1 : 1);
                var forward = RitualArrivalPlacement.SeatForward(player);
                var upperGrip = center + cup.transform.up*(handover*.022f);
                guest.Hold(upperGrip,cup.transform.up,sipRadius,forward-side*.65f,
                    side*.70f+Vector3.down*1.35f-forward*.40f);
                RimError = Vector3.Distance(center+LipOffset(true),Mouth(true));
            }
            UpdateSlosh(handTracked && HeadTracked && !Declined && !reachingBack);
            EvaluateDrinkingPose(Time.unscaledDeltaTime, handTracked && HeadTracked, CupCenter, Mouth(true));
            if (!reachingBack || (!handTracked && !collectingReleased))
            {
                ik.SetHandTarget(false, null, false, 0);
                server.Release();
                return;
            }
        }
        var gripCenter = Stage=="AwaitCupReturnPose"?CupReturnTarget:
            reachingBack?CupReturnTarget+Vector3.ClampMagnitude(center-CupReturnTarget,.14f):center;
        var direction = Vector3.ProjectOnPlane(gripCenter - opening.female.position, Vector3.up).normalized;
        if (direction.sqrMagnitude < .01f) direction = opening.female.forward;
        var host = opening.female;
        var pole = host.right + Vector3.Lerp(Vector3.down*1.3f,host.forward*.42f+Vector3.up*.18f,handover);
        var heading = Quaternion.AngleAxis(12f,Vector3.up)*direction;
        // Open the receiving fingers while waiting for the guest to offer the cup back.
        float closure = reachingForTableCup ? cupTableLean : 1f;
        if (reachingBack) closure = Mathf.SmoothStep(0,1,
            Mathf.InverseLerp(.10f,.025f,Vector3.Distance(center,gripCenter)));
        var lowerGrip = gripCenter - cup.transform.up*(handover*.029f);
        var goal = server.Hold(lowerGrip,cup.transform.up,sipRadius,heading,pole,closure);
        HostHandError = Vector3.Distance(opening.femaleVisible.GetBoneTransform(HumanBodyBones.RightHand).position,goal);
        grip.position = servingLean > 0f || cupTableLean > 0f ? lean.BeforeLean(goal) : goal;
        ik.enableIK = true;
        ik.SetHandTarget(false, grip, true, 0);
        if (hostCarrying) UpdateCarryArm(true);
    }
    IEnumerator Move(Vector3 target) =>
        RitualNavigationClearance.MoveSafe(opening, opening.female, target, Block, () => Failure != null);
    IEnumerator Face(Vector3 target) => RitualHostMotion.TurnTowards(opening.female, target - opening.female.position);
    void Bool(string name,bool value){foreach(var a in opening.female.GetComponentsInChildren<Animator>(true))foreach(var p in a.parameters)if(p.name==name&&p.type==AnimatorControllerParameterType.Bool){a.SetBool(name,value);break;}}
    void OnDisable(){if(response)response.Cancel();ResetCup();}
}
