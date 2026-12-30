using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR;
using TMPro;

// First greeting, isolated opening preview only. Player hands always belong to tracking.
public partial class RitualGreetingPreview : MonoBehaviour
{
    public RitualOpeningPreview opening;
    public string Stage { get; private set; }="WaitingForConversation";
    public string Failure { get; private set; }
    public ShoulderReachPreview Reach { get; private set; }
    public float FootContactSeconds { get; private set; }
    public float FootLeftError { get; private set; }
    public float FootRightError { get; private set; }
    public bool ChairMoved { get; private set; }
    public int CompletionCount { get; private set; }
    PlayerController player;bool maleMode,standingConfirmed,sittingConfirmed,gesture,shoulders,feet,lean;
    Transform actor,inviteL,inviteR,npcHandL,npcHandR,footL,footR,headTarget,chair;Animator visible;UniversalIKController ik;
    TMP_Text prompt;RitualDelayedHint hint;Transform ui;float seatedHeadY,standingHeadY;Vector3 center,forward,right,chairLastMale;bool carryChair;float standingHold,sittingHold;
    AudioSource chairSlideSource;
    float chairTravel;
    float footReachBlend;
    bool chairSlidePlayed;
    protected virtual string Label=>"GreetingPreview";
    protected virtual bool MoveSpareChair => true;
    protected virtual bool AutoStart=>false;
    protected virtual bool LeaveFromGreeting => false;
    float seatGestureStarted = -1f;
    protected virtual string StandingInstruction=>"Should I stand up now?";
    protected virtual float MaleContactHold=>2f;
    protected virtual float FemaleContactHold=>1f;
    public float ContactDuration {get; private set;}
    float contactBegan;
    public float InteractionProgress=>Stage=="AwaitStanding"?Mathf.Clamp01(standingHold/.5f):Stage=="AwaitSitting"?Mathf.Clamp01(sittingHold/.5f):Stage=="AwaitShoulders"&&Reach?Mathf.Clamp01(Reach.HeldTime/Reach.requiredHold):Stage=="MaleContact"?Mathf.Clamp01((Time.time-contactBegan)/MaleContactHold):Stage=="FootGreeting"&&feet?Mathf.Clamp01(FootContactSeconds/FemaleContactHold):0;
    protected virtual IEnumerator WaitBeforeSetup(){yield break;}
    protected void SetStage(string s){if(hint)hint.Clear();Stage=s;if(s=="AwaitStanding"){standingConfirmed=false;standingHold=0;}if(s=="AwaitSitting"){sittingConfirmed=false;sittingHold=0;}Debug.Log("["+Label+"] "+s,this);}
    protected void Block(string s){Failure=s;SetStage("Blocked");if(hint)hint.ShowImmediate("Interaction paused");Debug.LogError("["+Label+"] "+s,this);}
    protected IEnumerator Start(){yield return WaitBeforeSetup();if(Failure!=null)yield break;yield return SetUp();}
    protected IEnumerator SetUp(){yield return null;if(!opening || !opening.Space){Block("Missing RitualArea bindings");yield break;}var arrival=opening.GetComponent<RitualArrivalPlacement>();if(arrival){while(!arrival.Ready){if(arrival.Failure!=null){Block(arrival.Failure);yield break;}yield return null;}}player=FindFirstObjectByType<PlayerController>();if(!player){Block("Missing player");yield break;}maleMode=RitualSession.SelectedGender==Gender.Male;center=RitualArrivalPlacement.SeatPosition(player);forward=Vector3.ProjectOnPlane((opening.maleSeat.position+opening.femaleSeat.position)*.5f-center,Vector3.up).normalized;right=Vector3.Cross(Vector3.up,forward);chair=opening.playerChair.transform;
        if (AutoStart) MakeUI();
        if (AutoStart) { yield return Greeting(); yield break; }
        opening.greetingReady.AddListener(Begin);
        while (Stage == "WaitingForConversation" && opening.Failure == null) yield return null;
        if (Stage == "WaitingForConversation" && opening.Failure != null)
            Block("Opening failed: " + opening.Failure);
    }
    void Begin(){if(Stage!="WaitingForConversation")return;StartCoroutine(FirstGreeting());}
    Vector3 FemaleInvitationPosition => center + forward * 1.10f + right * .28f;

