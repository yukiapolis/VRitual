using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

// Phase 6 integration fixture. All simulated hands/head go through the same
// Input System devices as a real controller, never the meal's test shortcuts.
public sealed class Phase63MealProbe
{
    readonly RitualOpeningPreview host;
    readonly RitualHostMealPreview meal;
    readonly RitualSecondBowPreview second;
    readonly PlayerController player;
    readonly FemaleHandTrackingPreview hands;
    readonly Action<string> note, shot;
    readonly Action<Transform,Vector3,Quaternion> head;
    readonly Action<Vector3,Vector3,bool,bool,bool,bool> input;
    readonly int variant;
    readonly bool female, left, retry;
    readonly Vector3 seated, forward, right;
    readonly HashSet<string> captures = new HashSet<string>();
    bool lifted;
    float since, start;
    string stage;
    int invites, pickups;
    bool sawHeld, sawUntracked, sawNod, pressed, sawReleased, sawReacquired, loggedOffer;
    float Age => Time.unscaledTime-since;
    int Demonstrations => female ? 2 : 1;

    public Phase63MealProbe(RitualOpeningPreview host, PlayerController player,
        FemaleHandTrackingPreview hands, Action<string> note, Action<Transform,Vector3,Quaternion> head,
        Action<Vector3,Vector3,bool,bool,bool,bool> input, Action<string> shot, int variant)
    {
        this.host=host;
        this.player=player;
        this.hands=hands;
        this.note=note;
        this.head=head;
        this.input=input;
        this.shot=shot;
        this.variant=variant;
        meal=host.GetComponent<RitualHostMealPreview>();
        second=host.GetComponentInChildren<RitualSecondBowPreview>(true);
        Require(meal && meal.response && second && hands && meal.CompletionCount==0,"Missing meal or second ritual");
        Require(!meal.editorReceiveInput && !meal.response.editorSyntheticInput,"Synthetic meal shortcut enabled");
        Require(!meal.response.MicrophoneConsented && !meal.response.microphoneEnabled,"Unexpected microphone access");
        female=RitualSession.SelectedGender==Gender.Woman;
        left=variant==2 || variant==3;
        retry=variant==1;
        start=Time.unscaledTime;
        seated=player.playerRigRoot.InverseTransformPoint(player.controlledCamera.position);
        forward=RitualArrivalPlacement.SeatForward(player);
        right=RitualArrivalPlacement.SeatRight(player);
        note($"Meal63 variant={variant} gender={RitualSession.SelectedGender} pickup={(left?"left":"right")} retry={retry}");
    }

    static void Require(bool ok,string reason)
    {
        if (!ok) throw new InvalidOperationException("Meal63 "+reason);
    }

    void Frame(string label)
    {
        if (captures.Add(label)) shot("63-"+label);
    }

    void Enter()
    {
        stage=meal.Stage;
        since=Time.unscaledTime;
        note($"Meal/{stage} elapsed={since-start:F2}s nuts={meal.NutCount} crunch={meal.CrunchCount} " +
            $"host={meal.ResponsePlayCount} hostess={meal.FemaleResponsePlayCount} confirms={meal.response.AcceptedCount} " +
            $"mic={meal.response.MicrophoneStatus}");
        if (stage=="AwaitFoodReceive")
        {
            invites++;
            loggedOffer=false;
            Require(invites<=(retry?2:1),"repeated invitation");
            Require(meal.ClickPlayed && meal.NutCount==Demonstrations && meal.CrunchCount==Demonstrations,
                "invitation before demonstration or extra consumption");
            Require(meal.ResponsePlayCount==1 && meal.FemaleResponsePlayCount==(female?1:0),
                "incorrect MMM count");
        }
        if (stage=="AwaitPieceAtMouth")
        {
            pickups++;
            Require(meal.UsedLeftHand==left && pickups==invites,"wrong hand or pickup count");
            Require(pressed,"a hand or a held controller took the walnut without a fresh press");
            pressed=false;
        }
        if (stage=="PlayerChewing")
            Require(lifted,"ate a walnut while holding it at pickup");
        if (stage=="AwaitPlayerResponse")
        {
            double quiet=AudioSettings.dspTime-host.Space.Eating.LastEndDsp;
            note($"Meal63 post-chew quiet={quiet:F3}s");
            Require(quiet>=.38 && !host.Space.Eating.Busy,"response gate before quiet interval");
        }
    }

