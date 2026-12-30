using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using UnityEngine.Profiling;
using Unity.Profiling;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class B37Bench
{
    const string Key="Art37.Bench";
    static string folder;
    static int last=-1;
    static bool audit,mirror,pair;
    static B37Live contacts;
    static LobbyOrientation lobby;
    static RitualOpeningPreview hosts;
    static readonly HashSet<string> sampled=new HashSet<string>();
    static readonly List<double[]> frames=new List<double[]>();
    static ProfilerRecorder main;
    static readonly FrameTiming[] timing=new FrameTiming[1];
    static B37Bench(){
        EditorApplication.playModeStateChanged+=Change;
        EditorApplication.update+=Tick;
    }
    public static void Set(string label) { SessionState.SetString(Key,label); }
    static void Change(PlayModeStateChange ch)
    {
        if(ch==PlayModeStateChange.EnteredPlayMode)
        {
            var label=SessionState.GetString(Key,""); if(label=="")return;
            SessionState.EraseString(Key);folder="Captures/Art37/"+label+"/";
            Directory.CreateDirectory(folder);
            if(label.StartsWith("Hands")||label=="After")contacts=new B37Live(folder);
            sampled.Clear();frames.Clear();audit=mirror=pair=false;
            last=-1;
            main=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Main Thread",5);
        }
        if(ch==PlayModeStateChange.ExitingPlayMode)
        {
            if(main.Valid)main.Dispose();folder=null;contacts=null;
        }
    }
    static void Tick()
    {
        if(folder==null||!Application.isPlaying||last==Time.frameCount)return;
        last=Time.frameCount;
        contacts?.Observe();
        var scene=SceneManager.GetActiveScene();
        if(scene.name=="OpeningCourtyardPreview")
        {
            if(!lobby) lobby=Object.FindFirstObjectByType<LobbyOrientation>();
            if(!lobby||!lobby.Started)return;
            if(!audit && lobby.IsComplete && folder.EndsWith("Before/")) {audit=true;B37Audit.Report();}
            string phase=lobby.Flow.Stage.ToString();
            if(!mirror&&phase=="AwaitTouch") {
                string r=B37DunesEditor.Reflection(folder);mirror=r.StartsWith("Mirror RT");
                if(mirror)ScreenCapture.CaptureScreenshot(folder+"Mirror.png");
            }
            if(lobby.IsComplete && !sampled.Contains("Courtyard"))Sample("Courtyard",scene);
        }
        if(scene.name=="OpeningRitualPreview"){
            if(!hosts)hosts=Object.FindFirstObjectByType<RitualOpeningPreview>();
            if(!hosts)return;
            if(!sampled.Contains("Courtyard"))frames.Clear();
            if(hosts.Stage=="Conversation"&&!sampled.Contains("Hosts")) Sample("Hosts",scene);
            if(!pair && hosts.Stage=="Conversation" && hosts.FirstExchangeSeconds>.95f){
                pair=true;
                ScreenCapture.CaptureScreenshot(folder+"RitualPair.png");
                var f=hosts.femaleVisible;var m=hosts.maleVisible;
                var p=(f.GetBoneTransform(HumanBodyBones.Hips).position+m.GetBoneTransform(HumanBodyBones.Hips).position)*.5f+Vector3.up*.38f;
                Photo(folder+"HostsTogether.png",p+(hosts.female.forward+hosts.male.forward).normalized*2.9f+Vector3.up*.32f,p,41f);
                var state=f.GetCurrentAnimatorStateInfo(0);
                File.WriteAllText(folder+"runtime.txt",$"{f.name} controller={f.runtimeAnimatorController.name} clips={string.Join(",",f.GetCurrentAnimatorClipInfo(0).Select(c=>c.clip.name))} state={state.shortNameHash} hips={f.GetBoneTransform(HumanBodyBones.Hips).position} sit={f.GetBool("SitDown")} human={f.isHuman} rootMotion={f.applyRootMotion}\n"+string.Join("\n",new[]{m,f}.Select(a=>a.name+" "+a.avatar.name+" "+string.Join(",",a.GetComponentsInChildren<SkinnedMeshRenderer>().Where(x=>x.name=="bod"||x.name=="Object_3.004"||x.name=="Eye_L").Select(x=>x.name+"="+x.sharedMesh.vertexCount+"/"+x.sharedMaterial.name)))));
            }
        }
    }
    static void Sample(string label,Scene scene)
    {
        if(!sampled.Contains(label+"inventory")){
            sampled.Add(label+"inventory");
            frames.Clear();
            var all=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Renderer>(true)).ToArray();
            var mats=all.SelectMany(r=>r.sharedMaterials).Where(m=>m).Distinct().ToArray();
            var textures=mats.SelectMany(m=>m.GetTexturePropertyNames().Select(p=>m.GetTexture(p))).OfType<Texture2D>().Distinct().ToArray();
            var skin=all.OfType<SkinnedMeshRenderer>().Where(r=>r.sharedMesh).ToArray();
            string line=$"Scene inventory (incl inactive) materials={mats.Length} textures={textures.Length} textureResidentMiB={textures.Sum(t=>Profiler.GetRuntimeMemorySizeLong(t))/1048576d:F2} skinned={skin.Length} skinnedTris={skin.Sum(r=>Enumerable.Range(0,r.sharedMesh.subMeshCount).Sum(i=>(long)r.sharedMesh.GetIndexCount(i)/3))} pink={mats.Count(m=>!m.shader||m.shader.name.Contains("InternalErrorShader"))}";
            line+="\nUnsupported scene materials: "+string.Join(",",mats.Where(m=>!m.shader||m.shader.name.Contains("InternalError")||!m.shader.isSupported).Select(m=>m.name));
            if(label=="Hosts"){
                var rs=new[]{hosts.maleVisible,hosts.femaleVisible}.SelectMany(a=>a.GetComponentsInChildren<SkinnedMeshRenderer>(true)).Where(r=>r.sharedMesh).ToArray();
                var ms=rs.SelectMany(x=>x.sharedMaterials).Distinct().ToArray();
                var ts=ms.SelectMany(m=>m.GetTexturePropertyNames().Select(p=>m.GetTexture(p))).OfType<Texture2D>().Distinct().ToArray();
                line+=$"\nHost pair SMR={rs.Length} enabled={rs.Count(r=>r.enabled)} tris={rs.Sum(r=>Enumerable.Range(0,r.sharedMesh.subMeshCount).Sum(i=>(long)r.sharedMesh.GetIndexCount(i)/3))} materials={ms.Length} textureMiB={ts.Sum(t=>Profiler.GetRuntimeMemorySizeLong(t))/1048576d:F2}";
            }
            File.WriteAllText(folder+label+".txt",line+"\n");
        }
        FrameTimingManager.CaptureFrameTimings();
        uint count=FrameTimingManager.GetLatestTimings(1,timing);
        frames.Add(new double[]{UnityStats.triangles,UnityStats.drawCalls,UnityStats.batches,Time.unscaledDeltaTime*1000f,
            main.Valid?main.LastValue/1e6:0,count>0?timing[0].cpuFrameTime:0,count>0?timing[0].gpuFrameTime:0});
        if(frames.Count<42)return;
        var rows=frames.Skip(6).ToArray();
        string[] fields={"tris","draws","batches","unscaledMs","mainMs","cpuMs","gpuMs"};
        File.AppendAllText(folder+label+".txt","36 editor frames, median / P95\n"+string.Join("\n",fields.Select((name,i)=>{
            var ns=rows.Select(r=>r[i]).Where(n=>n>0).OrderBy(n=>n).ToArray();
            return name+" "+(ns.Length==0?"n/a":$"{ns[ns.Length/2]:F3} {ns[(int)(.95f*ns.Length)]:F3}");
        })));
        sampled.Add(label);frames.Clear();
    }
    public static void Photo(string path,Vector3 position,Vector3 focus,float fov,Scene scene=default)
    {
        var go=new GameObject("Art37 observer"){hideFlags=HideFlags.HideAndDontSave};
        if(scene.IsValid())SceneManager.MoveGameObjectToScene(go,scene);
        var c=go.AddComponent<Camera>(); c.enabled=false;c.stereoTargetEye=StereoTargetEyeMask.None;
        if(scene.IsValid()) c.scene=scene;
        c.nearClipPlane=.015f;c.fieldOfView=fov;
        go.transform.position=position;go.transform.LookAt(focus);
        var rt=RenderTexture.GetTemporary(1440,1080,24);
        var old=RenderTexture.active;
        var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        try{
            c.targetTexture=rt;c.Render();RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
            File.WriteAllBytes(path,tex.EncodeToPNG());
        }
        finally{c.targetTexture=null;RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(tex);Object.DestroyImmediate(go);}
    }
}
