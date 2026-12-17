using System;using System.Linq;using System.IO;using System.Collections.Generic;using UnityEngine;using UnityEngine.SceneManagement;using UnityEditor;using UnityEditor.SceneManagement;
[InitializeOnLoad]public static class RitualWashPreviewSetup{
const string ScenePath="Assets/Scenes/Diagnostics/OpeningRitualPreview.unity";static double started,since;static int phase;static string previous;static bool initialPropsChecked;static float pausedWashProgress;static HashSet<string> captures=new HashSet<string>();static string Report=>"/private/tmp/wash-"+SessionState.GetInt("Wash.Gender",0)+".txt";
static RitualWashPreviewSetup(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=Changed;}
[MenuItem("Tools/VRitual/Wash/Attach Conversation And Washing")]
static void Prepare(){if(Application.isPlaying)throw new Exception("Stop first");var s=SceneManager.GetSceneByPath(ScenePath);if(!s.isLoaded)s=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);var opening=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<RitualOpeningPreview>(true)).First();var w=opening.GetComponent<RitualWashPreview>();if(!w)w=opening.gameObject.AddComponent<RitualWashPreview>();w.opening=opening;w.greeting=opening.GetComponent<RitualGreetingPreview>();EditorUtility.SetDirty(w);EditorSceneManager.MarkSceneDirty(s);EditorSceneManager.SaveScene(s);}
[MenuItem("Tools/VRitual/Wash/Test Boy")]static void Boy()=>Run(Gender.Male);
[MenuItem("Tools/VRitual/Wash/Test Girl")]static void Girl()=>Run(Gender.Woman);
public static void Run(Gender g){if(Application.isPlaying)throw new Exception("Stop first");SessionState.SetBool("Wash.Auto",true);SessionState.SetInt("Wash.Gender",(int)g);File.WriteAllText(Report,"Full desktop test from role selection through first greeting, second conversation and washing; no headset validation.\n");RitualGreetingPreviewSetup.Run(g);}
static void Changed(PlayModeStateChange state){if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("Wash.Auto",false)){phase=0;started=since=EditorApplication.timeSinceStartup;previous="";initialPropsChecked=false;captures.Clear();}if(state==PlayModeStateChange.EnteredEditMode)SessionState.SetBool("Wash.Auto",false);}
static void Note(string s)=>File.AppendAllText(Report,s+"\n");
static void End(string s){Note(s);SessionState.SetBool("Wash.Auto",false);SessionState.SetBool("Greeting.Auto",false);EditorApplication.isPlaying=false;}
static void Tick(){if(!Application.isPlaying||!SessionState.GetBool("Wash.Auto",false)||phase==12)return;try{double now=EditorApplication.timeSinceStartup;if(now-started>190){End("FAIL timeout");return;}if(SceneManager.GetActiveScene().path!=ScenePath)return;var w=UnityEngine.Object.FindFirstObjectByType<RitualWashPreview>();var pc=UnityEngine.Object.FindFirstObjectByType<PlayerController>();if(!w||!pc)return;if(!initialPropsChecked){initialPropsChecked=true;var roots=SceneManager.GetActiveScene().GetRootGameObjects();var transforms=roots.SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();var table=transforms.First(t=>t.name=="Table 2"&&!t.parent).GetComponentsInChildren<Renderer>(true).FirstBounds();var food=transforms.Select(t=>t.GetComponent<State_4>()).First(x=>x).Table_Wan;var foodBounds=food.GetComponentsInChildren<Renderer>(true).FirstBounds();bool placed=food.activeInHierarchy&&Mathf.Abs(foodBounds.min.y-table.max.y)<.015f&&foodBounds.min.x>=table.min.x&&foodBounds.max.x<=table.max.x&&foodBounds.min.z>=table.min.z&&foodBounds.max.z<=table.max.z;Note("Initial food visible/inside tabletop="+placed+" vertical gap="+(foodBounds.min.y-table.max.y));if(!placed){End("FAIL initial food placement");return;}CaptureView("initial-food",pc,foodBounds.center,-1f);}if(w.Failure!=null){Capture("failure");End("FAIL "+w.Failure);return;}if(w.Stage!=previous){Note("Stage "+w.Stage);previous=w.Stage;}
if(w.Stage=="Conversation2"&&phase==0){phase=1;since=now;}
if(phase==1){pc.controlledCamera.rotation=Quaternion.LookRotation(w.GazeTarget.position-pc.controlledCamera.position)*Quaternion.Euler(0,90,0);if(now-since>2.3){Note("Second conversation waits while looking away="+(w.Stage=="Conversation2")+" reminder="+(w.ReminderCount>0));phase=2;since=now;}}
else if(phase==2){pc.controlledCamera.rotation=Quaternion.LookRotation(w.GazeTarget.position-pc.controlledCamera.position);if(now-since>1.1){phase=3;since=now;}}
else if(phase==3){pc.controlledCamera.rotation=Quaternion.LookRotation(w.GazeTarget.position-pc.controlledCamera.position)*Quaternion.Euler(0,90,0);if(now-since>.4){Note("Interrupted second gaze reset="+(w.GazeSeconds<.1f));if(w.GazeSeconds>.1f){End("FAIL second gaze reset");return;}phase=4;}}
else if(phase==4&&w.Stage=="Conversation2")pc.controlledCamera.rotation=Quaternion.LookRotation(w.GazeTarget.position-pc.controlledCamera.position);
if(w.Stage=="HostWashing"&&w.HostWashSeconds>1){Capture("host-wash");var point=w.opening.carriedBasin.GetComponent<Renderer>().bounds.center;CaptureView("host-wash-view",pc,point,-1f);if(SessionState.GetInt("Wash.Gender",0)==(int)Gender.Woman)CaptureView("host-wash-low-view",pc,point,.95f);}if(w.Stage=="HostDrying"&&w.HostDrySeconds>.8f){Capture("host-dry");CaptureView("host-dry-view",pc,w.opening.carriedBasin.GetComponent<Renderer>().bounds.center+Vector3.up*.10f,-1f);}
if(w.Stage=="PlayerWashing"&&phase<5){Note("Host first: wash="+w.HostWashSeconds+" dry="+w.HostDrySeconds+" max wrist error="+w.HostHandError);w.editorHandInput=true;phase=5;since=now;}
if(phase==5){Drive(w,pc,0,false);if(now-since>1.5){Note("No hands cannot skip="+(w.Stage=="PlayerWashing"&&w.PlayerHold<.1f));phase=6;since=now;}}
else if(phase==6){Drive(w,pc,1,true);if(now-since>1.3){Note("One hand cannot skip="+(w.Stage=="PlayerWashing"&&w.PlayerHold<.1f));phase=7;since=now;}}
else if (phase == 7)
{
    Drive(w, pc, 2, true);
    if (w.PlayerHold >= .20f) { phase = 8; since = now; }
}
else if (phase == 8)
{
    Drive(w, pc, 2, false);
    if (now - since > .4)
    {
        if (w.PlayerHold > .1f || w.PlayerWashStarted) { End("FAIL wash entry did not reset before it began"); return; }
        Note("PASS tracking loss before wash resets entry");
        phase = 9;
    }
}
else if (phase == 9)
{
    Drive(w, pc, 2, true);
    if (w.PlayerWashStarted && w.InteractionProgress >= .20f)
    {
        pausedWashProgress = w.InteractionProgress;
        phase = 10;
        since = now;
    }
}
else if (phase == 10)
{
    Drive(w, pc, 2, false);
    if (now - since > .5)
    {
        if (w.Stage != "PlayerWashing" || Mathf.Abs(w.InteractionProgress - pausedWashProgress) > .02f)
        { End("FAIL tracking loss during wash did not preserve progress"); return; }
        Note("PASS tracking loss during wash pauses without resetting");
        phase = 11;
    }
}
else if (phase == 11 && (w.Stage == "PlayerWashing" || w.Stage == "PlayerDrying"))
{
    Drive(w, pc, 2, true);
    var basin = w.opening.carriedBasin.GetComponent<Renderer>().bounds.center;
    if (w.Stage == "PlayerWashing" && w.InteractionProgress > .4f)
    { Capture("player-wash"); CaptureView("player-wash-view", pc, basin, -1f); }
    if (w.Stage == "PlayerDrying" && w.InteractionProgress > .35f)
    { Capture("player-dry"); CaptureView("player-dry-view", pc, basin + Vector3.up * .10f, -1f); }
}
if(w.Stage=="Complete"){var h=pc.playerAnimator.GetComponent<FemaleHandTrackingPreview>();bool male=SessionState.GetInt("Wash.Gender",0)==(int)Gender.Male;bool branch=male?w.PlayerWashed&&!w.PlayerSkipped:w.PlayerSkipped&&!w.PlayerWashed;bool props=!w.opening.carriedBasin.activeSelf&&w.opening.tableBasin.activeSelf;bool tracking=h.TracksLeftWrist&&h.TracksRightWrist;Note("Host wash="+w.HostWashSeconds+" dry="+w.HostDrySeconds+" correct gender branch="+branch+" props restored="+props+" tracked hands retained="+tracking+" movement locked="+pc.locomotionLock.IsMovementLocked+" completed once="+(w.CompletionCount==1));if(SessionState.GetBool("FirstRitual.Auto",false)&&branch&&props&&tracking&&w.CompletionCount==1){Note("PASS washing handed over to first ritual");phase=12;return;}End(branch&&props&&tracking&&w.CompletionCount==1?"PASS second conversation and washing":"FAIL end-state check");}
}catch(Exception e){End("FAIL "+e);}}
static void Drive(RitualWashPreview w,PlayerController p,int mode,bool valid){var h=p.playerAnimator.GetComponent<FemaleHandTrackingPreview>();h.leftController.position=(mode>0?w.LeftGoal.position:w.LeftGoal.position+Vector3.up*.5f)-h.leftController.TransformVector(h.leftPositionOffset);h.rightController.position=(mode==2?w.RightGoal.position:w.RightGoal.position+Vector3.up*.5f)-h.rightController.TransformVector(h.rightPositionOffset);h.ApplyTargets();h.RefreshHandOwnership();w.EvaluatePlayerHands(Time.deltaTime,valid,h.LeftTarget.position,h.RightTarget.position,p.playerAnimator.GetBoneTransform(HumanBodyBones.LeftHand).position,p.playerAnimator.GetBoneTransform(HumanBodyBones.RightHand).position);}
static void Capture(string label){if(!captures.Add(label))return;var go=new GameObject("WashTestCamera");var c=go.AddComponent<Camera>();c.transform.position=new Vector3(10.8f,3.5f,11.2f);c.transform.LookAt(new Vector3(7.7f,.8f,8));c.fieldOfView=52;c.nearClipPlane=.1f;c.farClipPlane=100;var rt=new RenderTexture(1280,900,24);c.targetTexture=rt;c.Render();RenderTexture.active=rt;var tex=new Texture2D(1280,900,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1280,900),0,0);tex.Apply();File.WriteAllBytes("/private/tmp/wash-"+SessionState.GetInt("Wash.Gender",0)+"-"+label+".png",tex.EncodeToPNG());RenderTexture.active=null;UnityEngine.Object.DestroyImmediate(go);UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(rt);}
static void CaptureView(string label,PlayerController pc,Vector3 target,float eyeHeight){if(!captures.Add(label))return;var go=new GameObject("PlayerViewVisibilityCheck");var camera=go.AddComponent<Camera>();var p=pc.controlledCamera.position;if(eyeHeight>0)p.y=eyeHeight;camera.transform.position=p;camera.transform.LookAt(target);camera.fieldOfView=65;camera.nearClipPlane=.03f;camera.farClipPlane=80;var rt=new RenderTexture(1200,900,24);camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var tex=new Texture2D(1200,900,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1200,900),0,0);tex.Apply();File.WriteAllBytes("/private/tmp/wash-"+SessionState.GetInt("Wash.Gender",0)+"-"+label+".png",tex.EncodeToPNG());RenderTexture.active=null;UnityEngine.Object.DestroyImmediate(go);UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(rt);}
}