    public bool Drive()
    {
        Require(meal.Failure==null,meal.Failure);
        Require(second.Failure==null,second.Failure);
        if (meal.Stage!=stage) Enter();
        Require(Age<40f && Time.unscaledTime-start<150f,"timeout "+stage);
        Require(!meal.response.PreparingMicrophone && !meal.response.MicrophoneReady &&
            !meal.response.MicrophoneConsented,"mic was enabled without consent");
        Require(!meal.response.HintVisible || Age>=14.8f,"premature help text");
        Require(!host.Space.Eating.Busy || !meal.response.Waiting,"response gate active during chewing");
        Require(meal.CompletionCount<=1 && meal.PlayerResponses<=1,"repeated completion");
        if (stage=="Complete") return CheckEnd();

        var eye=player.playerRigRoot.TransformPoint(seated);
        var lap=player.playerAnimator.GetBoneTransform(HumanBodyBones.Hips).position+forward*.12f+Vector3.up*.03f;
        var l=lap-right*.18f;
        var r=lap+right*.18f;
        var hostess=host.femaleVisible.GetBoneTransform(HumanBodyBones.Head);
        var focus=meal.Focus && meal.FoodHeld ? meal.Focus.position : hostess.position;
        bool lost=false, confirm=false;
        float nod=0f;
        if (stage=="HostEating" || stage=="HostResponse")
        {
            focus=host.Space.maleRig.Mouth.position;
            if (stage=="HostEating") Frame("01-host-bite");
        }
        if (stage=="HostessChewing") { focus=hostess.position; Frame("02-hostess-bite"); }
        if (retry && stage=="PlayerApproach") confirm=true;
        if (stage=="AwaitFoodReceive")
        {
            Require(meal.NutCount==Demonstrations,"reserved nut consumed on retry");
            float blend=Mathf.SmoothStep(0f,1f,(Age-.25f)/.65f);
            if (left) l=Vector3.Lerp(l,meal.FoodCenter,blend);
            else r=Vector3.Lerp(r,meal.FoodCenter,blend);
            if (Age>.14f && !loggedOffer)
            {
                loggedOffer=true;
                var bowl=meal.FoodCenter;
                float lh=Vector3.Distance(RitualPropGrip.Center(host.femaleVisible,true),bowl);
                float rh=Vector3.Distance(RitualPropGrip.Center(host.femaleVisible,false),bowl);
                note($"Meal63 bowl={bowl:F3} palm clearance L={lh:F3} R={rh:F3}");
                Frame("03-bowl");
            }
            if (retry && Age<1.20f) confirm=true;
            if (retry && invites==2 && Age>.40f && RitualXRInput.IsTracked(XRNode.RightHand))
                sawReacquired=true;
            if (Age>1.65f) { confirm=true; pressed=true; }
            if (Age>3.1f)
                throw new InvalidOperationException($"Meal63 no pickup left={left} goal={meal.FoodCenter:F3} " +
                    $"L={hands.LeftTarget.position:F3} R={hands.RightTarget.position:F3}");
        }
        if (stage=="AwaitPieceAtMouth")
        {
            focus=hostess.position;
            confirm=retry;
            if (retry && pickups==1)
            {
                // Hold at the same pickup point past the full bite dwell before losing tracking.
                r=meal.FoodCenter;
                lost=Age>.42f;
                if (Age>.6f && !RitualXRInput.IsTracked(XRNode.RightHand)) sawUntracked=true;
                Require(meal.NutCount==Demonstrations && Age<4f,"tracking loss did not reoffer");
            }
            else
            {
                var wrist=Vector3.Lerp(meal.FoodCenter,meal.ParticipantMouthTarget,
                    Mathf.SmoothStep(0f,1f,(Age-.65f)/.82f));
                if (Age>.65f && Vector3.Distance(wrist,meal.FoodCenter)>.04f) lifted=true;
                if (left) l=wrist; else r=wrist;
                if (Age>.95f) Frame("04-lift");
                Require(Age<4,"could not reach mouth");
            }
        }
        if (stage=="PlayerChewing")
        {
            focus=hostess.position;
            confirm=retry;
            Require(!meal.response.Waiting && meal.response.AcceptedCount==0,"chewing accepted input");
        }
        if (stage=="AwaitPlayerResponse")
        {
            focus=hostess.position;
            if (Age<1.1f)
                nod=24f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(Age/1.1f));
            if (retry && Age<1.5f)
            {
                confirm=true;
                if (Age>.24f && RitualXRInput.PrimaryPressed(XRNode.RightHand)) sawHeld=true;
            }
            if (Age>1.18f && !meal.response.Accepted) sawNod=true;
            if (Age<1.95f)
                Require(!meal.response.Accepted && meal.response.AcceptedCount==0,"nod or held button acknowledged");
            if (Age>1.72f && !RitualXRInput.PrimaryPressed(left?XRNode.LeftHand:XRNode.RightHand) &&
                meal.response.ButtonFallbackAvailable) sawReleased=true;
            if (Age>1.95f && sawReleased) { confirm=true; pressed=true; }
            Require(Age<4,"no fresh button response");
        }
        var look=Quaternion.LookRotation(focus-eye)*Quaternion.Euler(nod,0,0);
        head(player.controlledCamera,eye,look);
        input(l,r,lost,!left && confirm,false,left && confirm);
        return false;
    }

    bool CheckEnd()
    {
        if (second.Stage=="WaitingForMeal" && Age<1f) return false;
        Require(second.Stage!="WaitingForMeal","no handoff to second ritual");
        Require(meal.CompletionCount==1 && meal.PlayerResponses==1 && meal.response.AcceptedCount==1,
            "meal did not finish exactly once");
        Require(sawNod && sawReleased && pressed && meal.response.Method=="Button" &&
            !meal.response.Waiting && meal.SkipSource==null,"response method mismatch");
        Require(meal.NutCount==Demonstrations+1 && meal.CrunchCount==meal.NutCount,
            "nut/crunch count mismatch");
        Require(meal.ReofferCount==(retry?1:0) && invites==pickups,"reoffer count mismatch");
        Require(!retry || (sawHeld && sawUntracked && sawReacquired),"tracking/held-button branch untested");
        Require(meal.ResponseEndedDsp-meal.ResponseStartedDsp>=meal.responseClip.length-.08 &&
            meal.RetractionStartedDsp>=meal.ResponseEndedDsp,"host MMM timing");
        Require(host.Space.Props.BowlDocked && !meal.FoodHeld,"bowl not docked");
        note($"PASS Meal63 variant={variant} role={RitualSession.SelectedGender} left={left} retries={meal.ReofferCount} " +
            $"nuts={meal.NutCount} crunch={meal.CrunchCount} response={meal.response.Method}/{meal.response.ResponseSeconds:F2}s " +
            $"mic={meal.response.MicrophoneStatus} second={second.Stage}");
        return true;
    }
}
