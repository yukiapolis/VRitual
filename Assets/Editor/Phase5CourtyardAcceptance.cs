using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Step = LobbyMirrorFlow.Step;

/// <summary>
/// Phase 5 continuous courtyard-to-ritual acceptance harness.
/// Drives real XRSimulatedHMD + XRSimulatedController devices:
/// - Real NearFarInteractor XR ray hover + trigger click on Role Select & Standing Calibration UI
/// - Real left-thumbstick DynamicMoveProvider continuous walking from default spawn (zero teleports)
/// - Real tracked hand palm touches, mirror recovery, and neutral->forward virtual portal entry
/// - 1x run with text telemetry and six keyframes through ritual fade-in
/// </summary>
[InitializeOnLoad]
public static class Phase5CourtyardAcceptance
{
    private const string KeyMode = "Phase5Accept.Mode"; // 0=Off, 1=EdgeCases, 2=Boy1x, 3=Girl1x
    private const string CourtyardScene = "Assets/Scenes/Diagnostics/OpeningCourtyardPreview.unity";
    private const string RitualScene = "Assets/Scenes/Diagnostics/OpeningRitualPreview.unity";

    private static double startedWall, stateStartWall;
    private static int mode;
    private static string subState;
    private static int sceneLoadCount, consoleErrorCount;
    private static bool fadeSeenInRitual, arrivalVerified, rayHitRole, rayHitCalib;
    private static bool edgeVillagerEngaged, edgeElderPresent, edgeGazerStarted;
    private static bool edgePreInviteRejected, edgeOpenedOnce, edgeRecoveredToZero, edgeReopenedLeft;
    private static float maxBlendSeen, minBlendAfterLeave, maxGlowSeen;
    private static bool goldMotesSeenPlaying, goldMotesStoppedOnLeave;
    private static bool sawNotice, sawLook, sawLead, sawCheck, sawAside, sawWatch;
    private static bool sawObserve, sawDemo, sawAwaitTouch, sawOpening, sawOpen, sawLoading;
    private static Vector3 startRigPos;
    private static float totalWalkDistance;
    private static Vector3 lastRigPos;
    private static StringBuilder report;
    private static string reportPath, keyframeDir;
    private static RenderTexture captureRT;
    private static Texture2D captureTex;
    private static float stateStartTime, arrivalTime;
    private static bool approachStarted, pushed, demoCaptured, openingCaptured;
    private static int touchHand;
    private static LobbyMirrorFlow.Invitation invitation;
    private static Vector3 approachStartPos;