    IEnumerator Greeting(){SetStage("HostApproach");actor=maleMode?opening.male:opening.female;visible=maleMode?opening.maleVisible:opening.femaleVisible;ik=visible.GetComponent<UniversalIKController>();ClearSeat(actor);yield return new WaitForSeconds(1.2f);yield return Move(actor, !maleMode && MoveSpareChair ? FemaleInvitationPosition : center + forward * .82f);if(Failure!=null)yield break;yield return Face(actor,center);
        inviteL=Target("InvitationLeft");inviteR=Target("InvitationRight");seatedHeadY=RitualBodyCalibration.Height(player.controlledCamera,player.playerRigRoot);gesture=true;if(!maleMode && MoveSpareChair)ik.SetHeadTarget(player.controlledCamera,true);SetStage("AwaitStanding");Show(StandingInstruction,"Could I use the confirm button once I am standing?");
        while(!standingConfirmed)yield return null;
        gesture=false;if(!maleMode && MoveSpareChair)ik.SetHeadTarget(null,false);ReleaseHands(ik);standingHeadY=RitualBodyCalibration.Height(player.controlledCamera,player.playerRigRoot);SetStage("StandingConfirmed");
        yield return ApplyParticipantPose(PlayerPoseController.PlayerPose.Stand);
        var hip=player.playerAnimator.GetBoneTransform(HumanBodyBones.Hips);var foot=player.playerAnimator.GetBoneTransform(HumanBodyBones.LeftFoot);
        float minimum=RitualBodyCalibration.Calibrated?RitualBodyCalibration.StandingHeight*.30f:.45f;
        if(hip.position.y-foot.position.y<minimum){Block("Player standing pose has not recovered: hips/foot="+(hip.position.y-foot.position.y));yield break;}
        if(maleMode)yield return MaleGreeting();else yield return FemaleGreeting();if(Failure!=null)yield break;
        if (LeaveFromGreeting)
        {
            SetStage("MakingRoomForPlayer");
            yield return Move(actor, center + forward * .82f);
            if (Failure != null) yield break;
            yield return Face(actor, center);
            seatGestureStarted = Time.time;
        }
        else if (!maleMode && MoveSpareChair)
        {
            SetStage("MakingRoomForPlayer");
            yield return Move(actor, FemaleInvitationPosition);
            if (Failure != null) yield break;
            yield return Face(actor, center);
        }
        else if (maleMode)
        {
            SetStage("HostDemonstratesSitting");
            yield return Return(opening.male, opening.maleSeat, true);
            if (Failure != null) yield break;
        }
        SetStage("AwaitSitting");Show("Should I sit back down now?");
        while(!sittingConfirmed)yield return null;
        EndSeatGesture();
        yield return ApplyParticipantPose(maleMode ? PlayerPoseController.PlayerPose.Sit : PlayerPoseController.PlayerPose.Crouch);
        SetStage("HostsReturning");
        if (!maleMode && !LeaveFromGreeting)
        {
            if (MoveSpareChair)
            {
                yield return Return(opening.male, opening.maleSeat, true);
                if (Failure != null) yield break;
            }
            yield return Return(opening.female, opening.femaleSeat, false, false);
            if (Failure != null) yield break;
        }
        CompletionCount++;
        SetStage("Complete");
    }
    IEnumerator ApplyParticipantPose(PlayerPoseController.PlayerPose pose)
    {
        var arrival=opening.GetComponent<RitualArrivalPlacement>();if(arrival)arrival.RestoreBodyAnchor();
        player.poseController.ApplyPose(pose);var animator=player.playerAnimator;animator.applyRootMotion=false;
        foreach(var parameter in animator.parameters)
        {
            if(parameter.type==AnimatorControllerParameterType.Bool&&(parameter.name=="Sit"||parameter.name=="SitDown"||parameter.name=="DunXia"))
                animator.SetBool(parameter.name,pose==PlayerPoseController.PlayerPose.Sit?parameter.name=="Sit":pose==PlayerPoseController.PlayerPose.Crouch?parameter.name=="DunXia":false);
            if(parameter.type==AnimatorControllerParameterType.Trigger&&parameter.name=="TaiShou")animator.ResetTrigger(parameter.name);
        }
        if (!AutoStart && !maleMode && pose == PlayerPoseController.PlayerPose.Crouch)
            RitualArrivalPlacement.ApplyFloorSeat(player);
        if(pose==PlayerPoseController.PlayerPose.Stand){int idle=Animator.StringToHash("Base Layer.idle");if(animator.HasState(0,idle))animator.CrossFadeInFixedTime(idle,.4f);}
        yield return new WaitForSeconds(1.2f);
        if(arrival){arrival.RestoreBodyAnchor();if(!maleMode)yield return arrival.AlignSeatedView();}
    }
    IEnumerator MaleGreeting(){yield return Move(actor,center+forward*.54f);if(Failure!=null)yield break;yield return Face(actor,center);var hands=player.playerAnimator.GetComponent<FemaleHandTrackingPreview>();if(!hands){Block("No player tracked hands");yield break;}npcHandL=Target("HostHandToPlayerRightShoulder");npcHandR=Target("HostHandToPlayerLeftShoulder");shoulders=true;Reach=gameObject.AddComponent<ShoulderReachPreview>();Reach.hands=hands;Reach.playerAnimator=player.playerAnimator;
        Reach.leftGoal=Goal("PlayerLeftToHostRight",visible.GetBoneTransform(HumanBodyBones.RightUpperArm));Reach.rightGoal=Goal("PlayerRightToHostLeft",visible.GetBoneTransform(HumanBodyBones.LeftUpperArm));Reach.radius=.14f;Reach.requiredHold=1;Reach.leftMarker=Marker(Reach.leftGoal);Reach.rightMarker=Marker(Reach.rightGoal);Reach.waitingMaterial=Material(new Color(1,.65f,.1f));Reach.readyMaterial=Material(Color.cyan);Reach.completeMaterial=Material(Color.green);SetStage("AwaitShoulders");Show("Should I put both hands on the marked spots on his shoulders?");
        while(!Reach.Completed)yield return null;SetStage("MaleContact");Reach.leftMarker.gameObject.SetActive(false);Reach.rightMarker.gameObject.SetActive(false);headTarget=player.playerAnimator.GetBoneTransform(HumanBodyBones.Head);lean=true;float contactStart=Time.time;contactBegan=contactStart;yield return new WaitForSeconds(MaleContactHold);ContactDuration=Time.time-contactStart;lean=false;shoulders=false;ReleaseHands(ik);ik.SetHeadTarget(null,false);
    }
    IEnumerator FemaleGreeting()
    {
        if (MoveSpareChair)
        {
            SetStage("MovingChair");
            LookAtChair();
            ClearSeat(opening.male);
            yield return new WaitForSeconds(1f);
            var chairCenter = chair.Find("FloorCenter").position;
            yield return Move(opening.male, center - right * 1.3f);
            if (Failure != null) yield break;
            yield return Move(opening.male, chairCenter - forward * .48f);
            if (Failure != null) yield break;
            yield return Face(opening.male, chairCenter);

            chairLastMale = opening.male.position;
            chairTravel = 0f;
            chairSlidePlayed = false;
            carryChair = true;
            yield return Move(opening.male, opening.male.position + (opening.Space.Anchor("SpareChairStorage").position - chairCenter));
            carryChair = false;
            ReleaseHands(opening.maleVisible.GetComponent<UniversalIKController>());
            if (Failure != null)
            {
                if (chairSlideSource) chairSlideSource.Stop();
                yield break;
            }
            ChairMoved = true;
            if (SkipSource != null) yield break;
            LookAtFace();
            yield return new WaitForSeconds(.65f);
            if (SkipSource != null) yield break;
        }

        footL = player.playerAnimator.GetBoneTransform(HumanBodyBones.LeftFoot);
        footR = player.playerAnimator.GetBoneTransform(HumanBodyBones.RightFoot);
        if (!footL || !footR) { Block("Visible player feet missing"); yield break; }
        npcHandL = Target("HostLeftToPlayerRightFoot");
        npcHandR = Target("HostRightToPlayerLeftFoot");

        ContactDuration = 0f;
        SetStage("FootGreeting");
        var feetCenter = (footL.position + footR.position) * .5f;
        if (!AutoStart)
        {
            focus.position = feetCenter;
            ik.SetHeadTarget(focus, true);
            yield return new WaitForSeconds(.7f);
            if (SkipSource != null) yield break;
        }
        var approach = feetCenter + (AutoStart
            ? (forward + right * 2.4f).normalized * .62f
            : right * .525f + forward * .075f);
        approach.y = actor.position.y;
        yield return Move(actor, approach);
        if (Failure != null) yield break;
        if (SkipSource != null) yield break;
        yield return TryFootContact(feetCenter);
        if (SkipSource != null) yield break;

        if (ContactDuration < FemaleContactHold && TryFootRetryPosition(out var retryPosition))
        {
            SetStage("RepositionForFootGreeting");
            if (hint) hint.ShowImmediate("Please stay standing while the host adjusts her position.");
            yield return Move(actor, retryPosition);
            if (Failure != null) yield break;
            SetStage("FootGreeting");
            if (SkipSource != null) yield break;
            yield return TryFootContact((footL.position + footR.position) * .5f);
            if (SkipSource != null) yield break;
        }

        if (ContactDuration < FemaleContactHold)
        {
            Block("Foot contact out of reach: " + FootLeftError + " / " + FootRightError);
            if (hint) hint.ShowImmediate("The host could not complete the greeting. Please restart the experience.");
            yield break;
        }
        if (!AutoStart) LookAtFace();
        yield return new WaitForSeconds(1);
    }

