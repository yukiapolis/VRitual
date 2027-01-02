using System;using System.IO;using System.Linq;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.SceneManagement;using UnityEngine.EventSystems;using UnityEngine.InputSystem;using UnityEngine.InputSystem.LowLevel;using UnityEngine.XR;using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

// Feeds real Simulator device states. Never calls ritual Confirm/Evaluate or enables bypass flags.
[InitializeOnLoad]public static class RitualSimulatorWalkthrough
{
 static float washStageStart;
 static Quaternion preWashL,preWashR;
 static bool washingHands;
 static double started,changed;static string previous;static Vector3 seatedHead,seatedRigPosition,cupReceive;static bool haveSeat,chosen,localStarted;static Quaternion look;static string Report=>"/private/tmp/vritual-mac-regression-"+SessionState.GetInt("SimulatorAudit.Role",0)+".txt";
 static readonly System.Collections.Generic.List<float> frameTimesMs = new System.Collections.Generic.List<float>(30000);
 static int lastSampledFrame = -1;
 static RitualSimulatorWalkthrough(){InputSystem.onAfterUpdate+=Tick;EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("SimulatorAudit.Run",false)){started=changed=EditorApplication.timeSinceStartup;previous="";haveSeat=chosen=localStarted=washingHands=false;frameTimesMs.Clear();lastSampledFrame=-1;
    Application.runInBackground = true;
    bool realTime = SessionState.GetBool("SimulatorAudit.RealTime", false);
    if (!realTime
        && !SessionState.GetBool("SimulatorAudit.CupOnly",false)
        && !SessionState.GetBool("SimulatorAudit.MealOnly",false)
        && !SessionState.GetBool("SimulatorAudit.ChairOnly",false)
        && !SessionState.GetBool("SimulatorAudit.ThroughDrink",false)) Time.timeScale = 2f;
    else Time.timeScale = 1f;
    File.WriteAllText(Report,"Actual simulated Input System devices; time scale="+Time.timeScale+".\n");}if(s==PlayModeStateChange.EnteredEditMode){SessionState.SetBool("SimulatorAudit.Run",false);SessionState.SetBool("SimulatorAudit.RealTime",false);}};}
 [MenuItem("Tools/VRitual/Simulator/Walk Boy Through Ceremony")]static void Boy()=>Run(0);
 [MenuItem("Tools/VRitual/Simulator/Walk Girl Through Ceremony")]static void Girl()=>Run(1);
 [MenuItem("Tools/VRitual/Simulator/Walk Boy Through Ceremony (1x)")]static void Boy1x(){SessionState.SetBool("SimulatorAudit.RealTime",true);Run(0);}
 [MenuItem("Tools/VRitual/Simulator/Walk Girl Through Ceremony (1x)")]static void Girl1x(){SessionState.SetBool("SimulatorAudit.RealTime",true);Run(1);}
 [MenuItem("Tools/VRitual/Simulator/Check Boy Cup Input")]static void BoyCup()=>Run(0,true);
 [MenuItem("Tools/VRitual/Simulator/Check Boy Cup Reoffer")]static void BoyCupReturn()=>Run(0,true,cupCase:1);
 [MenuItem("Tools/VRitual/Simulator/Check Boy Cup Decline")]static void BoyCupDecline()=>Run(0,true,cupCase:2);
 [MenuItem("Tools/VRitual/Simulator/Check Boy Cup Tracking Gap")]static void BoyCupTrackingGap()=>Run(0,true,cupCase:3);
 static int offers,withdrawals;
 static bool observedSip,observedWait,observedResponse,observedDrinkNod,observedTrackingGap,observedDrinkSkip;
 static float maxSipRimError;
 [MenuItem("Tools/VRitual/Simulator/Check Girl Cup Input")]static void GirlCup()=>Run(1,true);
 [MenuItem("Tools/VRitual/Simulator/Check Boy Meal Left")]static void BoyMealLeft()=>Run(0,false,true,true);
 [MenuItem("Tools/VRitual/Simulator/Check Boy Meal Right")]static void BoyMealRight()=>Run(0,false,true,false);
 [MenuItem("Tools/VRitual/Simulator/Check Girl Meal Left")]static void MealLeft()=>Run(1,false,true,true);
 [MenuItem("Tools/VRitual/Simulator/Check Girl Meal Right")]static void MealRight()=>Run(1,false,true,false);
 static Vector3 initialChair;
 static bool observedInvitation;
 [MenuItem("Tools/VRitual/Simulator/Check Girl Chair Greeting")]static void GirlChair()=>Run(1,false,false,false,true);
 static Vector3 lastCup, waitingTray;
 static float cupJump, trayDrift;
 static int cupFrame;
 [MenuItem("Tools/VRitual/Simulator/Check Girl Greeting Through Drink")]
 static void ThroughDrink()=>Run(1,false,false,true,false,true);
 static void Run(int role,bool cupOnly=false,bool mealOnly=false,bool leftMeal=false,bool chairOnly=false,bool throughDrink=false,int cupCase=0){if(Application.isPlaying)throw new Exception("Stop first");RitualPlayModeEntry.UseInteractive();SessionState.SetInt("SimulatorAudit.CupCase",cupCase);SessionState.SetBool("SimulatorAudit.ThroughDrink",throughDrink);SessionState.SetBool("SimulatorAudit.ChairOnly",chairOnly);SessionState.SetBool("SimulatorAudit.MealOnly",mealOnly);SessionState.SetBool("SimulatorAudit.LeftMeal",leftMeal);SessionState.SetBool("SimulatorAudit.CupOnly",cupOnly);SessionState.SetInt("SimulatorAudit.Role",role);SessionState.SetBool("SimulatorAudit.Run",true);EditorApplication.isPlaying=true;}
 static void Note(string s)=>File.AppendAllText(Report,s+"\n");
 static void Finish(string s){if(frameTimesMs.Count>10){frameTimesMs.Sort();double sum=0;for(int i=0;i<frameTimesMs.Count;i++)sum+=frameTimesMs[i];double avg=sum/frameTimesMs.Count;float p50=frameTimesMs[(int)(frameTimesMs.Count*0.50f)],p95=frameTimesMs[(int)(frameTimesMs.Count*0.95f)],p99=frameTimesMs[(int)(frameTimesMs.Count*0.99f)],max=frameTimesMs[frameTimesMs.Count-1];Note($"Telemetry: wall={(EditorApplication.timeSinceStartup-started):F2}s frames={frameTimesMs.Count} avgMs={avg:F2} p50={p50:F2} p95={p95:F2} p99={p99:F2} max={max:F2} avgFPS={(1000.0/avg):F1}");}Note(s);SessionState.SetBool("SimulatorAudit.Run",false);SessionState.SetBool("SimulatorAudit.RealTime",false);EditorApplication.delayCall+=()=>{if(Application.isPlaying)EditorApplication.isPlaying=false;};}
 static void Tick(){if(!Application.isPlaying||!SessionState.GetBool("SimulatorAudit.Run",false)||started<=0)return;try{
 if(Time.frameCount!=lastSampledFrame){lastSampledFrame=Time.frameCount;float ms=Time.unscaledDeltaTime*1000f;if(ms>0.1f&&ms<2000f)frameTimesMs.Add(ms);}
 double now=EditorApplication.timeSinceStartup;if(now-started>600){Finish("FAIL overall timeout");return;}
 var scene=SceneManager.GetActiveScene().path;
 bool mealOnly=SessionState.GetBool("SimulatorAudit.MealOnly",false);
 var role = (Gender)SessionState.GetInt("SimulatorAudit.Role",0);
 if (scene.EndsWith("OpeningCourtyardPreview.unity"))
 {
     if (!chosen && DriveCourtyard(role, ref changed))
     {
         chosen = true;
         Note("Courtyard calibrated and selected " + role + "; standing height=" + RitualBodyCalibration.StandingHeight.ToString("F2"));
     }
     if (now - started > 35) Finish("FAIL courtyard did not load the selected role; calibrated=" + RitualBodyCalibration.Calibrated);
     return;
 }
 if(!scene.EndsWith("OpeningRitualPreview.unity")){Finish("FAIL unexpected destination: "+scene);return;}
 var p=UnityEngine.Object.FindFirstObjectByType<PlayerController>();var arrival=UnityEngine.Object.FindFirstObjectByType<RitualArrivalPlacement>();if(!p||!arrival)return;
 if (!arrival.Ready)
 {
     if (arrival.Failure != null) { Finish("FAIL arrival: " + arrival.Failure); return; }
     string arrivalStage = "Arrival/" + arrival.Stage;
     if (arrivalStage != previous) { Note(arrivalStage); previous = arrivalStage; changed = now; }
     if (now - changed > 40) { Finish("FAIL no progress: " + arrivalStage); return; }
     DriveArrival(p, arrival, role);
     return;
 }
 var hmd=InputSystem.devices.OfType<XRSimulatedHMD>().FirstOrDefault();var left=InputSystem.devices.OfType<XRSimulatedController>().FirstOrDefault(c=>c.usages.Contains(UnityEngine.InputSystem.CommonUsages.LeftHand));var right=InputSystem.devices.OfType<XRSimulatedController>().FirstOrDefault(c=>c.usages.Contains(UnityEngine.InputSystem.CommonUsages.RightHand));if(hmd==null||left==null||right==null){Finish("FAIL Simulator devices missing");return;}
 var hands=p.playerAnimator.GetComponent<FemaleHandTrackingPreview>();if(!haveSeat){seatedHead=p.controlledCamera.position;seatedRigPosition=p.playerRigRoot.position;look=p.controlledCamera.rotation;haveSeat=true;Note("Arrival ready; head="+seatedHead+" pose="+p.poseController.CurrentPose);}
 var o=UnityEngine.Object.FindFirstObjectByType<RitualOpeningPreview>();var greet=UnityEngine.Object.FindObjectsByType<RitualGreetingPreview>(FindObjectsSortMode.None).First(x=>x.GetType()==typeof(RitualGreetingPreview));var wash=UnityEngine.Object.FindFirstObjectByType<RitualWashPreview>();var first=o.GetComponents<RitualFirstBowPreview>().First(x=>x.GetType()==typeof(RitualFirstBowPreview));var meal=o.GetComponent<RitualHostMealPreview>();var second=o.GetComponentInChildren<RitualSecondBowPreview>();var drink=o.GetComponent<RitualDrinkPreview>();var conv=o.GetComponent<RitualFinalConversationPreview>();var third=o.GetComponentInChildren<RitualThirdBowPreview>();var farewell=o.GetComponentInChildren<RitualFarewellPreview>();var dep=o.GetComponent<RitualDeparturePreview>();
 foreach(var flow in new MonoBehaviour[]{o,greet,wash,first,meal,second,drink,conv,third,farewell,dep}){var f=flow.GetType().GetProperty("Failure");var error=f==null?null:f.GetValue(flow) as string;if(error!=null){Finish("FAIL "+flow.GetType().Name+": "+error);return;}}
 bool cupOnly=SessionState.GetBool("SimulatorAudit.CupOnly",false);
 if(mealOnly&&!localStarted){
 localStarted=true;
 foreach(var flow in o.GetComponentsInChildren<MonoBehaviour>(true))flow.StopAllCoroutines();o.SetBasinCarried(false);foreach(var host in new[]{o.male,o.female}){RitualLocalFixtureNavigation.Place(host,host==o.male?o.maleSeat.position:o.femaleSeat.position);host.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(RitualArrivalPlacement.SeatPosition(p)-host.position,Vector3.up));foreach(var a in host.GetComponentsInChildren<Animator>(true))foreach(var param in a.parameters)if(param.type==AnimatorControllerParameterType.Bool&&(param.name=="Walk"||param.name=="Sit"||param.name=="SitDown"||param.name=="DunXia"))a.SetBool(param.name,param.name==(host==o.male?"Sit":"SitDown"));}
 typeof(RitualFirstBowPreview).GetMethod("SetStage",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(first,new object[]{"Complete"});
 meal.StartCoroutine("Start");
 Note("Focused meal from seated hosts; actual XR Simulator input");
 }
 if(cupOnly&&!localStarted){localStarted=true;foreach(var flow in o.GetComponentsInChildren<MonoBehaviour>(true))flow.StopAllCoroutines();o.SetBasinCarried(false);foreach(var host in new[]{o.male,o.female}){RitualLocalFixtureNavigation.Place(host,host==o.male?o.maleSeat.position:o.femaleSeat.position);host.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(RitualArrivalPlacement.SeatPosition(p)-host.position,Vector3.up));foreach(var a in host.GetComponentsInChildren<Animator>(true))foreach(var param in a.parameters)if(param.type==AnimatorControllerParameterType.Bool&&(param.name=="Walk"||param.name=="Sit"||param.name=="SitDown"||param.name=="DunXia"))a.SetBool(param.name,param.name==(host==o.male?"Sit":"SitDown"));}if(RitualSession.SelectedGender==Gender.Woman)drink.StartCoroutine(StartFloorCup(p,arrival,drink));else drink.BeginLocalTest();Note("Focused cup fixture; preceding ceremony skipped, actual input gates retained");}
 string stage=o.Stage;RitualGreetingPreview active=null;
 if(o.Stage=="GreetingReady"){
 if(greet.Stage!="Complete"){stage="Greeting/"+greet.Stage;active=greet;}
 else if(wash.Stage!="Complete")stage="Wash/"+wash.Stage;
 else if(first.Stage!="Complete")stage="Ritual1/"+first.Stage;
 else if(meal.Stage!="Complete")stage="Meal/"+meal.Stage;
 else if(second.Stage!="Complete")stage="Ritual2/"+second.Stage;
 else if(drink.Stage!="Complete")stage="Drink/"+drink.Stage;
 else if(conv.Stage!="Complete")stage="Conversation3/"+conv.Stage;
 else if(third.Stage!="Complete")stage="Ritual3/"+third.Stage;
 else if(farewell.Stage!="Complete"){stage="Farewell/"+farewell.Stage;active=farewell;}
 else stage="Departure/"+dep.Stage;
 }
 bool useLeft=SessionState.GetBool("SimulatorAudit.LeftMeal",false);
 if(o.Space && o.Space.Eating && o.Space.Eating.Busy && (meal.response.Waiting || meal.response.PreparingMicrophone))
 { Finish("FAIL microphone open during crunch"); return; }
 if(meal.Stage=="Complete")
 {
     int expected=role==Gender.Woman?3:2;
     if(meal.NutCount!=expected || meal.CrunchCount!=expected || meal.PlayerResponses!=1 ||
        meal.UsedLeftHand!=useLeft || !o.Space.Props.BowlDocked || meal.FoodHeld)
     { Finish($"FAIL {role} nuts={meal.NutCount} crunch={meal.CrunchCount} left={meal.UsedLeftHand} responses={meal.PlayerResponses} docked={o.Space.Props.BowlDocked}"); return; }
 }
 if(mealOnly){stage="Meal/"+meal.Stage;active=null;
 if(meal.Stage=="Complete"){Finish($"PASS {role} meal; nuts={meal.NutCount} crunch={meal.CrunchCount} method={meal.response.Method} left={meal.UsedLeftHand}");return;}}
 bool chairOnly=SessionState.GetBool("SimulatorAudit.ChairOnly",false);
 if(chairOnly && greet.Stage=="AwaitStanding" && previous!="Greeting/AwaitStanding"){
 initialChair=o.playerChair.transform.position;observedInvitation=true;
 if(p.poseController.CurrentPose!=PlayerPoseController.PlayerPose.Sit || !o.playerChair.activeInHierarchy){Finish("FAIL initial seat");return;}
 Note("Chair seated; initial eye error="+arrival.EyeError);
 }
 if(chairOnly && greet.Stage=="Complete"){
 float shift=Vector3.Distance(initialChair,o.playerChair.transform.position);
 var eye=RitualArrivalPlacement.Eye(p.playerAnimator,arrival.Anchor.forward);
 var error=p.controlledCamera.position-eye;
 Note("chair shift="+shift+" final pose="+p.poseController.CurrentPose+" eye delta="+error);
 Finish(observedInvitation && greet.ChairMoved && shift>.4f && p.poseController.CurrentPose==PlayerPoseController.PlayerPose.Crouch && error.magnitude<.16f?"PASS female chair greeting":"FAIL chair or eyes");return;}
 if(cupOnly){stage="Drink/"+drink.Stage;active=null;}
 bool combined=SessionState.GetBool("SimulatorAudit.ThroughDrink",false);
 if(combined && stage!=previous){
 if(stage=="Meal/AwaitFoodReceive"){waitingTray=meal.FoodCenter;trayDrift=0;}
 if(stage=="Drink/AwaitCupReceive"){cupFrame=-1;cupJump=0;}
 if(previous=="Drink/AwaitCupReceive" || previous=="Meal/AwaitFoodReceive")Note(previous+" waited "+(now-changed).ToString("F2")+"s");
 if(stage=="Meal/AwaitFoodReceive" || stage=="Drink/AwaitCupReceive")Note("Seated eye error "+Vector3.Distance(p.controlledCamera.position,RitualArrivalPlacement.Eye(p.playerAnimator,arrival.Anchor.forward)).ToString("F3")+"m");
 }
 if(combined && (meal.Stage=="AwaitFoodReceive" || meal.Stage=="AwaitPieceAtMouth" || meal.Stage=="AwaitPlayerResponse"))trayDrift=Mathf.Max(trayDrift,Vector3.Distance(waitingTray,meal.FoodCenter));
 if(combined && drink.CupHeld && drink.Stage!="ReturnCup" && (drink.Stage.StartsWith("AwaitCup")||drink.Stage.StartsWith("Player")) && cupFrame!=Time.frameCount){
 if(cupFrame==Time.frameCount-1)cupJump=Mathf.Max(cupJump,Vector3.Distance(lastCup,drink.CupCenter));
 lastCup=drink.CupCenter;cupFrame=Time.frameCount;}
 if(combined && drink.Stage=="Complete"){Note("meal="+meal.PlayerResponses+" drink="+drink.DrinkingCount+" returns="+drink.CompletionCount+" trayDrift="+trayDrift+" maxCupFrameStep="+cupJump+"m");Finish(meal.PlayerResponses==1 && drink.DrinkingCount==1 && drink.CompletionCount==1?"PASS through drink":"FAIL duplicate or missing completion");return;}
 bool maleCup=cupOnly && RitualSession.SelectedGender==Gender.Male;
 int cupCase=SessionState.GetInt("SimulatorAudit.CupCase",0);
 if(maleCup && stage!=previous){
 if(stage=="Drink/CollectCup"){offers=withdrawals=0;observedSip=observedWait=observedResponse=observedDrinkNod=observedTrackingGap=observedDrinkSkip=false;maxSipRimError=0;}
 if(stage=="Drink/PlayerOffering")offers++;
 if(stage=="Drink/WithdrawingPlayerCup")withdrawals++;
 if(stage=="Drink/PlayerDrinking")observedSip=true;
 if(stage=="Drink/WaitingToReoffer")observedWait=true;
 if(stage=="Drink/AwaitDrinkResponse")observedResponse=true;
 if(stage=="Drink/HostAcknowledgesDrink")observedDrinkNod=true;
 if(stage=="Drink/PlayerDrinkSkipped")observedDrinkSkip=true;
 }
 if(stage!=previous){washStageStart=Time.time;Note(stage);previous=stage;changed=now;if(stage=="Drink/PlayerHoldingCup")cupReceive=drink.CupCenter;
 if(stage=="Drink/AwaitCupLowered")Note("Sip hold="+drink.SipHold.ToString("F2")+"s");
 if(stage=="Drink/RecoveringCupTracking" && role==Gender.Woman){
     Finish($"FAIL unexpected recovery sip={drink.SipHold:F2} lower={drink.LowerHold:F2} lip error={Vector3.Distance(drink.CupCenter,drink.PlayerSipCenter):F3}m");return;}
 if(stage=="Drink/AwaitCupAtMouth"||stage=="Drink/AwaitCupReceive")Note("Host face distance="+Vector3.Distance(o.femaleVisible.GetBoneTransform(HumanBodyBones.Head).position,p.controlledCamera.position).ToString("F2")+"m");
 if(stage=="Drink/TakingCupBack")Note("Lower hold="+drink.LowerHold.ToString("F2")+"s");}
 double stallLimit = SessionState.GetBool("SimulatorAudit.RealTime", false) ? 75 : 40;
 if(now-changed>stallLimit){string extra="";if(active&&active.Stage=="AwaitShoulders"&&active.Reach){var lw=p.playerAnimator.GetBoneTransform(HumanBodyBones.LeftHand);var rw=p.playerAnimator.GetBoneTransform(HumanBodyBones.RightHand);extra=$" LReady={active.Reach.LeftReady} RReady={active.Reach.RightReady} LTrkDist={Vector3.Distance(hands.LeftTarget.position,active.Reach.leftGoal.position):F3} RTrkDist={Vector3.Distance(hands.RightTarget.position,active.Reach.rightGoal.position):F3} LVisDist={(lw?Vector3.Distance(lw.position,active.Reach.leftGoal.position):-1f):F3} RVisDist={(rw?Vector3.Distance(rw.position,active.Reach.rightGoal.position):-1f):F3}";}Finish("FAIL no stage progress: "+stage+" tracking="+RitualXRInput.IsTracked(XRNode.Head)+"/"+RitualXRInput.IsTracked(XRNode.LeftHand)+"/"+RitualXRInput.IsTracked(XRNode.RightHand)+extra);return;}
 Vector3 head=seatedHead+Vector3.ProjectOnPlane(p.playerRigRoot.position-seatedRigPosition,Vector3.up);if(combined||cupOnly)head.y=p.playerRigRoot.position.y+RitualBodyCalibration.SeatedHeight;bool button=false;Vector3 gaze=Vector3.zero;
 if(o.Stage=="Conversation")gaze=o.GazeTarget.position;
 if(wash.Stage=="Conversation2")gaze=wash.GazeTarget.position;
 if(conv.Stage=="Conversation3")gaze=conv.GazeTarget.position;
 if(active){
 bool gettingUp=active.Stage=="AwaitStanding";
 bool waitSeated=gettingUp && now-changed<2;
 if(gettingUp && waitSeated){button=now-changed>.5 && now-changed<1.2;
 if(chairOnly && Vector3.Distance(initialChair,o.playerChair.transform.position)>.01f){Finish("FAIL premature chair movement");return;}}
 if((gettingUp&&!waitSeated)||(!gettingUp&&active.Stage!="HostApproach"&&active.Stage!="AwaitSitting"&&active.Stage!="HostsReturning"))
 head.y=p.playerRigRoot.position.y+RitualBodyCalibration.StandingHeight;
 else head.y=p.playerRigRoot.position.y+RitualBodyCalibration.SeatedHeight;
 }
 if(chairOnly && greet.Stage=="HostsReturning")head.y=p.playerRigRoot.position.y+RitualBodyCalibration.SeatedHeight;
 if(gaze!=Vector3.zero)look=Quaternion.LookRotation(gaze-head);
 var origin=RitualArrivalPlacement.SeatPosition(p);var fwd=RitualArrivalPlacement.SeatForward(p);var side=RitualArrivalPlacement.SeatRight(p);
 var hips=p.playerAnimator.GetBoneTransform(HumanBodyBones.Hips).position;
 var lap=hips+fwd*.10f+Vector3.up*.03f;
 var restLeft=lap-side*.18f;var restRight=lap+side*.18f;
 Vector3 l=restLeft,r=restRight;bool tracked=true;
 if(active&&active.Stage=="AwaitShoulders"&&active.Reach){l=active.Reach.leftGoal.position;r=active.Reach.rightGoal.position;if(now-changed<1.2)r+=Vector3.down*.5f;else if(now-changed<1.7)tracked=false;}
 // Hold both shoulders through the bow. Returning to the lap here signals withdrawal.
 if(active && active.Stage=="MaleContact" && active.Reach)
 {
     l=active.Reach.leftGoal.position;
     r=active.Reach.rightGoal.position;
     look=Quaternion.LookRotation(fwd);
 }
 Quaternion? controlL=null,controlR=null;
 if(wash.Stage=="PlayerWashing"||wash.Stage=="PlayerDrying")
 {
     bool wet=wash.Stage=="PlayerWashing";
     float elapsed=Time.time-washStageStart;
     var water=o.Space.Props.WashCenter.position;
     var axis=Vector3.ProjectOnPlane(fwd,Vector3.up).normalized;
     Vector3 Palm(bool left)
     {
         float sign=left?-1f:1f;
         var rest=left?restLeft:restRight;
         var goal=(left?wash.LeftGoal:wash.RightGoal).position;
         var over=water+side*(sign*.064f)+Vector3.up*.14f;
         if(wet)
         {
             var lifted=rest+Vector3.up*(over.y-rest.y);
             if(elapsed<.45f)return Vector3.Lerp(rest,lifted,Mathf.SmoothStep(0,1,elapsed/.45f));
             if(elapsed<.95f)return Vector3.Lerp(lifted,over,Mathf.SmoothStep(0,1,(elapsed-.45f)/.5f));
             var stroke=axis*(sign*.035f*Mathf.Sin(7f*elapsed));
             return Vector3.Lerp(over,goal+stroke+Vector3.up*.007f,Mathf.SmoothStep(0,1,(elapsed-.95f)/.45f));
         }
         if(elapsed<.55f)return Vector3.Lerp(water+side*(sign*.064f),over,Mathf.SmoothStep(0,1,elapsed/.55f));
         var clear=over-axis*.23f;
         if(elapsed<1.7f)return Vector3.Lerp(over,clear,Mathf.SmoothStep(0,1,(elapsed-.55f)/.55f));
         return Vector3.Lerp(clear,goal+Vector3.up*(sign*.032f*Mathf.Sin(7f*elapsed)),Mathf.SmoothStep(0,1,(elapsed-1.7f)/.55f));
     }
     if(!washingHands)
     {
         preWashL=hands.leftController.rotation;
         preWashR=hands.rightController.rotation;
         washingHands=true;
     }
     // Angle the fingers down into the water with the wrists above the rim.
     float pitch=wet?1.05f:Mathf.Lerp(1.05f,.1f,Mathf.SmoothStep(0,1,(elapsed-.55f)/.8f));
     var grip=Quaternion.LookRotation(axis-Vector3.up*pitch,Vector3.up);
     Vector3 Wrist(bool left, out Quaternion? controllerRotation)
     {
         var hand=p.playerAnimator.GetBoneTransform(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);
         var offset=left?hands.leftRotationOffset:hands.rightRotationOffset;
         var bone=left?hands.LeftGripToBone:hands.RightGripToBone;
         var rotation=Quaternion.Slerp(left?preWashL:preWashR,grip*Quaternion.Inverse(Quaternion.Euler(offset)),
             wet?Mathf.SmoothStep(0,1,elapsed/.8f):1f);
         controllerRotation=rotation;
         var localPalm=Quaternion.Inverse(hand.rotation)*(RitualPropGrip.Center(p.playerAnimator,left)-hand.position);
         return Palm(left)-rotation*Quaternion.Euler(offset)*bone*localPalm;
     }
     l=Wrist(true,out controlL);
     r=Wrist(false,out controlR);
     var focus=wet?water:Vector3.Lerp(water,wash.WipePoint,Mathf.SmoothStep(0,1,(elapsed-.7f)/1.1f));
     look=Quaternion.LookRotation(focus-head);
 }
 else if(washingHands)
 {
     controlL=preWashL;
     controlR=preWashR;
     washingHands=false;
 }
 bool pinch=meal.Stage=="AwaitFoodReceive" && now-changed>=1.5;
 if(meal.Stage=="AwaitFoodReceive"||meal.Stage=="AwaitPieceAtMouth"){
 var target=meal.Stage=="AwaitFoodReceive"?meal.FoodCenter:meal.ParticipantMouthTarget;
 if(now-changed>=1.5){if(useLeft)l=target;else r=target;}
 }
 if(role==Gender.Woman && meal.Stage=="AwaitPlayerResponse"&&now-changed>1&&now-changed<2)look=Quaternion.LookRotation(gaze==Vector3.zero?fwd:gaze-head)*Quaternion.Euler(22,0,0);
 else if(meal.Stage=="AwaitPlayerResponse")look=Quaternion.LookRotation(fwd);
 if(meal.Stage=="AwaitPlayerResponse")button=now-changed>1&&((int)((now-changed)*2)%2==0);
 if (role == Gender.Woman)
 {
     switch (drink.Stage)
     {
         case "AwaitCupReceive":
         case "PlayerHoldingCup":
             r = RightWristForCup(p, hands, drink, drink.CupCenter);
             break;
         case "AwaitCupAtMouth":
             r = RightWristForCup(p, hands, drink, now - changed < 1
                 ? cupReceive : drink.PlayerSipCenter);
             break;
         case "AwaitCupLowered":
             var sip = drink.PlayerSipCenter;
             var lowered = sip - Vector3.up * .26f + fwd * .17f;
             var blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)(now - changed - 1)));
             r = RightWristForCup(p, hands, drink, Vector3.Lerp(sip, lowered, blend));
             break;
         case "AwaitCupReturnPose":
         case "TakingCupBack":
             r = RightWristForCup(p, hands, drink, drink.CupReturnTarget);
             break;
     }
 }
 // In the full ceremony, too, offer the cup before reaching for it.
 // A wrist already inside the grip volume cannot register an approach.
 if(role==Gender.Woman && drink.Stage=="AwaitCupReceive" && now-changed<2.5)r=restRight;
 bool headTracked=true;
 if(maleCup){
 bool retreat=(cupCase==1||cupCase==2) && offers==1 && (((drink.Stage=="PlayerOffering"&&now-changed>.15)||drink.Stage=="PlayerDrinking")||drink.Stage=="WithdrawingPlayerCup"||(drink.Stage=="WaitingToReoffer"&&(cupCase==2||now-changed<1.2)));
 if(retreat)head-=fwd*.30f;
 if(drink.Stage=="PlayerDrinking"){
 if(cupCase==3 && now-changed>.30 && now-changed<.62){headTracked=false;observedTrackingGap=true;}
 head+=side*(.04f*Mathf.Sin((float)(now-changed)*2));
 look=Quaternion.AngleAxis(12f*Mathf.Sin((float)(now-changed)*2),Vector3.up)*Quaternion.LookRotation(fwd);
 maxSipRimError=Mathf.Max(maxSipRimError,drink.RimError);}
 if(drink.Stage=="AwaitDrinkResponse")
 {
     var hostHead=o.femaleVisible.GetBoneTransform(HumanBodyBones.Head);
     look=cupCase==0||cupCase==3 ? Quaternion.LookRotation(hostHead.position-head) : Quaternion.LookRotation(-fwd);
     if(drink.response.Waiting || drink.response.HintVisible){Finish("FAIL drinking acknowledgement opened a response prompt");return;}
 }
 if(drink.Stage=="Complete"){
 bool expected=cupCase!=2;
 bool ok=offers==(cupCase==1?2:1)&&withdrawals==offers&&drink.CompletionCount==1&&drink.DrinkingCount==(expected?1:0)&&observedSip==expected&&observedWait==(cupCase==1||cupCase==2)&&observedResponse==expected
     &&observedDrinkNod==(cupCase==0||cupCase==3)&&observedTrackingGap==(cupCase==3)
     &&observedDrinkSkip==!expected&&drink.PlayerSkippedDrink==!expected;
 Finish((ok?"PASS":"FAIL")+" male cup case="+cupCase+" offers="+offers+" withdrawals="+withdrawals+" drinks="+drink.DrinkingCount+" complete="+drink.CompletionCount+" hostNod="+observedDrinkNod+" trackingGap="+observedTrackingGap+" skipped="+drink.PlayerSkippedDrink+" maxSipRimError="+maxSipRimError);return;}
 }
 FeedHead(hmd,p.controlledCamera.parent.InverseTransformPoint(head),Quaternion.Inverse(p.controlledCamera.parent.rotation)*look,headTracked);
 Feed(left,hands.leftController,l,hands.leftPositionOffset,tracked,button || (pinch && useLeft),controlL);
 // The seated male guest accepts with a rising edge on A. Leave the focused
 // withdrawal/reoffer cases to their own input sequence.
 bool acceptCup=!cupOnly && role==Gender.Male && stage=="Drink/PlayerOffering"
     && now-changed>.7 && now-changed<1.3;
 Feed(right,hands.rightController,r,hands.rightPositionOffset,tracked,button || acceptCup || (pinch && !useLeft),controlR);
 if(cupOnly&&drink.Stage=="Complete"){Note("Cup check: drinks="+drink.DrinkingCount+" count="+drink.CompletionCount+" handError="+drink.HostHandError+" rimError="+drink.RimError);Finish("PASS actual Simulator cup input");return;}
 if (dep.Stage == "ExperienceComplete")
 {
     bool passed = first.BowCount == 3 && second.BowCount == 3 && third.BowCount == 3
         && greet.CompletionCount == 1 && farewell.CompletionCount == 1
         && (role == Gender.Male ? wash.PlayerWashed : wash.PlayerSkipped)
         && meal.PlayerResponses == 1
         && drink.DrinkingCount == 1 && drink.CompletionCount == 1
         && o.Space.Props.Packed && !o.Space.Props.tray.gameObject.activeInHierarchy
         && dep.MaleExited && dep.FemaleExited && dep.MaleExitTime < dep.FemaleExitTime && dep.CompletionCount == 1;
     Note("Ending checks: bows=" + first.BowCount + "/" + second.BowCount + "/" + third.BowCount
         + " wash=" + wash.PlayerWashed + " skip=" + wash.PlayerSkipped + " meal=" + meal.PlayerResponses
         + " cup=" + drink.DrinkingCount + " exits=" + dep.MaleExited + "/" + dep.FemaleExited);
     Finish(passed ? "PASS staged guide to departure (travel and UI ray excluded)" : "FAIL ending reached with missing interaction");
 }
 }catch(Exception e){Finish("FAIL input runner exception: "+e);}}
 internal static bool DriveCourtyard(Gender role, ref double lastAdvance)
 {
     var lobby = UnityEngine.Object.FindFirstObjectByType<LobbyOrientation>();
     var panel = UnityEngine.Object.FindFirstObjectByType<LobbyRolePanelProximity>();
     var hmd = InputSystem.devices.OfType<XRSimulatedHMD>().FirstOrDefault();
     if (!lobby || !panel || hmd == null) return false;
     var camera = lobby.viewer.transform;
     if (!lobby.guide || !lobby.rig || !camera.parent) return false;
     double now = EditorApplication.timeSinceStartup;
     if (!lobby.IsComplete)
     {
         FeedHead(hmd, camera.parent.InverseTransformPoint(lobby.rig.position + Vector3.up * 1.7f),
                  Quaternion.Inverse(camera.parent.rotation) * lobby.rig.rotation);
         if (!lobby.Started || now - lastAdvance < 1.2) return false;
         if (lobby.CanChoose)
         {
             var buttons = panel.GetComponentInChildren<SelectPanel>(true);
             if (!buttons) return false;
             var button = role == Gender.Male ? buttons.MaleBtn : buttons.WomanBtn;
             if (!button || !button.interactable || !button.gameObject.activeInHierarchy) return false;
             button.onClick.Invoke();
         }
         else lobby.Advance();
         lastAdvance = now;
         return false;
     }
     if (!RitualBodyCalibration.Calibrated || panel.IsVisible ||
         !RitualSession.HasSelection || RitualSession.SelectedGender != role) return false;

     // Segment smoke test only. Travel, collision, real hand reach and UI rays remain separate checks.
     var mirror = UnityEngine.Object.FindFirstObjectByType<LobbyPlanarMirror>();
     if (!mirror || !mirror.mirrorSurface || !lobby.rightPalm) return false;
     var stand = mirror.Center + mirror.Front * .45f;
     stand.y = lobby.guide.position.y;
     if (Vector3.Distance(lobby.rig.position, stand) > 2f)
     {
         lobby.rig.position = stand;
         Note("Staged mirror test after spawn selection and calibration. Travel and UI rays not tested.");
     }
     var eye = stand + Vector3.up * 1.7f;
     var flow = lobby.Flow;
     bool invite = flow.Stage == LobbyMirrorFlow.Step.Observe && flow.Age > 2.5f;
     var focus = invite ? lobby.guide.position + Vector3.up * 1.55f : mirror.Center + Vector3.up * .32f;
     FeedHead(hmd, camera.parent.InverseTransformPoint(eye),
              Quaternion.Inverse(camera.parent.rotation) * Quaternion.LookRotation(focus - eye));
     var right = InputSystem.devices.OfType<XRSimulatedController>()
         .FirstOrDefault(c => c.usages.Contains(UnityEngine.InputSystem.CommonUsages.RightHand));
     if (right == null) return false;
     bool touch = flow.Stage == LobbyMirrorFlow.Step.AwaitTouch && flow.Age >= .5f;
     // Palm anchors are children of animated hand bones. Feed the tracked controller in rig space.
     var social = UnityEngine.Object.FindFirstObjectByType<LobbySocialCoordinator>();
     if (!social || !social.rightController) return false;
     var controller = social.rightController;
     var target = mirror.Center + mirror.Side * .18f + Vector3.up * .31f + mirror.Front * (touch ? .025f : .28f);
     var correction = Vector3.ClampMagnitude(target - lobby.rightPalm.position, .045f);
     if (Vector3.Distance(controller.position, eye) > 1.1f)
         correction = Vector3.ClampMagnitude(target - controller.position, .15f);
     Feed(right, controller, controller.position + correction, Vector3.zero, true, false);
     if (flow.CanConfirm) lobby.Advance();
     return flow.Stage == LobbyMirrorFlow.Step.Loading;
 }

 internal static void DriveArrival(PlayerController player, RitualArrivalPlacement arrival, Gender role)
 {
     var hmd = InputSystem.devices.OfType<XRSimulatedHMD>().FirstOrDefault();
     if (hmd == null) return;
     bool sitting = arrival.Stage == "AwaitInitialSitting";
     float height = sitting ? (role == Gender.Male ? 1.12f : 1.05f) : 1.7f;
     DriveHeight(player, height);
     bool ready = sitting ? arrival.SittingProgress >= 1f
         : arrival.Stage == "AwaitStandingCalibration" && arrival.CalibrationProgress >= 1f;
     if (!ready) return;
     var button = arrival.GetComponentsInChildren<UnityEngine.UI.Button>()
         .FirstOrDefault(x => x.name == "Continue" && x.isActiveAndEnabled && x.interactable);
     if (button) button.onClick.Invoke();
 }

 internal static void DriveHeight(PlayerController player, float height)
 {
     var hmd = InputSystem.devices.OfType<XRSimulatedHMD>().FirstOrDefault();
     if (hmd == null) return;
     var camera = player.controlledCamera;
     var target = camera.position;
     target.y = player.playerRigRoot.position.y + height;
     FeedHead(hmd, camera.parent.InverseTransformPoint(target), camera.localRotation);
 }

 static Vector3 RightWristForCup(PlayerController player, FemaleHandTrackingPreview hands, RitualDrinkPreview drink, Vector3 desiredCenter)
 {
     var wrist = hands.RightTarget;
     return drink.CupPalmTarget(desiredCenter,false)
         - RitualPropGrip.TrackedPalmOffset(player.playerAnimator,false,wrist);
 }

 static System.Collections.IEnumerator StartFloorCup(PlayerController p,RitualArrivalPlacement arrival,RitualDrinkPreview drink){
 // The greeting has already removed this chair by the time the guest drinks.
 var opening=arrival.GetComponent<RitualOpeningPreview>();
 opening.playerChair.transform.position-=RitualArrivalPlacement.SeatRight(p)*.8f;
 p.poseController.ApplyPose(PlayerPoseController.PlayerPose.Crouch);
 yield return new WaitForSeconds(1.2f);
 arrival.RestoreBodyAnchor();
 yield return arrival.AlignSeatedView();
 drink.BeginLocalTest();
 }
 static void FeedHead(XRSimulatedHMD hmd,Vector3 position,Quaternion rotation,bool tracked=true){var state=new XRSimulatedHMDState();state.Reset();state.isTracked=tracked;state.trackingState=tracked?3:0;state.centerEyePosition=state.devicePosition=position;state.centerEyeRotation=state.deviceRotation=rotation;InputState.Change(hmd,state);var sim=UnityEngine.Object.FindFirstObjectByType<XRDeviceSimulator>();if(sim){var f=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;sim.GetType().GetField("m_HMDState",f).SetValue(sim,state);sim.GetType().GetField("m_HMDIsTracked",f).SetValue(sim,tracked);}}
 static void Feed(XRSimulatedController device,Transform controller,Vector3 wrist,Vector3 offset,bool tracked,bool button,Quaternion? orientation=null){var s=new XRSimulatedControllerState();s.Reset();s.isTracked=tracked;s.trackingState=tracked?3:0;s.devicePosition=controller.parent.InverseTransformPoint(wrist-(orientation.HasValue?orientation.Value*Vector3.Scale(controller.lossyScale,offset):controller.TransformVector(offset)));s.deviceRotation=Quaternion.Inverse(controller.parent.rotation)*(orientation??controller.rotation);s=s.WithButton(ControllerButton.PrimaryButton,button);InputState.Change(device,s);var sim=UnityEngine.Object.FindFirstObjectByType<XRDeviceSimulator>();if(sim){var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;sim.GetType().GetField("m_PrimaryButtonInput",flags).SetValue(sim,button);var field=device.usages.Contains(UnityEngine.InputSystem.CommonUsages.LeftHand)?"m_LeftControllerState":"m_RightControllerState";sim.GetType().GetField(field,flags).SetValue(sim,s);}}
}
