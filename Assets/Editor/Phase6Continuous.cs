using System;
using System.Linq;
using UnityEngine;
using Object=UnityEngine.Object;

// Continue on the same simulated devices. Read game state, write only XR inputs.
// Spawn runs never change the clock. The edit-time fixture speeds up travel/bows.
internal sealed class Phase6Continuous
{
    readonly RitualOpeningPreview host;
    readonly PlayerController player;
    readonly FemaleHandTrackingPreview hands;
    readonly Action<string> note, shot;
    readonly Action<Transform,Vector3,Quaternion> head;
    readonly Action<Vector3,Vector3,bool,bool,bool> feed;
    readonly Action<Vector3,Vector3,bool,bool,bool,bool> both;
    readonly Action<string,Vector3,Vector3> observe;
    readonly bool female,fast;
    readonly int variant;
    readonly RitualFirstBowPreview[] bows;
    readonly RitualFarewellPreview farewell;
    readonly RitualFinalConversationPreview talk;
    readonly RitualDeparturePreview departure;
    readonly Vector3 forward, right, seated;
    Phase63MealProbe meal;
    Phase64DrinkProbe drink;
    int part, ends;
    readonly int stop;
    float since;
    float Age => Time.time-since;
    bool rose,returned,captured;
    string phase;
    public Phase6Continuous(RitualOpeningPreview host,PlayerController player,FemaleHandTrackingPreview hands,
        Action<string> note,Action<Transform,Vector3,Quaternion> head,Action<Vector3,Vector3,bool,bool,bool> feed,
        Action<Vector3,Vector3,bool,bool,bool,bool> both,Action<string> shot,
        Action<string,Vector3,Vector3> observe,int variant,bool fast,int initial,int last)
    {
        part=initial; stop=last;
        this.host=host; this.player=player; this.hands=hands; this.note=note; this.head=head;
        this.feed=feed; this.both=both; this.shot=shot; this.observe=observe;
        this.variant=variant; this.fast=fast;
        female=RitualSession.SelectedGender==Gender.Woman;
        var all=Object.FindObjectsByType<RitualFirstBowPreview>(FindObjectsSortMode.None);
        bows=new[]{all.Single(x=>x.GetType()==typeof(RitualFirstBowPreview)),
            all.OfType<RitualSecondBowPreview>().Single(),all.OfType<RitualThirdBowPreview>().Single()};
        farewell=Object.FindFirstObjectByType<RitualFarewellPreview>();
        talk=Object.FindFirstObjectByType<RitualFinalConversationPreview>();
        departure=Object.FindFirstObjectByType<RitualDeparturePreview>();
        departure.experienceEnded.AddListener(()=>ends++);
        seated=player.playerRigRoot.InverseTransformPoint(player.controlledCamera.position);
        forward=RitualArrivalPlacement.SeatForward(player);
        right=RitualArrivalPlacement.SeatRight(player);
        note($"Phase6 continuation variant={variant} fixture={fast}");
    }
    void Enter(string s)
    {
        if (phase==s) { Check(Age<55,"stalled in "+phase); return; }
        phase=s;
        since=Time.time;
        captured=false;
        note(s);
    }
    static void Check(bool test,string msg) { if (!test) throw new InvalidOperationException(msg); }
    Vector3 Eye => player.playerRigRoot.TransformPoint(seated);
    void Watch(Vector3 focus)
    {
        head(player.controlledCamera,Eye,Quaternion.LookRotation(focus-Eye));
        var lap=Eye-Vector3.up*.38f+forward*.20f;
        feed(lap-right*.19f,lap+right*.19f,false,false,false);
    }
    public bool Drive()
    {
        if (fast) Time.timeScale=(part==0 || part==2 || part==5 || part==7)?2.4f:1f;
        if (part+2>stop) return true;
        switch (part)
        {
            case 0: Bow(0); break;
            case 1:
                if (meal==null) meal=new Phase63MealProbe(host,player,hands,note,head,both,shot,variant);
                if (meal.Drive()) part++;
                break;
            case 2: Bow(1); break;
            case 3:
                if (drink==null) drink=new Phase64DrinkProbe(host,player,hands,note,head,feed,shot,variant);
                if (drink.Drive()) part++;
                break;
            case 4:
                Enter("Conversation3/"+talk.Stage);
                Check(talk.Failure==null,talk.Failure);
                Watch(female?host.Space.Bow.position:host.Space.maleRig.GazeOrigin.position);
                if (Age>.5f) shot("64-conversation");
                if (talk.Stage=="Complete")
                {
                    Check(talk.CompletionCount==1 && talk.ReminderCount==0,"Last exchange");
                    part++;
                }
                break;
            case 5: Bow(2); break;
            case 6: Goodbye(); break;
            case 7: return Depart();
        }
        return false;
    }