    IEnumerator TryFootContact(Vector3 faceTarget)
    {
        // Point the crouch past the toes, leaving room between the two avatars' knees.
        var towardFeet = faceTarget - actor.position;
        yield return RitualHostMotion.TurnTowards(actor, Quaternion.AngleAxis(AutoStart ? 44f : -6f, Vector3.up) * towardFeet);
        if (!AutoStart)
        {
            yield return FirstFootContact();
            yield break;
        }
        Show("Should I stay standing while she greets me?");
        SetBool(actor, "DunXia", true);
        yield return new WaitForSeconds(1.5f);
        FootContactSeconds = 0f;
        feet = lean = true;
        yield return RitualTableTransfer.Blend(.45f, weight => footReachBlend = weight);
        float deadline = Time.time + 8f;
        while (FootContactSeconds < FemaleContactHold && Time.time < deadline) yield return null;
        if (FootContactSeconds >= FemaleContactHold)
        {
            ContactDuration = FootContactSeconds;
            yield return new WaitForSeconds(1);
        }
        yield return RitualTableTransfer.Blend(.35f, weight => footReachBlend = 1f - weight);
        feet = lean = false;
        ReleaseHands(ik);
        ik.SetHeadTarget(null, false);
        SetBool(actor, "DunXia", false);
        if (ContactDuration >= FemaleContactHold)
            Show("");
        yield return new WaitForSeconds(.65f);
    }

