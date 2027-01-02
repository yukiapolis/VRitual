using System.Collections;
using UnityEngine;
using UnityEngine.XR;

public partial class RitualHostMealPreview
{
    bool demonstrating, selfFeeding, picked;
    float toPick, toMouth;
    Vector3 MouthContact => selfFeeding ? opening.Space.femaleRig.Mouth.position :
        opening.Space.HostLip + opening.Space.HostFacing*.018f;

    Vector3 DemonstrationGrip(Vector3 resting)
    {
        var from = Vector3.Lerp(resting,FoodCenter,toPick);
        var forward = selfFeeding ? actor.forward : opening.Space.HostFacing;
        // Approach from outside the lips. The nut reaches the mouth while
        // the serving palm stays below and forward of the bite point.
        var target = Vector3.Lerp(from,MouthContact,toMouth) +
            (forward*.04f + Vector3.up*.034f)*Mathf.Sin(toMouth*Mathf.PI);
        if (picked)
        {
            // Use the solved hand, with only a small fingertip allowance towards the bite.
            var palm = RitualPropGrip.Center(hostess,false);
            nut.Place(palm + Vector3.ClampMagnitude(target-palm,.027f));
        }
        return target + (forward*.026f - Vector3.up*.013f)*toMouth;
    }

    IEnumerator Demonstrate(bool hostessEating)
    {
        selfFeeding = hostessEating;
        if (!selfFeeding) yield return RitualSpaceBindings.WaitForView(player,MouthContact);
        demonstrating = true;
        SetStage(selfFeeding ? "HostessEating" : "OfferingFood");
        nut.Present();
        yield return RitualTableTransfer.Blend(.55f,w => toPick=w);
        yield return RitualTableTransfer.WaitForGrip(
            () => Vector3.Distance(RitualPropGrip.Center(hostess,false),FoodCenter),.09f);
        if (Vector3.Distance(RitualPropGrip.Center(hostess,false),FoodCenter) > .09f)
        { Block("Hostess could not pick up a walnut"); yield break; }
        picked = true;
        nut.Detach(props.transform);
        yield return RitualTableTransfer.Blend(1.6f,w => {
            toMouth=w;
            if (!selfFeeding) lean=.55f*w;
        });
        float deadline=Time.time+4f, held=0;
        while (held<.18f)
        {
            yield return null;
            float error = Vector3.Distance(nut.Bite,MouthContact);
            held = error < .075f ? held+Mathf.Min(.06f,Time.deltaTime) : 0f;
            if (Time.time>deadline) { Block($"Walnut missed {Stage} mouth by {error:F3}m"); yield break; }
        }
        picked = false;
        SetStage(selfFeeding ? "HostessChewing" : "HostEating");
        yield return Consume(selfFeeding ? RitualEatingAudio.Eater.Hostess : RitualEatingAudio.Eater.Host);
        if (Failure != null) yield break;

        var voice = selfFeeding ? FemaleVoice : Voice;
        if (ResponsesEnabled && voice.clip)
        {
            SetStage(selfFeeding ? "HostessResponse" : "HostResponse");
            if (selfFeeding)
            {
                FemaleResponsePlayCount++;
                voice.Play();
            }
            else if (!TryPlayResponse()) { Block("Repeated host response"); yield break; }
            yield return null;
            while (voice.isPlaying) yield return null;
            if (!selfFeeding) ResponseEndedDsp = AudioSettings.dspTime;
        }
        if (!selfFeeding) RetractionStartedDsp = AudioSettings.dspTime;
        SetStage(selfFeeding ? "HostessRetracting" : "RetractingHand");
        yield return RitualTableTransfer.Blend(1.3f,w => {
            toMouth = 1-w;
            toPick = 1-w;
            if (!selfFeeding) lean=.55f*(1-w);
        });
        demonstrating = false;
    }

    public bool TryPlayResponse()
    {
        if (Stage!="HostResponse" || ResponsePlayCount!=0 || !ResponsesEnabled || eating.Busy || !Voice || !Voice.clip)
            return false;
        ResponseStartedDsp = AudioSettings.dspTime;
        ResponsePlayCount++;
        Voice.Play();
        return true;
    }

    IEnumerator Consume(RitualEatingAudio.Eater eater)
    {
        nut.Consume();
        NutCount = nut.Consumed;
        yield return eating.Chew(eater,response);
        if (eating.Failure != null || NutCount != eating.CrunchCount)
            Block(eating.Failure ?? "Walnut/audio event mismatch");
    }

#if UNITY_EDITOR
    [System.NonSerialized] public bool editorReceiveInput;
    public void EvaluateFoodReceive(bool tracked, Vector3 left, Vector3 right)
    {
        if (!editorReceiveInput || !tracked || Stage!="AwaitFoodReceive" || nut==null) return;
        if (!nut.TryPinch(true,left,props.transform)) nut.TryPinch(false,right,props.transform);
    }
#endif

    public int ReofferCount { get; private set; }
    public string SkipSource { get; private set; }
    public bool CanSkip => participantTarget && SkipSource == null && Failure == null &&
        (Stage == "AwaitFoodReceive" || Stage == "AwaitPieceAtMouth" ||
            (Stage == "AwaitPlayerResponse" && response.Waiting));

    bool declineLeft, declineRight;

    static bool NewDecline(XRNode node, ref bool armed)
    {
        if (!RitualXRInput.TryGreetingDecline(node,out bool down)) { armed=false; return false; }
        bool edge = armed && down;
        armed = !down;
        return edge;
    }

    [ContextMenu("Phase 6.3/Skip current meal invitation")]
    public void SkipByFacilitator() => Decline("Facilitator");

