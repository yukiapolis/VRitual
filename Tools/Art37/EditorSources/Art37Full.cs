// Editor-only regression harness. No changes to the game, controllers, transforms, thresholds or clocks.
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

[InitializeOnLoad]
public static class Art37Full
{
    const string Key = "Art37.PassThrough";
    static Trial trial;

    static Art37Full()
    {
        EditorApplication.playModeStateChanged += Changed;
        Application.logMessageReceived += OnLog;
        InputSystem.onAfterUpdate += Tick;
        EditorApplication.update += Observe;
    }

    [MenuItem("Tools/VRitual/Art37/Full Boy Spawn to Exit (1x)")]
    static void Boy() => Run(1);
    [MenuItem("Tools/VRitual/Art37/Full Girl Spawn to Exit (1x)")]
    static void Girl() => Run(2);
    public static void Run(int role)
    {
        if (role != 1 && role != 2) throw new ArgumentOutOfRangeException(nameof(role));
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
            SceneManager.GetActiveScene().isDirty || SceneManager.GetActiveScene().path != RitualPlayModeEntry.Courtyard)
            throw new InvalidOperationException("Start in the clean, saved courtyard in Edit Mode.");
        SessionState.SetInt(Key, role);
        try { Phase61Acceptance.RunFromSpawn(role); }
        catch { SessionState.EraseInt(Key); throw; }
    }

    [MenuItem("Tools/VRitual/Art37/Focused male seated hands through washing (1x)")]
    public static void CheckHands()
    {
        Run(1);
        SessionState.SetBool(Key+".HandsOnly",true);
    }

    static void Changed(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            int role = SessionState.GetInt(Key, 0);
            SessionState.EraseInt(Key);
            if (role != 0) trial = new Trial(role == 2, SessionState.GetBool(Key+".HandsOnly",false));
            SessionState.EraseBool(Key+".HandsOnly");
        }
        if (change == PlayModeStateChange.ExitingPlayMode && trial != null)
        {
            if (!trial.Done) trial.Note("RESULT: INCOMPLETE | Play Mode exited before the final verdict");
            trial = null;
        }
        if (change == PlayModeStateChange.EnteredEditMode) SessionState.EraseInt(Key);
    }

    // Hook in Phase61Acceptance.Trial.Finish after it writes its own verdict,
    // before scheduling Play Mode exit. Declines ordinary Phase 6.1 runs.
    public static bool Continue(bool pass, string reason)
    {
        if (trial == null || trial.Done || trial.Active) return false;
        try { trial.Handoff(pass, reason); }
        catch (Exception ex) { trial.End(false, ex.ToString()); }
        return true;
    }

    static void OnLog(string message, string stack, LogType type)
    {
        if (trial == null || trial.Done || type == LogType.Log) return;
        if (type == LogType.Warning) trial.Warnings++;
        else trial.Errors++;
        trial.Note(type + " " + message);
    }

    static void Observe()
    {
        if (!Application.isPlaying || trial == null || trial.Done) return;
        try { trial.visuals.Observe(); }
        catch (Exception ex) { trial.End(false, ex.ToString()); }
    }

    static void Tick()
    {
        if (!Application.isPlaying || trial == null || trial.Done || !trial.Active) return;
        try { trial.Drive(); }
        catch (Exception ex) { trial.End(false, ex.ToString()); }
    }

    sealed class Trial
    {
        readonly string dir, log;
        public readonly B37Live visuals;
        readonly bool female;
        readonly Gender role;
        readonly HashSet<string> captures = new HashSet<string>();
        readonly HashSet<string> seen = new HashSet<string>();
        public bool Active, Done;
        public int Errors, Warnings;
        string stage;
        readonly double start;
        double changed;
        float since;
        float Age => Time.time - since;
        int previousFrame = -1;
        readonly List<float> wall = new List<float>(40000);

        RitualOpeningPreview opening;
        RitualGreetingPreview greeting;
        RitualWashPreview wash;
        RitualFirstBowPreview first;
        RitualHostMealPreview meal;
        RitualSecondBowPreview second;
        RitualDrinkPreview drink;
        RitualFinalConversationPreview talk;
        RitualThirdBowPreview third;
        RitualFarewellPreview farewell;
        RitualDeparturePreview departure;
        PlayerController player;
        FemaleHandTrackingPreview hands;
        XRSimulatedHMD hmd;
        XRSimulatedController left, right;
        XRDeviceSimulator sim;
        Vector3 seatedLocal, forward, side, receivedCup, serving;
        Quaternion front;
        bool mealChecked, rightButtonSent, nodSent;
        float maxWashHandError, maxDrinkHandError, maxDrinkRimError;
        float lastInputLog;
        readonly List<AnimatorClipInfo> clips = new List<AnimatorClipInfo>(4);

        readonly bool handsOnly;
        public Trial(bool woman,bool focused)
        {
            handsOnly = focused;
            female = woman;
            role = woman ? Gender.Woman : Gender.Male;
            dir = Path.Combine("Captures", "Art37", focused?"Focused":"Full", woman ? "Female" : "Male");
            Directory.CreateDirectory(dir);
            visuals = new B37Live(dir);
            log = Path.Combine(dir, "report.txt");
            start = changed = EditorApplication.timeSinceStartup;
            File.WriteAllText(log, $"{DateTime.Now:O} | Unity {Application.unityVersion} | {role} | XR Device Simulator 1x | continuous from courtyard spawn to {(focused ? "washing only" : "ExperienceComplete")}\n");
        }
        public void Note(string line) => File.AppendAllText(log, $"[{Time.time:F3}] {line}\n");
        static void Check(bool state, string error)
        {
            if (!state) throw new InvalidOperationException(error);
        }
        public void End(bool ok, string detail)
        {
            if (Done) return;
            Done = true;
            if (wall.Count > 10)
            {
                wall.Sort();
                Note($"Editor elapsed frame ms after first greeting, incl. captures: N={wall.Count} median={wall[wall.Count/2]:F2} p95={wall[(int)(wall.Count*.95f)]:F2}. Not GPU or headset timing.");
            }
            Note($"RESULT: {(ok && Errors==0 ? "PASS" : "FAIL")} | {role} errors={Errors} warnings={Warnings} elapsed={EditorApplication.timeSinceStartup-start:F1}s stage={stage} {detail}");
            EditorApplication.delayCall += () => { if (Application.isPlaying) EditorApplication.isPlaying = false; };
        }

        public void Handoff(bool pass, string reason)
        {
            Note($"Phase 6.1 handoff pass={pass} {reason}");
            var phase5 = Path.Combine("Captures","Phase5","FinalAcceptance",female ? "report_girl_1x.txt" : "report_boy_1x.txt");
            var phase61 = Path.Combine("Captures","Phase61",female ? "Female" : "MaleStill","report.txt");
            if (File.Exists(phase5)) File.Copy(phase5, Path.Combine(dir,"courtyard.txt"), true);
            if (File.Exists(phase61)) File.Copy(phase61, Path.Combine(dir,"first-greeting.txt"), true);
            Check(pass, "Court or first greeting failed. See preceding reports.");
            Check(File.ReadAllText(phase5).Contains("RESULT: PASS") &&
                File.ReadAllText(phase61).Contains("Handoff Conversation2"), "Missing entry or handoff evidence");
            Check(SceneManager.GetActiveScene().path == RitualPlayModeEntry.Ceremony &&
                RitualSession.HasSelection && RitualSession.SelectedGender == role, "Scene or role mismatch");

            player = Object.FindFirstObjectByType<PlayerController>();
            opening = Object.FindFirstObjectByType<RitualOpeningPreview>();
            greeting = Object.FindObjectsByType<RitualGreetingPreview>(FindObjectsSortMode.None)
                .Single(x => x.GetType() == typeof(RitualGreetingPreview));
            wash = Object.FindFirstObjectByType<RitualWashPreview>();
            first = opening.GetComponents<RitualFirstBowPreview>().Single(x=>x.GetType()==typeof(RitualFirstBowPreview));
            meal = opening.GetComponent<RitualHostMealPreview>();
            second = opening.GetComponentInChildren<RitualSecondBowPreview>();
            drink = opening.GetComponent<RitualDrinkPreview>();
            talk = opening.GetComponent<RitualFinalConversationPreview>();
            third = opening.GetComponentInChildren<RitualThirdBowPreview>();
            farewell = opening.GetComponentInChildren<RitualFarewellPreview>();
            departure = opening.GetComponent<RitualDeparturePreview>();
            Check(player && opening && greeting && wash && first && meal && second && drink && talk && third && farewell && departure,
                  "Missing ceremony component");
            Check(greeting.Stage=="Complete" && greeting.CompletionCount==1 && greeting.SkipSource==null && wash.Stage=="Conversation2", "Unexpected handoff");
            hands = player.playerAnimator.GetComponent<FemaleHandTrackingPreview>();
            sim = Object.FindFirstObjectByType<XRDeviceSimulator>();
            hmd = InputSystem.devices.OfType<XRSimulatedHMD>().FirstOrDefault();
            var controllers = InputSystem.devices.OfType<XRSimulatedController>();
            left = controllers.FirstOrDefault(c=>c.usages.Contains(UnityEngine.InputSystem.CommonUsages.LeftHand));
            right = controllers.FirstOrDefault(c=>c.usages.Contains(UnityEngine.InputSystem.CommonUsages.RightHand));
            Check(hands && sim && hmd!=null && left!=null && right!=null,"Missing XR Simulator devices or hand tracking");
            seatedLocal = player.playerRigRoot.InverseTransformPoint(player.controlledCamera.position);
            forward = RitualArrivalPlacement.SeatForward(player);
            side = RitualArrivalPlacement.SeatRight(player);
            front = Quaternion.LookRotation(forward);
            foreach (var a in new[]{opening.maleVisible, opening.femaleVisible})
            {
                Check(a && a.avatar && a.avatar.isHuman && a.avatar.isValid, "Invalid host Avatar");
                Note($"Host {a.name} avatar={a.avatar.name} controller={a.runtimeAnimatorController.name} rendererCount={a.GetComponentsInChildren<SkinnedMeshRenderer>().Count(r=>r.enabled)}");
            }
            changed = EditorApplication.timeSinceStartup;
            Active = true;
        }

        string Current()
        {
            if (wash.Stage!="Complete") return "Wash/"+wash.Stage;
            if (first.Stage!="Complete") return "Bow1/"+first.Stage;
            if (meal.Stage!="Complete") return "Meal/"+meal.Stage;
            if (second.Stage!="Complete") return "Bow2/"+second.Stage;
            if (drink.Stage!="Complete") return "Drink/"+drink.Stage;
            if (talk.Stage!="Complete") return "Talk/"+talk.Stage;
            if (third.Stage!="Complete") return "Bow3/"+third.Stage;
            if (farewell.Stage!="Complete") return "Farewell/"+farewell.Stage;
            return "Departure/"+departure.Stage;
        }

        public void Drive()
        {
            Check(SceneManager.GetActiveScene().path==RitualPlayModeEntry.Ceremony && RitualSession.SelectedGender==role, "Unexpected scene or role change");
            Check(Mathf.Abs(Time.timeScale-1f)<.001f, "Unexpected simulation speed");
            var failure = opening.Failure ?? greeting.Failure ?? wash.Failure ?? first.Failure ?? meal.Failure ??
                second.Failure ?? drink.Failure ?? talk.Failure ?? third.Failure ?? farewell.Failure ?? departure.Failure;
            Check(failure==null, failure);
            var now = EditorApplication.timeSinceStartup;
            var next = Current();
            if (stage!=next)
            {
                stage = next;
                seen.Add(stage);
                since = Time.time;
                changed = now;
                var a = opening.femaleVisible;
                a.GetCurrentAnimatorClipInfo(0, clips);
                string motion = clips.Count>0 && clips[0].clip ? clips[0].clip.name : "-";
                Note($"{stage} male={opening.male.position:F3} female={opening.female.position:F3} clip={motion} pose={player.poseController.CurrentPose}");
                if (stage=="Meal/AwaitFoodReceive") serving = meal.FoodCenter;
                if (stage=="Drink/PlayerHoldingCup") receivedCup = drink.CupCenter;
                if (stage=="Drink/AwaitCupLowered") Note($"SipHold={drink.SipHold:F3}");
                if (stage=="Drink/TakingCupBack") Note($"LowerHold={drink.LowerHold:F3}");
                if (stage=="Drink/RecoveringCupTracking" && female)
                    throw new InvalidOperationException($"Unexpected recovery sip={drink.SipHold:F3} lower={drink.LowerHold:F3} lip error={Vector3.Distance(drink.CupCenter,drink.PlayerSipCenter):F3}");
            }
            if(handsOnly && wash.Stage=="Complete")
            {
                Check(!female && wash.CompletionCount==1 && wash.PlayerWashed &&
                    seen.Contains("Wash/HostWashing") && seen.Contains("Wash/HostDrying") &&
                    seen.Contains("Wash/PlayerWashing") && seen.Contains("Wash/PlayerDrying"),
                    "Focused wash or towel handoff missing");
                End(true,$"FOCUSED ONLY. Greeting and washing complete. Host wash={wash.HostWashSeconds:F3} dry={wash.HostDrySeconds:F3} guest washed={wash.PlayerWashed}");
                return;
            }
            Check(now - start < 720 && now - changed < 75,
                $"Timeout {stage} tracked={RitualXRInput.IsTracked(XRNode.Head)}/{RitualXRInput.IsTracked(XRNode.LeftHand)}/{RitualXRInput.IsTracked(XRNode.RightHand)}");
            if (opening.Space && opening.Space.Eating && opening.Space.Eating.Busy &&
                (meal.response.Waiting || meal.response.PreparingMicrophone))
                throw new InvalidOperationException("Microphone open during crunch");
            if (meal.Stage=="Complete" && !mealChecked)
            {
                int expected = female ? 3 : 2;
                Note($"Meal nuts={meal.NutCount} crunch={meal.CrunchCount} responses={meal.PlayerResponses} via={meal.response.Method} left={meal.UsedLeftHand} docked={opening.Space.Props.BowlDocked}");
                Check(meal.NutCount==expected && meal.CrunchCount==expected && meal.PlayerResponses==1 &&
                    !meal.UsedLeftHand && opening.Space.Props.BowlDocked && !meal.FoodHeld, "Unexpected meal outcome");
                mealChecked = true;
            }
            if (Time.frameCount!=previousFrame)
            {
                previousFrame=Time.frameCount;
                wall.Add(Time.unscaledDeltaTime*1000f);
                Inspect();
            }
            if (departure.Stage=="ExperienceComplete") { CheckEnding(); return; }
            ProvideInputs();
        }
        void ProvideInputs()
        {
            var rig = player.playerRigRoot;
            var head = rig.TransformPoint(seatedLocal);
            float stand = 0f;
            if (stage=="Farewell/AwaitStanding") stand = Blend(1.4f, .8f);
            else if (stage=="Farewell/AwaitSitting") stand = 1f-Blend(.5f, .8f);
            else if (stage.StartsWith("Farewell/") && farewell.Stage!="HostApproach" &&
                farewell.Stage!="WaitingForThirdRitual" && farewell.Stage!="HostsReturning") stand=1f;
            head.y = rig.position.y + Mathf.Lerp(RitualBodyCalibration.SeatedHeight, RitualBodyCalibration.StandingHeight,stand);
            var view = front;
            if (wash.Stage=="Conversation2") view=Quaternion.LookRotation(wash.GazeTarget.position-head);
            else if (talk.Stage=="Conversation3") view=Quaternion.LookRotation(talk.GazeTarget.position-head);
            else if (stage=="Drink/AwaitDrinkResponse")
            {
                view=Quaternion.LookRotation(opening.femaleVisible.GetBoneTransform(HumanBodyBones.Head).position-head);
                Check(!drink.response.Waiting && !drink.response.HintVisible, "Unexpected drink response prompt");
            }

            var lap=player.playerAnimator.GetBoneTransform(HumanBodyBones.Hips).position + forward*.1f + Vector3.up*.03f;
            var l=lap-side*.18f;
            var r=lap+side*.18f;
            bool confirm=false;
            if (wash.Stage=="PlayerWashing" || wash.Stage=="PlayerDrying")
            {
                if (wash.LeftGoal && wash.RightGoal)
                {
                    float blend=Blend(.12f,.36f);
                    l=Vector3.Lerp(l,wash.LeftGoal.position-PalmOffset(true),blend);
                    r=Vector3.Lerp(r,wash.RightGoal.position-PalmOffset(false),blend);
                }
            }
            if (meal.Stage=="AwaitFoodReceive")
            {
                r=Vector3.Lerp(r,meal.FoodCenter,Blend(.7f,.65f));
                confirm=Age>=1.5f;
            }
            else if (meal.Stage=="AwaitPieceAtMouth")
            {
                r=Vector3.Lerp(serving,meal.ParticipantMouthTarget,Blend(.2f,.85f));
            }
            else if (meal.Stage=="AwaitPlayerResponse")
            {
                // A female participant can nod. Otherwise wait for the game's own
                // fallback affordance before pressing the real simulated button.
                if (female && Age>=.8f && Age<2f)
                {
                    float nod = Mathf.Sin((Age-.8f)/1.2f*Mathf.PI);
                    view=front*Quaternion.Euler(22f*nod,0,0);
                    nodSent=true;
                }
                if (meal.response.ButtonFallbackAvailable)
                {
                    confirm= (int)(Age*2)%2==0;
                    rightButtonSent |= confirm;
                }
            }
            if (female)
            {
                var sip=drink.Stage=="AwaitCupAtMouth" || drink.Stage=="AwaitCupLowered" || drink.Stage=="ReturningForPlayerCup"
                    ? drink.PlayerSipCenter : Vector3.zero;
                var lowered=sip-Vector3.up*.26f+forward*.17f;
                switch (drink.Stage)
                {
                    case "AwaitCupReceive":
                        r=Vector3.Lerp(r,CupWrist(drink.CupCenter),Blend(.45f,.55f));
                        break;
                    case "PlayerHoldingCup": r=CupWrist(receivedCup); break;
                    case "AwaitCupAtMouth": r=CupWrist(Vector3.Lerp(receivedCup,sip,Blend(.45f,.7f))); break;
                    case "AwaitCupLowered": r=CupWrist(Vector3.Lerp(sip,lowered,Blend(.5f,.85f))); break;
                    case "ReturningForPlayerCup": r=CupWrist(lowered); break;
                    case "AwaitCupReturnPose":
                    case "TakingCupBack": r=CupWrist(drink.CupReturnTarget); break;
                }
            }
            if (farewell.Stage=="AwaitShoulders" && farewell.Reach && farewell.Reach.leftGoal && farewell.Reach.rightGoal)
            {
                l=Vector3.Lerp(l,farewell.Reach.leftGoal.position,Blend(.4f,.55f));
                r=Vector3.Lerp(r,farewell.Reach.rightGoal.position,Blend(1f,.55f));
            }
            if (farewell.Stage=="MaleContact" && farewell.Reach)
            {
                l=farewell.Reach.leftGoal.position;
                r=farewell.Reach.rightGoal.position;
            }
            FeedHead(head,view);
            Remember("m_PrimaryButtonInput",confirm);
            Feed(left,hands.leftController,l,hands.leftPositionOffset,true,false);
            Feed(right,hands.rightController,r,hands.rightPositionOffset,false,confirm);
        }

        float Blend(float delay, float duration) => Mathf.SmoothStep(0f,1f,(Age-delay)/duration);
        Vector3 PalmOffset(bool isLeft) => RitualPropGrip.TrackedPalmOffset(player.playerAnimator,isLeft,
            isLeft ? hands.LeftTarget : hands.RightTarget);
        Vector3 CupWrist(Vector3 target) => drink.CupPalmTarget(target,false)-PalmOffset(false);

        void Remember(string key,object value)
        {
            sim.GetType().GetField(key,BindingFlags.Instance|BindingFlags.NonPublic)?.SetValue(sim,value);
        }
        void FeedHead(Vector3 position,Quaternion rotation)
        {
            var parent=player.controlledCamera.parent;
            var state=new XRSimulatedHMDState();
            state.Reset();
            state.isTracked=true;
            state.trackingState=3;
            state.centerEyePosition=state.devicePosition=parent.InverseTransformPoint(position);
            state.centerEyeRotation=state.deviceRotation=Quaternion.Inverse(parent.rotation)*rotation;
            InputState.Change(hmd,state);
            Remember("m_HMDState",state);
            Remember("m_HMDIsTracked",true);
        }
        void Feed(XRSimulatedController device,Transform controller,Vector3 position, Vector3 offset,bool isLeft,bool confirm)
        {
            var state=new XRSimulatedControllerState();
            state.Reset();
            state.isTracked=true;
            state.trackingState=3;
            state.deviceRotation=Quaternion.Inverse(controller.parent.rotation)*controller.rotation;
            state.devicePosition=controller.parent.InverseTransformPoint(position)-state.deviceRotation*offset;
            state=state.WithButton(ControllerButton.PrimaryButton,confirm);
            InputState.Change(device,state);
            Remember(isLeft ? "m_LeftControllerState" : "m_RightControllerState",state);
            Remember(isLeft ? "m_LeftControllerIsTracked" : "m_RightControllerIsTracked",true);
        }

        void CheckEnding()
        {
            var props=opening.Space.Props;
            Note($"Ending wash={wash.PlayerWashed} observed={wash.PlayerSkipped} hostWash={wash.HostWashSeconds:F2}s dry={wash.HostDrySeconds:F2}s");
            Note($"Bows={first.BowCount}/{second.BowCount}/{third.BowCount} contacts={first.CrownContacts}/{second.CrownContacts}/{third.CrownContacts} restored={first.PoseRestored}/{second.PoseRestored}/{third.PoseRestored}");
            Note($"Meal fallbackSent={rightButtonSent} nodInput={nodSent} drink={drink.DrinkingCount} skipped={drink.PlayerSkippedDrink} completed={drink.CompletionCount} packed={props.Packed}");
            Note($"Greeting={greeting.CompletionCount} farewell={farewell.CompletionCount} contact={farewell.ContactDuration:F3}s maleExit={departure.MaleExitTime:F3} femaleExit={departure.FemaleExitTime:F3} complete={departure.CompletionCount}");
            Note($"Measured during host serving phases incl. hand approach, peak deviations (m): washing={maxWashHandError:F3} cupHand={maxDrinkHandError:F3} rim={maxDrinkRimError:F3}");
            foreach (var b in new[]{first,second,third})
                Check(b.BowCount==3 && b.CrownContacts==3 && b.CompletionCount==1 && b.PoseRestored,
                      $"Bow count, contact or pose error: {b.GetType().Name}");
            Check(greeting.CompletionCount==1 && farewell.CompletionCount==1 && talk.CompletionCount==1 &&
                  wash.CompletionCount==1 && (female ? wash.PlayerSkipped : wash.PlayerWashed),"Greeting, wash or conversation outcome");
            Check(mealChecked && meal.CompletionCount==1 && meal.PlayerResponses==1 &&
                  drink.DrinkingCount==1 && drink.CompletionCount==1 && !drink.PlayerSkippedDrink,
                  "Meal or drink outcome");
            Check(seen.Contains("Wash/Conversation2") && seen.Contains("Talk/Conversation3") &&
                  seen.Contains("Meal/AwaitFoodReceive") && seen.Contains("Meal/AwaitPieceAtMouth") &&
                  seen.Contains("Meal/HostEating") && seen.Contains("Drink/HostDrinking"),"Missing interaction stage");
            if (female) Check(seen.Contains("Meal/HostessChewing") && seen.Contains("Drink/AwaitCupAtMouth") &&
                seen.Contains("Drink/AwaitCupLowered") && seen.Contains("Drink/TakingCupBack"),"Missing female serving stage");
            else Check(seen.Contains("Wash/PlayerWashing") && seen.Contains("Wash/PlayerDrying") &&
                seen.Contains("Drink/PlayerDrinking"),"Missing male serving stage");
            Check(props.Packed && !props.tray.gameObject.activeInHierarchy && departure.MaleExited && departure.FemaleExited &&
                  departure.MaleExitTime<departure.FemaleExitTime && departure.CompletionCount==1, "Packing, departure order or ending");
            End(true,"Continuous XR Simulator 1x from spawn through ordered host exits");
        }
        void Inspect()
        {
            if (stage=="Wash/HostWashing") maxWashHandError=Mathf.Max(maxWashHandError,wash.HostHandError);
            if (stage=="Drink/HostDrinking" || stage=="Drink/PlayerDrinking")
            {
                maxDrinkHandError=Mathf.Max(maxDrinkHandError,drink.HostHandError);
                maxDrinkRimError=Mathf.Max(maxDrinkRimError,drink.RimError);
            }
            if (Age>3 && Time.time-lastInputLog>3)
            {
                lastInputLog=Time.time;
                if (stage.StartsWith("Drink/")) Note($"Cup center={drink.CupCenter:F3} handError={drink.HostHandError:F3} rimError={drink.RimError:F3} sip={drink.SipHold:F3} lower={drink.LowerHold:F3}");
                if (stage.StartsWith("Wash/")) Note($"Wash host={wash.HostWashSeconds:F3} dry={wash.HostDrySeconds:F3} handError={wash.HostHandError:F3} participant={wash.PlayerHold:F3}");
                if (stage.StartsWith("Meal/")) Note($"Meal nut={meal.NutCount} crunch={meal.CrunchCount} handError={meal.HandError:F3} answer={meal.response.Method} fallback={meal.response.ButtonFallbackAvailable}");
                if (stage.StartsWith("Farewell/")) Note($"Farewell reach={farewell.Reach?.HeldTime:F3} feet={farewell.FootLeftError:F3}/{farewell.FootRightError:F3}");
            }
            switch (stage)
            {
                case "Wash/Conversation2": if (Age>.55f) Pair("01-seated-hosts"); break;
                case "Wash/HostWashing": if (wash.HostWashSeconds>.6f) Pair("02-wash"); break;
                case "Wash/HostDrying": if (wash.HostDrySeconds>.45f) Pair("03-towel"); break;
                case "Wash/PlayerWashing": if (Age>.8f) Participant("04-player-washing"); break;
                case "Bow1/Bow1": if (first.BowProgress>.97f) Pair("05-first-bow"); break;
                case "Meal/ReachForFood": if (Age>.28f) Focus("06-table-bowl",opening.femaleVisible); break;
                case "Meal/HostEating": if (Age>.14f) Pair("07-host-meal"); break;
                case "Meal/HostessEating": if (Age>.4f) Focus("08-seated-serving",opening.femaleVisible); break;
                case "Meal/HostessChewing": if (Age>.12f) Focus("09-seated-meal",opening.femaleVisible); break;
                case "Meal/AwaitFoodReceive": if (Age>.64f) Participant("10-guest-walnut"); break;
                case "Bow2/Bow1": if (second.BowProgress>.97f) Pair("11-second-bow"); break;
                case "Drink/HostDrinking": if (Age>.5f) Pair("12-host-cup"); break;
                case "Drink/PlayerDrinking": if (Age>.3f) Participant("13-guest-cup"); break;
                case "Drink/AwaitCupReceive": if (Age>.28f) Participant("13-guest-cup"); break;
                case "Drink/TakingCupBack": if (Age>.06f) Participant("14-cup-return"); break;
                case "Talk/Conversation3": if (Age>.6f) Pair("15-conversation-three"); break;
                case "Bow3/Bow1": if (third.BowProgress>.97f) Pair("16-third-bow"); break;
                case "Farewell/AwaitStanding": if (Age>.6f) Participant("17-farewell"); break;
                case "Departure/CollectItems": if (Age>.6f) Participant("18-departure"); break;
                case "Departure/EndingPause": if (Age>.6f) Participant("19-after-exits"); break;
            }
        }

        static Vector3 Body(Animator a) => Vector3.Lerp(a.GetBoneTransform(HumanBodyBones.Hips).position,
            a.GetBoneTransform(HumanBodyBones.Head).position,.46f);

        void Pair(string label)
        {
            if (captures.Contains(label)) return;
            Vector3 m=Body(opening.maleVisible), f=Body(opening.femaleVisible);
            var center=(m+f)*.5f-Vector3.up*.14f;
            var across=Vector3.ProjectOnPlane(f-m,Vector3.up);
            var toViewer=Vector3.Cross(Vector3.up,across).normalized;
            if (toViewer.sqrMagnitude<.5f) toViewer=-forward;
            if (Vector3.Dot(toViewer,-forward)<0f) toViewer=-toViewer;
            float distance=Mathf.Max(2.23f,across.magnitude*1.1f+.95f);
            Observe(label,center,toViewer*distance + Vector3.up*.53f);
        }
        void Participant(string label)
        {
            if (captures.Contains(label)) return;
            var center=Vector3.Lerp(Body(opening.femaleVisible),player.controlledCamera.position-Vector3.up*.4f,.4f);
            Observe(label,center,(side-forward*.42f).normalized*2.35f+Vector3.up*.49f);
        }
        void Focus(string label, Animator a)
        {
            if (captures.Contains(label)) return;
            Observe(label,Body(a)-Vector3.up*.13f,(a.transform.forward+.52f*a.transform.right).normalized*1.85f+Vector3.up*.38f);
        }
        // Single-frame inspection camera. It never replaces the XR camera or becomes a game object in the saved scene.
        void Observe(string label, Vector3 focus, Vector3 offset)
        {
            if (!captures.Add(label)) return;
            var obj = new GameObject("Ceremony QA frame") { hideFlags=HideFlags.HideAndDontSave };
            var c=obj.AddComponent<Camera>();
            c.enabled=false;
            c.stereoTargetEye=StereoTargetEyeMask.None;
            c.transform.position=focus+offset;
            c.transform.LookAt(focus);
            c.nearClipPlane=.04f;
            c.fieldOfView=49;
            var prior=RenderTexture.active;
            var target=RenderTexture.GetTemporary(1440,1080,24);
            var image=new Texture2D(1440,1080,TextureFormat.RGB24,false);
            try
            {
                c.targetTexture=target;
                c.Render();
                RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                File.WriteAllBytes(Path.Combine(dir,label+".png"),image.EncodeToPNG());
                Note($"Captured {label}.png from {stage}");
            }
            finally
            {
                c.targetTexture=null;
                RenderTexture.active=prior;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(obj);
            }
        }
    }
}