    bool TryFootRetryPosition(out Vector3 position)
    {
        position = default;
        var agent = actor.GetComponent<NavMeshAgent>();
        if (!agent || !agent.isOnNavMesh) return false;
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        var midpoint = (footL.position + footR.position) * .5f;
        var outward = Vector3.ProjectOnPlane(actor.position - midpoint, Vector3.up).normalized;
        if (outward.sqrMagnitude < .01f) outward = forward;
        var side = Vector3.Cross(Vector3.up, outward);
        var path = new NavMeshPath();
        var alternatives = AutoStart
            ? new[] { new Vector2(.56f, -.10f), new Vector2(.56f, .10f) }
            : new[] { new Vector2(.36f, -.08f), new Vector2(.36f, .08f) };
        foreach (var adjustment in alternatives)
        {
            var candidate = midpoint + outward * adjustment.x + side * adjustment.y;
            candidate.y = actor.position.y;
            if (!NavMesh.SamplePosition(candidate, out var hit, .12f, filter)) continue;
            var projected = Vector3.ProjectOnPlane(hit.position - midpoint, Vector3.up);
            if (Vector3.Dot(projected, outward) < (AutoStart ? .54f : .34f) || Vector3.Distance(hit.position, actor.position) < .07f) continue;
            if (!NavMesh.CalculatePath(actor.position, hit.position, filter, path)
                || path.status != NavMeshPathStatus.PathComplete) continue;
            position = hit.position;
            return true;
        }
        return false;
    }

