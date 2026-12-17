using System;using System.IO;using System.Linq;using System.Collections.Generic;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.AI;using UnityEngine.SceneManagement;
[InitializeOnLoad]public static class RitualDrinkSetup{
const string Scene="Assets/Scenes/Diagnostics/OpeningRitualPreview.unity",Entry="Assets/Scenes/Diagnostics/OpeningCourtyardPreview.unity";
static double started,since;static int phase;static string previous;static HashSet<string> shots=new HashSet<string>();static bool responseStarted;static int acceptedBefore;static Vector3 cupReceivedAt;
static string Report=>"/private/tmp/drink-"+(SessionState.GetBool("Drink.Local",false)?"local-":"full-")+SessionState.GetInt("Drink.Gender",0)+".txt";
static RitualDrinkSetup(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=Changed;}
[MenuItem("Tools/VRitual/Drink/Attach Drinking")]static void Prepare(){if(Application.isPlaying)throw new Exception("Stop first");var s=SceneManager.GetSceneByPath(Scene);if(!s.isLoaded)s=EditorSceneManager.OpenScene(Scene,OpenSceneMode.Additive);var o=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<RitualOpeningPreview>(true)).First();var d=o.GetComponent<RitualDrinkPreview>();if(!d)d=o.gameObject.AddComponent<RitualDrinkPreview>();d.opening=o;d.secondRitual=o.GetComponentInChildren<RitualSecondBowPreview>(true);d.response=o.GetComponent<RitualMealResponse>();d.tableCup=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<State_5>(true)).First().Table_ShuiBei;EditorUtility.SetDirty(d);EditorSceneManager.MarkSceneDirty(s);EditorSceneManager.SaveScene(s);Debug.Log("[DrinkSetup] source cup bounds="+d.tableCup.GetComponentsInChildren<Renderer>(true).FirstBounds());}
[MenuItem("Tools/VRitual/Drink/Quick Test Boy Drinking")]static void Boy()=>Run(Gender.Male,true);
[MenuItem("Tools/VRitual/Drink/Quick Test Girl Drinking")]static void Girl()=>Run(Gender.Woman,true);
[MenuItem("Tools/VRitual/Drink/Test Girl Full Flow Through Drinking")]static void Full()=>Run(Gender.Woman,false);
public static void Run(Gender gender,bool local){if(Application.isPlaying)throw new Exception("Stop first");foreach(var k in new[]{"Arrival.Auto","Opening.Auto","Greeting.Auto","Wash.Auto","FirstRitual.Auto","HostMmm.Auto","SecondRitual.Auto"})SessionState.SetBool(k,false);SessionState.SetBool("Drink.Auto",true);SessionState.SetBool("Drink.Local",local);SessionState.SetInt("Drink.Gender",(int)gender);File.WriteAllText(Report,(local?"Local drink fixture: skips prelude; ":"Full actual scene chain; ")+"synthetic hand poses only; drinking uses no microphone/button confirmation.\n");if(!local){RitualSecondBowSetup.Run(gender);return;}EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(Entry);EditorApplication.isPlaying=true;}
static void Changed(PlayModeStateChange s){if(s==PlayModeStateChange.EnteredPlayMode){started=since=EditorApplication.timeSinceStartup;phase=0;previous="";responseStarted=false;shots.Clear();}if(s==PlayModeStateChange.EnteredEditMode)SessionState.SetBool("Drink.Auto",false);}
static void Note(string t)=>File.AppendAllText(Report,t+"\n");static void End(string text){Note(text);foreach(var k in new[]{"Drink.Auto","SecondRitual.Auto","HostMmm.Auto","FirstRitual.Auto","Wash.Auto","Greeting.Auto"})SessionState.SetBool(k,false);EditorApplication.isPlaying=false;}
static void Tick(){if(!Application.isPlaying||!SessionState.GetBool("Drink.Auto",false))return;try{double now=EditorApplication.timeSinceStartup;if(now-started>450){End("FAIL timeout");return;}bool local=SessionState.GetBool("Drink.Local",false);int gender=SessionState.GetInt("Drink.Gender",0);if (local && phase == 0 && SceneManager.GetActiveScene().path == Entry)
{
    if (RitualSimulatorWalkthrough.DriveCourtyard((Gender)gender, ref since)) phase=1;
    return;
}if(SceneManager.GetActiveScene().path!=Scene)return;var d=UnityEngine.Object.FindFirstObjectByType<RitualDrinkPreview>();if(!d)return;d.response.editorSyntheticInput=true;if(!responseStarted){acceptedBefore=d.response.AcceptedCount;}
if(local&&phase==1){var arrival=UnityEngine.Object.FindFirstObjectByType<RitualArrivalPlacement>();if (!arrival.Ready)
{
    var participant = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
    if (participant) RitualSimulatorWalkthrough.DriveArrival(participant, arrival, (Gender)gender);
    return;
}
if(now-since<2)return;foreach(var flow in d.opening.GetComponents<MonoBehaviour>())if(!(flow is RitualFinalConversationPreview)&&!(flow is RitualDeparturePreview))flow.StopAllCoroutines();foreach(var bow in d.opening.GetComponentsInChildren<RitualFirstBowPreview>())if(!(bow is RitualThirdBowPreview))bow.StopAllCoroutines();d.opening.SetBasinCarried(false);foreach(var host in new[]{d.opening.male,d.opening.female}){RitualLocalFixtureNavigation.Place(host,host==d.opening.male?d.opening.maleSeat.position:d.opening.femaleSeat.position);host.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(arrival.Anchor.position-host.position,Vector3.up));foreach(var a in host.GetComponentsInChildren<Animator>(true))foreach(var p in a.parameters)if(p.type==AnimatorControllerParameterType.Bool&&(p.name=="Walk"||p.name=="Sit"||p.name=="SitDown"||p.name=="DunXia"))a.SetBool(p.name,p.name==(host==d.opening.male?"Sit":"SitDown"));}d.BeginLocalTest();phase=2;}
if(d.Failure!=null){End("FAIL "+d.Failure);return;}if(d.Stage!=previous){Note("Stage "+d.Stage);previous=d.Stage;}
if(!local&&d.secondRitual.Stage!="Complete"&&d.Stage!="WaitingForSecondRitual")throw new Exception("Drinking started before second ritual");
if(d.Stage=="HostDrinking"){Capture("host-drink",d);if(shots.Add("host-metric"))Note("Host hand error="+d.HostHandError+" rim error="+d.RimError);}
if(d.Stage=="PlayerDrinking"){responseStarted=true;Capture("player-drink",d);if(d.response.Waiting)throw new Exception("Male drinking opened microphone gate");}
if(d.Stage=="AwaitCupReceive")
{
    cupReceivedAt=d.CupCenter;
    d.editorReceiveInput=true;
    var player=UnityEngine.Object.FindFirstObjectByType<PlayerController>();
    var hands=player.playerAnimator.GetComponent<FemaleHandTrackingPreview>();
    foreach(var behaviour in hands.rightController.GetComponents<Behaviour>().Where(x=>x.GetType().Name.Contains("TrackedPoseDriver")))
        behaviour.enabled=false;
    hands.rightController.position=d.CupCenter-hands.rightController.TransformVector(hands.rightPositionOffset);
    hands.ApplyTargets();
    d.EvaluateCupReceive(false,true,hands.LeftTarget.position,hands.RightTarget.position);
}
if(d.Stage=="AwaitCupReturnPose"||d.Stage=="TakingCupBack")
{
    var hands=UnityEngine.Object.FindFirstObjectByType<PlayerController>().playerAnimator.GetComponent<FemaleHandTrackingPreview>();
    if(shots.Add("return-hold")) since=now;
    // Keep the cup low briefly to exercise the wait, then bring it to the handoff point.
    if(now-since>.75 && Vector3.Distance(d.CupReturnTarget,d.CupCenter)>.06f)
    {
        hands.rightController.position+=Vector3.ClampMagnitude(d.CupReturnTarget-d.CupCenter,.04f);
        hands.ApplyTargets();
    }
}
if(d.Stage=="AwaitCupAtMouth"||d.Stage=="AwaitCupLowered"){
    var h=UnityEngine.Object.FindFirstObjectByType<PlayerController>().playerAnimator.GetComponent<FemaleHandTrackingPreview>();
    if(!responseStarted){responseStarted=true;since=now;}
    float wait=(float)(now-since);Vector3 desired;
    if(d.Stage=="AwaitCupAtMouth"){
        if(wait<1.5f){desired=cupReceivedAt;if(d.SipHold>=.6f)throw new Exception("Cup in lap counted as drinking");}
        else {desired=d.PlayerMouth-Vector3.up*d.CupHalfHeight;Capture("player-drink",d);}
    }else{
        if(shots.Add("lower-wait"))since=now;
        wait=(float)(now-since);
        if(wait<1.2f){desired=d.PlayerMouth-Vector3.up*d.CupHalfHeight;if(d.LowerHold>=.35f)throw new Exception("Cup at mouth counted as lowered");}
        else desired=cupReceivedAt-Vector3.up*.14f;
    }
    h.rightController.position=desired-Vector3.up*.04f-h.rightController.TransformVector(h.rightPositionOffset);h.ApplyTargets();
    if(d.response.Waiting||d.response.AcceptedCount!=acceptedBefore)throw new Exception("Drinking used voice/button confirmation");
}
if(d.Stage=="Complete"){var p=UnityEngine.Object.FindFirstObjectByType<PlayerController>();var h=p.playerAnimator.GetComponent<FemaleHandTrackingPreview>();bool ok=responseStarted&&d.DrinkingCount==1&&d.response.AcceptedCount==acceptedBefore&&!d.response.Waiting&&d.CompletionCount==1&&d.tableCup.activeSelf&&!d.CupHeld&&h.TracksLeftWrist&&h.TracksRightWrist&&p.locomotionLock.IsMovementLocked;Note("Drinks="+d.DrinkingCount+" once="+d.CompletionCount+" cup returned="+d.tableCup.activeSelf+" hands="+(h.TracksLeftWrist&&h.TracksRightWrist)+" host hand error="+d.HostHandError);Capture("complete",d);if(ok&&SessionState.GetBool("Conversation3.Auto",false)){Note("PASS drinking handed over to conversation 3");SessionState.SetBool("Drink.Auto",false);return;}End(ok?"PASS drinking without voice/buttons; male timed demo / female lift and lower; cup restored; actor seated":"FAIL final state");}
}catch(Exception e){End("FAIL "+e);}}
static void Capture(string label,RitualDrinkPreview d){if(!shots.Add(label))return;var go=new GameObject("DrinkProofCamera");var c=go.AddComponent<Camera>();c.transform.position=new Vector3(10.4f,2.5f,10.7f);c.transform.LookAt(new Vector3(7.4f,.9f,8.3f));c.fieldOfView=53;var rt=new RenderTexture(1280,900,24);c.targetTexture=rt;c.Render();RenderTexture.active=rt;var tex=new Texture2D(1280,900,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1280,900),0,0);tex.Apply();File.WriteAllBytes("/private/tmp/drink-"+SessionState.GetInt("Drink.Gender",0)+"-"+label+".png",tex.EncodeToPNG());RenderTexture.active=null;UnityEngine.Object.DestroyImmediate(go);UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);}
}