    void Decline(string source)
    {
        if (!CanSkip) return;
        SkipSource = source;
        response.Cancel();
        nut.ReturnUneaten();
        Debug.Log($"[Meal63] skip={source} stage={Stage} nuts={NutCount} crunch={CrunchCount}",this);
    }

    void Update()
    {
        RestoreBowlPose();
        if (!CanSkip || RitualWatchAgain.SuppressInput)
        {
            declineLeft = declineRight = false;
            return;
        }
        bool left = NewDecline(XRNode.LeftHand,ref declineLeft);
        bool right = NewDecline(XRNode.RightHand,ref declineRight);
        if (left || right) Decline("Player");
#if ENABLE_INPUT_SYSTEM
        if (UnityEngine.InputSystem.Keyboard.current?.f8Key.wasPressedThisFrame == true) SkipByFacilitator();
#endif
    }

    bool HeadTracked => RitualXRInput.IsTracked(XRNode.Head) &&
        RitualBodyCalibration.Height(player.controlledCamera,player.playerRigRoot) > .25f;

    IEnumerator OfferPiece()
    {
        var hands = player.playerAnimator.GetComponent<FemaleHandTrackingPreview>();
        if (!hands) { Block("Missing player hand tracking"); yield break; }
        bool low = RitualSession.SelectedGender == Gender.Woman;
        // Establish the two-handed support before changing the leg pose.
        yield return RitualTableTransfer.Blend(.3f,w=>supportWeight=w);
        if (low) { Bool("DunXia",true); yield return new WaitForSeconds(1.45f); }
        var shoulder = hostess.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        var seat = RitualArrivalPlacement.SeatPosition(player);
        offerPosition = actor.position + actor.forward*.37f;
        offerPosition.y = Mathf.Clamp(ParticipantMouthTarget.y-.23f,shoulder.position.y-.28f,shoulder.position.y-.10f);
        offerPosition.y = Mathf.Max(seat.y+.22f,offerPosition.y + (low ? .045f : 0f));
        yield return RitualTableTransfer.Blend(.7f,w => presentation=w);
        // The guest can only pick up once the bowl has stopped moving.
        yield return new WaitForSeconds(.3f);
        yield return ParticipantMeal(hands);
        if (Failure != null) yield break;
        response.ClearFeedback();
        if (SkipSource != null) SetStage("PlayerMealSkipped");
        yield return RitualTableTransfer.Blend(.7f,w => presentation=1-w);
        if (low) { Bool("DunXia",false); yield return new WaitForSeconds(1.2f); }
        yield return RitualTableTransfer.Blend(.3f,w=>supportWeight=1-w);
    }

    IEnumerator ParticipantMeal(FemaleHandTrackingPreview hands)
    {
        while (true)
        {
            nut.Present();
            SetStage("AwaitFoodReceive");
            response.ShowInstruction("Reach for a walnut and squeeze the trigger.");
            while (!nut.Held)
            {
                if (SkipSource != null) yield break;
                if (RitualWatchAgain.SuppressInput || !HeadTracked) nut.ResetPickup();
                else if (nut.TryTake(hands,true,props.transform) || nut.TryTake(hands,false,props.transform))
                    RitualHaptics.Pulse(nut.Left,RitualHaptics.Cue.Walnut);
                yield return null;
            }

            UsedLeftHand = nut.Left;
            var target = nut.Left ? hands.LeftTarget : hands.RightTarget;
            SetStage("AwaitPieceAtMouth");
            response.ShowInstruction("Bring the walnut near your mouth.");
            float held=0, lost=0;
            // Pinch IK alone can move the bite point up to 6 cm. A stationary
            // tracked hand next to the mouth must still just hold the walnut.
            float farthestGrip=Vector3.Distance(target.position,player.controlledCamera.position);
            bool approach = Vector3.Distance(nut.Bite,ParticipantMouthTarget) > .14f;
            while (held < .2f && lost < 2f)
            {
                if (SkipSource != null) yield break;
                if (RitualWatchAgain.SuppressInput) { held=0; approach=false; farthestGrip=0; yield return null; continue; }
                bool valid = HeadTracked && RitualNutInteraction.Tracked(hands,nut.Left);
#if UNITY_EDITOR
                if (editorReceiveInput) valid = target;
#endif
                if (!valid)
                {
                    lost += Time.unscaledDeltaTime;
                    farthestGrip=0;
                    held = 0f;
                    approach = false;
                }
                else
                {
                    lost = 0f;
                    nut.Follow(player.playerAnimator,target);
                    float distance = Vector3.Distance(nut.Bite,ParticipantMouthTarget);
                    // Reacquiring a hand already at the face is not a new bite.
                    if (distance > .14f) approach = true;
                    float gripGap=Vector3.Distance(target.position,player.controlledCamera.position);
                    farthestGrip=Mathf.Max(farthestGrip,gripGap);
                    bool broughtCloser=farthestGrip-gripGap>=.04f;
                    held = approach && broughtCloser && distance < .115f
                        ? held+Mathf.Min(.06f,Time.unscaledDeltaTime) : 0f;
                }
                yield return null;
            }
            if (SkipSource != null) yield break;
            if (held >= .2f) break;
            // Present the same reserved piece again, without consuming or replaying.
            ReofferCount++;
        }
        response.ClearFeedback();
        SetStage("PlayerChewing");
        yield return Consume(RitualEatingAudio.Eater.Participant);
        if (Failure != null) yield break;
        SetStage("AwaitPlayerResponse");
        yield return response.Begin(useMealGuidance:true);
        while (!response.Accepted && SkipSource == null) yield return null;
        if (SkipSource != null) yield break;
        PlayerResponses++;
        SetStage("PlayerAcknowledged");
    }
}