    IEnumerator Return(Transform host, Transform seat, bool chairSeat, bool sit = true)
    {
        ClearSeat(host);
        if (chairSeat && host == opening.male)
        {
            Vector3 frontOfStool = seat.position + Vector3.ProjectOnPlane(seat.forward, Vector3.up).normalized * 0.44f;
            yield return Move(host, frontOfStool);
            if (Failure != null) yield break;
            yield return Move(host, seat.position, allowOwnStool: true);
        }
        else
        {
            yield return Move(host, seat.position);
        }
        if (Failure != null) yield break;
        yield return Face(host, host.position + seat.forward);
        if (sit)
        {
            SetBool(host, chairSeat ? "Sit" : "SitDown", true);
            if (!AutoStart && !chairSeat) RitualFloorSeat.Begin(opening.femaleVisible);
            RitualNavigationClearance.SetSeatedPriority(host, true);
            yield return new WaitForSeconds(1.5f);
        }
    }
    IEnumerator Move(Transform host, Vector3 p, bool allowOwnStool = false) =>
        RitualNavigationClearance.MoveSafe(opening, host, p, Block, () => Failure != null, allowOwnStool: allowOwnStool);
    IEnumerator Face(Transform host, Vector3 to) => RitualHostMotion.TurnTowards(host, to - host.position);
    static void ClearSeat(Transform host){SetBool(host,"Sit",false);SetBool(host,"SitDown",false);SetBool(host,"DunXia",false);}
    static void SetBool(Transform host,string name,bool v){foreach(var a in host.GetComponentsInChildren<Animator>(true))foreach(var p in a.parameters)if(p.name==name&&p.type==AnimatorControllerParameterType.Bool){a.SetBool(name,v);break;}}
    static bool TrackedHead()=>RitualXRInput.IsTracked(XRNode.Head);
    bool AtStandingHeight(float height)
    {
        float seated = RitualBodyCalibration.SeatedHeight > 0f
            ? RitualBodyCalibration.SeatedHeight : seatedHeadY;
        return height - seated >= .20f && RitualBodyCalibration.Standing(height, seated);
    }
    bool AtSeatedHeight()=>player&&TrackedHead()&&RitualBodyCalibration.Sitting(RitualBodyCalibration.Height(player.controlledCamera,player.playerRigRoot),standingHeadY);
    public void ConfirmStanding()
    {
        if (Stage == "AwaitStanding" && TrackedHead() && standingHold >= .25f)
            standingConfirmed = true;
    }
    public void ConfirmSitting(){if(Stage=="AwaitSitting"&&AtSeatedHeight())sittingConfirmed=true;}
    public void EvaluatePosture(float dt,bool tracked,float height)
    {
        dt=Mathf.Max(0,dt);
        if(Stage=="AwaitStanding"){standingHold=tracked&&AtStandingHeight(height)?standingHold+dt:0;if(standingHold>=.5f)standingConfirmed=true;}
        if(Stage=="AwaitSitting"){sittingHold=tracked&&RitualBodyCalibration.Sitting(height,standingHeadY)?sittingHold+dt:0;if(sittingHold>=.5f)sittingConfirmed=true;}
    }
    bool wasButton;protected void Update()
    {
        if (!AutoStart)
        {
            RestoreFootPose();
            Forehead?.Restore();
            if (firstActive) UpdateFirstGreeting();
            return;
        }
        if(RitualWatchAgain.SuppressInput){wasButton=RitualXRInput.AnyPrimaryPressed();return;}
        if(player)EvaluatePosture(Time.unscaledDeltaTime,TrackedHead(),RitualBodyCalibration.Height(player.controlledCamera,player.playerRigRoot));
        if (Stage == "AwaitShoulders" && Reach && hint)
        {
            if (Reach.LeftReady && Reach.RightReady) hint.UpdateInstruction("Should I keep my hands here a little longer?");
            else if (Reach.LeftReady) hint.UpdateInstruction("Should I bring my right hand to the marker?");
            else if (Reach.RightReady) hint.UpdateInstruction("Should I bring my left hand to the marker?");
            else hint.UpdateInstruction("Should I put both hands on the marked spots on his shoulders?");
        }
        bool down=RitualXRInput.AnyPrimaryPressed();if(down&&!wasButton){ConfirmStanding();ConfirmSitting();}wasButton=down;
    }
    void EndSeatGesture()
    {
        if (seatGestureStarted < 0f) return;
        seatGestureStarted = -1f;
        ReleaseHands(ik);
    }

