using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Editor only. Segment tests seed the hosts and complete the preceding stage
// in the simulation. The segment being measured runs from XR input.
public static class Phase62Acceptance
{
    const string Key = "Phase62.Acceptance";
    enum Route { None, Male, Female, Delayed, Refuse, Facilitator, Both }
    internal static bool Requested => SessionState.GetInt(Key, 0) != 0;
    [MenuItem("Tools/VRitual/Phase6/Wash/Male, right hand dry")]
    static void Male() => Run(1);
    [MenuItem("Tools/VRitual/Phase6/Wash/Female, observe")]
    static void Female() => Run(2);
    [MenuItem("Tools/VRitual/Phase6/Wash/Inactivity, static hands, alternating dry")]
    static void Delayed() => Run(3);
    [MenuItem("Tools/VRitual/Phase6/Wash/Refuse with controller")]
    static void Refuse() => Run(4);
    [MenuItem("Tools/VRitual/Phase6/Wash/Facilitator skips")]
    static void Staff() => Run(5);
    [MenuItem("Tools/VRitual/Phase6/Wash/Simultaneous dry")]
    static void Both() => Run(6);

    [MenuItem("Tools/VRitual/Phase6/Full/Boy spawn to exit panel 1x")]
    static void FullMale() => ThroughEnd(1,true);
    [MenuItem("Tools/VRitual/Phase6/Full/Girl spawn to exit panel 1x")]
    static void FullFemale() => ThroughEnd(2,true);
    public static void ThroughEnd(int route,bool spawn=false,int variant=0)
        => Begin(route,spawn,variant);
    const string Segments = "Tools/VRitual/Phase6/Segments/";
    [MenuItem(Segments+"Wash - delayed then alternate hands")]
    static void CheckDelayed() => Segment(3,1,0,1);
    [MenuItem(Segments+"Wash - female observer")]
    static void CheckObserver() => Segment(2,1,0,1);
    [MenuItem(Segments+"Meal - male left hand")]
    static void CheckLeft() => Segment(1,3,2,3);
    [MenuItem(Segments+"Meal - female tracking recovery")]
    static void CheckRecovery() => Segment(2,3,1,3);
    [MenuItem(Segments+"Drink - male no response")]
    static void CheckStill() => Segment(1,5,2,5);
    [MenuItem(Segments+"Drink - female tracking recovery")]
    static void CheckReturn() => Segment(2,5,1,6);
    [MenuItem(Segments+"Farewell - male through panel")]
    static void CheckMaleExit() => Segment(1,8,0,9);
    [MenuItem(Segments+"Farewell - female through panel")]
    static void CheckFemaleExit() => Segment(2,8,0,9);

    // Local fixtures seed only the predecessor of the segment under test.
    // 1 wash, 2 first bow, 3 food, 4 second bow, 5 cup, 6 conversation, 7 final bow, 8 farewell.
    public static void Segment(int route,int start,int variant=0,int last=9)
    {
        if (start<1 || start>8 || last<start || last>9) throw new ArgumentOutOfRangeException();
        SessionState.SetInt(Key+".start",start);
        SessionState.SetInt(Key+".last",last);
        try { Begin(route,false,variant); }
        catch { SessionState.EraseInt(Key+".start"); SessionState.EraseInt(Key+".last"); throw; }
    }

