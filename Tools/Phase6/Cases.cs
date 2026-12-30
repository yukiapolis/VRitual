using System;
using System.Reflection;
using UnityEngine;
using static RitualXRInput;
using M=UnityEngine.Microphone;
class Cases {
 static int count;
 static readonly BindingFlags f=BindingFlags.Instance|BindingFlags.NonPublic;
 static readonly MethodInfo step=typeof(RitualMealResponse).GetMethod("Update",f);
 static void Check(bool ok,string s){if(!ok) throw new Exception(s);Console.WriteLine("PASS "+s); count++;}
 static RitualMealResponse Gate(bool on=false) {
  var g=new RitualMealResponse();
  typeof(RitualMealResponse).GetMethod("Awake",f).Invoke(g,null);
  if(on) g.SetMicrophoneConsent(true);
  g.Begin().MoveNext();
  return g;
 }
 static void Tick(RitualMealResponse g,int n=1,float rms=0,bool moving=true) {
  for(int i=0;i<n;i++) {
   Time.realtimeSinceStartup+=.02f;
   M.rms=rms;
   if(M.running && moving) M.cursor=(M.cursor+960)%96000;
   step.Invoke(g,null);
  }
 }
 static void Main(){
  var g=Gate();
  down[1]=true;Tick(g,730);
  Check(!g.Accepted && !g.HintVisible && M.calls==0 && !g.MicrophoneConsented,"default no device query, held and pre-15s silent");
  Tick(g,40); Check(g.HintVisible,"15s safety cue");
  down[1]=false;Tick(g);tracked[1]=false;Tick(g);down[1]=true;tracked[1]=true;Tick(g,5);
  Check(!g.Accepted,"held across loss");
  down[1]=false;Tick(g);down[1]=true;Tick(g,3);
  Check(g.Accepted && g.Method=="Button" && g.AcceptedCount==1 && !g.HintVisible,"one right response");
  down[1]=false;g=Gate();Tick(g);
  tracked[2]=false;Tick(g);tracked[2]=true;down[0]=true;Tick(g,3);Check(!g.Accepted,"lost head requires release");
  down[0]=false;Tick(g);down[0]=true;Tick(g);
  Check(g.Accepted && g.Method=="Button","fresh left response");
  down[0]=false;Application.approved=false;g=Gate(true);Tick(g);
  Check(M.calls==0&&!M.running&&g.MicrophoneStatus=="Permission denied" &&g.ButtonFallbackAvailable,"denied");
  Application.approved=true;M.noDevice=true;g=Gate(true);Tick(g);
  Check(!M.running&&g.MicrophoneStatus=="No device" &&g.ButtonFallbackAvailable,"no device");
  M.noDevice=false;g=Gate(true);Tick(g,150,0,false);
  Check(!M.running&&!g.Accepted&&g.MicrophoneStatus=="Capture stalled"&&g.ButtonFallbackAvailable,"device never starts");
  g=Gate(true);Tick(g,45);Check(g.MicrophoneReady&&M.running,"silent calibration with advancing samples");
  Tick(g,7,.1f);Tick(g,20);Check(!g.Accepted&&g.Held==0,"short impulse");
  Tick(g,22,.02f);Check(!g.Accepted,"440ms rejected");
  Tick(g,1,.02f);Check(g.Accepted&&g.Method=="Microphone"&&!M.running&&RitualSession.MealMicrophone==null,"460ms accepted and stopped");
  g=Gate(true);Tick(g,120,.02f);Check(!g.Accepted&&g.Threshold>.04f,"steady noise at calibration");
  Tick(g,1);Tick(g,35,.02f);Check(!g.Accepted,"one empty audio block should not reset room noise"); Tick(g,15);Tick(g,25,.03f);Check(g.Accepted && !M.running,"quiet then new activity");
  g=Gate(true);Tick(g,60);Tick(g,16,.03f);M.fail=true;Tick(g);M.fail=false;
  Check(!g.Accepted&&!M.running&&g.MicrophoneStatus=="Disconnected"&&g.ButtonFallbackAvailable,"removed device");
  g=Gate(true);Tick(g,60);g.SetMicrophoneConsent(false);Tick(g,30,.1f);
  Check(!g.Accepted&&!M.running&&g.ButtonFallbackAvailable,"revoked");
  g=Gate(true);Tick(g,60);Tick(g,15,.1f);RitualWatchAgain.SuppressInput=true;Tick(g,22,.1f);
  RitualWatchAgain.SuppressInput=false;Tick(g,14,.1f);Check(!g.Accepted,"replay or tracking gap interrupts sound");
  g.Cancel();Check(!M.running&&!g.Waiting&&M.end==M.start,"no active stream");
  var p=new RitualPropSet();var nut=new RitualNutInteraction(p);var h=new FemaleHandTrackingPreview();
  nut.Present();down[1]=true;Check(!nut.TryTake(h,false,p.transform),"held through invitation");
  down[1]=false;nut.TryTake(h,false,p.transform);down[1]=true;h.RightTarget.position=new Vector3{x=.3f};
  Check(!nut.TryTake(h,false,p.transform),"press far from bowl");
  h.RightTarget.position=new Vector3{x=0};Check(!nut.TryTake(h,false,p.transform),"held through reach");
  down[1]=false;nut.TryTake(h,false,p.transform);tracked[1]=false;nut.TryTake(h,false,p.transform);
  down[1]=true;tracked[1]=true;Check(!nut.TryTake(h,false,p.transform),"held after tracking gap");
  down[1]=false;nut.TryTake(h,false,p.transform);down[1]=true;
  Check(nut.TryTake(h,false,p.transform)&&nut.Held&&!nut.Left,"tracked right edge");
  nut.Present();Check(!nut.Held&&nut.Consumed==0,"reoffer without consumption");
  down[0]=false;nut.TryTake(h,true,p.transform);down[0]=true;
  Check(nut.TryTake(h,true,p.transform)&&nut.Held&&nut.Left,"tracked left edge");
  nut.Consume();nut.Consume();Check(nut.Consumed==1&&!nut.Held,"no duplicate");
  Console.WriteLine("PASS "+count+" offline replay checks; stubbed hardware, no device access.");
 }
}
