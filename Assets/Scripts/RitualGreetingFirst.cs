using System.Collections;
using UnityEngine;
using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Both invitations share reach, refusal and pose recovery. Farewell supplies longer contact holds.
public partial class RitualGreetingPreview
{
    public RitualForeheadContact Forehead { get; private set; }
    public string SkipSource { get; private set; }
    public int InvitationLifts { get; private set; }
    public int ShoulderCues { get; private set; }
    public bool GazeRaised { get; private set; }
    public bool DemonstratedSeat { get; private set; }
    public bool Paused { get; private set; }
    public bool CanSkip => firstActive && !closing && SkipSource == null && Failure == null;
    public int Pauses { get; private set; }
    public bool HostAcknowledged { get; private set; }
    public bool ClickPlayed { get; private set; }
    public bool ShoulderContact { get; private set; }

    bool firstActive, closing, raisedHands, waitingShoulders, contactActive, withdrawingHands;
    bool leftArmed, rightArmed, withdrawing, joined, partialResponse;
    float liftTime, shoulderWait, shoulderBlend, returnedFor, awayFor;
    int cueBurst;
    Transform focus;
    Vector3 standingOrigin, acceptedLeft, acceptedRight, posedLeft, posedRight;
    Quaternion palmLeft, palmRight;
    AudioClip approval;
    AudioSource hostVoice;

    // Press edges are re-armed only after a tracked release. An input held across
    // an earlier screen or tracking interruption cannot decline a new greeting.
    static bool NewDecline(XRNode side, ref bool armed)
    {
        if (!RitualXRInput.TryGreetingDecline(side, out bool down))
        {
            armed = false;
            return false;
        }
        bool edge = armed && down;
        armed = !down;
        return edge;
    }

    [ContextMenu("Phase 6/Skip this greeting or farewell")]
    public void SkipByFacilitator() => Decline("Facilitator");

    void Decline(string source)
    {
        if (!CanSkip) return;
        SkipSource = source;
        if (hostVoice) hostVoice.Stop();
        if (Reach) Reach.enabled = false;
        Debug.Log($"[{Label}] Skip source={source} stage={Stage} shoulders={ShoulderContact} foot={FootContactSeconds:F2} forehead={Forehead?.ContactCount ?? 0}", this);
    }

    // Some device resets report a tracked head at the floor for one frame.
    // Treat that as missing data, including at the standing origin capture.
    bool FirstHeadValid() => TrackedHead() &&
        RitualBodyCalibration.Height(player.controlledCamera, player.playerRigRoot) > .25f;

    void UpdateFirstGreeting()
    {
        RestoreGuestStance();
        bool tracked = FirstHeadValid();
        if (CanSkip)
        {
            bool left = NewDecline(XRNode.LeftHand, ref leftArmed);
            bool right = NewDecline(XRNode.RightHand, ref rightArmed);
            if (left || right) Decline("Player");
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame)
                SkipByFacilitator();
#endif
        }
        if (RitualWatchAgain.SuppressInput) return;
        float height = RitualBodyCalibration.Height(player.controlledCamera,player.playerRigRoot);
        EvaluatePosture(Time.deltaTime, tracked, height);
        if (!contactActive) return;

