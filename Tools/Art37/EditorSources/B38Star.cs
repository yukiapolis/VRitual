using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

// Editor only. Never changes the active scene, controller, import settings or shared materials.
public static class B38Star
{
    const string Court="Assets/Scenes/Diagnostics/OpeningCourtyardPreview.unity";
    const string Models="Assets/Models/Human/Lobby/";
    const int Count=133;
    public static bool Dense=true; // false: photograph the ends and midpoint of each inspection window.
    static bool Key(int f) => f==1 || f==133 || f==37 || f==41 || f==45 || f==53 || f==59 || f==65 ||
        (Dense && ((f>=37 && f<=45) || (f>=53 && f<=65)));

    public static string Run(bool revised)
    {
        B37Import.Safe();
        string dir=B37Import.Cap+(revised?"StarR3/":"StarBase/");
        Directory.CreateDirectory(dir);
        var scene=EditorSceneManager.OpenPreviewScene(Court);
        try {
            var a=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Animator>(true))
                .Single(x=>x.name=="Villager_Stargazer");
            if(!a.isActiveAndEnabled || !a.avatar || !a.avatar.isHuman || !a.avatar.isValid)
                throw new InvalidOperationException("Stargazer Humanoid unavailable");
            var idle=a.runtimeAnimatorController.animationClips.First(c=>c.humanMotion);
            if(revised) B38Garments.Apply(a,"S");
            a.applyRootMotion=false;
            a.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            // Keep the courtyard lighting, remove obstructions (incl. floor for the back view).
            // This preview deliberately cannot establish floor contact or gameplay behavior.
            foreach(var r in scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Renderer>(true)))
                if(!r.transform.IsChildOf(a.transform)) r.forceRenderingOff=true;
            var skins=a.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Where(r=>r.enabled && r.gameObject.activeInHierarchy && !r.forceRenderingOff).ToArray();
            if(skins.Length==0) throw new InvalidOperationException("No visible Stargazer skins");
            foreach(var sk in skins){
                if(!sk.sharedMesh || !sk.rootBone || sk.bones.Any(t=>!t) ||
                   sk.sharedMaterials.Any(m=>!m || !m.shader || !m.shader.isSupported || m.shader.name.Contains("InternalError")))
                    throw new InvalidOperationException("Broken Stargazer binding: "+sk.name);
                sk.updateWhenOffscreen=true;
            }
            AnimationClip Clip(string name)=>AssetDatabase.LoadAllAssetsAtPath(Models+name+".fbx")
                .OfType<AnimationClip>().Single(c=>c.name==name && c.humanMotion);
            var rise=Clip("Stargazer_Rise");
            var lying=Clip("Stargazer_Lying");
            var samples=Mathf.RoundToInt(rise.length*rise.frameRate)+1;
            if(samples!=Count || rise.isLooping)
                throw new InvalidOperationException($"Unexpected Rise clip: samples={samples}, loop={rise.isLooping}");
            var summary=new StringBuilder();
            summary.AppendLine($"Independent preview {Court} / {a.name}, R3={revised}, avatar={a.avatar.name}");
            summary.AppendLine($"Scene controller={a.runtimeAnimatorController.name}, idle={idle.name}, rise={rise.name} {rise.frameRate}fps, {rise.length:F5}s");
            summary.AppendLine("F001..F133 = Contact_R3/Checks/S_test.csv numbering; Unity clip frame = F - 1.");
            summary.AppendLine("Rise and Reverse are standalone Humanoid Playable stress tests using the SAME Rise clip. Reverse is not a Return state.");
            summary.AppendLine("Views track pelvis/chest; non-actor renderers hidden. No runtime IK, pointing, open-palm, floor, or state transition claims.");
            foreach(var r in skins) summary.AppendLine($"{r.name} {r.sharedMesh.name} v={r.sharedMesh.vertexCount} {AssetDatabase.GetAssetPath(r.sharedMesh)}");
            File.WriteAllText(dir+"source.txt",summary.ToString());
            var log=new StringBuilder("pass\tF\tunityFrame\tseconds\thips\thead\tleftFoot\trightFoot\tphotoPrefix\n");
            int photos=0;
            Vector3 Bone(HumanBodyBones b)=>a.GetBoneTransform(b).position;
            var graph=PlayableGraph.Create("B38 isolated stargazer");
            try {
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output=AnimationPlayableOutput.Create(graph,"Stargazer",a);
                AnimationClipPlayable Bind(AnimationClip clip){
                    var play=AnimationClipPlayable.Create(graph,clip);
                    play.SetApplyFootIK(false);
                    play.SetApplyPlayableIK(false);
                    play.SetSpeed(0);
                    output.SetSourcePlayable(play);
                    return play;
                }
                var play=Bind(rise);
                graph.Play();
                void Render(string label,bool full){
                    // Local body axes follow the torso when the actor lies on his back.
                    var hips=Bone(HumanBodyBones.Hips);
                    var shoulders=(Bone(HumanBodyBones.LeftUpperArm)+Bone(HumanBodyBones.RightUpperArm))*.5f;
                    var up=(shoulders-hips).normalized;
                    var right=(Bone(HumanBodyBones.RightUpperLeg)-Bone(HumanBodyBones.LeftUpperLeg)).normalized;
                    var front=Vector3.Cross(right,up).normalized;
                    right=Vector3.Cross(up,front).normalized;
                    if(front.sqrMagnitude<.9f) throw new Exception("Stargazer body frame degenerate: "+label);
                    var center=hips-up*.024f;
                    float distance=1.28f;
                    if(full){
                        var feet=(Bone(HumanBodyBones.LeftFoot)+Bone(HumanBodyBones.RightFoot))*.5f;
                        center=(Bone(HumanBodyBones.Head)+feet)*.5f;
                        distance=3.0f;
                    }
                    var temp=new List<GameObject>();
                    var meshes=new List<Mesh>();
                    try{
                        foreach(var r in skins){
                            var mesh=new Mesh(); meshes.Add(mesh);
                            r.BakeMesh(mesh,false);
                            var go=new GameObject("B38 posed surface"){hideFlags=HideFlags.HideAndDontSave};
                            temp.Add(go);
                            SceneManager.MoveGameObjectToScene(go,scene);
                            go.transform.SetPositionAndRotation(r.transform.position,r.transform.rotation);
                            go.transform.localScale=Vector3.one;
                            go.AddComponent<MeshFilter>().sharedMesh=mesh;
                            go.AddComponent<MeshRenderer>().sharedMaterials=r.sharedMaterials;
                            r.forceRenderingOff=true;
                        }
                        void View(string side,Vector3 direction){
                            var pos=center+(direction+up*.08f+right*.04f).normalized*distance;
                            B37Bench.Photo(dir+label+"-"+side+".png",pos,center,40,scene);
                            photos++;
                        }
                        View("Front",front);
                        View("Side",right);
                        View("Back",-front);
                    }finally{
                        foreach(var r in skins) r.forceRenderingOff=false;
                        foreach(var go in temp) Object.DestroyImmediate(go);
                        foreach(var mesh in meshes) Object.DestroyImmediate(mesh);
                    }
                }
                void Pass(bool reverse){
                    string pass=reverse?"Reverse":"Rise";
                    using var fit=new B38Fit(a,dir+(reverse?"fit-reverse.tsv":"fit.tsv"));
                    for(int i=1;i<=Count;i++){
                        int f=reverse?Count+1-i:i;
                        double time=(f-1)*(double)rise.length/(Count-1);
                        play.SetTime(time); graph.Evaluate(0);
                        fit.Sample(f);
                        string prefix=Key(f)?$"{pass}-F{f:D3}":"";
                        log.AppendLine($"{pass}\t{f}\t{f-1}\t{time:F6}\t{Bone(HumanBodyBones.Hips):F5}\t{Bone(HumanBodyBones.Head):F5}\t{Bone(HumanBodyBones.LeftFoot):F5}\t{Bone(HumanBodyBones.RightFoot):F5}\t{prefix}");
                        if(prefix.Length!=0) Render(prefix,f==1 || f==Count);
                    }
                }
                Pass(false);
                Pass(true);
                // Standalone reference clips only, not a reconstruction of an interaction.
                foreach(var clip in new[]{lying,idle}){
                    var p=Bind(clip);
                    p.SetTime(clip.length*.25);
                    graph.Evaluate(0);
                    Render(clip==lying?"Lying":"SceneIdle",true);
                }
            }finally{
                graph.Destroy();
                File.WriteAllText(dir+"pose.tsv",log.ToString());
            }
            string report=$"{dir} Rise {Count} + Reverse {Count} samples; {photos} PNGs; scene controller {a.runtimeAnimatorController.name}";
            File.AppendAllText(dir+"source.txt",report+"\n");
            return report;
        }finally{EditorSceneManager.ClosePreviewScene(scene);}
    }
}