    void UpdateSeatGesture()
    {
        if (seatGestureStarted < 0f) return;
        float progress = (Time.time - seatGestureStarted) / 1.2f;
        if (progress >= 1f)
        {
            EndSeatGesture();
            return;
        }
        var cue = actor.position + actor.forward * .32f
            + Vector3.up * Mathf.SmoothStep(1.14f, .86f, progress);
        inviteL.position = cue - actor.right * .22f;
        inviteR.position = cue + actor.right * .22f;
        ApplyHands(ik, inviteL, inviteR);
    }

    protected void LateUpdate(){if(!player)return;UpdateSeatGesture();if(ui){ui.position=player.controlledCamera.position+player.controlledCamera.forward*.65f-player.controlledCamera.up*(AutoStart ? .03f : .22f);ui.rotation=player.controlledCamera.rotation;}
        if (!AutoStart && firstActive) PoseFirstGreeting();
        if(gesture){float height=1.00f+Mathf.SmoothStep(0,1,.5f+.5f*Mathf.Sin(Time.time*2.4f))*.28f;inviteL.position=actor.position+actor.forward*.35f-actor.right*.22f+Vector3.up*height;inviteR.position=actor.position+actor.forward*.35f+actor.right*.22f+Vector3.up*height;ApplyHands(ik,inviteL,inviteR);}
        if(shoulders){Vector3 shoulderSurface=forward*.055f+Vector3.up*.03f;npcHandL.position=player.playerAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm).position+shoulderSurface; npcHandR.position=player.playerAnimator.GetBoneTransform(HumanBodyBones.LeftUpperArm).position+shoulderSurface;ApplyHands(ik,npcHandL,npcHandR);}
        if (feet) ApplyFootReach();
        if(lean&&visible){var spine=visible.GetBoneTransform(HumanBodyBones.Spine);if(spine&&maleMode)spine.rotation=Quaternion.AngleAxis(4.5f,actor.right)*spine.rotation;if(headTarget)ik.SetHeadTarget(headTarget,true);else if(feet)ik.SetHeadTarget(footR,true);}
        if(carryChair){var delta=opening.male.position-chairLastMale;chair.position+=delta;chairLastMale=opening.male.position;PlayChairSlideAfterMovement(delta);var l=chair.Find("GripLeft");var r=chair.Find("GripRight");ApplyHands(opening.maleVisible.GetComponent<UniversalIKController>(),l,r);}}
    void ApplyFootReach()
    {
        var toeOffset = RitualArrivalPlacement.SeatForward(player) * .06f + Vector3.up * .05f;
        var leftContact = footR.position + toeOffset;
        var rightContact = footL.position + toeOffset;
        var spine = visible.GetBoneTransform(HumanBodyBones.Spine);
        var towardFeet = Vector3.ProjectOnPlane((leftContact + rightContact) * .5f - actor.position, Vector3.up);
        var bendAxis = Vector3.Cross(Vector3.up, towardFeet).normalized;
        if (!AutoStart) BowToFeet(leftContact, rightContact, bendAxis);
        else
        {
            var bend = spine ? Quaternion.AngleAxis(7f * footReachBlend, bendAxis) : Quaternion.identity;
            var pivot = spine ? spine.position : actor.position;
            // The hand IK is evaluated before LateUpdate bends the torso.
            var inverseBend = Quaternion.Inverse(bend);
            var leftWrist = RitualPropGrip.WristForGrip(visible, true, leftContact);
            var rightWrist = RitualPropGrip.WristForGrip(visible, false, rightContact);
            npcHandL.position = pivot + inverseBend * (leftWrist - pivot);
            npcHandR.position = pivot + inverseBend * (rightWrist - pivot);
            ApplyHands(ik, npcHandL, npcHandR);
            if (spine) spine.rotation = bend * spine.rotation;
        }

        FootLeftError = Vector3.Distance(RitualPropGrip.Center(visible, true), leftContact);
        FootRightError = Vector3.Distance(RitualPropGrip.Center(visible, false), rightContact);
        if (ContactDuration < FemaleContactHold && footReachBlend >= .99f && (AutoStart || (!Paused && SkipSource == null)))
            FootContactSeconds = (AutoStart
                ? Mathf.Min(FootLeftError, FootRightError) <= .15f && Mathf.Max(FootLeftError, FootRightError) <= .20f
                : Mathf.Max(FootLeftError, FootRightError) <= .045f)
                ? FootContactSeconds + Time.deltaTime : 0f;
    }

    void PlayChairSlideAfterMovement(Vector3 delta)
    {
        if (chairSlidePlayed) return;
        chairTravel += Vector3.ProjectOnPlane(delta, Vector3.up).magnitude;
        if (chairTravel < .012f) return;
        chairSlidePlayed = true;

        var clip = Resources.Load<AudioClip>("Interaction/WoodenChairSlide");
        if (!clip) return;
        if (!chairSlideSource)
            chairSlideSource = RitualHostMotion.CreateMovementAudio(chair, "ChairSlideAudio", .55f);
        chairSlideSource.PlayOneShot(clip);
    }

    void MakeUI(){var go=new GameObject("GreetingInstructions");go.transform.SetParent(transform,false);var canvas=go.AddComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;var rect=go.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(650,140);rect.localScale=Vector3.one*.001f;ui=rect;var text=new GameObject("Text");text.transform.SetParent(rect,false);prompt=text.AddComponent<TextMeshProUGUI>();prompt.rectTransform.sizeDelta=new Vector2(650,140);prompt.fontSize=28;prompt.alignment=TextAlignmentOptions.Center;prompt.color=Color.white;prompt.raycastTarget=false;hint=text.AddComponent<RitualDelayedHint>();hint.Bind(prompt);Show("");}
    void Show(string s,string fallback=""){if(hint)hint.Request(s,fallback);}
    Transform Target(string n){var t=new GameObject(n).transform;t.SetParent(transform,false);return t;}
    Transform Goal(string n,Transform bone){var t=new GameObject(n).transform;var anchor=(visible?visible.GetBoneTransform(HumanBodyBones.UpperChest)??visible.GetBoneTransform(HumanBodyBones.Chest):null)??actor;t.SetParent(anchor,false);t.position=bone.position+actor.forward*.06f;return t;}
    Renderer Marker(Transform goal){var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);Destroy(go.GetComponent<Collider>());go.transform.SetParent(goal,false);go.transform.localScale=Vector3.one*(.06f/Mathf.Abs(goal.lossyScale.x));return go.GetComponent<Renderer>();}
    Material Material(Color c){var m=new Material(Shader.Find("Unlit/Color"));m.color=c;return m;}
    static void ApplyHands(UniversalIKController controller,Transform l,Transform r){controller.enableIK=true;controller.SetHandTarget(true,l,true,0);controller.SetHandTarget(false,r,true,0);}
    static void ReleaseHands(UniversalIKController controller){controller.SetHandTarget(true,null,false,0);controller.SetHandTarget(false,null,false,0);}
    protected void OnDisable(){if (!AutoStart) EndFirstGreeting();if(chairSlideSource)chairSlideSource.Stop();if(opening)opening.greetingReady.RemoveListener(Begin);if(ik){ReleaseHands(ik);ik.SetHeadTarget(null,false);}if(Reach){Reach.enabled=false;if(Reach.leftMarker)Reach.leftMarker.gameObject.SetActive(false);if(Reach.rightMarker)Reach.rightMarker.gameObject.SetActive(false);}if(ui)ui.gameObject.SetActive(false);}
}
public static class GreetingRendererBounds{public static Bounds FirstBounds(this Renderer[] rs){var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);return b;}}
