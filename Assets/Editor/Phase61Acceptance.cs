using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using Object = UnityEngine.Object;

// Editor only. Never invoke a success callback, write a participant transform,
// move a host, or override a threshold. The facilitator case uses its real skip.
[InitializeOnLoad]
public static class Phase61Acceptance
{
    const string Key = "Phase61.Acceptance";
    enum Route { None, MaleStill, Female, MaleLean, PlayerSkip, StaffSkip, Recovery, Retreat, FootSkip }
    static Trial current;
    const string QuickKey = Key + ".FastFixture";

    static Phase61Acceptance()
    {
        EditorApplication.playModeStateChanged += Changed;
        InputSystem.onAfterUpdate += Tick;
        Application.logMessageReceived += OnLog;
    }

    [MenuItem("Tools/VRitual/Phase6/Continuous male to first greeting (1x)")]
    static void Boy() => RunFromSpawn(1);
    [MenuItem("Tools/VRitual/Phase6/Continuous female to first greeting (1x)")]
    static void Girl() => RunFromSpawn(2);
    [MenuItem("Tools/VRitual/Phase6/Check active lean")]
    static void Join() => Run(3);
    [MenuItem("Tools/VRitual/Phase6/Check refusal via controller")]
    static void PlayerSkip() => Run(4);
    [MenuItem("Tools/VRitual/Phase6/Check seated facilitator skip")]
    static void StaffSkip() => Run(5);
    [MenuItem("Tools/VRitual/Phase6/Check delayed response and tracking recovery")]
    static void Recovery() => Run(6);
    [MenuItem("Tools/VRitual/Phase6/Check retreat and renewed invitation")]
    static void Retreat() => Run(7);
    [MenuItem("Tools/VRitual/Phase6/Check refusal during foot contact")]
    static void FootSkip() => Run(8);

