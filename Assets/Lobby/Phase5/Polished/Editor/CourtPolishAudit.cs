using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Profiling;
using Unity.Profiling;
using Object=UnityEngine.Object;

// Editor-only observer. Bench runs use independent camera poses, never a gameplay/acceptance input.
[InitializeOnLoad]
public static class CourtPolishAudit
{
    const string Key="CourtPolishAudit.Output";
    const string Scene="Assets/Scenes/Diagnostics/OpeningCourtyardPreview.unity";
    static string path;
    static LobbyOrientation lobby;
    static LobbyPlanarMirror mirror;
    static LobbyGuideBehavior guide;
    static int frame,lastFrame,view;
    static bool bench, rendering;
    static HashSet<string> saved=new HashSet<string>();
    static Dictionary<int,string> voices=new Dictionary<int,string>();
    static Camera cam;
    static Vector3 oldPos;
    static Quaternion oldRot;
    static ProfilerRecorder main;
    static readonly FrameTiming[] timing=new FrameTiming[1];
    static readonly string[] views={"Spawn","Mirror","Return"};
    static CourtPolishAudit(){
        EditorApplication.playModeStateChanged+=State;
    }
    static void State(PlayModeStateChange state){
        if(state==PlayModeStateChange.EnteredPlayMode){
            path=SessionState.GetString(Key,""); if(path=="")return;
            SessionState.EraseString(Key);
            Directory.CreateDirectory(path);saved.Clear();voices.Clear();
            bench=path.EndsWith("Bench");frame=view=0;lastFrame=-1;
            Application.logMessageReceived+=Log;
            EditorApplication.update+=Tick;
            if(!bench)RenderPipelineManager.endCameraRendering+=RecordLayout;
            if(bench){
                main=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Main Thread",1);
                File.WriteAllText(path+"/frames.csv","view,triangles,draw,batches,passes,deltaMs,mainMs,cpuMs,gpuMs,textureBytes,instanced,screen\n");
                RenderPipelineManager.beginCameraRendering+=Before; RenderPipelineManager.endCameraRendering+=After;
            }
        }
        if(state==PlayModeStateChange.ExitingPlayMode){
            EditorApplication.update-=Tick;
            RenderPipelineManager.endCameraRendering-=RecordLayout;
            RenderPipelineManager.beginCameraRendering-=Before; RenderPipelineManager.endCameraRendering-=After;Application.logMessageReceived-=Log;
            if(main.Valid)main.Dispose(); path="";
        }
    }
    public static void Run(string label,int mode){
        if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path!=Scene || SceneManager.GetActiveScene().isDirty)throw new Exception("Clean courtyard in edit mode required");
        string folder="Captures/Phase5/Polish/"+label+(mode==0?"Bench":"");
        Directory.CreateDirectory(folder);
        File.WriteAllText(folder+"/audit.txt",Application.unityVersion+" "+SystemInfo.graphicsDeviceName+" "+SystemInfo.graphicsDeviceType+"\n");
        SessionState.SetString(Key,folder);
        if(mode==0){RitualPlayModeEntry.UseInteractive();EditorApplication.isPlaying=true;}
        if(mode==1)Phase5CourtyardAcceptance.RunEdgeCases();
        if(mode==2)Phase5CourtyardAcceptance.RunBoy1x();
        if(mode==3)Phase5CourtyardAcceptance.RunGirl1x();
    }
    static void Note(string s){if(!string.IsNullOrEmpty(path)) File.AppendAllText(path+"/audit.txt",Time.time.ToString("F3")+" "+s+"\n");}
    static void Log(string msg,string trace,LogType t){if(t!=LogType.Log || msg.Contains("CourtyardAudio")||msg.Contains("Polish") || msg.Contains("Phase5Accept"))Note(t+" "+msg);}
    static void RecordLayout(ScriptableRenderContext _, Camera c){
        if(!cam || c!=cam || rendering || !lobby || !lobby.CanChoose || !lobby.rolePanel)return;
        if(!saved.Add(Time.time<.12f?"SpawnPose":"TrackedPose"))return;
        var panel=lobby.rolePanel.GetComponentInChildren<SelectPanel>(true);
        var corners=new Vector3[4];
        ((RectTransform)panel.transform).GetWorldCorners(corners);
        var lo=c.WorldToViewportPoint(corners[0]); var hi=c.WorldToViewportPoint(corners[2]);
        Note($"Role render eye={c.transform.position:F3} target={panel.transform.position:F3} viewport={lo:F3} to {hi:F3}");
    }
    static void Before(ScriptableRenderContext _, Camera c){
        if(!cam || c!=cam || rendering || !mirror || view>=3 || mirror.Front.sqrMagnitude<.5f)return;
        oldPos=c.transform.position;oldRot=c.transform.rotation;
        var center=mirror.Center;
        Vector3 p=view==0?new Vector3(20,1.7f,0):center+mirror.Front*(view==1?1.45f:2.4f);
        p.y=1.7f;
        Vector3 target=view==0?new Vector3(0,1.65f,0):view==1?center+Vector3.up*.29f:new Vector3(14,2.4f,0);
        c.transform.SetPositionAndRotation(p,Quaternion.LookRotation(target-p));
    }
    static void After(ScriptableRenderContext _, Camera c){
        if(!cam || c!=cam || rendering || !mirror || view>=3 || mirror.Front.sqrMagnitude<.5f)return;
        c.transform.SetPositionAndRotation(oldPos,oldRot);
    }
    static void Tick(){
        if(!Application.isPlaying||lastFrame==Time.frameCount||SceneManager.GetActiveScene().path!=Scene)return;
        lastFrame=Time.frameCount;
        try{
            if(!lobby) lobby=Object.FindFirstObjectByType<LobbyOrientation>();
            if(!lobby || !lobby.viewer || !lobby.guide)return;
            if(!mirror)mirror=Object.FindFirstObjectByType<LobbyPlanarMirror>();
            if(!guide)guide=Object.FindFirstObjectByType<LobbyGuideBehavior>();
            cam=lobby.viewer;
            if(!mirror||!guide||!cam)return;
            ++frame;
            if(bench)Bench();else Observe();
        }catch(Exception e){Note("AUDIT ERROR "+e); EditorApplication.update-=Tick;if(bench)EditorApplication.isPlaying=false;}
    }
    static void Bench(){
        if(view>=3)return;
        FrameTimingManager.CaptureFrameTimings();
        if(frame==15){
            Note("Sky "+RenderSettings.skybox+" camera "+cam.pixelWidth+"x"+cam.pixelHeight+" "+cam.fieldOfView+" mirror "+mirror.Center+" "+mirror.Front);
            foreach(var group in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r=>r.enabled&&r.GetComponent<MeshFilter>()&&r.GetComponent<MeshFilter>().sharedMesh).GroupBy(r=>r.GetComponent<MeshFilter>().sharedMesh).Select(g=>new{mesh=g.Key,count=g.Count(),tris=Tris(g.Key),vis=g.Count(r=>r.isVisible)}).OrderByDescending(g=>g.tris*g.count).Take(12))Note("Mesh "+group.mesh.name+" tris="+group.tris+" instances="+group.count+" visible="+group.vis);
            var tex=Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include,FindObjectsSortMode.None).SelectMany(r=>r.sharedMaterials).Append(RenderSettings.skybox).Where(m=>m).Distinct().SelectMany(m=>m.GetTexturePropertyNames().Select(p=>m.GetTexture(p))).Where(t=>t&&(t.name.StartsWith("KB3D_SOL_")||t.name.StartsWith("NightGalaxy"))).Distinct().ToList();
            foreach(var t in tex)Note("Texture "+t.name+" "+t.width+" "+t.graphicsFormat+" "+Profiler.GetRuntimeMemorySizeLong(t));
            Note("KB3D+sky totalBytes="+tex.Sum(t=>Profiler.GetRuntimeMemorySizeLong(t)));
        }
        if(frame>58&&frame<=178){
            bool ok=FrameTimingManager.GetLatestTimings(1,timing)>0;
            File.AppendAllText(path+"/frames.csv",FormattableString.Invariant($"{views[view]},{UnityStats.triangles},{UnityStats.drawCalls},{UnityStats.batches},{UnityStats.setPassCalls},{Time.unscaledDeltaTime*1000:F3},{(main.Valid?main.LastValue/1e6:0):F3},{(ok?timing[0].cpuFrameTime:0):F3},{(ok?timing[0].gpuFrameTime:0):F3},{Texture.currentTextureMemory},{UnityStats.instancedBatches},{cam.pixelWidth}x{cam.pixelHeight}\n"));
        }
        if(frame==180){
            var center=mirror.Center;
            Vector3 p=view==0?new Vector3(20,1.7f,0):center+mirror.Front*(view==1?1.45f:2.4f);p.y=1.7f;
            Vector3 target=view==0?new Vector3(0,1.65f,0):view==1?center+Vector3.up*.29f:new Vector3(14,2.4f,0);
            Shot(views[view],p,target,67);
            if(view==0){Shot("Courtyard",new Vector3(8,3.8f,-.5f),new Vector3(-5,1.6f,0),62); Shot("Sky",new Vector3(0,4,0),new Vector3(-4,14,2),65);}
            ++view;frame=0;
            if(view==3){Note("BENCH COMPLETE");EditorApplication.isPlaying=false;}
        }
    }
    static long Tris(Mesh m){long n=0;for(int i=0;i<m.subMeshCount;i++)n+=m.GetIndexCount(i)/3;return n;}
    static string Get(object o,string field)=>o.GetType().GetField(field,BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(o)?.ToString();
    static void Observe(){
        var flow=lobby.Flow;string phase=Get(guide,"phase");
        foreach(var a in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None)){
            var id=a.GetInstanceID();string v=a.isPlaying&&!a.mute?a.name+" "+a.clip+" "+a.volume+" "+a.spatialBlend:"";
            if(v!=""&&(!voices.TryGetValue(id,out var prev)||prev==""))Note("Playing "+v);
            voices[id]=v;
        }
        if(lobby.rolePanel.IsVisible&&!RitualSession.HasSelection){
            var select=lobby.rolePanel.GetComponentInChildren<SelectPanel>(true);
            if(select){
                var l=select.MaleBtn; var r=select.WomanBtn;
                if(Time.time>.12f && saved.Add("Role")){
                    Canvas.ForceUpdateCanvases();
                    Note("World UI "+select.GetComponentInParent<Canvas>().renderMode+" buttons="+l.image.rectTransform.rect+" / "+r.image.rectTransform.rect+" swap="+l.transition+" "+r.transition);
                    Shot("Role");
                    Note($"Role settled eye={cam.transform.position:F3} panel={select.transform.position:F3}");
                }
                foreach(var b in new[]{l,r}){
                    var sprite=b.image.overrideSprite;
                    if(sprite&&saved.Add(b.name+sprite.name)){
                        var head=cam.transform;
                        var center=select.transform.position;
                        Note($"XR role {b.name} {sprite.name} eye={head.position:F3} forward={head.forward:F3} panel={center:F3} distance={Vector3.Distance(head.position,center):F3}");
                        if(sprite.name=="Button_Highlight" && saved.Add("RoleHover")) Shot("RoleHover");
                        if(sprite.name=="Button_Pressed" && saved.Add("RolePressed")) Shot("RolePressed");
                    }
                }
            }
        }
        if(!lobby.IsComplete && RitualSession.HasSelection && !lobby.rolePanel.IsVisible && saved.Add("Calib"))Shot("Calib");
        if(flow.Stage==LobbyMirrorFlow.Step.Open && flow.Age>.08f && saved.Add("Portal")) Shot("Portal");
        if(flow.Stage==LobbyMirrorFlow.Step.Open && flow.Age>.35f && saved.Add("EntryDepth"))
            Note($"Open rigDepth={Vector3.Dot(cam.transform.position-mirror.Center,mirror.Front):F3}m");
        if(!lobby.IsComplete)return;
        if(!saved.Contains("Help") && lobby.transform.Find("OrientationPanel") && lobby.transform.Find("OrientationPanel").gameObject.activeInHierarchy){
            saved.Add("Help");Shot("Help");
        }
        if(frame%5==0){
            var guideAnim = guide.GetComponentInChildren<Animator>();
            if(guideAnim && guideAnim.isHuman){
                var face=guideAnim.GetComponentsInChildren<SkinnedMeshRenderer>().FirstOrDefault(m=>m.name=="bod.003");
                if(face)foreach(var key in new[]{"Eye_Blink","Mouth_Open","Mouth_Ooh"}){
                    int i=face.sharedMesh.GetBlendShapeIndex(key);
                    if (i>=0 && face.GetBlendShapeWeight(i)>.1f && saved.Add(key))Note("expression "+key+"="+face.GetBlendShapeWeight(i));
                }
            }
        }
        if(saved.Add("Start")){Note("calibrated");}
        if(frame%6==0 && !saved.Contains("Chat")){
            var chat=GameObject.Find("Villager_CompanionA");
            if(chat&&(Vector3.Distance(cam.transform.position,chat.transform.position)<3.7f || Time.time>5f)){
                saved.Add("Chat");
                foreach(var who in new[]{"Villager_CompanionA","Villager_CompanionB"}){
                    var a=GameObject.Find(who).GetComponentInChildren<Animator>();
                    Portrait(a,who);
                }
            }
        }
        if(phase=="Wait" && Time.time>3f && saved.Add("Stand"))Portrait(guide.GetComponentInChildren<Animator>(),"Stand");
        if(phase=="Notice"||phase=="Look"||phase=="Lead"||phase=="Check"||phase=="Aside"){
            float.TryParse(Get(guide,"elapsed"),out var age);
            if (phase=="Lead" && age>.65f && saved.Add("Walking"))Portrait(guide.GetComponentInChildren<Animator>(),"Walking");
            if(age>.13f&&saved.Add(phase))Portrait(guide.GetComponentInChildren<Animator>(),phase);
        }
        if(flow.Stage==LobbyMirrorFlow.Step.Demonstrate){
            foreach(float t in new[]{.7f,1.23f,1.88f,2.29f}){
                if(flow.Age>=t&&saved.Add("Demo"+t))Portrait(guide.GetComponentInChildren<Animator>(),"Demo"+t);
            }
        }
        if(flow.Stage==LobbyMirrorFlow.Step.AwaitTouch&&saved.Add("Withdraw"))Portrait(guide.GetComponentInChildren<Animator>(),"Withdraw");
    }
    static void Portrait(Animator a,string id){
        var clip=a.GetCurrentAnimatorClipInfo(0);
        var probe=typeof(CourtPolishAudit).Assembly.GetType("CourtyardClothProbe")?.GetMethod("Sample");
        Note(id+" pose "+a.name+" "+(clip.Length>0?clip[0].clip.name:"-")+" "+a.GetCurrentAnimatorStateInfo(0).normalizedTime+" "+probe?.Invoke(null,new object[]{a}));
        var t=a.transform;var at=t.position+Vector3.up*.93f;var f=Vector3.ProjectOnPlane(t.forward,Vector3.up).normalized;
        Shot(id,at+f*2.35f+t.right*.80f,at,48);
    }
    static void Shot(string name,Vector3? p=null,Vector3? target=null,float fov=60){
        rendering=true;
        var rt=RenderTexture.GetTemporary(1600,900,24,RenderTextureFormat.ARGB32);
        var prev=cam.targetTexture;var active=RenderTexture.active;var pos=cam.transform.position; var rot=cam.transform.rotation;var old=cam.fieldOfView;
        var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        try{
            if(p.HasValue){cam.transform.SetPositionAndRotation(p.Value,Quaternion.LookRotation(target.Value-p.Value));cam.fieldOfView=fov;}
            cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
            File.WriteAllBytes(path+"/"+name+".png",tex.EncodeToPNG());
        }finally{
            cam.targetTexture=prev;RenderTexture.active=active;cam.fieldOfView=old;cam.transform.SetPositionAndRotation(pos,rot);
            Object.DestroyImmediate(tex);RenderTexture.ReleaseTemporary(rt);rendering=false;
        }
    }
}
