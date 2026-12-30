using System;using System.IO;using System.Linq;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.SceneManagement;
[InitializeOnLoad]public static class RitualFinalConversationSetup{
const string Path="Assets/Scenes/Diagnostics/OpeningRitualPreview.unity";static double started,since;static int phase;
static string Report=>"/private/tmp/conversation3-"+SessionState.GetInt("Conversation3.Gender",0)+".txt";
static RitualFinalConversationSetup(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=Changed;}
[MenuItem("Tools/VRitual/Conversation/Attach Third Conversation")]static void Prepare(){if(Application.isPlaying)throw new Exception("Stop first");var s=SceneManager.GetSceneByPath(Path);if(!s.isLoaded)s=EditorSceneManager.OpenScene(Path,OpenSceneMode.Additive);var o=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<RitualOpeningPreview>(true)).First();var c=o.GetComponent<RitualFinalConversationPreview>();if(!c)c=o.gameObject.AddComponent<RitualFinalConversationPreview>();c.opening=o;c.drinking=o.GetComponent<RitualDrinkPreview>();EditorUtility.SetDirty(c);EditorSceneManager.MarkSceneDirty(s);EditorSceneManager.SaveScene(s);}
[MenuItem("Tools/VRitual/Conversation/Quick Test Boy After Drinking")]static void Boy()=>Run(Gender.Male);
[MenuItem("Tools/VRitual/Conversation/Quick Test Girl After Drinking")]static void Girl()=>Run(Gender.Woman);
public static void Run(Gender gender){if(Application.isPlaying)throw new Exception("Stop first");SessionState.SetBool("Conversation3.Auto",true);SessionState.SetInt("Conversation3.Gender",(int)gender);File.WriteAllText(Report,"Actual local drinking completion → conversation 3; simulated head direction, not eye tracking or headset validation.\n");RitualDrinkSetup.Run(gender,true);}
static void Changed(PlayModeStateChange s){if(s==PlayModeStateChange.EnteredPlayMode){started=since=EditorApplication.timeSinceStartup;phase=0;}if(s==PlayModeStateChange.ExitingPlayMode)RestoreView();if(s==PlayModeStateChange.EnteredEditMode)SessionState.SetBool("Conversation3.Auto",false);}
static void Note(string text)=>File.AppendAllText(Report,text+"\n");static void End(string text){RestoreView();Note(text);SessionState.SetBool("Conversation3.Auto",false);SessionState.SetBool("Drink.Auto",false);EditorApplication.isPlaying=false;}
static Transform cameraUnderTest;
static Behaviour[] drivers;
static Quaternion savedRotation;
static bool sawPlayer, sawBow;

static void RestoreView()
{
    if (cameraUnderTest) cameraUnderTest.rotation = savedRotation;
    if (drivers != null)
        foreach (var b in drivers) if (b) b.enabled = true;
    cameraUnderTest = null;
    drivers = null;
}

static void Tick()
{
    if (!Application.isPlaying || !SessionState.GetBool("Conversation3.Auto", false)) return;
    try
    {
        double now=EditorApplication.timeSinceStartup;
        if (now-started>120) { End("FAIL timeout"); return; }
        var c=UnityEngine.Object.FindFirstObjectByType<RitualFinalConversationPreview>();
        if (!c) return;
        if (c.Failure!=null) { End("FAIL "+c.Failure); return; }
        if (c.Stage=="WaitingForDrink") return;
        if (c.drinking.Stage!="Complete" || c.drinking.CompletionCount!=1 || !c.opening.Space.Props.CupDocked)
            throw new Exception("Conversation began before the cup was returned once");

        var p=c.opening.Space.player;
        var camera=p.controlledCamera;
        bool male=(Gender)SessionState.GetInt("Conversation3.Gender",0)==Gender.Male;
        var bow=c.opening.Space.Bow;
        if (phase==0)
        {
            if (c.Stage!="Conversation3") throw new Exception("Missed third conversation");
            var expected=(male ? c.opening.maleVisible : c.opening.femaleVisible).GetBoneTransform(HumanBodyBones.Head);
            if (c.GazeTarget!=expected) throw new Exception("Wrong speaker for role");
            cameraUnderTest=camera;
            savedRotation=camera.rotation;
            drivers=camera.GetComponents<Behaviour>()
                .Where(b=>b && b.enabled && b.GetType().Name.Contains("TrackedPoseDriver")).ToArray();
            foreach (var b in drivers) b.enabled=false;
            sawPlayer=sawBow=false;
            Note($"Cup docked. Speaker={expected.name}, looking toward {(male ? "bow point" : "environment")}");
            phase=1;
            since=now;
        }

        if (c.ReminderCount!=0 || c.Reminder)
            throw new Exception("Silent exchange created a reminder");
        if (c.Stage=="Conversation3")
        {
            // Exercise two observations without changing either role's rules.
            // Looking directly at the next event is valid; looking away never
            // creates a false positive or prevents the observation sequence.
            var target=Quaternion.LookRotation(bow.position-camera.position);
            camera.rotation=male ? target : Quaternion.AngleAxis(100f,Vector3.up)*target;
            var focus=c.FocusFor(male);
            if (focus==camera && !sawBow) sawPlayer=true;
            if (focus==bow && sawPlayer) sawBow=true;
            if (c.FocusFor(!male)==camera) throw new Exception("Both hosts addressed the participant");
            if (now-since>12) throw new Exception("Exchange did not finish. Check simulated HMD tracking.");
            return;
        }
        if (c.Stage!="Complete") throw new Exception("Unexpected exchange state "+c.Stage);
        if (phase==1)
        {
            RestoreView();
            if (!sawPlayer || !sawBow || c.FocusFor(male) || c.FocusFor(!male))
                throw new Exception("Missing speaker → bow transition or focus not released");
            if (male && !c.BowObserved) throw new Exception("Direct attention to bow was missed");
            if (c.AttentionObserved!=male) throw new Exception("Incorrect recorded attention for test view");
            Note($"Attended={c.AttentionObserved} bow={c.BowObserved} gaze={c.GazeSeconds:F2}s reminders={c.ReminderCount}");
            phase=2;
            since=now;
            return;
        }
        if (now-since<.6) return;
        var hands=p.playerAnimator.GetComponent<FemaleHandTrackingPreview>();
        if (c.CompletionCount!=1 || !p.locomotionLock.IsMovementLocked || !hands.TracksLeftWrist || !hands.TracksRightWrist)
            throw new Exception("Completion count or player tracking changed during handoff");
        if (SessionState.GetBool("ThirdRitual.Auto",false))
        {
            Note("PASS conversation 3 handed off to third ritual");
            SessionState.SetBool("Conversation3.Auto",false);
            return;
        }
        End("PASS cup returned, silent exchange, single completion");
    }
    catch(Exception e) { End("FAIL "+e); }
}
}
