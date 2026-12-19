using System.Collections;
using UnityEngine;
using UnityEngine.XR;

public partial class RitualHostMealPreview
{
    bool demonstrating, selfFeeding, picked;
    float toPick, toMouth;
    Vector3 MouthContact => selfFeeding ? opening.Space.femaleRig.Mouth.position :
        opening.Space.maleRig.Mouth.position + opening.male.forward*.018f;

    Vector3 DemonstrationGrip(Vector3 resting)
    {
        var from = Vector3.Lerp(resting,FoodCenter,toPick);
        var target = Vector3.Lerp(from,MouthContact,toMouth) + Vector3.up*(.06f*Mathf.Sin(toMouth*Mathf.PI));
        if (picked)
        {
            // Use the solved hand, with only a small fingertip allowance towards the bite.
            var palm = RitualPropGrip.Center(hostess,false);
            nut.Place(palm + Vector3.ClampMagnitude(target-palm,.027f));
        }
        return target;
    }

    IEnumerator Demonstrate(bool hostessEating)
    {
        selfFeeding = hostessEating;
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

    IEnumerator OfferPiece()
    {
        var hands = player.playerAnimator.GetComponent<FemaleHandTrackingPreview>();
        if (!hands) { Block("Missing player hand tracking"); yield break; }
        bool low = RitualSession.SelectedGender == Gender.Woman;
        if (low) { Bool("SitDown",true); yield return new WaitForSeconds(1.45f); }
        var shoulder = hostess.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        var seat = RitualArrivalPlacement.SeatPosition(player);
        offerPosition = actor.position + actor.forward*.37f;
        offerPosition.y = Mathf.Clamp(ParticipantMouthTarget.y-.23f,shoulder.position.y-.28f,shoulder.position.y-.10f);
        offerPosition.y = Mathf.Max(seat.y+.22f,offerPosition.y);
        yield return RitualTableTransfer.Blend(.7f,w => presentation=w);
        bool retry = false;
        while (true)
        {
            nut.Present();
            SetStage("AwaitFoodReceive");
            response.ShowInstruction(retry ? "Should I take another walnut from the bowl?" :
                "Should I squeeze the trigger or press the primary button to take a walnut?");
            while (!nut.Held)
            {
                if (!RitualWatchAgain.SuppressInput && !nut.TryTake(hands,true,props.transform))
                    nut.TryTake(hands,false,props.transform);
                yield return null;
            }

            UsedLeftHand = nut.Left;
            var node = nut.Left ? XRNode.LeftHand : XRNode.RightHand;
            var target = nut.Left ? hands.LeftTarget : hands.RightTarget;
            SetStage("AwaitPieceAtMouth");
            response.ShowInstruction("Should I bring the walnut to my mouth?");
            float held=0, lost=0, headLost=0;
            string previousHint = "";
            while (held < .2f && lost < 2f)
            {
                if (RitualWatchAgain.SuppressInput) { held=0; yield return null; continue; }
                bool tracked = target && RitualXRInput.IsTracked(node) &&
                    (nut.Left ? hands.TracksLeftWrist : hands.TracksRightWrist);
                bool head = RitualXRInput.IsTracked(XRNode.Head);
#if UNITY_EDITOR
                if (editorReceiveInput) { tracked = target; head = true; }
#endif
                lost = tracked ? 0f : lost+Time.unscaledDeltaTime;
                headLost = head ? 0f : headLost+Time.unscaledDeltaTime;
                if (tracked) nut.Follow(player.playerAnimator,target);
                held = tracked && head && Vector3.Distance(nut.Bite,ParticipantMouthTarget) < .115f
                    ? held+Mathf.Min(.06f,Time.unscaledDeltaTime) : 0f;
                string hint = lost >= .35f ? "Can I bring my hand back into view?" :
                    headLost >= .35f ? "Can I wait for headset tracking to return?" : "";
                if (previousHint != hint)
                {
                    response.ShowInstruction(hint.Length>0 ? hint : "Should I bring the walnut to my mouth?",immediate:hint.Length>0);
                    previousHint=hint;
                }
                yield return null;
            }
            if (held>=.2f) break;
            retry=true;
        }
        response.ClearFeedback();
        SetStage("PlayerChewing");
        yield return Consume(RitualEatingAudio.Eater.Participant);
        if (Failure != null) yield break;
        SetStage("AwaitPlayerResponse");
        yield return response.Begin(acceptNod:low,useMealGuidance:true);
        while (!response.Accepted) yield return null;
        PlayerResponses++;
        SetStage("PlayerAcknowledged");
        yield return RitualTableTransfer.Blend(.7f,w => presentation=1-w);
        if (low) { Bool("SitDown",false); yield return new WaitForSeconds(1.2f); }
    }
}