    public static void Run(int route) => Begin(route,false,-1);
    static void Begin(int route,bool spawn,int variant)
    {
        if (route < 1 || route > (int)Route.Both) throw new ArgumentOutOfRangeException(nameof(route));
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isUpdating ||
            EditorApplication.isCompiling || SceneManager.sceneCount != 1 ||
            SceneManager.GetActiveScene().path != RitualPlayModeEntry.Courtyard)
            throw new InvalidOperationException("Run the wash probe from the idle courtyard editor.");
        // This fixture never saves, opens or reloads a scene in Edit Mode.
        SessionState.SetInt(Key,route);
        SessionState.SetInt(Key+".variant",variant);
        SessionState.SetBool(Key+".spawn",spawn);
        try
        {
            if (spawn) Phase61Acceptance.RunFromSpawn(route==2?2:1);
            else Phase61Acceptance.RunFastFixture(route==2?2:1);
        }
        catch { SessionState.EraseInt(Key); throw; }
    }

    internal static Probe Take()
    {
        int route=SessionState.GetInt(Key,0);
        SessionState.EraseInt(Key);
        return route != 0 ? new Probe(route) : null;
    }

    internal sealed class Probe
    {
        readonly Route route;
        internal readonly string Folder;
        internal bool Active { get; private set; }
        RitualOpeningPreview host;
        RitualWashPreview wash;
        RitualFirstBowPreview first;
        PlayerController player;
        FemaleHandTrackingPreview hands;
        Action<string> note, shot;
        Action<string,Vector3,Vector3> observe;
        Action<Transform,Vector3,Quaternion> head;
        Action<Vector3,Vector3,bool,bool,bool> feed;
        readonly HashSet<string> states=new HashSet<string>();
        readonly HashSet<string> shots=new HashSet<string>();
        string stage;
        float start, since, lastNote, sideDelay, minClear=float.PositiveInfinity;
        float maxVisibleDistance, maxTrackedDistance;
        int previousHelp=-1;
        bool sent, hintSeen, sawWater, sawDry, firstSwipe, secondSwipe, recovering, sawSeats;
        Vector3 seated, forward, right, wetLeft, wetRight;
        float Age => Time.time-since;
        bool IsReturn => stage=="ReturnSeat" || stage=="Reseat" || stage=="SeatedPause";
        bool FemaleRoute => route==Route.Female;
        bool Decline => route==Route.Refuse || route==Route.Facilitator;
        internal int StartAt {get;}
        internal int StopAt {get;}
        internal int Variant {get;}
        internal bool ThroughEnd => Variant>=0;
        internal Probe(int route)
        {
            this.route=(Route)route;
            StartAt=SessionState.GetInt(Key+".start",0);
            StopAt=SessionState.GetInt(Key+".last",9);
            SessionState.EraseInt(Key+".start");
            SessionState.EraseInt(Key+".last");
            Variant=SessionState.GetInt(Key+".variant",-1);
            bool spawn=SessionState.GetBool(Key+".spawn",false);
            SessionState.EraseInt(Key+".variant");
            SessionState.EraseBool(Key+".spawn");
            Folder=StartAt>0 ? Path.Combine("Captures","Phase6",this.route+"-segment-"+StartAt+"-"+Variant) : ThroughEnd ? Path.Combine("Captures","Phase6",this.route+(spawn?"-spawn-":"-fixture-")+Variant)
                : Path.Combine("Captures","Phase62",this.route.ToString());
        }

        static void Check(bool pass,string message)
        {
            if (!pass) throw new InvalidOperationException(message);
        }
        internal void Start(RitualOpeningPreview opening,PlayerController p,FemaleHandTrackingPreview h,
            Action<string> log,Action<Transform,Vector3,Quaternion> headset,
            Action<Vector3,Vector3,bool,bool,bool> controllers,Action<string> capture,
            Action<string,Vector3,Vector3> inspection)
        {
            host=opening; player=p; hands=h; note=log; head=headset; feed=controllers; shot=capture; observe=inspection;
            wash=Object.FindFirstObjectByType<RitualWashPreview>();
            first=host.GetComponents<RitualFirstBowPreview>().Single(x=>x.GetType()==typeof(RitualFirstBowPreview));
            Check(wash && first && hands && wash.Stage=="Conversation2" && wash.CompletionCount==0,
                "Unexpected greeting handoff");
            Check(FemaleRoute==(RitualSession.SelectedGender==Gender.Woman),"Wrong role");
            start=Time.time;
            seated=p.playerRigRoot.InverseTransformPoint(p.controlledCamera.position);
            forward=RitualArrivalPlacement.SeatForward(p);
            right=RitualArrivalPlacement.SeatRight(p);
            Time.timeScale=1f;
            Active=true;
            note($"Phase62={route} wash after first greeting, eye={p.controlledCamera.position.y:F3}");
        }

        internal bool Drive()
        {
            Check(SceneManager.GetActiveScene().path==RitualPlayModeEntry.Ceremony,"Unexpected scene change");
            Check(wash && wash.Failure==null && host.Failure==null && first.Failure==null,
                wash ? $"failure: {wash.Failure} {host.Failure} {first.Failure}" : "Missing wash");
            if(stage!=wash.Stage)
            {
                if(stage!=null) note($"End {stage} duration={Age:F3} gaze={wash.GazeSeconds:F2}s");
                if(stage=="Conversation2" && (route==Route.Delayed || FemaleRoute))
                    Check(wash.GazeSeconds<.3f,"Away-facing conversation did not test gaze-free handoff");
                if(stage=="SeatedPause") Check(Age>=1.15f,"Seat pause too short");
                stage=wash.Stage; since=Time.time; previousHelp=-1; lastNote=-1f;
                Check(states.Add(stage),"Repeated stage "+stage);
                note($"Wash/{stage} elapsed={Time.time-start:F2} clicks={wash.ClickCount} host={wash.HostWashSeconds:F3}/{wash.HostDrySeconds:F3} guestDry={wash.PlayerDrySeconds:F3} source={wash.SkipSource}");
            }
            Check(Age<32f && Time.time-start<105,"Timeout in "+stage);
            Check(wash.ClickCount<=1,"Repeated wash signal");
            Check(!FemaleRoute || !stage.StartsWith("Player"),"Offered the basin to a female guest");
            Check(wash.CompletionCount<=1,"Repeated wash completion");
            if(stage=="Complete") return CheckEnd();

            var eye=player.playerRigRoot.TransformPoint(seated);
            var focus=host.Space.Props.WashCenter.position;
            if(stage=="Conversation2")
                focus=route==Route.Delayed||FemaleRoute
                    ?eye+Quaternion.AngleAxis(88,Vector3.up)*forward:wash.GazeTarget.position;
            if(IsReturn || stage=="WashSignal")
                focus=host.femaleVisible.GetBoneTransform(HumanBodyBones.Head).position;
            var lap=player.playerAnimator.GetBoneTransform(HumanBodyBones.Hips).position+forward*.12f+Vector3.up*.03f;
            var l=lap-right*.18f; var r=lap+right*.18f;
            bool refuse=false;
            bool washing=stage=="PlayerWashing";
            bool drying=stage=="PlayerDrying";
            if(washing || drying)
            {
                Check(wash.LeftGoal && wash.RightGoal,"Missing palm goals");
                focus=(wash.LeftGoal.position+wash.RightGoal.position)*.5f;
                if(previousHelp!=wash.HelpLevel)
                {
                    note($"help={wash.HelpLevel} age={Age:F2} text={wash.HintVisible}");
                    previousHelp=wash.HelpLevel;
                }
                if(wash.HintVisible)
                {
                    Check(route==Route.Delayed && washing && Age>=14.8f,"Unexpected or early text");
                    hintSeen=true;
                    if(shots.Add("hint"))shot("62-late-hint");
                }
                if(Decline)
                {
                    Check(!drying,"Refusal led to drying");
                    if(Age>.95f)
                    {
                        if(route==Route.Refuse) refuse=Age<1.38f;
                        else if(!sent) wash.SkipByFacilitator();
                        sent=true;
                    }
                    Check(Age<5f,"Refusal did not close the invitation");
                }
                else if(washing)
                {
                    float t=Age-(route==Route.Delayed?16f:.3f);
                    float move=route==Route.Delayed?Mathf.Max(0,t-4.8f):t;
                    var sway=forward*(.029f*Mathf.Sin(6f*move));
                    // Raise outside the lip, advance above it, then lower the palms.
                    Vector3 IntoWater(bool left,Vector3 start)
                    {
                        var aim=Wrist(left)+(left?sway:-sway);
                        var over=aim+Vector3.up*.138f;
                        var raised=over-forward*.285f+right*(left?-.13f:.13f);
                        if(t<.42f) return Vector3.Lerp(start,raised,Mathf.SmoothStep(0,1,t/.42f));
                        if(t<.89f) return Vector3.Lerp(raised,over,Mathf.SmoothStep(0,1,(t-.42f)/.47f));
                        return Vector3.Lerp(over,aim,Mathf.SmoothStep(0,1,(t-.89f)/.32f));
                    }
                    l=IntoWater(true,l);
                    r=IntoWater(false,r);
                    wetLeft=l; wetRight=r;
                    if(route==Route.Delayed && t<4.7f)
                        Check(!wash.PlayerWashed && wash.PlayerDrySeconds<=0f, "Stationary hands progressed to towel");
                    if(t>1.95f && move>.45f)
                    {
                        sawWater=true;
                        Check(!wash.HintVisible,"Help followed active washing");
                        Frame("62-05-guest-water",focus,true);
                    }
                }
                else
                {
                    if(route==Route.Delayed) Check(sawWater && hintSeen,"Stationary hands or no late cue");
                    Vector3 Withdraw(Vector3 wet,Vector3 lap)
                    {
                        var up=wet+Vector3.up*.155f;
                        var back=up-forward*.28f;
                        if (Age<.29f) return Vector3.Lerp(wet,up,Mathf.SmoothStep(0,1,Age/.29f));
                        if (Age<.63f) return Vector3.Lerp(up,back,Mathf.SmoothStep(0,1,(Age-.29f)/.34f));
                        return Vector3.Lerp(back,lap,Mathf.SmoothStep(0,1,(Age-.63f)/.53f));
                    }
                    l=Withdraw(wetLeft,l);
                    r=Withdraw(wetRight,r);
                    float t=Age-1.85f;
                    float rise=Mathf.SmoothStep(0,1,t/.42f);
                    var rub=Vector3.up*(.036f*Mathf.Sin(t*7.0f));
                    if(route==Route.Delayed && t>=1.28f && !recovering)
                    {
                        recovering=true; sideDelay=wash.PlayerDrySeconds;
                        Check(sideDelay>.1f && sideDelay<1.9f,"First hand did not contribute");
                    }
                    float blendLeft=route==Route.Delayed?rise*(1-Mathf.SmoothStep(0,1,(t-1.23f)/.35f)):route==Route.Both?rise:0;
                    float blendRight=route==Route.Delayed?Mathf.SmoothStep(0,1,(t-1.78f)/.36f):rise;
                    l=Vector3.Lerp(l,Wrist(true)+rub,blendLeft);
                    r=Vector3.Lerp(r,Wrist(false)-rub,blendRight);
                    if(blendLeft>.97f) firstSwipe=true;
                    if(blendRight>.97f) secondSwipe=true;
                    if(wash.PlayerDrySeconds>.3f || t>2.2f)
                    {
                        sawDry=true;
                        Frame("62-06-guest-towel",focus,true);
                    }
                }
                if (Age-lastNote>.70f)
                {
                    lastNote=Age;
                    note($"t={Age:F2} hold={wash.PlayerHold:F2} progress={wash.InteractionProgress:F2} dry={wash.PlayerDrySeconds:F2} hapticsRequested={wash.HapticRequests} goals={wash.LeftGoal.position:F3}/{wash.RightGoal.position:F3}");
                }
            }
            if(stage=="Conversation2"&&Age>.65f) Pair("62-01-quiet");
            if(stage=="CollectBasin" && !host.Space.Props.BasinDocked) Frame("62-02-lift",focus,false);
            if(stage=="HostWashing" && Age>1.8f) Frame("62-03-demo-water",focus,false);
            if(stage=="HostDrying" && Age>2.65f)
                Frame("62-04-demo-towel",host.femaleVisible.GetBoneTransform(HumanBodyBones.LeftLowerArm).position,false);
            if(stage=="HostDrying" && Age>3f && shots.Add("reach-check"))
            {
                var m=host.maleVisible;
                note($"REACH {Age:F2} error={wash.HostHandError:F3} target={wash.WipePoint:F3} arms={(m.GetBoneTransform(HumanBodyBones.LeftUpperArm).position-wash.WipePoint):F3}/{(m.GetBoneTransform(HumanBodyBones.RightUpperArm).position-wash.WipePoint):F3}");
            }
            if(stage=="HostDrying" && wash.HostDrySeconds>1.3f) Towel("62-04-demo-towel-late");
            if(stage=="PlayerDrying" && route==Route.Delayed && secondSwipe && wash.PlayerDrySeconds>1.35f)
                Towel("62-06-guest-towel-right");
            if(stage=="ReturnBasin" && host.Space.Props.BasinDocked) Frame("62-07-return",focus,false);
            if(stage=="SeatedPause" && !sawSeats && host.femaleVisible.GetBool("SitDown") && host.maleVisible.GetBool("Sit")
                && !host.femaleVisible.IsInTransition(0)
                && host.femaleVisible.GetCurrentAnimatorStateInfo(0).shortNameHash == Animator.StringToHash("SitDown")
                && host.Space.Props.BasinDocked)
            {
                sawSeats=true;
                var delta=Vector3.ProjectOnPlane(host.female.position-host.femaleSeat.position,Vector3.up);
                note($"Settled seats male=Sit female=SitDown horizontal offset={delta.magnitude:F3}m");
                Pair("62-08-sit");
                shot("62-08-sit-eye");
            }
            CheckClearance();
            var view=Quaternion.LookRotation(focus-eye);
            head(player.controlledCamera,eye,view);
            feed(l,r,false,false,refuse);
            return false;
        }
        Vector3 Wrist(bool left)
        {
            var target=left?hands.LeftTarget:hands.RightTarget;
            return (left?wash.LeftGoal:wash.RightGoal).position-RitualPropGrip.TrackedPalmOffset(
                player.playerAnimator,left,target);
        }
        float minScalp=float.PositiveInfinity;
        string nearAt;
        void CheckClearance()
        {
            var rig=host.Space.femaleRig;
            var skull=rig.Head.position;
            var crown=rig.AssistCrown.position;
            var scalp=crown-(crown-skull).normalized*.09f; // same proxy as RitualSeatedAssist
            var body=host.maleVisible;

            void Test(Vector3 a,Vector3 b,float r,HumanBodyBones bone)
            {
                var ab=b-a;
                float t=Mathf.Clamp01(Vector3.Dot(scalp-a,ab)/Mathf.Max(ab.sqrMagnitude,1e-8f));
                float separation=Vector3.Distance(scalp,a+ab*t)-r-.09f;
                if(separation>=minScalp)return;
                minScalp=separation;
                nearAt=$"{wash.Stage}/{bone} @{Age:F2}s";
            }
            for(int i=0;i<2;++i)
            {
                bool left=i==0;
                var wrist=body.GetBoneTransform(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand).position;
                var elbow=left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm;
                Test(body.GetBoneTransform(elbow).position,wrist,.044f,elbow);
                var palm=RitualPropGrip.Center(body,left);
                minClear=Mathf.Min(minClear,Vector3.Distance(skull,palm));
                Test(wrist,palm,.032f,left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);
                var startBone=left?HumanBodyBones.LeftThumbProximal:HumanBodyBones.RightThumbProximal;
                for(int f=0;f<5;f++)
                {
                    var p=wrist;
                    for(int j=0;j<3;j++)
                    {
                        var id=(HumanBodyBones)((int)startBone+3*f+j);
                        var phalanx=body.GetBoneTransform(id);
                        if(!phalanx)break;
                        var q=phalanx.position;
                        Test(p,q,j==0?.023f:.012f,id);
                        if(j==2)Test(q,q+(q-p).normalized*.027f,.012f,id);
                        p=q;
                    }
                }
            }
        }
        void Pair(string label)
        {
            if(!shots.Add(label))return;
            var mid=(host.maleVisible.GetBoneTransform(HumanBodyBones.Hips).position+
                host.femaleVisible.GetBoneTransform(HumanBodyBones.Hips).position)*.5f+Vector3.up*.31f;
            var across=Vector3.ProjectOnPlane(host.female.position-host.male.position,Vector3.up);
            var view=Vector3.Cross(Vector3.up,across).normalized;
            if(view.sqrMagnitude<.5f) view=-forward;
            if(Vector3.Dot(view,-forward)<0f) view=-view;
            observe(label,mid,view*Mathf.Max(2.35f,across.magnitude*1.1f+.95f)+Vector3.up*.42f);
        }
        void Frame(string label,Vector3 focus,bool guest)
        {
            if(!shots.Add(label))return;
            shot(label+"-eye");
            var visitor=guest?player.controlledCamera.position:host.maleVisible.GetBoneTransform(HumanBodyBones.Head).position;
            var serving=host.femaleVisible.GetBoneTransform(HumanBodyBones.Head).position;
            var lateral=Vector3.Cross(Vector3.up,visitor-serving).normalized;
            if(!guest && Vector3.Dot(lateral,-forward)<0f) lateral=-lateral;
            float range=guest?1.32f:1.75f;
            observe(label+"-side",focus,lateral*range+Vector3.up*.40f);
            if(stage=="HostDrying" || stage=="PlayerDrying") Towel(label+"-detail");
            if(!guest)
            {
                var basin=host.Space.Props.basin;
                var leftGrip=Vector3.Distance(RitualPropGrip.Center(host.femaleVisible,true),basin.Find("GripLeft").position);
                var rightGrip=Vector3.Distance(RitualPropGrip.Center(host.femaleVisible,false),basin.Find("GripRight").position);
                note($"SERVICE {stage} docked={host.Space.Props.BasinDocked} hostPalmToHandle L/R={leftGrip:F3}/{rightGrip:F3}m towelOffer={host.TowelOffer:F2} maleHandError={wash.HostHandError:F3}m");
                return;
            }
            foreach(bool left in new[]{true,false})
            {
                if(route==Route.Male && stage=="PlayerDrying" && left)continue;
                if(route==Route.Delayed && stage=="PlayerDrying" && !left)continue;
                var goal=(left?wash.LeftGoal:wash.RightGoal).position;
                var target=left?hands.LeftTarget:hands.RightTarget;
                var tracked=target.position+RitualPropGrip.TrackedPalmOffset(player.playerAnimator,left,target);
                var palm=RitualPropGrip.Center(player.playerAnimator,left);
                var upper=player.playerAnimator.GetBoneTransform(left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm);
                var visibleError=Vector3.Distance(palm,goal);
                var trackedError=Vector3.Distance(tracked,goal);
                maxVisibleDistance=Mathf.Max(maxVisibleDistance,visibleError);
                maxTrackedDistance=Mathf.Max(maxTrackedDistance,trackedError);
                note($"CONTACT {stage} L={left} goalFromShoulder={Vector3.Distance(upper.position,goal):F3} trackedDistance={trackedError:F3} visibleDistance={visibleError:F3} palm={palm:F3}");
            }
        }
        void Towel(string label)
        {
            if(!shots.Add(label))return;
            var point=wash.WipePoint;
            var elbow=host.femaleVisible.GetBoneTransform(HumanBodyBones.LeftLowerArm).position;
            var wrist=host.femaleVisible.GetBoneTransform(HumanBodyBones.LeftHand).position;
            var focus=Vector3.Lerp(point,(elbow+wrist)*.5f,.28f);
            var offset=-host.female.right*.52f-host.female.forward*.17f+Vector3.up*.17f;
            observe(label,focus,offset);
            var body=stage=="HostDrying"?host.maleVisible:player.playerAnimator;
            var left=RitualPropGrip.Center(body,true)-point;
            var right=RitualPropGrip.Center(body,false)-point;
            note($"TOWEL {label} wipe={point:F3}m palmMinusWipe L={left:F3} ({left.magnitude:F3}m) R={right:F3} ({right.magnitude:F3}m) camera={focus+offset:F3} lookAt={focus:F3} eye={player.controlledCamera.position:F3}");
        }
        bool CheckEnd()
        {
            Pair("62-09-end");
            note($"Return seated={wash.ReturnedToSeat} washCount={wash.CompletionCount} playerWashed={wash.PlayerWashed} skipped={wash.PlayerSkipped} source={wash.SkipSource} hapticRequests={wash.HapticRequests} minHostPalmToHeadBone={minClear:F3}m minScalp={minScalp:F3}m at {nearAt} keyframeMaxTracked={maxTrackedDistance:F3}m keyframeMaxVisible={maxVisibleDistance:F3}m next={first.Stage}");
            Check(wash.CompletionCount==1 && sawSeats && wash.ReturnedToSeat && host.Space.Props.BasinDocked,"Return seat or docking invalid");
            Check(states.Contains("Conversation2") && states.Contains("WashSignal") && states.Contains("CollectBasin") &&
                states.Contains("HostWashing") && states.Contains("HostDrying") && states.Contains("ReturnSeat") && states.Contains("Reseat") && states.Contains("SeatedPause") &&
                states.Contains("ReturnBasin"),"Missing wash stage");
            Check(wash.ClickCount==1 && wash.HostWashSeconds>=2.99f && wash.HostDrySeconds>=1.99f,"Click or demonstration failed");
            Check(minScalp>0,"Host arm inside scalp proxy "+nearAt);
            Check(minClear>.115f,"Male hand approached female skull during return, inspect side view");
            Check(!wash.HintVisible,"Late cue still visible at completion");
            string source=Convert.ToString(wash.SkipSource);
            if(FemaleRoute || Decline)
            {
                Check(wash.PlayerSkipped && !wash.PlayerWashed && wash.HapticRequests==0,"Observer or refusal awarded physical contact");
                if(FemaleRoute) Check(!states.Contains("PlayerApproach") && (string.IsNullOrEmpty(source)||source=="None"),"Observer treated as refusal");
                if(Decline) Check(sent && source==(route==Route.Refuse?"Player":"Facilitator"),"Wrong skip source");
            }
            else
            {
                Check(sawWater && sawDry && wash.PlayerWashed && !wash.PlayerSkipped && wash.HapticRequests>0,"No valid wash and dry");
                Check(route!=Route.Delayed || (hintSeen && firstSwipe && secondSwipe && sideDelay>.1f),"Did not alternate on delayed route");
                Check(route!=Route.Male || (!firstSwipe&&secondSwipe),"Single-hand route used both");
            }
            note($"TEST PASS {route} through wash only, XR simulator; no physical haptics or HMD verified.");
            return true;
        }
    }
}