        bool handsTracked = !maleMode || (Reach && Reach.hands && Reach.hands.TracksLeftWrist &&
            Reach.hands.TracksRightWrist && RitualXRInput.IsTracked(XRNode.LeftHand) &&
            RitualXRInput.IsTracked(XRNode.RightHand));
        if (tracked)
        {
            float away = Vector3.Dot(standingOrigin - player.controlledCamera.position, forward);
            if (away > .13f || height < standingHeadY - .23f)
            {
                withdrawing = true;
                awayFor += Mathf.Min(.05f, Time.deltaTime);
            }
            else awayFor = 0f;
            // Stop immediately, resume only after the person has settled again.
            returnedFor = withdrawing && away < .07f && height > standingHeadY - .14f
                ? returnedFor + Time.deltaTime : 0f;
            if (returnedFor >= .18f) withdrawing = false;
        }
        else returnedFor = awayFor = 0f;
        bool pause = !tracked || !handsTracked || withdrawing;
        if (pause != Paused)
        {
            Paused = pause;
            if (pause)
            {
                ++Pauses;
                if (hostVoice) hostVoice.Stop();
            }
            Debug.Log($"[{Label}] paused={pause} head={tracked} hands={handsTracked} retreat={withdrawing} height={height:F3} delta={standingOrigin-player.controlledCamera.position:F3}", this);
        }
        if (Reach && waitingShoulders)
        {
            Reach.enabled = waitingShoulders && !Paused && SkipSource == null;
            if (Paused) Reach.ResetAttempt();
        }
    }

    IEnumerator FirstGreeting()
    {
        firstActive = true;
        SetStage("HostApproach");
        actor = maleMode ? opening.male : opening.female;
        visible = maleMode ? opening.maleVisible : opening.femaleVisible;
        ik = visible.GetComponent<UniversalIKController>();
        if (!ik) { Block("Missing host IK"); yield break; }
        focus = Target("FirstGreetingFocus");
        inviteL = Target("InvitationLeft");
        inviteR = Target("InvitationRight");
        var speaker = maleMode ? opening.Space.maleRig : opening.Space.femaleRig;
        hostVoice = RitualEatingAudio.Source(speaker.Mouth, "FirstGreetingVoice", true);
        hostVoice.volume = .46f;
        approval = Resources.Load<AudioClip>("FirstGreeting/Albatross_ApprovalHum");
        if (!maleMode && MoveSpareChair)
        {
            // The click belongs to the male host at the start of the female greeting.
            var click = Resources.Load<AudioClip>("FirstGreeting/Albatross_AttentionClick");
            if (click)
            {
                var voice = RitualEatingAudio.Source(opening.Space.maleRig.Mouth, "FirstGreetingClick", true);
                voice.PlayOneShot(click, .52f);
                ClickPlayed = true;
            }
        }
        ClearSeat(actor);
        RitualNavigationClearance.SetSeatedPriority(actor, false);
        yield return new WaitForSeconds(1.2f);
        if (SkipSource == null)
        {
            yield return Move(actor, maleMode ? center + forward * .82f : FemaleInvitationPosition);
            if (Failure != null) yield break;
            yield return Face(actor, center);
        }
        standingHeadY = RitualBodyCalibration.StandingHeight;
        if (SkipSource == null)
        {
            seatedHeadY = RitualBodyCalibration.Height(player.controlledCamera,player.playerRigRoot);
            LookAtFace();
            palmLeft = OrientPalm(true, actor.forward + Vector3.up * .22f, Vector3.up);
            palmRight = OrientPalm(false, actor.forward + Vector3.up * .22f, Vector3.up);
            raisedHands = true;
            SetStage("AwaitStanding");
            while (!standingConfirmed && SkipSource == null) yield return null;
            raisedHands = false;
            ReleaseHands(ik);
            ik.SetHeadTarget(null, false);
        }
        if (standingConfirmed)
        {
            standingHeadY = RitualBodyCalibration.Height(player.controlledCamera,player.playerRigRoot);
            SetStage("StandingConfirmed");
            yield return ApplyParticipantPose(PlayerPoseController.PlayerPose.Stand);
            var hip = player.playerAnimator.GetBoneTransform(HumanBodyBones.Hips);
            var foot = player.playerAnimator.GetBoneTransform(HumanBodyBones.LeftFoot);
            if (hip.position.y - foot.position.y < standingHeadY * .30f)
            {
                Block("Player did not recover standing pose");
                yield break;
            }
            while (SkipSource == null && !FirstHeadValid()) yield return null;
            if (SkipSource == null)
            {
                standingOrigin = player.controlledCamera.position;
                if (maleMode) yield return FirstMaleContact();
                else yield return FemaleGreeting();
                if (Failure != null) yield break;
            }
        }

        closing = true;
        contactActive = false;
        Paused = false;
        ReleaseHands(ik);
        ik.SetHeadTarget(null, false);
        if (Reach) Reach.enabled = false;
        if (!AutoStart && SkipSource == null && ContactDuration > 0 && (partialResponse || joined) &&
            approval && !hostVoice.isPlaying)
        {
            hostVoice.PlayOneShot(approval, .65f);
            HostAcknowledged = true;
        }
        SetStage("HostDemonstratesSitting");
        yield return Return(actor, maleMode ? opening.maleSeat : opening.femaleSeat, maleMode);
        if (Failure != null) yield break;
        DemonstratedSeat = true;
        bool stillSeated = !standingConfirmed && AtSeatedHeight();
        if (!stillSeated)
        {
            SetStage("AwaitSitting");
            if (!maleMode && !AutoStart)
            {
                // A real-world chair reminder, never a ritual action instruction.
                MakeUI();
                hint.ShowImmediate("Sit back in your real chair.");
            }
            while (!sittingConfirmed) yield return null;
            if (ui) ui.gameObject.SetActive(false);
            if (standingConfirmed)
                yield return ApplyParticipantPose(maleMode ? PlayerPoseController.PlayerPose.Sit :
                    PlayerPoseController.PlayerPose.Crouch);
        }
        SetStage("HostsReturning");
        if (!maleMode && ChairMoved)
        {
            yield return Return(opening.male, opening.maleSeat, true);
            if (Failure != null) yield break;
        }
        EndFirstGreeting();
        CompletionCount++;
        SetStage("Complete");
        Debug.Log($"[{Label}] complete count={CompletionCount} role={(maleMode ? "male" : "female")} skip={SkipSource ?? "none"} lifts={InvitationLifts} gaze={GazeRaised} cues={ShoulderCues} pauses={Pauses} contact={ContactDuration:F2}s hum={HostAcknowledged} click={ClickPlayed}",this);
    }

    void LookAtFace()
    {
        ik.enableIK = true;
        ik.SetHeadTarget(player.controlledCamera, true);
    }

    void LookAtChair()
    {
        focus.position = chair.Find("FloorCenter").position + Vector3.up * .32f;
        ik.SetHeadTarget(focus, true);
        RitualNavigationClearance.SetSeatedPriority(opening.male, false);
    }

    // Adapt the hand orientation to the rig's imported bone axes.
    Quaternion OrientPalm(bool left, Vector3 direction, Vector3 normalDirection)
    {
        var hand = visible.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        var index = visible.GetBoneTransform(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
        var little = visible.GetBoneTransform(left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);
        if (!index || !little) return hand.rotation;
        var normal = Vector3.Cross(index.position - hand.position, little.position - hand.position);
        if (!left) normal = -normal;
        var fingers = (index.position + little.position) * .5f - hand.position;
        var anatomy = Quaternion.Inverse(Quaternion.LookRotation(fingers, normal)) * hand.rotation;
        return Quaternion.LookRotation(direction, normalDirection) * anatomy;
    }

    void InvitationPose()
    {
        // Freeze the lift and maintain its wrist pose through missing samples.
        // Releasing IK for a single invalid frame makes the palms flip down.
        bool valid = FirstHeadValid();
        if (!valid && liftTime <= 0f) return;
        float height = valid ? RitualBodyCalibration.Height(player.controlledCamera, player.playerRigRoot)
            : seatedHeadY;
        if (height > seatedHeadY + .10f || standingConfirmed || SkipSource != null)
        {
            ReleaseHands(ik);
            LookAtFace();
            return;
        }
        if (valid) liftTime += Time.deltaTime;
        const float period = 1.55f;
        if (liftTime < period * 3)
        {
            float fraction = (liftTime % period) / period;
            InvitationLifts = 1 + (int)(liftTime / period);
            float lift = Mathf.SmoothStep(0, 1, .5f - .5f * Mathf.Cos(fraction * 2 * Mathf.PI));
            var mid = actor.position + actor.forward * .32f + Vector3.up * (1.07f + .32f * lift);
            inviteL.SetPositionAndRotation(mid - actor.right * .22f, palmLeft);
            inviteR.SetPositionAndRotation(mid + actor.right * .22f, palmRight);
            // Humanoid wrist IK uses its own axis convention. Solve wrist position
            // there, then orient the actual hand bones from the finger axes.
            ApplyHands(ik, inviteL, inviteR);
            float weight = Mathf.SmoothStep(0f, 1f, Mathf.Min(liftTime, period * 3 - liftTime) / .32f);
            var leftHand = visible.GetBoneTransform(HumanBodyBones.LeftHand);
            var rightHand = visible.GetBoneTransform(HumanBodyBones.RightHand);
            leftHand.rotation = Quaternion.Slerp(leftHand.rotation, palmLeft, weight);
            rightHand.rotation = Quaternion.Slerp(rightHand.rotation, palmRight, weight);
            return;
        }
        ReleaseHands(ik);
        if (!valid) return;
        if (liftTime < period * 3 + .72f) { LookAtFace(); return; }
        GazeRaised = true;
        focus.position = player.controlledCamera.position + Vector3.up *
            Mathf.Max(0, RitualBodyCalibration.StandingHeight - height);
        ik.SetHeadTarget(focus, true);
    }

    IEnumerator FirstMaleContact()
    {
        // Leave enough reach for a shallow lean when the guest is tall.
        float spacing = Mathf.Lerp(.54f, .34f, Mathf.InverseLerp(1.48f, 1.68f, RitualBodyCalibration.StandingHeight));
        yield return Move(actor, center + forward * spacing);
        if (Failure != null || SkipSource != null) yield break;
        yield return Face(actor, center);
        var hands = player.playerAnimator.GetComponent<FemaleHandTrackingPreview>();
        if (!hands) { Block("No player tracked hands"); yield break; }
        npcHandL = Target("HostHandToPlayerRightShoulder");
        npcHandR = Target("HostHandToPlayerLeftShoulder");
        Reach = gameObject.AddComponent<ShoulderReachPreview>();
        Reach.hands = hands;
        Reach.playerAnimator = player.playerAnimator;
        Reach.leftGoal = Goal("PlayerLeftToHostRight", visible.GetBoneTransform(HumanBodyBones.RightUpperArm));
        Reach.rightGoal = Goal("PlayerRightToHostLeft", visible.GetBoneTransform(HumanBodyBones.LeftUpperArm));
        // The hand lands on the outer upper surface, clear of the host's chest.
        // Goals stay attached to the chest as it leans, never to an XR controller.
        Vector3 surface = Vector3.up * .068f + actor.forward * .028f;
        Reach.leftGoal.position += surface + actor.right * .025f;
        Reach.rightGoal.position += surface - actor.right * .025f;
        Reach.radius = .14f;
        Reach.requiredHold = 1f;
        contactActive = true;
        LookAtFace();
        while (SkipSource == null)
        {
            SetStage("AwaitShoulders");
            waitingShoulders = true;
            shoulderWait = 0f;
            cueBurst = 0;
            while (SkipSource == null && (Paused || !Reach.Completed)) yield return null;
            waitingShoulders = false;
            if (SkipSource != null) break;
            ShoulderContact = true;
            posedLeft = acceptedLeft = hands.LeftTarget.position;
            posedRight = acceptedRight = hands.RightTarget.position;
            LookAtFace();
            shoulderBlend = 1f;
            withdrawingHands = false;
            Forehead = new RitualForeheadContact(visible, actor, player.controlledCamera, AutoStart ? MaleContactHold : .65f);
            contactBegan = Time.time;
            SetStage("MaleContact");
            while (!Forehead.Finished) yield return null;
            Forehead.Restore();
            ContactDuration = Forehead.ContactSeconds;
            Debug.Log($"[{Label}] forehead={Forehead.ContactCount} minGap={Forehead.MinimumGap:F3}m advance={Forehead.PlayerAdvance:F3}m retreat={Forehead.Retreated} unreachable={Forehead.Unreachable}");
            if (SkipSource != null || Forehead.Touched)
            {
                joined = Forehead.Touched && Forehead.PlayerAdvance > .035f;
                break;
            }
            // Never chase a withdrawing participant. Require a fresh reach before retrying.
            ReleaseHands(ik);
            shoulderBlend = 0f;
            Reach.enabled = false;
            SetStage("ShouldersReleased");
            while (SkipSource == null && (Paused ||
                   (Vector3.Distance(hands.LeftTarget.position, Reach.leftGoal.position) < .18f &&
                    Vector3.Distance(hands.RightTarget.position, Reach.rightGoal.position) < .18f)))
                yield return null;
            Reach.ResetAttempt();
            Reach.enabled = SkipSource == null;
        }
    }

    bool feltLeft, feltRight, feltGreeting;
    void FeelShoulder(bool left, ref bool contact)
    {
        var avatar=Reach.playerAnimator;
        var wrist=avatar.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        var target=left ? Reach.hands.LeftTarget : Reach.hands.RightTarget;
        if (!wrist || !target) return;
        var spot=(left ? Reach.leftGoal : Reach.rightGoal).position;
        float visibleGap=RitualHaptics.HandDistance(wrist.position,RitualPropGrip.Center(avatar,left),spot);
        float trackedGap=RitualHaptics.HandDistance(target.position,
            target.position+RitualPropGrip.TrackedPalmOffset(avatar,left,target),spot);
        if (visibleGap>.08f || trackedGap>.10f) contact=false;
        if (contact || visibleGap>.043f || trackedGap>.06f) return;
        contact=true;
        RitualHaptics.Pulse(left,RitualHaptics.Cue.Shoulder);
    }

    void PoseFirstGreeting()
    {
        if (!maleMode && standingConfirmed) KeepFootViewClear();
        if (raisedHands) InvitationPose();
        if (!maleMode || !contactActive || !Reach || closing) return;
        // A one-frame pose discontinuity pauses immediately. Sustained withdrawal
        // ends this approach, so a fresh bilateral invitation is needed.
        bool cancel = awayFor >= .075f || SkipSource != null;
        if (waitingShoulders && !Paused && !cancel)
        {
            FeelShoulder(true,ref feltLeft);
            FeelShoulder(false,ref feltRight);
            bool partial = Reach.LeftReady != Reach.RightReady;
            if (partial != partialResponseNow)
            {
                partialResponseNow = partial;
                cueBurst = 0;
                shoulderWait = 0f;
                LookAtFace();
            }
            // Ignore momentary hand jitter as evidence of a separate attempt.
            partialResponse |= partial && shoulderWait >= .5f;
            if (Reach.LeftReady && Reach.RightReady)
            {
                shoulderWait = 0f;
                LookAtFace();
            }
            else
            {
                shoulderWait += Time.deltaTime;
                if (shoulderWait >= 2.2f)
                {
                    bool showLeft = !Reach.LeftReady && (Reach.RightReady || (ShoulderCues / 3) % 2 == 0);
                    ik.SetHeadTarget(showLeft ? Reach.leftGoal : Reach.rightGoal, true);
                    if (cueBurst < 3 && shoulderWait >= 2.42f + cueBurst * .97f && approval && !hostVoice.isPlaying)
                    {
                        hostVoice.PlayOneShot(approval, .65f);
                        ++ShoulderCues;
                        ++cueBurst;
                    }
                    if (shoulderWait >= 5.3f)
                    {
                        LookAtFace();
                        shoulderWait = 0f;
                        cueBurst = 0;
                    }
                }
            }
        }
        bool touching = Stage == "MaleContact" && Forehead != null && !Forehead.Finished;
        if (touching)
        {
            if (!Paused)
            {
                var h = Reach.hands;
                // Following the moving shoulder is still contact during the lean.
                withdrawingHands |= (Vector3.Distance(h.LeftTarget.position, acceptedLeft) > .24f &&
                           Vector3.Distance(h.LeftTarget.position, posedLeft) > .18f) ||
                          (Vector3.Distance(h.RightTarget.position, acceptedRight) > .24f &&
                           Vector3.Distance(h.RightTarget.position, posedRight) > .18f);
            }
            cancel |= withdrawingHands;
            Forehead.Tick(Time.deltaTime, !Paused, cancel);
            if (!feltGreeting && !cancel && !Paused && Forehead.Touched)
            {
                feltGreeting=true;
                RitualHaptics.Both(RitualHaptics.Cue.Forehead);
            }
            // The additive lean is restored before the next Animator update.
            // Compare against the actual shoulder positions seen by the player.
            posedLeft = Reach.leftGoal.position;
            posedRight = Reach.rightGoal.position;
            cancel |= Forehead.Retreated || Forehead.Unreachable;
        }
        if (Paused || cancel || (!waitingShoulders && !touching))
        {
            ReleaseHands(ik);
            return;
        }
        // Stop short until both participant hands arrive. One hand never commits both.
        shoulderBlend = Mathf.MoveTowards(shoulderBlend,
            touching || (Reach.LeftReady && Reach.RightReady) ? 1f : 0f, Time.deltaTime * 2.5f);
        Vector3 offset = forward * Mathf.Lerp(.21f, .055f, shoulderBlend) + Vector3.up * .03f;
        npcHandL.position = player.playerAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm).position + offset;
        npcHandR.position = player.playerAnimator.GetBoneTransform(HumanBodyBones.LeftUpperArm).position + offset;
        ApplyHands(ik, npcHandL, npcHandR);
    }
    bool partialResponseNow;

    // A downward XR gaze can put the camera inside the avatar's collar.
    // Ease the guest's weight back over planted feet, preserving the tracked
    // hands. No change to the camera, origin, controllers or foot targets.
    Transform guestHips;
    RitualPoseLimb[] planted;
    Vector3 guestHipBase;
    float stanceWeight;
    bool wroteStance;

    void KeepFootViewClear()
    {
        bool standing = player.poseController.CurrentPose == PlayerPoseController.PlayerPose.Stand;
        bool active = standing && SkipSource == null && (Stage == "FootGreeting" ||
            Stage == "RepositionForFootGreeting" || Stage == "MovingChair");
        // Plant once for the greeting. Looking away must not move either foot.
        float target = active ? 1f : 0f;
        stanceWeight = Mathf.MoveTowards(stanceWeight, target, Time.deltaTime / .42f);
        if (!standing || stanceWeight <= 0f) return;
        var body = player.playerAnimator;
        if (!guestHips)
        {
            guestHips = body.GetBoneTransform(HumanBodyBones.Hips);
            planted = new[]
            {
                new RitualPoseLimb(body, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, forward - right * .12f),
                new RitualPoseLimb(body, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, forward + right * .12f),
                new RitualPoseLimb(body, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, -right - forward * .35f),
                new RitualPoseLimb(body, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, right - forward * .35f)
            };
        }
        float weight = Mathf.SmoothStep(0f,1f,stanceWeight);
        guestHipBase = guestHips.localPosition;
        wroteStance = true;
        // A step-length stance opens the sight line to both insteps. Plant
        // the feet in seat space so the idle sway cannot move a contact.
        foreach (var limb in planted) limb.Capture();
        var delta = (-forward * .235f - Vector3.up * .07f) * weight;
        guestHips.position += delta;
        Plant(0,HumanBodyBones.LeftFoot,HumanBodyBones.LeftToes,-1f);
        Plant(1,HumanBodyBones.RightFoot,HumanBodyBones.RightToes,1f);
        planted[2].Pin(weight);
        planted[3].Pin(weight);

        void Plant(int i,HumanBodyBones ankle,HumanBodyBones toe,float side)
        {
            var foot = body.GetBoneTransform(ankle);
            var tip = body.GetBoneTransform(toe);
            var rot = foot.rotation;
            float scale = RitualBodyCalibration.StandingHeight / 1.7f;
            if (tip)
            {
                var line = tip.position-foot.position;
                var level = (forward + right * (.09f*side)).normalized;
                rot = Quaternion.FromToRotation(line,level * .14f - Vector3.up * .045f)*rot;
            }
            var anchor = center + (forward*.245f+right*(.085f*side))*scale
                + Vector3.up * RitualGuestFeet.StandingAnkle(scale,i==0);
            planted[i].Reach(anchor,rot,weight);
            RitualGuestFeet.AlignSole(body,i==0,forward,weight);
        }
    }

    void RestoreGuestStance()
    {
        if (!wroteStance) return;
        wroteStance = false;
        if (guestHips) guestHips.localPosition = guestHipBase;
        foreach (var limb in planted) limb.Restore();
    }

    RitualPoseLimb leftArm, rightArm;
    Transform footSpine, footHead;
    Quaternion spineBeforeBow, headBeforeBow;
    bool wroteBow;

    void RestoreFootPose()
    {
        if (!wroteBow) return;
        wroteBow = false;
        if (footSpine) footSpine.localRotation = spineBeforeBow;
        if (footHead) footHead.localRotation = headBeforeBow;
        leftArm.Restore();
        rightArm.Restore();
    }

    // Work in the final animated pose. Aim the palms at opposite insteps and
    // let the measured arm lengths limit reach. Tracking a foot never moves it.
    void BowToFeet(Vector3 leftGoal, Vector3 rightGoal, Vector3 bendAxis)
    {
        if (!footSpine) return;
        wroteBow = true;
        spineBeforeBow = footSpine.localRotation;
        headBeforeBow = footHead.localRotation;
        var gaze = footHead.rotation;
        leftArm.Capture();
        rightArm.Capture();
        float weight = Mathf.SmoothStep(0, 1, footReachBlend);
        footSpine.rotation = Quaternion.AngleAxis(39f * weight, bendAxis) * footSpine.rotation;
        // The animated head is already looking down. Avoid adding the full
        // spine bend to the neck and driving the face into the participant.
        footHead.rotation = Quaternion.Slerp(footHead.rotation, gaze, .83f);
        ReachInstep(true, leftArm, leftGoal, weight);
        ReachInstep(false, rightArm, rightGoal, weight);
    }

    void ReachInstep(bool left, RitualPoseLimb arm, Vector3 goal, float weight)
    {
        var hand = visible.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        var palm = OrientPalm(left, actor.forward - Vector3.up * .10f, Vector3.down);
        var offset = Quaternion.Inverse(hand.rotation) * (RitualPropGrip.Center(visible, left) - hand.position);
        arm.Reach(goal - palm * offset, palm, weight);
    }

    IEnumerator FirstFootContact()
    {
        if (SkipSource != null) yield break;
        contactActive = true;
        if (!AutoStart)
        {
            yield return PlayFootGreeting();
            yield break;
        }
        footSpine = visible.GetBoneTransform(HumanBodyBones.Spine);
        footHead = visible.GetBoneTransform(HumanBodyBones.Head);
        leftArm = new RitualPoseLimb(visible, HumanBodyBones.LeftUpperArm,
            HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, -actor.right - actor.forward);
        rightArm = new RitualPoseLimb(visible, HumanBodyBones.RightUpperArm,
            HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, actor.right - actor.forward);
        SetBool(actor, "DunXia", true);
        yield return RitualSpaceBindings.WaitForView(player,(footL.position+footR.position)*.5f);
        float elapsed = 0f;
        FootContactSeconds = 0f;
        while (SkipSource == null && elapsed < 5f && FootContactSeconds < FemaleContactHold)
        {
            if (Paused)
            {
                if (feet) ReleaseHands(ik);
                feet = false;
                footReachBlend = 0f;
                FootContactSeconds = 0f;
                // A tracking interruption must not use up an unreachable-pose retry.
                elapsed = 0f;
            }
            else
            {
                elapsed += Time.deltaTime;
                if (elapsed >= 1.5f)
                {
                    feet = true;
                    footReachBlend = Mathf.MoveTowards(footReachBlend, 1f, Time.deltaTime / .45f);
                }
            }
            yield return null;
        }
        if (SkipSource == null && FootContactSeconds >= FemaleContactHold)
            ContactDuration = FootContactSeconds;
        while (feet && !Paused && SkipSource == null && footReachBlend > 0)
        {
            footReachBlend = Mathf.MoveTowards(footReachBlend, 0f, Time.deltaTime / .35f);
            yield return null;
        }
        feet = false;
        ReleaseHands(ik);
        ik.SetHeadTarget(null, false);
        SetBool(actor, "DunXia", false);
        yield return new WaitForSeconds(.85f);
    }

    RitualFootGreeting footTake;
    float takeFrame, takeWeight, takeReach;

    IEnumerator PlayFootGreeting()
    {
        yield return RitualSpaceBindings.WaitForView(player,(footL.position+footR.position)*.5f);
        if (SkipSource != null) yield break;
        ik.SetHeadTarget(null,false);
        FootContactSeconds = 0;
        takeFrame=1; takeWeight=takeReach=0;
        footTake=new RitualFootGreeting(visible,player.playerAnimator,forward,center.y+RitualSpaceBindings.FrontTile);
        try
        {
            float held=0;
            feet=true;
            while(SkipSource==null && FootContactSeconds<FemaleContactHold && held<3f)
            {
                if(Paused)
                {
                    FootContactSeconds=held=0;
                    takeFrame=Mathf.MoveTowards(takeFrame,Mathf.Min(takeFrame,52),Time.deltaTime*32);
                }
                else if(takeWeight<1) takeWeight=Mathf.MoveTowards(takeWeight,1,Time.deltaTime/.32f);
                else if(takeFrame<62) takeFrame=Mathf.Min(62,takeFrame+Time.deltaTime*24);
                else held+=Time.deltaTime;
                takeReach=Mathf.SmoothStep(0,1,(takeFrame-43)/13);
                footReachBlend=takeFrame>=62?1:0;
                yield return null;
            }
            if(SkipSource==null && FootContactSeconds>=FemaleContactHold) ContactDuration=FootContactSeconds;
            footReachBlend=0;
            // Exit via the authored hand lift and reverse the initial descent to stand.
            if(takeFrame>=62) takeFrame=86;
            while(takeFrame>1)
            {
                float dt=Time.deltaTime*(SkipSource==null?24:48);
                if(takeFrame>=86)
                {
                    takeFrame+=dt;
                    takeReach=Mathf.SmoothStep(0,1,(107-takeFrame)/14);
                    if(takeFrame>=120) takeFrame=32;
                }
                else
                {
                    takeFrame=Mathf.Max(1,takeFrame-dt);
                    takeReach=Mathf.SmoothStep(0,1,(takeFrame-43)/13);
                }
                yield return null;
            }
            while(takeWeight>0)
            {
                takeWeight=Mathf.MoveTowards(takeWeight,0,Time.deltaTime/.32f);
                yield return null;
            }
        }
        finally { ReleaseTake(); }
    }

    void ReleaseTake()
    {
        if(footTake==null)return;
        footTake.Dispose();
        footTake=null;
        feet=false;
        footReachBlend=0;
    }

    void EndFirstGreeting()
    {
        ReleaseTake();
        RestoreGuestStance();
        RestoreFootPose();
        Forehead?.Restore();
        firstActive = contactActive = raisedHands = waitingShoulders = false;
        if (hostVoice && hostVoice.isPlaying) hostVoice.Stop();
    }
}