    // Mode 1 male holds position, 2 female, 3 male leans, 4 male refuses,
    // 5 female facilitator skip, 6 male delayed response and tracking gap,
    // 7 withdrawal during approach followed by a fresh reach, 8 female refuses.
    public static void Run(int mode) => Begin(mode, false);
    public static void RunFastFixture(int mode)
    {
        Begin(mode, false);
        SessionState.SetBool(QuickKey, true);
    }
    public static void RunFromSpawn(int mode) => Begin(mode, true);
    static void Begin(int mode, bool full)
    {
        if (mode < 1 || mode > (int)Route.FootSkip) throw new ArgumentOutOfRangeException(nameof(mode));
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || (scene.isDirty && !Phase62Acceptance.Requested) ||
            SceneManager.sceneCount != 1 || scene.path != RitualPlayModeEntry.Courtyard)
            throw new InvalidOperationException("Start in the saved courtyard in Edit Mode.");
        RitualPlayModeEntry.UseInteractive();
        SessionState.SetInt(Key, full ? mode : -mode);
        if (!full) EditorApplication.isPlaying = true;
        else if (IsFemale((Route)mode)) Phase5CourtyardAcceptance.RunGirl1x();
        else Phase5CourtyardAcceptance.RunBoy1x();
    }
    static bool IsFemale(Route route) => route == Route.Female || route == Route.StaffSkip || route == Route.FootSkip;
    static void Changed(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            int value = SessionState.GetInt(Key, 0);
            SessionState.EraseInt(Key);
            if (value != 0) current = new Trial((Route)Math.Abs(value), value > 0);
        }
        if (change == PlayModeStateChange.ExitingPlayMode && current != null)
        {
            if (!current.Done) current.Note("INCOMPLETE: Play Mode stopped before verdict");
            Application.runInBackground = current.OriginalBackground;
            Time.timeScale = 1f;
            current = null;
        }
        if (change == PlayModeStateChange.EnteredEditMode) SessionState.EraseInt(Key);
    }
    // Called only after Phase 5 has written its full verdict and relinquished input.
    public static bool ContinueFromArrival(bool pass, string summary)
    {
        if (current == null || !current.AwaitingCourtyard || current.Done) return false;
        current.Note("Phase 5: " + summary);
        if (!pass) current.Finish(false, "courtyard failed");
        else current.AwaitingCourtyard = false;
        return true;
    }
    static void Tick()
    {
        if (!Application.isPlaying || current == null || current.Done || current.AwaitingCourtyard) return;
        try { current.Drive(); }
        catch (Exception e) { current.Finish(false, e.ToString()); }
    }
    static void OnLog(string message, string trace, LogType type)
    {
        if (current == null || current.Done) return;
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
        {
            current.Errors++;
            current.Note(type + " " + message);
        }
        else if (type == LogType.Warning) current.Warnings++;
        else if (message.StartsWith("[Touch] ")) current.Note(message);
    }

    sealed class Trial
    {
        readonly Route route;
        readonly Phase62Acceptance.Probe washTest = Phase62Acceptance.Take();
        Phase6Continuous flow;
        bool preset, linked;
        float seatAt;
        void SeedHosts()
        {
            opening.StopAllCoroutines();
            greeting.StopAllCoroutines();
            opening.SetBasinCarried(false);
            bool stood = washTest.StartAt==3 || washTest.StartAt==5;
            foreach (var actor in new[]{opening.male,opening.female})
            {
                bool male=actor==opening.male;
                var seat=male ? opening.maleSeat : stood ? opening.Space.Bow : opening.femaleSeat;
                RitualLocalFixtureNavigation.Place(actor,seat.position);
                actor.rotation=seat.rotation;
                foreach(var a in actor.GetComponentsInChildren<Animator>(true))
                    foreach(var p in a.parameters)
                        if (p.type==AnimatorControllerParameterType.Bool &&
                            (p.name=="Walk" || p.name=="Sit" || p.name=="SitDown" || p.name=="DunXia"))
                            a.SetBool(p.name,male ? p.name=="Sit" : !stood && p.name=="SitDown");
                RitualNavigationClearance.SetSeatedPriority(actor,male || !stood);
            }
            if (!stood) RitualFloorSeat.Begin(opening.femaleVisible);
            typeof(RitualOpeningPreview).GetProperty("MaleSeated").SetValue(opening,true);
            typeof(RitualOpeningPreview).GetProperty("FemaleSeated").SetValue(opening,!stood);
            seatAt=Time.time;
            preset=true;
            Note("SEGMENT fixture start="+washTest.StartAt+" stop="+washTest.StopAt+"; no earlier stages tested");
        }

        void StartSegment()
        {
            var w=Object.FindFirstObjectByType<RitualWashPreview>();
            if (!linked)
            {
                var all=Object.FindObjectsByType<RitualFirstBowPreview>(FindObjectsSortMode.None);
                MonoBehaviour previousStage=washTest.StartAt switch
                {
                    1=>greeting, 2=>w, 3=>all.Single(x=>x.GetType()==typeof(RitualFirstBowPreview)),
                    4=>Object.FindFirstObjectByType<RitualHostMealPreview>(),
                    5=>all.OfType<RitualSecondBowPreview>().Single(), 6=>Object.FindFirstObjectByType<RitualDrinkPreview>(),
                    7=>Object.FindFirstObjectByType<RitualFinalConversationPreview>(), 8=>all.OfType<RitualThirdBowPreview>().Single(),
                    _=>throw new InvalidOperationException()
                };
                previousStage.StopAllCoroutines();
                var prop=previousStage is RitualFirstBowPreview ? typeof(RitualFirstBowPreview).GetProperty("Stage") :
                    previousStage.GetType().GetProperty("Stage");
                prop.SetValue(previousStage,"Complete");
                linked=true;
                return;
            }
            if (washTest.StartAt==1)
            {
                Check(w.Failure==null,w.Failure);
                if (w.Stage=="Conversation2") washTest.Start(opening,player,hands,Note,Head,Hands,Shot,Observe);
            }
            else flow=new Phase6Continuous(opening,player,hands,Note,Head,Hands,HandsBoth,Shot,Observe,washTest.Variant,fast,washTest.StartAt-2,washTest.StopAt);
        }
        readonly bool female;
        readonly string folder, file;
        readonly HashSet<string> captures = new HashSet<string>();
        public readonly bool OriginalBackground;
        public bool Done, AwaitingCourtyard;
        public int Errors, Warnings;
        readonly double start;
        bool loading, sawSeat, sawEntry, sawConversation, sawInvite, sawRise, sawReturn;
        bool facilitatorSent, gapInjected, singleReady, sawMarkers, sawRing;
        Vector3 seatedLocal, chairStart;
        float seatEyeY, phaseTime, lean, firstSeatAge, peakLean;
        string previous, foreheadPhase;
        int lastAudit = -1;
        double changed;
        XRSimulatedHMD hmd;
        XRSimulatedController left, right;
        XRDeviceSimulator sim;
        RitualArrivalPlacement arrival;
        RitualOpeningPreview opening;
        RitualGreetingPreview greeting;
        PlayerController player;
        FemaleHandTrackingPreview hands;
        readonly bool fast;
        int liftSamples, liftFrame = -1;
        float minLiftLeft = 1f, minLiftRight = 1f;
        float Age => Time.time - phaseTime;
        Gender Role => female ? Gender.Woman : Gender.Male;

        public Trial(Route route, bool full)
        {
            this.route = route;
            fast = !full && SessionState.GetBool(QuickKey, false);
            SessionState.EraseBool(QuickKey);
            female = IsFemale(route);
            AwaitingCourtyard = full;
            start = changed = EditorApplication.timeSinceStartup;
            OriginalBackground = Application.runInBackground;
            Application.runInBackground = true;
            Time.timeScale = 1f;
            Time.captureFramerate = 0;
            folder = washTest?.Folder ?? Path.Combine("Captures", "Phase61", route.ToString());
            Directory.CreateDirectory(folder);
            file = Path.Combine(folder, "report.txt");
            File.WriteAllText(file, $"{DateTime.Now:O} {Application.unityVersion} {route} XR Simulator {(fast ? "accelerated transit, real-time gesture" : "1x")} "
                + (full ? "continuous from courtyard spawn" : "arrival fixture, no courtyard traversal") + "\n");
        }
        public void Note(string s) => File.AppendAllText(file, $"[{Time.time:F3}] {s}\n");
        public void Finish(bool pass, string reason)
        {
            if (Done) return;
            Done = true;
            Note($"RESULT: {(pass && Errors == 0 ? "PASS" : "FAIL")} | {route} errors={Errors} warnings={Warnings} {reason}");
            EditorApplication.delayCall += () => { if (Application.isPlaying) EditorApplication.isPlaying = false; };
        }
        void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException(reason);
        }
        void Shot(string label)
        {
            if (!captures.Add(label)) return;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, label + ".png"));
        }
        // Editor-only side view. Do not reposition the XR rig to get a diagnostic shot.
        void Observe(string label, Vector3 focus, Vector3 offset)
        {
            if (!captures.Add(label)) return;
            var observer = new GameObject("Greeting inspection") { hideFlags = HideFlags.HideAndDontSave };
            var camera = observer.AddComponent<Camera>();
            camera.enabled = false;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.fieldOfView = 50;
            camera.nearClipPlane = .03f;
            camera.transform.position = focus + offset;
            camera.transform.LookAt(focus);
            var prior = RenderTexture.active;
            var target = RenderTexture.GetTemporary(960, 720, 24);
            var pixels = new Texture2D(960, 720, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                File.WriteAllBytes(Path.Combine(folder, label + ".png"), pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = prior;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(observer);
                Object.DestroyImmediate(pixels);
            }
        }

        void CheckFloor(Animator body, string label)
        {
            var leftHip = body.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position;
            var rightHip = body.GetBoneTransform(HumanBodyBones.RightUpperLeg).position;
            var center = (leftHip + rightHip) * .5f;
            var left = body.GetBoneTransform(HumanBodyBones.LeftFoot).position;
            var right = body.GetBoneTransform(HumanBodyBones.RightFoot).position;
            var cross = Vector3.Dot(left - right, body.transform.right);
            var depth = Mathf.Abs(Vector3.Dot(left - right, body.transform.forward));
            Note($"Floor {label} cross={cross:F3} stagger={depth:F3} hipY={center.y:F3} anklesY={left.y:F3}/{right.y:F3}");
            Observe(label, center + Vector3.up * .32f + body.transform.forward * .15f,
                body.transform.forward * 1.22f + body.transform.right * .5f + Vector3.up * .43f);
            Check(cross > .08f && depth > .06f, "Ankles not crossed in " + label);
        }

        public void Drive()
        {
            double now = EditorApplication.timeSinceStartup;
            Check(washTest!=null ? now-start<1100 : now-start<240 && (previous==null || now-changed<80), "Timeout at " + previous);
            var scene = SceneManager.GetActiveScene().path;
            if (hmd == null || !hmd.added || left == null || !left.added || right == null || !right.added || !sim)
            {
                hmd = InputSystem.devices.OfType<XRSimulatedHMD>().FirstOrDefault();
                var controllers = InputSystem.devices.OfType<XRSimulatedController>();
                left = controllers.FirstOrDefault(x => x.usages.Contains(UnityEngine.InputSystem.CommonUsages.LeftHand));
                right = controllers.FirstOrDefault(x => x.usages.Contains(UnityEngine.InputSystem.CommonUsages.RightHand));
                sim = Object.FindFirstObjectByType<XRDeviceSimulator>();
                if (!sim || hmd == null || left == null || right == null) return;
            }
            if (flow!=null || (washTest != null && washTest.Active))
            {
                if (flow!=null)
                {
                    if (flow.Drive()) Finish(true,"through segment "+washTest.StopAt);
                    return;
                }
                if (washTest.Drive())
                {
                    if (!washTest.ThroughEnd || washTest.StopAt==1) Finish(true,"through wash and return to seat");
                    else flow=new Phase6Continuous(opening,player,hands,Note,Head,Hands,HandsBoth,Shot,Observe,washTest.Variant,fast,0,washTest.StopAt);
                }
                return;
            }
            if (scene == RitualPlayModeEntry.Courtyard)
            {
                if (loading) return;
                var lobby = Object.FindFirstObjectByType<LobbyOrientation>();
                if (!lobby || !lobby.viewer || !lobby.rig) return;
                var eye = lobby.viewer.transform;
                Head(eye, lobby.rig.position + Vector3.up * 1.70f, lobby.rig.rotation);
                if (now - start < .9 || Mathf.Abs(RitualBodyCalibration.Height(eye,lobby.rig) - 1.70f) > .01f ||
                    !RitualBodyCalibration.CaptureStanding(eye, lobby.rig)) return;
                RitualSession.SelectRole(Role);
                Note($"Fixture role={Role} measured height={RitualBodyCalibration.StandingHeight:F3}. Load through entry fade.");
                loading = true;
                RitualEntryFade.Load(RitualPlayModeEntry.Ceremony, lobby.viewer, _ => Finish(false,"scene load"));
                return;
            }
            Check(scene == RitualPlayModeEntry.Ceremony, "Unexpected scene: " + scene);
            if (!arrival)
            {
                arrival = Object.FindFirstObjectByType<RitualArrivalPlacement>();
                if (!arrival) return;
                opening = arrival.GetComponent<RitualOpeningPreview>();
                greeting = Object.FindObjectsByType<RitualGreetingPreview>(FindObjectsSortMode.None)
                    .Single(x => x.GetType() == typeof(RitualGreetingPreview));
                player = Object.FindFirstObjectByType<PlayerController>();
                Check(opening && greeting && player && RitualSession.HasSelection && RitualSession.SelectedGender == Role &&
                    RitualBodyCalibration.Calibrated && Mathf.Abs(RitualBodyCalibration.StandingHeight - 1.7f) <= .01f, "Arrival bindings/role/height");
                Note($"Arrival role={Role} standing={RitualBodyCalibration.StandingHeight:F3}");
            }
            if (fast)
                Time.timeScale = arrival.Ready &&
                    (opening.Stage == "Entering" || greeting.Stage == "HostApproach" ||
                    greeting.Stage == "MovingChair" || greeting.Stage == "HostsReturning" ||
                    greeting.Stage == "HostDemonstratesSitting") ? 3f : 1f;
            var fail = arrival.Failure ?? opening.Failure ?? greeting.Failure;
            Check(fail == null, fail);
            if (!hands && player.playerAnimator) hands = player.playerAnimator.GetComponent<FemaleHandTrackingPreview>();
            if (washTest!=null && washTest.StartAt>0)
            {
                Time.timeScale=1f;
                if (!preset && opening.Stage=="Entering") SeedHosts();
                if (arrival.Ready)
                {
                    if (preset && Time.time-seatAt>2.65f && hands) StartSegment();
                    return;
                }
            }
            var stage = !arrival.Ready ? "Arrival/" + arrival.Stage :
                opening.Stage != "GreetingReady" ? "Opening/" + opening.Stage : greeting.Stage;
            if (stage != previous)
            {
                previous = stage;
                phaseTime = Time.time;
                changed = now;
                Note($"{stage} pose={player.poseController.CurrentPose} chairMoved={greeting.ChairMoved} skip={greeting.SkipSource}");
            }
            if (opening.Stage == "Entering")
            {
                sawEntry = true;
                Check(!female || arrival.Ready, "Host entered before female seated");
            }
            if (stage == "Arrival/AwaitInitialSitting")
            {
                Check(female || opening.MaleSeated, "Male guest prompted before host sat");
                if (Age > .2f) Shot("01-seat");
                if (firstSeatAge == 0) firstSeatAge = Time.time;
            }
            var camera = player.controlledCamera;
            var rig = player.playerRigRoot;
            if (!arrival.Ready)
            {
                var wanted = camera.position;
                float down = firstSeatAge == 0 ? 0f : Mathf.SmoothStep(0f,1f,(Time.time-firstSeatAge-.55f)/.65f);
                wanted.y = rig.position.y + Mathf.Lerp(1.7f, female ? 1.05f : 1.12f, down);
                Head(camera, wanted, camera.rotation);
                bool confirm = firstSeatAge > 0f && arrival.SittingProgress >= 1f;
                var rest = wanted - Vector3.up*.48f + rig.forward*.18f;
                Hands(rest-rig.right*.22f,rest+rig.right*.22f,false,confirm,false);
                return;
            }
            if (!sawSeat)
            {
                sawSeat = true;
                seatEyeY = camera.position.y;
                seatedLocal = rig.InverseTransformPoint(camera.position);
                chairStart = Chair.position;
                var offset = chairStart - arrival.Anchor.position;
                float lateral = Vector3.Dot(offset, arrival.Anchor.right), front = Vector3.Dot(offset, arrival.Anchor.forward);
                Note($"First seat {player.poseController.CurrentPose} eyeY={seatEyeY:F3} alignment={arrival.EyeError:F3} chairSide={lateral:F3} chairForward={front:F3}");
                Check(player.poseController.CurrentPose == SeatPose && arrival.PlacementCount == 1, "Initial seat");
                if (female)
                {
                    var body = player.playerAnimator;
                    Vector3 Local(HumanBodyBones bone) => arrival.Anchor.InverseTransformPoint(body.GetBoneTransform(bone).position);
                    Note($"Floor pose local hip={Local(HumanBodyBones.Hips):F3} thigh={Local(HumanBodyBones.LeftUpperLeg):F3} knee={Local(HumanBodyBones.LeftLowerLeg):F3} ankle={Local(HumanBodyBones.LeftFoot):F3} toes={Local(HumanBodyBones.LeftToes):F3}");
                    Check(Mathf.Abs(lateral)>.2f && front<-.08f,"Stool not to rear side");
                    Check(player.playerAnimator.GetBool("SitDown") && !player.playerAnimator.GetBool("DunXia"),"Initial floor seat");
                }
            }
            DriveGuest(stage);
        }
        PlayerPoseController.PlayerPose SeatPose => female ? PlayerPoseController.PlayerPose.Crouch : PlayerPoseController.PlayerPose.Sit;
        Transform Chair => opening.playerChair.transform.Find("FloorCenter") ?? opening.playerChair.transform;
        int lifts, cues;
        bool raised, chairObserved, sawContact, withdrew;
        int approaches;
        float reachLog, lastFoot, waitStart, returnStart;
        bool measuredFeet;
        void DriveGuest(string stage)
        {
            var g = greeting;
            var a = arrival.Anchor;
            var forward = a.forward;
            var rig = player.playerRigRoot;
            var camera = player.controlledCamera;
            var seat = RitualBodyCalibration.SeatedHeight;
            var head = rig.TransformPoint(seatedLocal);
            float standOffset = route == Route.Recovery ? 6.15f : 1.65f;
            float standBlend = 0;
            if (stage == "Opening/Conversation")
            {
                if (!sawConversation)
                {
                    if (female) CheckFloor(player.playerAnimator, "02-floor-player");
                    CheckFloor(opening.femaleVisible, "02-floor-host");
                }
                sawConversation = true;
                if (Age > .65f) Shot("02-reden");
            }
            if (stage == "AwaitStanding")
            {
                sawInvite = true;
                if (Age > .6f) Shot("03-invite");
                if (Age >= .48f && Age <= 1f && liftFrame != Time.frameCount)
                {
                    ++liftSamples;
                    liftFrame = Time.frameCount;
                    var host = female ? opening.femaleVisible : opening.maleVisible;
                    float NormalY(bool left)
                    {
                        var wrist = host.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                        var index = host.GetBoneTransform(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
                        var little = host.GetBoneTransform(left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);
                        var normal = Vector3.Cross(index.position-wrist.position,little.position-wrist.position).normalized;
                        return left ? normal.y : -normal.y;
                    }
                    minLiftLeft = Mathf.Min(minLiftLeft, NormalY(true));
                    minLiftRight = Mathf.Min(minLiftRight, NormalY(false));
                }
                Check(!female || Vector3.Distance(Chair.position,chairStart)<.04f,"Chair moved while seated");
                if (route == Route.StaffSkip)
                {
                    if (Age > 1.05f && !facilitatorSent)
                    {
                        facilitatorSent = true;
                        g.SkipByFacilitator();
                        Note("Facilitator skip requested, player remains seated");
                    }
                }
                else standBlend = Mathf.SmoothStep(0f,1f,(Age-standOffset)/.70f);
            }
            if (standBlend > .9f) sawRise = true;
            if (stage == "AwaitSitting")
            {
                if (!sawReturn) returnStart = Time.time;
                sawReturn = true;
                if (Age > .12f) Shot("06-return");
            }
            if (sawRise) standBlend = sawReturn ? 1f-Mathf.SmoothStep(0f,1f,(Time.time-returnStart-.5f)/.72f) : 1f;
            if (route == Route.StaffSkip || stage == "Complete" || stage == "HostsReturning") standBlend = 0;
            head.y = rig.position.y + Mathf.Lerp(seat,RitualBodyCalibration.StandingHeight,standBlend);

            if (lifts != g.InvitationLifts || (!raised && g.GazeRaised) || cues != g.ShoulderCues)
            {
                lifts = g.InvitationLifts;
                cues = g.ShoulderCues;
                raised |= g.GazeRaised;
                Note($"Invitation lifts={lifts} gazeRaised={g.GazeRaised} shoulderCues={cues}");
            }
            if (g.Forehead != null && stage == "MaleContact")
            {
                var f = g.Forehead;
                if (foreheadPhase == null)
                {
                    approaches++;
                }
                if (f.Phase != foreheadPhase)
                {
                    foreheadPhase = f.Phase;
                    if (f.Phase == "Wait") waitStart = Time.time;
                    Note($"Forehead {f.Phase} gap={f.Gap:F3} advance={f.PlayerAdvance:F3} count={f.ContactCount}");
                }
                if (route == Route.MaleLean && waitStart > 0f)
                {
                    if (f.Phase == "Release" || f.Finished) lean = Mathf.MoveTowards(lean,0f,.16f*Time.deltaTime);
                    else if (!f.Touched) lean = .070f * Mathf.SmoothStep(0f,1f,(Time.time - waitStart)/.4f);
                    peakLean = Mathf.Max(peakLean,lean);
                }
                if (route == Route.Retreat && !withdrew && waitStart > 0f)
                {
                    lean = -.16f * Mathf.SmoothStep(0f,1f,(Time.time-waitStart)/.4f);
                    Check(!f.Touched,"Retreat triggered contact");
                }
                if (f.Touched)
                {
                    sawContact = true;
                    Shot("05-contact");
                    Observe("05-brow-side", f.HostPoint - Vector3.up * .18f, a.right * 1.22f + Vector3.up * .1f);
                }
            }
            else if (stage == "ShouldersReleased")
            {
                if (!withdrew) Note($"Release before contact: gap={g.Forehead.Gap:F3} retreated={g.Forehead.Retreated} unreachable={g.Forehead.Unreachable}");
                Check(route==Route.Retreat && !g.Forehead.Touched && (g.Forehead.Retreated || g.Pauses>0),"Unexpected contact abort");
                withdrew = true;
                lean = 0;
                foreheadPhase = null;
            }
            else lean = 0f;
            head += forward*lean;
            var focus = (female ? opening.femaleVisible : opening.maleVisible).GetBoneTransform(HumanBodyBones.Head);
            Vector3 look = focus.position + Vector3.up*.055f;
            if (stage.StartsWith("Opening/") && stage!="Opening/Conversation") look = head + forward;
            if (stage=="Opening/Conversation" && (route==Route.Recovery || Age>.85f))
                look = head + Quaternion.AngleAxis(70f,Vector3.up)*forward;
            if (stage == "FootGreeting") look = Vector3.Lerp(look, a.position,.55f);
            // A stationary participant does not follow the host skull through a near-field rotation.
            Head(camera,head,Quaternion.LookRotation(stage=="MaleContact" ? forward : look-head));

            bool lost = false, secondary = route==Route.FootSkip && stage=="FootGreeting" && g.FootContactSeconds>.24f;
            var lap = player.playerAnimator.GetBoneTransform(HumanBodyBones.Hips).position + forward*.16f;
            var l = lap-a.right*.23f;
            var r = lap+a.right*.23f;
            var reach = g.Reach;
            if ((stage=="AwaitShoulders" || stage=="MaleContact") && reach && reach.leftGoal && reach.rightGoal)
            {
                sawMarkers |= Shown(reach.leftMarker) || Shown(reach.rightMarker);
                bool wait = stage=="AwaitShoulders";
                if (wait && Age>.25f) Shot("04-shoulders");
                if (!wait)
                {
                    // Keep the simulated hands resting on the moving shoulders.
                    l = reach.leftGoal.position;
                    r = reach.rightGoal.position;
                }
                else if (route==Route.PlayerSkip) secondary = wait && Age>.9f;
                else
                {
                    float rightAt = route==Route.Recovery ? 3.4f : 1.1f;
                    l = Vector3.Lerp(l,reach.leftGoal.position,wait ? Mathf.SmoothStep(0,1,(Age-.4f)/.45f):1);
                    r = Vector3.Lerp(r,reach.rightGoal.position,wait ? Mathf.SmoothStep(0,1,(Age-rightAt)/.45f):1);
                    if (wait && route==Route.Recovery)
                    {
                        lost = Age>=4f && Age<4.6f;
                        if (lost && !gapInjected) Note("Right controller tracking gap");
                        gapInjected |= lost;
                        singleReady |= reach.LeftReady && !reach.RightReady;
                        Check(!reach.Completed || (gapInjected && Age>4.6f), "One hand or tracking gap completed shoulders");
                    }
                }
                if (wait && Time.time-reachLog>.65f)
                {
                    reachLog=Time.time;
                    var anim=player.playerAnimator;
                    float dl=Vector3.Distance(anim.GetBoneTransform(HumanBodyBones.LeftHand).position,reach.leftGoal.position);
                    float dr=Vector3.Distance(anim.GetBoneTransform(HumanBodyBones.RightHand).position,reach.rightGoal.position);
                    Note($"Shoulders L={reach.LeftReady} R={reach.RightReady} visual={dl:F3}/{dr:F3} held={reach.HeldTime:F3} markers={sawMarkers}");
                }
            }
            if (g.ChairMoved && !chairObserved)
            {
                chairObserved = true;
                Note($"Spare stool displacement={Vector3.Distance(Chair.position,chairStart):F3}");
            }
            if (stage=="FootGreeting" && !measuredFeet && (g.FootContactSeconds>.1f || Age>7f))
            {
                measuredFeet = true;
                var host = opening.femaleVisible;
                var footL = player.playerAnimator.GetBoneTransform(HumanBodyBones.LeftFoot);
                var footR = player.playerAnimator.GetBoneTransform(HumanBodyBones.RightFoot);
                var headBone = host.GetBoneTransform(HumanBodyBones.Head);
                var playerKneeL = player.playerAnimator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                var playerKneeR = player.playerAnimator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                float headClearance = Mathf.Min(Vector3.Distance(headBone.position, playerKneeL.position),
                    Vector3.Distance(headBone.position, playerKneeR.position));
                var chest = player.playerAnimator.GetBoneTransform(HumanBodyBones.Chest);
                Note($"Foot view eye={camera.position:F3} chest={chest.position:F3} room={Vector3.Dot(camera.position-chest.position,a.forward):F3}");
                Note($"Head to nearest knee bone={headClearance:F3} head={headBone.position:F3} knees={playerKneeL.position:F3}/{playerKneeR.position:F3}");
                Observe("05-feet-detail", a.position + a.forward * .32f + Vector3.up * .32f,
                    -a.right * .03f + Vector3.up * .30f + a.forward * 1.32f);
                if (g.FootContactSeconds>.1f)
                    Check(headClearance>.215f, "Host head too close to the participant knee");
                Note($"Feet anchors {footL.position:F3}/{footR.position:F3} palms={RitualPropGrip.Center(host,true):F3}/{RitualPropGrip.Center(host,false):F3} shoulders={host.GetBoneTransform(HumanBodyBones.LeftUpperArm).position:F3}/{host.GetBoneTransform(HumanBodyBones.RightUpperArm).position:F3} root={opening.female.position:F3}");
            }
            if (stage=="FootGreeting" && g.FootContactSeconds>0)
            {
                sawContact = true;
                if (g.FootContactSeconds>.1f)
                {
                    Shot("05-contact");
                    Observe("05-feet-side", a.position + a.forward * .31f + Vector3.up * .41f,
                        a.right * .45f + Vector3.up * .42f + a.forward * 1.37f);
                }
                if (g.ContactDuration == 0) Check(Mathf.Max(g.FootLeftError,g.FootRightError)<=.0451f, "Foot contact counted outside tolerance");
                if (g.SkipSource==null && g.ContactDuration == 0 && Time.time-lastFoot>.25f)
                {
                    lastFoot=Time.time;
                    Note($"Foot L/R error={g.FootLeftError:F3}/{g.FootRightError:F3} hold={g.FootContactSeconds:F3}");
                }
            }
            if (stage == "MovingChair" && Vector3.Distance(Chair.position,chairStart)>.1f) Shot("04-chair");
            Hands(l,r,lost,false,secondary);
            if (stage!="Complete" && lastAudit != Time.frameCount)
            {
                lastAudit = Time.frameCount;
                sawRing |= opening.GetComponentsInChildren<RitualProgressCue>().Any(x=>x.Visible);
            }
            if (stage=="Complete")
            {
                var next = opening.GetComponent<RitualWashPreview>();
                if (!next) next = Object.FindFirstObjectByType<RitualWashPreview>();
                if (next && next.Stage=="Conversation2")
                {
                    Note("Handoff " + next.Stage);
                    Verdict();
                }
                else Check(Age < 2f, "No handoff to Conversation2");
            }
        }
        static bool Shown(Renderer item) => item && item.enabled && item.gameObject.activeInHierarchy;
        void Verdict()
        {
            var g = greeting;
            float shift = Vector3.Distance(Chair.position,chairStart);
            float eyeChange = player.controlledCamera.position.y - seatEyeY;
            float alignment = Vector3.Distance(player.controlledCamera.position,RitualArrivalPlacement.Eye(player.playerAnimator,arrival.Anchor.forward));
            Note($"Return pose={player.poseController.CurrentPose} eyeChange={eyeChange:F3} alignment={alignment:F3} chairShift={shift:F3} demonstratedSeat={g.DemonstratedSeat}");
            Note($"Glance={opening.EntryGlanceShown} attention={opening.FirstAttentionObserved} duration={opening.FirstExchangeSeconds:F3} reminders={opening.ReminderCount} ring={sawRing} markers={sawMarkers}");
            Note($"Click={g.ClickPlayed} hum={g.HostAcknowledged} pauses={g.Pauses} invitations={lifts} cues={cues} gazeRaised={raised} approaches={approaches}");
            Note($"Greeting count={g.CompletionCount} contact={g.ContactDuration:F3} skip={g.SkipSource} rise={sawRise} return={sawReturn} singleHand={singleReady} trackingGap={gapInjected}");
            var f = g.Forehead;
            if (f != null) Note($"Forehead minGap={f.MinimumGap:F3} contacts={f.ContactCount} held={f.ContactSeconds:F3} activeAdvance={peakLean:F3}");
            Note($"Lift palm verticals min={minLiftLeft:F2}/{minLiftRight:F2} samples={liftSamples}");
            Check(liftSamples>0 && minLiftLeft>.85f && minLiftRight>.85f, "Invitation palms dropped during the lift");
            Check(sawEntry && sawSeat && sawConversation && sawInvite, "Skipped entry, seat, conversation or invitation");
            Check(opening.EntryGlanceShown && opening.FirstExchangeSeconds>=2.35f,"Entry glance or silent exchange missing");
            Check(!sawMarkers && !sawRing && opening.ReminderCount==0,"Unexpected visual or audio cue");
            Check(g.CompletionCount==1 && player.poseController.CurrentPose==SeatPose,"Single completion or final pose");
            if (female)
            {
                CheckFloor(player.playerAnimator, "07-floor-return");
                bool sit = player.playerAnimator.GetBool("SitDown");
                bool squat = player.playerAnimator.GetBool("DunXia");
                Note($"Female floor seat SitDown={sit} DunXia={squat}");
                Check(sit && !squat && Mathf.Abs(eyeChange)<.16f,"Floor pose or inconsistent seated eye height");
            }
            Check(g.ClickPlayed==female,"Unexpected or missing initial click");
            if (route==Route.StaffSkip || route==Route.PlayerSkip || route==Route.FootSkip)
            {
                Check(g.SkipSource==(route==Route.StaffSkip?"Facilitator":"Player") && sawContact==(route==Route.FootSkip) && g.ContactDuration<=0f, "Skip source or false contact");
                Check(!g.HostAcknowledged,"Approval sound after refusal");
                if (route==Route.FootSkip)
                {
                    Note($"Foot interruption after {g.FootContactSeconds:F3}s, completed={g.ContactDuration:F3}");
                    Check(g.ChairMoved && sawRise && g.FootContactSeconds>.2f && g.FootContactSeconds<1f,
                        "Female interruption expected during partial contact after stool removal");
                }
                if (route==Route.StaffSkip) Check(facilitatorSent && !sawRise && !g.ChairMoved && shift<.04f,"Seated skip moved stool or guest");
            }
            else
            {
                Check(sawRise && sawReturn && string.IsNullOrEmpty(g.SkipSource) && sawContact && g.DemonstratedSeat, "Expected unskipped contact and return demonstration");
                if (female) Check(shift>.1f && g.ChairMoved && g.ContactDuration>=.99f,"Chair or feet");
                else
                {
                    Check(f != null && f.Touched && f.ContactCount==1 && !f.Retreated,"Forehead contact");
                    if (route==Route.MaleLean) Check(peakLean>.02f && f.PlayerAdvance>.035f, "No active approach");
                    if (route==Route.Retreat) Check(withdrew && approaches==2,"Fresh reach after retreat missing");
                    if (route==Route.Recovery) Check(gapInjected && singleReady && raised && lifts>=3 && cues>0 && g.Pauses>0 && !opening.FirstAttentionObserved,"Delayed invitation or tracking test incomplete");
                }
            }
            if (washTest != null)
            {
                Check(Errors == 0, "Errors before wash");
                changed = EditorApplication.timeSinceStartup;
                washTest.Start(opening, player, hands, Note, Head, Hands, Shot, Observe);
                return;
            }
            Finish(true,"through first greeting");
        }
        static void Remember(XRDeviceSimulator device,string key,object value)
        {
            device.GetType().GetField(key,BindingFlags.Instance|BindingFlags.NonPublic)?.SetValue(device,value);
        }
        void Head(Transform camera,Vector3 position,Quaternion rotation)
        {
            var state = new XRSimulatedHMDState();
            state.Reset();
            state.isTracked = true;
            state.trackingState = 3;
            state.centerEyePosition = state.devicePosition = camera.parent.InverseTransformPoint(position);
            state.centerEyeRotation = state.deviceRotation = Quaternion.Inverse(camera.parent.rotation)*rotation;
            InputState.Change(hmd,state);
            Remember(sim,"m_HMDState",state);
            Remember(sim,"m_HMDIsTracked",true);
        }
        void Hands(Vector3 l,Vector3 r,bool lost,bool confirm,bool refuse) => HandsBoth(l,r,lost,confirm,refuse,false);
        void HandsBoth(Vector3 l,Vector3 r,bool lost,bool confirm,bool refuse,bool leftConfirm)
        {
            if (!hands || !hands.leftController || !hands.rightController) return;
            Remember(sim,"m_PrimaryButtonInput",confirm);
            Remember(sim,"m_SecondaryButtonInput",refuse);
            Feed(left,hands.leftController,l,hands.leftPositionOffset,true,true,leftConfirm,false);
            Feed(right,hands.rightController,r,hands.rightPositionOffset,false,!lost,confirm,refuse);
        }
        void Feed(XRSimulatedController device,Transform controller,Vector3 wrist,Vector3 offset,bool isLeft,bool tracked,bool confirm,bool refuse)
        {
            var state = new XRSimulatedControllerState();
            state.Reset();
            state.isTracked = tracked;
            state.trackingState = tracked ? 3 : 0;
            state.deviceRotation = Quaternion.Inverse(controller.parent.rotation)*controller.rotation;
            state.devicePosition = controller.parent.InverseTransformPoint(wrist)-state.deviceRotation*offset;
            state = state.WithButton(ControllerButton.PrimaryButton,confirm);
            state = state.WithButton(ControllerButton.SecondaryButton,refuse);
            InputState.Change(device,state);
            Remember(sim,isLeft?"m_LeftControllerState":"m_RightControllerState",state);
            Remember(sim,isLeft?"m_LeftControllerIsTracked":"m_RightControllerIsTracked",tracked);
        }
    }
}