    void Bow(int id)
    {
        var b=bows[id];
        Enter("Ritual"+(id+1)+"/"+b.Stage);
        var target=host.Space.femaleRig.Head.position;
        Watch(target);
        Check(b.Failure==null,$"{b.Failure} {b.ClosestPass} palm={b.MinimumPalmClearance:F4} arm={b.MinimumForearmClearance:F4}");
        if (!captured && ((b.Stage=="Kneeling" && Age>1.5f) ||
            (b.Stage=="Bow1" && Age>.85f) || (b.Stage=="Recover1" && Age>1f) ||
            (b.Stage=="StandingUp" && Age>1.35f) || (b.Stage=="Bow3" && Age>3.1f)))
        {
            captured=true;
            var label="bow-"+(id+1)+"-"+b.Stage;
            shot(label);
            observe(label+"-hand",target+Vector3.up*.08f,-host.male.right*.84f+Vector3.up*.28f+host.male.forward*.34f);
            note($"Crown {b.Stage} reach={b.MaxReachRatio:F3} margin={b.MinimumPalmClearance:F4}/{b.MinimumForearmClearance:F4}");
        }
        if (b.Stage!="Complete") return;
        note($"BOW {id+1} {b.BowCount} contacts={b.CrownContacts} clearance={b.MinimumPalmClearance:F4}/{b.MinimumForearmClearance:F4} samples={b.ClearanceSamples} closest={b.ClosestPass} maxReach={b.MaxReachRatio:F4} crownOffset={b.VisibleCrownOffset:F4} seated={b.MaleRemainedSeated}");
        Check(b.BowCount==3 && b.CrownContacts==3 && b.CompletionCount==1 && b.PoseRestored &&
              b.VisibleCrownOffset>.045f && b.VisibleCrownOffset<.09f && b.MaleRemainedSeated && b.ClearanceSamples>0 &&
              (b.UsesPairedClip ? b.MaxReachRatio<=.95f && b.MaxAssistanceError<.001f : b.MaxReachRatio<=.921f) &&
              b.MinimumPalmClearance>=-.002f && b.MinimumForearmClearance>=-.002f,"Bow or head clearance failed");
        part++;
    }
    void Goodbye()
    {
        var g=farewell;
        var s=g.Stage;
        Enter("Farewell/"+s);
        Check(g.Failure==null,g.Failure);
        Check(!g.ChairMoved && !g.ClickPlayed,"Repeated initial chair or click");
        var eye=Eye;
        float rise=0;
        if (s=="AwaitStanding")
        {
            if (Age>.62f) shot("64-goodbye-lift");
            rise=Mathf.SmoothStep(0,1,(Age-1.6f)/.77f);
        }
        if (s=="StandingConfirmed") rose=true;
        if (rose) rise=1;
        if (s=="AwaitSitting") { rise=1-Mathf.SmoothStep(0,1,(Age-.4f)/.75f); returned=true; }
        else if (returned) rise=0;
        eye.y=player.playerRigRoot.position.y+Mathf.Lerp(RitualBodyCalibration.SeatedHeight,RitualBodyCalibration.StandingHeight,rise);
        var target=(female ? host.Space.femaleRig : host.Space.maleRig).GazeOrigin.position;
        if (s=="FootGreeting") target+=Vector3.down*.24f;
        head(player.controlledCamera,eye,Quaternion.LookRotation(target-eye));
        var rest=eye-Vector3.up*.42f+forward*.15f;
        var l=rest-right*.22f;
        var r=rest+right*.22f;
        var reach=g.Reach;
        if ((s=="AwaitShoulders" || s=="MaleContact") && reach)
        {
            float w=s=="MaleContact"?1:Mathf.SmoothStep(0,1,(Age-.48f)/.58f);
            l=Vector3.Lerp(l,reach.leftGoal.position,w);
            r=Vector3.Lerp(r,reach.rightGoal.position,w);
        }
        feed(l,r,false,false,false);
        if (!captured && ((female && g.FootContactSeconds>.4f && s=="FootGreeting") ||
            (!female && s=="MaleContact" && g.Forehead!=null && g.Forehead.Touched)))
        {
            captured=true;
            shot("64-goodbye");
            observe("64-goodbye-contact",female?player.playerAnimator.GetBoneTransform(HumanBodyBones.LeftFoot).position+Vector3.up*.15f:
                g.Forehead.HostPoint-Vector3.up*.14f,right*1.22f+Vector3.up*.13f);
        }
        if (s!="Complete") return;
        note($"Farewell contact={g.ContactDuration:F3} clicked={g.ClickPlayed} chair={g.ChairMoved} count={g.CompletionCount} raised={rose} returned={returned}");
        Check(rose && returned && g.SkipSource==null && g.CompletionCount==1 &&
            g.ContactDuration>=(female?1.98f:3.96f) && (female || g.Forehead.ContactCount==1),"Farewell did not finish");
        part++;
    }
    bool Depart()
    {
        var d=departure;
        Enter("Departure/"+d.Stage);
        Check(d.Failure==null,d.Failure);
        if (!d.FemaleExited) Watch(d.MaleExited ? host.female.position+Vector3.up*1.18f : host.male.position+Vector3.up*1.25f);
        else Watch(Eye+forward);
        if (d.Stage!="ExperienceComplete" || Age<.55f) return false;
        var end=Object.FindFirstObjectByType<RitualEndPanel>();
        note($"Exit M={d.MaleExitTime:F3} F={d.FemaleExitTime:F3} packed={d.ItemsCarried} endEvents={ends} panel={end && end.IsVisible}");
        Check(d.MaleExited && d.FemaleExited && d.MaleExitTime<d.FemaleExitTime && d.ItemsCarried &&
            d.CompletionCount==1 && end && end.IsVisible && ends==1,"Departure order or panel");
        shot("65-end");
        return true;
    }
}