    static Phase5CourtyardAcceptance()
    {
        InputSystem.onAfterUpdate += Tick;
        Application.logMessageReceived += OnLog;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    [MenuItem("Tools/VRitual/Phase5/Check Courtyard Edge Cases")]
    public static void RunEdgeCases() => StartMode(1);

    [MenuItem("Tools/VRitual/Phase5/Run Continuous Boy Spawn To Ritual (1x)")]
    public static void RunBoy1x() => StartMode(2);

    [MenuItem("Tools/VRitual/Phase5/Run Continuous Girl Spawn To Ritual (1x)")]
    public static void RunGirl1x() => StartMode(3);

    private static void StartMode(int nextMode)
    {
        if (Application.isPlaying)
        {
            Debug.LogError("[Phase5Accept] Stop Play Mode first.");
            return;
        }
        if (SceneManager.GetActiveScene().path != CourtyardScene)
            EditorSceneManager.OpenScene(CourtyardScene, OpenSceneMode.Single);

        RitualPlayModeEntry.UseInteractive();
        SessionState.SetInt(KeyMode, nextMode);
        EditorApplication.isPlaying = true;
    }

    private static void OnLog(string condition, string stackTrace, LogType type)
    {
        if (mode == 0) return;
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
        {
            consoleErrorCount++;
            report?.AppendLine($"[CONSOLE {type}] {condition}");
        }
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode loadMode)
    {
        if (mode == 0) return;
        if (scene.path == RitualScene)
        {
            sceneLoadCount++;
            Note($"SceneLoaded: {scene.path} (loadCount={sceneLoadCount}) role={RitualSession.SelectedGender} standingHeight={RitualBodyCalibration.StandingHeight:F3} calibrated={RitualBodyCalibration.Calibrated}");
        }
    }

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            mode = SessionState.GetInt(KeyMode, 0);
            if (mode == 0) return;

            Application.runInBackground = true;
            Time.timeScale = 1f;
            Time.captureFramerate = 0;

            startedWall = stateStartWall = EditorApplication.timeSinceStartup;
            subState = "WaitInit";
            pushed = demoCaptured = openingCaptured = false;
            touchHand = 0;
            invitation = LobbyMirrorFlow.Invitation.None;
            sceneLoadCount = consoleErrorCount = 0;
            fadeSeenInRitual = arrivalVerified = rayHitRole = rayHitCalib = false;
            edgeVillagerEngaged = edgeElderPresent = edgeGazerStarted = false;
            edgePreInviteRejected = edgeOpenedOnce = edgeRecoveredToZero = edgeReopenedLeft = false;
            goldMotesSeenPlaying = goldMotesStoppedOnLeave = false;
            sawNotice = sawLook = sawLead = sawCheck = sawAside = sawWatch = false;
            sawObserve = sawDemo = sawAwaitTouch = sawOpening = sawOpen = sawLoading = false;
            maxBlendSeen = maxGlowSeen = 0f;
            minBlendAfterLeave = 1f;
            totalWalkDistance = 0f;
            approachStarted = false;

            string tag = mode == 1 ? "edge_cases" : (mode == 2 ? "boy_1x" : "girl_1x");
            string root = Path.Combine(Application.dataPath, "..", "Captures/Phase5/FinalAcceptance");
            Directory.CreateDirectory(root);
            reportPath = Path.Combine(root, $"report_{tag}.txt");
            keyframeDir = Path.Combine(root, $"keyframes_{tag}");
            Directory.CreateDirectory(keyframeDir);

            report = new StringBuilder();
            Note($"=== Phase 5 Acceptance Run: {tag} | timeScale={Time.timeScale} | captureFPS={Time.captureFramerate} ===");
        }
        else if (change == PlayModeStateChange.EnteredEditMode)
        {
            CleanupCapture();
            Time.captureFramerate = 0;
            mode = 0;
            SessionState.SetInt(KeyMode, 0);
        }
    }

    private static void CleanupCapture()
    {
        if (captureRT != null) { UnityEngine.Object.DestroyImmediate(captureRT); captureRT = null; }
        if (captureTex != null) { UnityEngine.Object.DestroyImmediate(captureTex); captureTex = null; }
    }

    private static void Note(string msg)
    {
        double elapsed = EditorApplication.timeSinceStartup - startedWall;
        string line = $"[+{elapsed:F2}s | sim={Time.time:F2}s] {msg}";
        report?.AppendLine(line);
        if (!string.IsNullOrEmpty(reportPath) && report != null)
            File.WriteAllText(reportPath, report.ToString());
    }

    private static void SetState(string next)
    {
        if (subState == next) return;
        subState = next;
        stateStartTime = Time.time;
        stateStartWall = EditorApplication.timeSinceStartup;
        Note($"STATE -> {next}");
    }

    private static void Finish(bool pass, string summary)
    {
        Note($"RESULT: {(pass ? "PASS" : "FAIL")} | {summary}");
        Note($"Metrics: walkDist={totalWalkDistance:F2}m rayRole={rayHitRole} rayCalib={rayHitCalib} loadCount={sceneLoadCount} consoleErrors={consoleErrorCount}");
        Note($"GuidePhases: Notice={sawNotice} Look={sawLook} Lead={sawLead} Check={sawCheck} Aside={sawAside} Watch={sawWatch}");
        Note($"MirrorFlow: Observe={sawObserve} Demo={sawDemo} AwaitTouch={sawAwaitTouch} Opening={sawOpening} Open={sawOpen} Loading={sawLoading}");
        Note($"MirrorVFX: maxBlend={maxBlendSeen:F3} maxGlow={maxGlowSeen:F3} motesPlayed={goldMotesSeenPlaying} minBlendAfterLeave={minBlendAfterLeave:F3} motesStopped={goldMotesStoppedOnLeave}");
        if (!string.IsNullOrEmpty(reportPath) && report != null)
            File.WriteAllText(reportPath, report.ToString());

        CleanupCapture();
        Time.captureFramerate = 0;
        mode = 0;
        SessionState.SetInt(KeyMode, 0);
        if (Phase61Acceptance.ContinueFromArrival(pass, summary)) return;
        EditorApplication.delayCall += () =>
        {
            if (Application.isPlaying) EditorApplication.isPlaying = false;
        };
    }

    private static void Tick()
    {
        if (!Application.isPlaying || mode == 0) return;
        try
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - startedWall > 240.0) { Finish(false, "Overall timeout (240s) at " + subState); return; }
            if (now - stateStartWall > 55.0) { Finish(false, "SubState stall timeout (55s) at " + subState); return; }

            var scenePath = SceneManager.GetActiveScene().path;
            if (scenePath == RitualScene)
            {
                TickRitualScene(now);
                return;
            }
            if (scenePath != CourtyardScene)
            {
                Finish(false, "Unexpected scene: " + scenePath);
                return;
            }

            var lobby = UnityEngine.Object.FindFirstObjectByType<LobbyOrientation>();
            var panel = UnityEngine.Object.FindFirstObjectByType<LobbyRolePanelProximity>();
            var mirror = UnityEngine.Object.FindFirstObjectByType<LobbyPlanarMirror>();
            var social = UnityEngine.Object.FindFirstObjectByType<LobbySocialCoordinator>();
            var guideBeh = UnityEngine.Object.FindFirstObjectByType<LobbyGuideBehavior>();
            var hmd = InputSystem.devices.OfType<XRSimulatedHMD>().FirstOrDefault();
            var left = InputSystem.devices.OfType<XRSimulatedController>()
                .FirstOrDefault(c => c.usages.Contains(UnityEngine.InputSystem.CommonUsages.LeftHand));
            var right = InputSystem.devices.OfType<XRSimulatedController>()
                .FirstOrDefault(c => c.usages.Contains(UnityEngine.InputSystem.CommonUsages.RightHand));

            if (!lobby || !panel || !mirror || !social || !guideBeh || hmd == null || left == null || right == null)
                return;

            var rig = lobby.rig;
            var camT = lobby.viewer.transform;
            if (!rig || !camT || !camT.parent) return;

            if (subState == "WaitInit")
            {
                startRigPos = lastRigPos = rig.position;
                Note($"Spawn verified: rig={rig.position:F2} guide={lobby.guide.position:F2} dist={Vector3.Distance(rig.position, lobby.guide.position):F2}m");
                SetState("SelectRole");
            }

            // Track real continuous walking distance
            float stepDist = Vector3.ProjectOnPlane(rig.position - lastRigPos, Vector3.up).magnitude;
            if (stepDist >= 1f) { Finish(false, $"Unexpected rig jump {stepDist:F2}m"); return; }
            totalWalkDistance += stepDist;
            lastRigPos = rig.position;

            // Track Guide & Mirror state telemetry
            TrackTelemetry(guideBeh, lobby.Flow, mirror);

            var targetRole = (mode == 3) ? Gender.Woman : Gender.Male;

            // Shared UI stages using real XR Ray + Trigger click
            if (subState == "SelectRole")
            {
                KeepStandingHead(hmd, rig, camT, rig.forward);
                FeedController(left, social.leftController, rig.position + rig.forward * 0.25f - rig.right * 0.22f + Vector3.up * 1.15f, Quaternion.LookRotation(rig.forward), Vector2.zero, false);

                if (lobby.CanChoose && Time.time - stateStartTime > .25f)
                {
                    var select = panel.GetComponentInChildren<SelectPanel>(true);
                    var btn = targetRole == Gender.Male ? select.MaleBtn : select.WomanBtn;
                    if (btn && btn.interactable && btn.gameObject.activeInHierarchy)
                    {
                        bool hit = AimAndClickUI(right, social.rightController, rig, btn, now);
                        if (hit) rayHitRole = true;
                    }
                }
                if (RitualSession.HasSelection && RitualSession.SelectedGender == targetRole && !panel.IsVisible)
                {
                    Note($"Role selected via XR ray (hit={rayHitRole}): {RitualSession.SelectedGender}");
                    CaptureKeyframe("01_role_selected_calib_ui.png");
                    SetState("CalibrateStanding");
                }
                return;
            }

            if (subState == "CalibrateStanding")
            {
                KeepStandingHead(hmd, rig, camT, rig.forward);
                FeedController(left, social.leftController, rig.position + rig.forward * 0.25f - rig.right * 0.22f + Vector3.up * 1.15f, Quaternion.LookRotation(rig.forward), Vector2.zero, false);

                var confirmBtn = lobby.GetComponentsInChildren<Button>(true)
                    .FirstOrDefault(b => b.name == "Continue" && b.gameObject.activeInHierarchy);
                if (confirmBtn && confirmBtn.interactable)
                {
                    bool hit = AimAndClickUI(right, social.rightController, rig, confirmBtn, now);
                    if (hit) rayHitCalib = true;
                }
                else
                {
                    FeedController(right, social.rightController, rig.position + rig.forward * 0.28f + rig.right * 0.22f + Vector3.up * 1.15f, Quaternion.LookRotation(rig.forward), Vector2.zero, false);
                }

                if (lobby.IsComplete && RitualBodyCalibration.Calibrated)
                {
                    Note($"Calibration confirmed via XR ray (hit={rayHitCalib}): standingHeight={RitualBodyCalibration.StandingHeight:F3}m");
                    SetState(mode == 1 ? "Edge_VisitVillagers" : "WalkToMirror");
                }
                return;
            }

            if (mode == 1)
                TickEdgeCases(now, lobby, mirror, social, guideBeh, hmd, left, right);
            else
                TickContinuousRun(now, targetRole, lobby, mirror, social, guideBeh, hmd, left, right);
        }
        catch (Exception ex)
        {
            Finish(false, "Exception: " + ex);
        }
    }

    private static void TickEdgeCases(
        double now, LobbyOrientation lobby, LobbyPlanarMirror mirror, LobbySocialCoordinator social,
        LobbyGuideBehavior guideBeh, XRSimulatedHMD hmd, XRSimulatedController left, XRSimulatedController right)
    {
        var rig = lobby.rig;
        var camT = lobby.viewer.transform;

        if (subState == "Edge_VisitVillagers")
        {
            var compA = GameObject.Find("Villager_CompanionA");
            var targetPos = compA.transform.position + new Vector3(0.4f, 0f, -1.65f);
            if (WalkToward(hmd, left, right, rig, camT, social, targetPos, compA.transform.position + Vector3.up * 1.45f, 0.35f))
            {
                var perc = compA.GetComponent<LobbySocialPerception>();
                if (perc && perc.Encounter.Engaged) edgeVillagerEngaged = true;
                if (edgeVillagerEngaged || now - stateStartWall > 14.0)
                {
                    Note($"Villagers check: engaged={edgeVillagerEngaged} owner={(social.Owner ? social.Owner.name : "none")}");
                    SetState("Edge_VisitElder");
                }
            }
            return;
        }

        if (subState == "Edge_VisitElder")
        {
            var elder = GameObject.Find("Villager_Elder");
            var ef = elder.transform.forward; ef.y = 0; ef.Normalize();
            var targetPos = elder.transform.position + ef * 1.65f;
            if (WalkToward(hmd, left, right, rig, camT, social, targetPos, elder.transform.position + Vector3.up * 1.05f, 0.40f))
            {
                edgeElderPresent = elder.GetComponent<LobbyElderBehavior>() != null;
                if ((social.Owner && social.Owner.gameObject == elder) || now - stateStartWall > 14.0)
                {
                    Note($"Elder check: behaviorAttached={edgeElderPresent} owner={(social.Owner ? social.Owner.name : "none")}");
                    SetState("Edge_VisitStargazer");
                }
            }
            return;
        }

        if (subState == "Edge_VisitStargazer")
        {
            var gazer = GameObject.Find("Villager_Stargazer");
            var gf = gazer.transform.forward; gf.y = 0; gf.Normalize();
            var targetPos = gazer.transform.position + gf * 1.85f;
            if (WalkToward(hmd, left, right, rig, camT, social, targetPos, gazer.transform.position + Vector3.up * 1.45f, 0.40f))
            {
                var sg = gazer.GetComponent<LobbyStargazerBehavior>();
                if (sg && sg.Trial.Active) edgeGazerStarted = true;
                if (edgeGazerStarted || now - stateStartWall > 14.0)
                {
                    Note($"Stargazer check: trialActive={edgeGazerStarted} owner={(social.Owner ? social.Owner.name : "none")}");
                    SetState("Edge_WalkToMirror");
                }
            }
            return;
        }

        var mirrorStand = mirror.Center + mirror.Front * 0.60f;
        mirrorStand.y = rig.position.y;
        var mirrorLook = mirror.Center + Vector3.up * 0.10f;

        if (subState == "Edge_WalkToMirror")
        {
            if (WalkToward(hmd, left, right, rig, camT, social, mirrorStand, mirrorLook, 0.12f))
            {
                if (lobby.Flow.Stage == Step.Observe) SetState("Edge_PreInviteTouchReject");
            }
            return;
        }

        if (subState == "Edge_PreInviteTouchReject")
        {
            var leanHead = rig.position - mirror.Front * 0.16f + Vector3.up * 1.68f;
            FeedHead(hmd, camT.parent.InverseTransformPoint(leanHead), Quaternion.Inverse(camT.parent.rotation) * Quaternion.LookRotation((mirrorLook - leanHead).normalized), true);
            // Push right palm onto glass BEFORE inviting Guide — MUST NOT open portal!
            var touchPt = mirror.Center + mirror.Side * 0.12f + Vector3.up * 0.18f + mirror.Front * 0.02f;
            PlaceHandPalm(right, social.rightController, lobby.rightPalm, lobby.playerBody ? lobby.playerBody.animator : null, false, touchPt, leanHead);
            FeedController(left, social.leftController, leanHead - Vector3.up * 0.55f - mirror.Side * 0.22f, Quaternion.LookRotation(-mirror.Front), Vector2.zero, false);
            if (lobby.Flow.Stage >= Step.Opening) { Finish(false, "Pre-invitation touch erroneously opened portal!"); return; }
            if (now - stateStartWall > 1.8)
            {
                edgePreInviteRejected = (lobby.Flow.Stage == Step.Observe && ReadMirrorFloat(mirror, "_PortalBlend") < 0.01f);
                Note($"Pre-invite touch rejected cleanly: {edgePreInviteRejected} (stage={lobby.Flow.Stage})");
                SetState("Edge_InviteAndOpen");
            }
            return;
        }

        if (subState == "Edge_InviteAndOpen")
        {
            var flow = lobby.Flow;
            bool lookGuide = flow.Stage == Step.Observe;
            bool doTouch = flow.Stage == Step.AwaitTouch && flow.Age >= 0.45f;
            var eye = rig.position + Vector3.up * 1.70f - (doTouch ? mirror.Front * 0.16f : Vector3.zero);
            var focus = lookGuide ? (lobby.guide.position + Vector3.up * 1.55f) : mirrorLook;
            FeedHead(hmd, camT.parent.InverseTransformPoint(eye), Quaternion.Inverse(camT.parent.rotation) * Quaternion.LookRotation((focus - eye).normalized), true);

            var rTarget = mirror.Center + mirror.Side * 0.12f + Vector3.up * 0.18f + mirror.Front * (doTouch ? 0.02f : 0.34f);
            PlaceHandPalm(right, social.rightController, lobby.rightPalm, lobby.playerBody ? lobby.playerBody.animator : null, false, rTarget, eye);
            FeedController(left, social.leftController, eye - Vector3.up * 0.55f + mirror.Side * -0.25f, Quaternion.LookRotation(-mirror.Front), Vector2.zero, false);

            if (flow.Stage == Step.Open && ReadMirrorFloat(mirror, "_PortalBlend") > 0.95f)
            {
                edgeOpenedOnce = true;
                Note($"Portal opened cleanly: blend={ReadMirrorFloat(mirror, "_PortalBlend"):F3} glow={ReadMirrorFloat(mirror, "_FrameGlow"):F3} motesPlaying={goldMotesSeenPlaying}");
                SetState("Edge_LeaveAndRecover");
            }
            return;
        }

        if (subState == "Edge_LeaveAndRecover")
        {
            var retreatPos = mirror.Center + mirror.Front * 3.85f;
            retreatPos.y = rig.position.y;
            WalkToward(hmd, left, right, rig, camT, social, retreatPos, mirrorLook, 0.25f, allowBackpedal: true);
            float blend = ReadMirrorFloat(mirror, "_PortalBlend");
            float glow = ReadMirrorFloat(mirror, "_FrameGlow");
            minBlendAfterLeave = Mathf.Min(minBlendAfterLeave, blend);
            var motes = mirror.transform.Find("MirrorPortalGoldMotes")?.GetComponent<ParticleSystem>();
            if (motes && !motes.isEmitting) goldMotesStoppedOnLeave = true;

            if (blend < 0.01f && glow < 0.01f && now - stateStartWall > 2.2)
            {
                edgeRecoveredToZero = true;
                Note($"Reversible recovery verified: blend={blend:F3} glow={glow:F3} motesStopped={goldMotesStoppedOnLeave} stage={lobby.Flow.Stage}");
                SetState("Edge_ReturnAndReopenLeft");
            }
            return;
        }

        if (subState == "Edge_ReturnAndReopenLeft")
        {
            if (WalkToward(hmd, left, right, rig, camT, social, mirrorStand, mirrorLook, 0.12f))
            {
                bool doTouch = lobby.Flow.Stage == Step.AwaitTouch && lobby.Flow.Age >= 0.4f;
                var eye = rig.position + Vector3.up * 1.70f - (doTouch ? mirror.Front * 0.16f : Vector3.zero);
                FeedHead(hmd, camT.parent.InverseTransformPoint(eye), Quaternion.Inverse(camT.parent.rotation) * Quaternion.LookRotation((mirrorLook - eye).normalized), true);
                var lTarget = mirror.Center - mirror.Side * 0.12f + Vector3.up * 0.18f + mirror.Front * (doTouch ? 0.02f : 0.34f);
                PlaceHandPalm(left, social.leftController, lobby.leftPalm, lobby.playerBody ? lobby.playerBody.animator : null, true, lTarget, eye);
                FeedController(right, social.rightController, eye - Vector3.up * 0.55f + mirror.Side * 0.25f, Quaternion.LookRotation(-mirror.Front), Vector2.zero, false);

                if (lobby.Flow.Stage == Step.Open && ReadMirrorFloat(mirror, "_PortalBlend") > 0.95f)
                {
                    edgeReopenedLeft = true;
                    Note("Left-hand re-activation verified cleanly!");
                    bool allOk = rayHitRole && rayHitCalib && edgeVillagerEngaged && edgeElderPresent &&
                                 edgePreInviteRejected && edgeOpenedOnce && edgeRecoveredToZero &&
                                 edgeReopenedLeft && consoleErrorCount == 0;
                    Finish(allOk, $"EdgeCases: villager={edgeVillagerEngaged} elder={edgeElderPresent} gazer={edgeGazerStarted} preReject={edgePreInviteRejected} open={edgeOpenedOnce} recover={edgeRecoveredToZero} reopenLeft={edgeReopenedLeft}");
                }
            }
        }
    }

    private static void TickContinuousRun(
        double now, Gender role, LobbyOrientation lobby, LobbyPlanarMirror mirror, LobbySocialCoordinator social,
        LobbyGuideBehavior guideBeh, XRSimulatedHMD hmd, XRSimulatedController left, XRSimulatedController right)
    {
        var rig = lobby.rig;
        var camT = lobby.viewer.transform;
        var flow = lobby.Flow;

        // Aim at the Guide until Notice. The old waypoint was outside the notice
        // radius when its tolerance was reached. It could flip the gaze between
        // mirror and Guide every frame, skipping the demonstration of leading.
        var guideApproachPos = lobby.guide.position + mirror.Front * (guideBeh.noticeDistance - 0.45f);
        guideApproachPos.y = rig.position.y;
        var mirrorStand = mirror.Center + mirror.Front * 0.61f; // Outside the 0.55 m entry threshold.
        mirrorStand.y = rig.position.y;
        var mirrorLook = mirror.Center + Vector3.up * 0.12f;

        if (subState == "WalkToMirror")
        {
            // First approach near Guide so Guide runs Notice -> Look -> Lead -> Check -> Aside naturally!
            if (!sawNotice)
            {
                WalkToward(hmd, left, right, rig, camT, social, guideApproachPos, lobby.guide.position + Vector3.up * 1.48f, 0.15f, allowBackpedal: true);
                return;
            }
            // Brief natural pause when Guide notices us so Guide leads smoothly toward mirror
            if (sawNotice && !sawCheck && !sawAside)
            {
                var eye = rig.position + Vector3.up * 1.7f;
                KeepStandingHead(hmd, rig, camT, (lobby.guide.position + Vector3.up * 1.50f - eye).normalized);
                RestHands(left, right, social, rig, eye);
                return;
            }
            // Follow Guide continuously to Mirror front!
            if (WalkToward(hmd, left, right, rig, camT, social, mirrorStand, mirrorLook, 0.04f))
            {
                if (flow.Stage == Step.Observe)
                {
                    CaptureKeyframe("02_observe_mirror_reflection.png");
                    SetState("ObserveMirror");
                }
            }
            return;
        }

        if (subState == "ObserveMirror")
        {
            var eye = rig.position + Vector3.up * 1.7f;
            KeepStandingHead(hmd, rig, camT, (mirrorLook - eye).normalized);
            RestHands(left, right, social, rig, eye);
            // Wait until we've observed calmly for 2.2s AND Guide has yielded aside (ReadyToShow)
            if (Time.time - stateStartTime >= 2.2f && guideBeh.ReadyToShow)
            {
                approachStarted = false;
                SetState("ReengageGuide");
            }
            return;
        }

        if (subState == "ReengageGuide")
        {
            var eye = rig.position + Vector3.up * 1.7f;
            if (role == Gender.Male)
            {
                // Boy tests Re-engagement Path A: Turn head to face Guide (facingGuide)
                KeepStandingHead(hmd, rig, camT, (lobby.guide.position + Vector3.up * 1.55f - eye).normalized);
                RestHands(left, right, social, rig, eye);
            }
            else
            {
                // Girl tests Re-engagement Path B: Actively walk closer to Guide (approached)
                if (!approachStarted) { approachStarted = true; approachStartPos = rig.position; }
                var toGuide = Vector3.ProjectOnPlane(lobby.guide.position - rig.position, Vector3.up);
                var goal = approachStartPos + toGuide.normalized * 0.55f;
                goal.y = rig.position.y;
                WalkToward(hmd, left, right, rig, camT, social, goal, mirrorLook, 0.10f, allowBackpedal: true);
            }

            if (flow.Stage == Step.Demonstrate)
            {
                invitation = flow.InvitedBy;
                Note($"Guide re-engaged via {invitation} -> Demonstrate");
                SetState("WatchDemoAndTouch");
            }
            return;
        }

        if (subState == "WatchDemoAndTouch")
        {
            // If Girl walked closer to Guide during approach, glide cleanly back to mirror center before touching
            if (role == Gender.Woman && flow.Stage == Step.Demonstrate && Vector3.ProjectOnPlane(rig.position - mirrorStand, Vector3.up).magnitude > .04f)
            {
                WalkToward(hmd, left, right, rig, camT, social, mirrorStand, mirrorLook, .035f, allowBackpedal: true);
                return;
            }

            bool useLeft = (role == Gender.Woman); // Boy uses Right palm, Girl uses Left palm
            bool doTouch = (flow.Stage == Step.AwaitTouch && flow.Age >= 0.45f);
            var eye = rig.position + Vector3.up * 1.70f - (doTouch ? mirror.Front * 0.16f : Vector3.zero);
            FeedHead(hmd, camT.parent.InverseTransformPoint(eye), Quaternion.Inverse(camT.parent.rotation) * Quaternion.LookRotation((mirrorLook - eye).normalized), true);

            if (flow.Stage == Step.Demonstrate && flow.Age >= 1.25f && !demoCaptured)
            {
                demoCaptured = true;
                CaptureKeyframe("03_guide_demo_touch_ripple.png");
            }

            float frontOffset = doTouch ? 0.02f : 0.36f;
            var activePt = mirror.Center + mirror.Side * (useLeft ? -0.10f : 0.10f) + Vector3.up * 0.24f + mirror.Front * frontOffset;
            var restPt = eye - Vector3.up * 0.55f + mirror.Side * (useLeft ? 0.26f : -0.26f);

            if (useLeft)
            {
                PlaceHandPalm(left, social.leftController, lobby.leftPalm, lobby.playerBody ? lobby.playerBody.animator : null, true, activePt, eye);
                FeedController(right, social.rightController, restPt, Quaternion.LookRotation(-mirror.Front), Vector2.zero, false);
            }
            else
            {
                PlaceHandPalm(right, social.rightController, lobby.rightPalm, lobby.playerBody ? lobby.playerBody.animator : null, false, activePt, eye);
                FeedController(left, social.leftController, restPt, Quaternion.LookRotation(-mirror.Front), Vector2.zero, false);
            }

            if (flow.Stage == Step.Opening && flow.Age >= 0.6f && !openingCaptured)
            {
                openingCaptured = true;
                CaptureKeyframe("04_portal_opening_gold_veins.png");
            }

            if (flow.Stage == Step.Open && ReadMirrorFloat(mirror, "_PortalBlend") > 0.96f)
            {
                CaptureKeyframe("05_portal_full_open.png");
                SetState("EnterPortalByStick");
            }
            return;
        }

        if (subState == "EnterPortalByStick")
        {
            var eye = rig.position + Vector3.up * 1.7f;
            KeepStandingHead(hmd, rig, camT, (mirrorLook - eye).normalized);
            // First hold left stick neutral (0,0) for 0.80s (after the help card settles), then actively push forward (0, +1) through DynamicMoveProvider!
            Vector2 stick = (Time.time - stateStartTime < 0.80f) ? Vector2.zero : new Vector2(0f, 1f);
            if (!pushed && stick.y > 0)
            {
                pushed = true;
                Note($"Stick neutral for {Time.time - stateStartTime:F3}s, pushing forward from depth={Vector3.Dot(eye - mirror.Center, mirror.Front):F3}m");
            }
            FeedController(left, social.leftController, eye - Vector3.up * 0.55f - mirror.Side * 0.25f, Quaternion.LookRotation(-mirror.Front), stick, false);
            FeedController(right, social.rightController, eye - Vector3.up * 0.55f + mirror.Side * 0.25f, Quaternion.LookRotation(-mirror.Front), Vector2.zero, false);

            if (flow.Stage == Step.Loading)
            {
                Note($"Virtual stick entry triggered Step.Loading cleanly! depth={Vector3.Dot(eye - mirror.Center, mirror.Front):F3}m");
                SetState("WaitRitualScene");
            }
        }
    }

    private static void TickRitualScene(double now)
    {
        var fade = UnityEngine.Object.FindFirstObjectByType<RitualEntryFade>();
        if (fade != null) fadeSeenInRitual = true;

        var arrival = UnityEngine.Object.FindFirstObjectByType<RitualArrivalPlacement>();
        var player = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
        var hmd = InputSystem.devices.OfType<XRSimulatedHMD>().FirstOrDefault();

        if (player && player.controlledCamera && player.controlledCamera.parent && hmd != null)
        {
            var targetHead = player.controlledCamera.position;
            targetHead.y = player.playerRigRoot.position.y + RitualBodyCalibration.StandingHeight;
            FeedHead(hmd, player.controlledCamera.parent.InverseTransformPoint(targetHead), player.controlledCamera.localRotation, true);
        }

        if (arrival != null && arrival.Failure != null)
        {
            Finish(false, "RitualArrivalPlacement failed: " + arrival.Failure);
            return;
        }

        // Wait until RitualEntryFade completes fade-in (destroyed) and Arrival is live for 1.0s
        if (fade == null && arrival != null && arrival.StandingPlacementReady)
        {
            if (!arrivalVerified)
            {
                arrivalVerified = true;
                arrivalTime = Time.time;
                CaptureKeyframe("06_ritual_scene_arrived.png");
                Note($"Ritual Arrival fade-in complete! Stage={arrival.Stage} Role={RitualSession.SelectedGender} Calibrated={RitualBodyCalibration.Calibrated} Height={RitualBodyCalibration.StandingHeight:F3}m");
            }
            if (Time.time - arrivalTime >= 1.0f)
            {
                Gender expected = (mode == 3) ? Gender.Woman : Gender.Male;
                bool ok = rayHitRole && rayHitCalib &&
                          Vector3.Distance(startRigPos, new Vector3(20, 1.7f, 0)) < .05f &&
                          Mathf.Abs(RitualBodyCalibration.StandingHeight - 1.7f) < .01f &&
                          fadeSeenInRitual && pushed && demoCaptured && openingCaptured &&
                          invitation == (mode == 3 ? LobbyMirrorFlow.Invitation.Approach : LobbyMirrorFlow.Invitation.Facing) &&
                          touchHand == (mode == 3 ? 1 : 2) &&
                          totalWalkDistance >= 20f &&
                          sawNotice && sawLook && sawLead && sawCheck && sawAside && sawWatch &&
                          sawObserve && sawDemo && sawAwaitTouch && sawOpening && sawOpen && sawLoading &&
                          maxBlendSeen > 0.96f && maxGlowSeen > 0.96f && goldMotesSeenPlaying &&
                          sceneLoadCount == 1 &&
                          RitualSession.SelectedGender == expected &&
                          RitualBodyCalibration.Calibrated &&
                          consoleErrorCount == 0;
                Finish(ok, $"Continuous {expected} Spawn->Ritual complete! walk={totalWalkDistance:F1}m loads={sceneLoadCount} errors={consoleErrorCount}");
            }
        }
    }

    private static void TrackTelemetry(LobbyGuideBehavior guideBeh, LobbyMirrorFlow flow, LobbyPlanarMirror mirror)
    {
        var phaseField = typeof(LobbyGuideBehavior).GetField("phase", BindingFlags.Instance | BindingFlags.NonPublic);
        if (phaseField != null)
        {
            string p = phaseField.GetValue(guideBeh).ToString();
            if (p == "Notice") sawNotice = true;
            if (p == "Look") sawLook = true;
            if (p == "Lead") sawLead = true;
            if (p == "Check") sawCheck = true;
            if (p == "Aside") sawAside = true;
            if (p == "Watch") sawWatch = true;
        }
        if (flow.TouchHand != 0 && touchHand != flow.TouchHand)
        {
            touchHand = flow.TouchHand;
            Note($"Contact hand={(touchHand == 1 ? "left" : "right")}");
        }
        switch (flow.Stage)
        {
            case Step.Observe: sawObserve = true; break;
            case Step.Demonstrate: sawDemo = true; break;
            case Step.AwaitTouch: sawAwaitTouch = true; break;
            case Step.Opening: sawOpening = true; break;
            case Step.Open: sawOpen = true; break;
            case Step.Loading: sawLoading = true; break;
        }
        float b = ReadMirrorFloat(mirror, "_PortalBlend");
        float g = ReadMirrorFloat(mirror, "_FrameGlow");
        if (b > maxBlendSeen) maxBlendSeen = b;
        if (g > maxGlowSeen) maxGlowSeen = g;
        var motes = mirror.transform.Find("MirrorPortalGoldMotes")?.GetComponent<ParticleSystem>();
        if (motes && motes.isPlaying) goldMotesSeenPlaying = true;
    }

    private static float ReadMirrorFloat(LobbyPlanarMirror mirror, string prop)
    {
        if (!mirror || !mirror.mirrorSurface) return 0f;
        var mpb = new MaterialPropertyBlock();
        mirror.mirrorSurface.GetPropertyBlock(mpb);
        return mpb.GetFloat(prop);
    }

    private static bool WalkToward(
        XRSimulatedHMD hmd, XRSimulatedController left, XRSimulatedController right,
        Transform rig, Transform camT, LobbySocialCoordinator social,
        Vector3 dest, Vector3 lookTarget, float arriveRadius, bool allowBackpedal = false)
    {
        var delta = dest - rig.position;
        delta.y = 0f;
        float dist = delta.magnitude;
        var eye = rig.position + Vector3.up * 1.7f;
        Vector3 headDir = (dist > arriveRadius && !allowBackpedal)
            ? Vector3.Lerp(delta.normalized, (lookTarget - eye).normalized, 0.25f).normalized
            : (lookTarget - eye).normalized;
        KeepStandingHead(hmd, rig, camT, headDir);

        Vector2 stick = Vector2.zero;
        if (dist > arriveRadius)
        {
            if (allowBackpedal)
            {
                // Project desired move direction onto camera horizontal basis
                var fwd = Vector3.ProjectOnPlane(headDir, Vector3.up).normalized;
                var rgt = Vector3.Cross(Vector3.up, fwd).normalized;
                stick = new Vector2(Vector3.Dot(delta.normalized, rgt), Vector3.Dot(delta.normalized, fwd)).normalized;
            }
            else
            {
                stick = new Vector2(0f, 1f);
            }
        }
        var fwdFlat = Vector3.ProjectOnPlane(headDir, Vector3.up).normalized;
        var sideFlat = Vector3.Cross(Vector3.up, fwdFlat).normalized;
        FeedController(left, social.leftController, eye - Vector3.up * 0.55f - sideFlat * 0.24f + fwdFlat * 0.20f, Quaternion.LookRotation(fwdFlat), stick, false);
        FeedController(right, social.rightController, eye - Vector3.up * 0.55f + sideFlat * 0.24f + fwdFlat * 0.20f, Quaternion.LookRotation(fwdFlat), Vector2.zero, false);
        return dist <= arriveRadius;
    }

    private static void RestHands(XRSimulatedController left, XRSimulatedController right, LobbySocialCoordinator social, Transform rig, Vector3 eye)
    {
        var fwd = Vector3.ProjectOnPlane(rig.forward, Vector3.up).normalized;
        var side = Vector3.Cross(Vector3.up, fwd).normalized;
        FeedController(left, social.leftController, eye - Vector3.up * 0.58f - side * 0.24f + fwd * 0.16f, Quaternion.LookRotation(fwd), Vector2.zero, false);
        FeedController(right, social.rightController, eye - Vector3.up * 0.58f + side * 0.24f + fwd * 0.16f, Quaternion.LookRotation(fwd), Vector2.zero, false);
    }

    private static void PlaceHandPalm(
        XRSimulatedController device, Transform controller, Transform palm, Animator avatar, bool isLeft,
        Vector3 targetPalmWorld, Vector3 eye)
    {
        Vector3 currentPalm = (avatar && avatar.isHuman && palm && palm.IsChildOf(avatar.transform))
            ? RitualPropGrip.Center(avatar, isLeft) : (palm ? palm.position : controller.position);
        Vector3 correction = Vector3.ClampMagnitude(targetPalmWorld - currentPalm, 0.06f);
        if (Vector3.Distance(controller.position, eye) > 1.15f)
            correction = Vector3.ClampMagnitude(targetPalmWorld - controller.position, 0.16f);
        Vector3 nextPos = controller.position + correction;
        var rot = Quaternion.LookRotation((targetPalmWorld - eye).normalized, Vector3.up);
        FeedController(device, controller, nextPos, rot, Vector2.zero, false);
    }

    private static bool AimAndClickUI(XRSimulatedController right, Transform rightCtrl, Transform rig, Button btn, double now)
    {
        Vector3 handPos = rig.position + rig.forward * 0.26f + rig.right * 0.18f + Vector3.up * 1.25f;
        Vector3 aimDir = (btn.transform.position - handPos).normalized;
        Quaternion aimRot = Quaternion.LookRotation(aimDir, Vector3.up);

        // Check if NearFarInteractor's ray is hovering UI
        bool hovering = false;
        var interactor = rightCtrl ? rightCtrl.GetComponentInChildren<NearFarInteractor>(true) : null;
        if (interactor != null && interactor.TryGetCurrentUIRaycastResult(out var hit) && hit.gameObject != null)
            hovering = hit.gameObject == btn.gameObject || hit.gameObject.transform.IsChildOf(btn.transform);

        // Pulse trigger cleanly every 0.35s once aimed so UI click fires through real XRI NearFarInteractor
        bool press = false;
        if (now - stateStartWall > 0.45)
        {
            double cycle = (now - stateStartWall) % 0.45;
            press = cycle < 0.18;
        }
        FeedController(right, rightCtrl, handPos, aimRot, Vector2.zero, press);
        return hovering;
    }

    private static void KeepStandingHead(XRSimulatedHMD hmd, Transform rig, Transform camT, Vector3 worldLookDir)
    {
        var headPos = rig.position + Vector3.up * 1.70f;
        var rot = worldLookDir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(worldLookDir.normalized, Vector3.up) : rig.rotation;
        FeedHead(hmd, camT.parent.InverseTransformPoint(headPos), Quaternion.Inverse(camT.parent.rotation) * rot, true);
    }

    private static void FeedHead(XRSimulatedHMD hmd, Vector3 localPos, Quaternion localRot, bool tracked)
    {
        var state = new XRSimulatedHMDState();
        state.Reset();
        state.isTracked = tracked;
        state.trackingState = tracked ? 3 : 0;
        state.centerEyePosition = state.devicePosition = localPos;
        state.centerEyeRotation = state.deviceRotation = localRot;
        InputState.Change(hmd, state);
        var sim = UnityEngine.Object.FindFirstObjectByType<XRDeviceSimulator>();
        if (sim)
        {
            var f = BindingFlags.Instance | BindingFlags.NonPublic;
            sim.GetType().GetField("m_HMDState", f)?.SetValue(sim, state);
            sim.GetType().GetField("m_HMDIsTracked", f)?.SetValue(sim, tracked);
        }
    }

    private static void FeedController(
        XRSimulatedController device, Transform controller, Vector3 worldPos, Quaternion worldRot,
        Vector2 stick, bool trigger)
    {
        if (device == null || controller == null || controller.parent == null) return;
        var s = new XRSimulatedControllerState();
        s.Reset();
        s.isTracked = true;
        s.trackingState = 3;
        s.devicePosition = controller.parent.InverseTransformPoint(worldPos);
        s.deviceRotation = Quaternion.Inverse(controller.parent.rotation) * worldRot;
        s.primary2DAxis = stick;
        s.trigger = trigger ? 1f : 0f;
        s = s.WithButton(ControllerButton.TriggerButton, trigger);
        InputState.Change(device, s);

        var sim = UnityEngine.Object.FindFirstObjectByType<XRDeviceSimulator>();
        if (sim)
        {
            var f = BindingFlags.Instance | BindingFlags.NonPublic;
            bool isLeft = device.usages.Contains(UnityEngine.InputSystem.CommonUsages.LeftHand);
            sim.GetType().GetField(isLeft ? "m_LeftControllerState" : "m_RightControllerState", f)?.SetValue(sim, s);
            sim.GetType().GetField(isLeft ? "m_LeftControllerIsTracked" : "m_RightControllerIsTracked", f)?.SetValue(sim, true);
        }
    }

    private static void CaptureKeyframe(string filename)
    {
        if (string.IsNullOrEmpty(keyframeDir)) return;
        var bytes = RenderActiveCameraPNG();
        if (bytes != null) File.WriteAllBytes(Path.Combine(keyframeDir, filename), bytes);
    }

    private static byte[] RenderActiveCameraPNG()
    {
        var cam = Camera.main;
        if (!cam) return null;
        if (captureRT == null) captureRT = new RenderTexture(1280, 720, 24);
        if (captureTex == null) captureTex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        var prevTarget = cam.targetTexture;
        cam.targetTexture = captureRT;
        cam.Render();
        RenderTexture.active = captureRT;
        captureTex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        captureTex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = prevTarget;
        return ImageConversion.EncodeToPNG(captureTex);
    }
}
