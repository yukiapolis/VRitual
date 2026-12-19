using UnityEditor;using UnityEngine;using System;using System.IO;
[InitializeOnLoad] public static class RitualMealGateChecks{
static RitualMealResponse gate;static int phase;static double since;const string Report="/private/tmp/meal-gate-check.txt";
static RitualMealGateChecks(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=Changed;}
[MenuItem("Tools/VRitual/Food/Check Response Gate Only")]static void Run(){if(Application.isPlaying)throw new Exception("Stop first");foreach(var k in new[]{"HostMmm.Auto","FirstRitual.Auto","Wash.Auto","Greeting.Auto","Opening.Auto"})SessionState.SetBool(k,false);SessionState.SetBool("Meal.GateChecks",true);phase=0;EditorApplication.isPlaying=true;}
static void Changed(PlayModeStateChange s){if(s==PlayModeStateChange.EnteredPlayMode)phase=0;if(s==PlayModeStateChange.EnteredEditMode)SessionState.SetBool("Meal.GateChecks",false);}
static void Assert(bool ok,string text){if(!ok)throw new Exception(text);File.AppendAllText(Report,"PASS "+text+"\n");}
static void Next(){phase++;since=EditorApplication.timeSinceStartup;}
static void Begin(){var e=gate.Begin(useMealGuidance:true);if(e.MoveNext())throw new Exception("Synthetic/disabled microphone unexpectedly yielded");}
static void End(string text){File.AppendAllText(Report,text+"\n");SessionState.SetBool("Meal.GateChecks",false);EditorApplication.isPlaying=false;}
static void Tick(){if(!Application.isPlaying||!SessionState.GetBool("Meal.GateChecks",false))return;try{float t=(float)(EditorApplication.timeSinceStartup-since),dt=Time.unscaledDeltaTime;
if(phase==0){File.WriteAllText(Report,"Focused runtime-component check; simulated levels, no live microphone.\n");gate=new GameObject("ResponseGateOnlyCheck").AddComponent<RitualMealResponse>();gate.editorSyntheticInput=true;gate.EvaluateLevel(.1f,.06f);gate.SubmitButton();Assert(!gate.Accepted&&gate.AcceptedCount==0,"outside window cannot accept");Begin();Next();}
else if(phase==1&&t>1)Next();
else if(phase==2){gate.EvaluateLevel(.1f,dt);if(t>.08f)Next();}
else if(phase==3){gate.EvaluateLevel(0,dt);if(t>.3f){Assert(!gate.Accepted,"short noise blocked");Next();}}
else if(phase==4){gate.EvaluateLevel(.02f,dt);if(t>.7f){Assert(gate.Accepted&&gate.AcceptedCount==1,"quieter sustained voice accepted");gate.SubmitButton();gate.EvaluateLevel(.1f,.06f);Assert(gate.AcceptedCount==1,"duplicate ignored");Begin();Next();}}
else if(phase==5){gate.EvaluateLevel(.015f,dt);if(t>1.9f){Assert(!gate.Accepted&&gate.Threshold>.04f,"steady calibrated noise rejected");Next();}}
else if(phase==6){gate.EvaluateLevel(0,dt);if(t>.3f)Next();}
else if(phase==7){gate.EvaluateLevel(.02f,dt);if(t>.7f){Assert(gate.Accepted&&gate.AcceptedCount==2,"new voice accepted after quiet interval");gate.editorSyntheticInput=false;gate.microphoneEnabled=false;Begin();Next();}}
else if(phase==8&&t>gate.hintDelay+.3f){Assert(!gate.Accepted&&gate.HintVisible,"unavailable microphone displays fallback and waits");gate.SubmitButton();Assert(gate.Accepted&&gate.Method=="Button fallback"&&gate.AcceptedCount==3,"button fallback accepted");gate.Cancel();Assert(!gate.Waiting,"cancel closes window");End("PASS all response gate checks");}
}catch(Exception e){End("FAIL "+e);}}
}
