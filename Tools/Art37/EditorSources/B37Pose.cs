using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEngine.Playables;
using UnityEngine.Animations;
using static B37Import;

public static class B37Pose
{
    static string path;
    static Vector3 Bone(Animator a,HumanBodyBones b)=>a.GetBoneTransform(b).position;
    static void View(Animator a,string name,Vector3 focus,float distance,float high=0,float angle=0,float fov=38f)
    {
        var f=Vector3.ProjectOnPlane(a.transform.forward,Vector3.up).normalized;
        // Editor preview evaluates multiple clip times without advancing a game frame.
        // Bake the current Unity skin to avoid reusing the GPU skin from the first view.
        var skins=a.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r=>r.enabled&&!r.forceRenderingOff).ToArray();
        // Portraits use a separate preview scene. Only isolate unrelated rigs.
        // Leave every renderer belonging to this actor visible, including shoes, cloth and feet.
        var others=a.gameObject.scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            .Where(r=>!r.forceRenderingOff && !r.transform.IsChildOf(a.transform)).ToArray();
        var temp=new System.Collections.Generic.List<GameObject>();
        try{
            foreach(var other in others) other.forceRenderingOff=true;
            foreach(var r in skins){
                var mesh=new Mesh();r.BakeMesh(mesh,false);
                var go=new GameObject("Sample"){hideFlags=HideFlags.HideAndDontSave};
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,a.gameObject.scene);
                go.transform.SetPositionAndRotation(r.transform.position,r.transform.rotation);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials=r.sharedMaterials;
                r.forceRenderingOff=true;temp.Add(go);
            }
            B37Bench.Photo(path+name+".png",focus+Quaternion.AngleAxis(angle,Vector3.up)*f*distance+Vector3.up*high,focus,fov,a.gameObject.scene);
        }finally{
            foreach(var other in others) other.forceRenderingOff=false;
            foreach(var r in skins) r.forceRenderingOff=false;
            foreach(var go in temp){UnityEngine.Object.DestroyImmediate(go.GetComponent<MeshFilter>().sharedMesh);UnityEngine.Object.DestroyImmediate(go);}
        }
    }
    static void Stand(Animator a,string name)
    {
        var h=Bone(a,HumanBodyBones.Head);
        var foot=Bone(a,HumanBodyBones.LeftFoot);
        View(a,name+"-Face",h+Vector3.up*.053f,.60f,.025f,11f,37f);
        View(a,name+"-Full",(h+foot)*.5f+Vector3.up*.06f,2.95f,.08f,-14f,name=="Man"?40f:37f);
    }

    public static string Run(bool revised=true,bool r3=false)
    {
        return B37Check.InScene((o,scene)=>{
            path=Cap+(r3?"FemaleR3/":revised?"Preview/":"Original/");
            Directory.CreateDirectory(path);
            if(revised)B37Build.Look.Apply(o,true,false);
            var a=o.femaleVisible;var m=o.maleVisible;
            if(r3) B38Garments.Apply(a,"F");
            foreach(var h in new[]{a,m}){
                foreach(var sk in h.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                    sk.forceRenderingOff=false;
                    sk.updateWhenOffscreen=true;
                    if(!sk.sharedMaterial||!sk.sharedMaterial.shader.isSupported||sk.sharedMaterial.shader.name.Contains("InternalError")||
                        !sk.rootBone||sk.bones.Any(t=>!t)) throw new Exception("Skin binding failed "+sk.name);
                }
                h.applyRootMotion=false;h.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            }
            using var cloth = r3 ? null : new B37Cloth(a, path+"cloth.tsv");
            using var fit = revised ? new B38Fit(a,path+"fit.tsv") {FloorY=a.transform.position.y,SeatY=a.transform.position.y} : null;
            var clips=AssetDatabase.LoadAllAssetsAtPath(Seat).OfType<AnimationClip>().Where(c=>c.humanMotion).ToArray();
            var graph=PlayableGraph.Create("Art37 independent humanoid preview");
            var log=new StringBuilder("frame\thips\tleftFoot\trightFoot\tleftHand\trightHand\tshinsCross\tdepth\trootShift\n");
            var origin=a.transform.position;
            var start=Vector3.zero;float hip=0,cross=0,stagger=0,maxShift=0,upError=0;
            try{
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                AnimationClipPlayable Bind(Animator host,AnimationClip clip){
                    var play=AnimationClipPlayable.Create(graph,clip);
                    play.SetApplyFootIK(false);play.SetApplyPlayableIK(false);play.SetSpeed(0);
                    var output=AnimationPlayableOutput.Create(graph,host.name,host);
                    output.SetSourcePlayable(play);
                    return play;
                }
                var home=(AnimationClip)((UnityEditor.Animations.AnimatorController)m.runtimeAnimatorController).layers[0].stateMachine.states.Single(c=>c.state.name=="idle").state.motion;
                var man=Bind(m,home);
                var down=Bind(a,clips.Single(c=>c.name.EndsWith("_Down")));
                var output=(AnimationPlayableOutput)graph.GetOutput(1);
                var sit=AnimationClipPlayable.Create(graph,clips.Single(c=>c.name.EndsWith("_Idle")));
                var up=AnimationClipPlayable.Create(graph,clips.Single(c=>c.name.EndsWith("_Up")));
                graph.Play(); man.SetTime(.33f);
                for(int frame=0;frame<=264;frame++)
                {
                    var p=frame<=108?down:frame<=156?sit:up;
                    if(frame==109||frame==157){output.SetSourcePlayable(p);p.SetApplyFootIK(false);p.SetApplyPlayableIK(false);p.SetSpeed(0);}
                    p.SetTime((frame<=108?frame:frame<=156?frame-108:frame-156)/30.0);
                    graph.Evaluate(0);
                    cloth?.Sample(frame);
                    fit?.Sample(frame);
                    var root=a.transform;
                    var h=Bone(a,HumanBodyBones.Hips);
                    var l=Bone(a,HumanBodyBones.LeftFoot);var r=Bone(a,HumanBodyBones.RightFoot);
                    var lh=Bone(a,HumanBodyBones.LeftHand);var rh=Bone(a,HumanBodyBones.RightHand);
                    var center=(l+r)*.5f;var fc=Vector3.ProjectOnPlane(root.forward,Vector3.up).normalized;
                    float x=Vector3.Dot(l-r,root.right),z=Mathf.Abs(Vector3.Dot(l-r,fc));
                    float shift=(origin-root.position).magnitude;
                    maxShift=Mathf.Max(maxShift,shift);
                    if(frame==0){start=h; Stand(m,"Man");Stand(a,"Woman");}
                    if(frame==130){hip=h.y-origin.y;cross=x;stagger=z;}
                    if(frame==264) upError=(h-start).magnitude;
                    log.AppendLine($"{frame}\t{h-origin:F4}\t{l-origin:F4}\t{r-origin:F4}\t{lh-origin:F4}\t{rh-origin:F4}\t{x:F4}\t{z:F4}\t{shift:F4}");
                    if(revised && (frame==55||frame==67||frame==73||frame==109||frame==211)){
                        var focus=(Bone(a,HumanBodyBones.Head)+center)*.5f+Vector3.up*.015f;
                        float dist=Mathf.Max(1.7f,(Bone(a,HumanBodyBones.Head).y-center.y)*1.32f+.72f);
                        View(a,"Front-"+frame,focus,dist,.29f,0,45);
                        View(a,"Profile-"+frame,focus,dist,.13f,-76,45);
                        View(a,"Rear-"+frame,focus,dist,.19f,160,45);
                    }
                    if(frame==46||frame==67||frame==85||frame==130||frame==208||frame==264)
                    {
                        var head=Bone(a,HumanBodyBones.Head);
                        var target=(head+center)*.5f+Vector3.up*.045f;
                        View(a,"Seat-"+frame,target,Mathf.Max(1.65f,(head.y-center.y)*1.48f+1),.23f,-15,37);
                        if(frame==46||frame==67)View(a,"Fabric-"+frame,h+fc*.14f,.95f,.055f,4f,38f);
                        if(frame==46||frame==67)View(a,"High-"+frame,h+fc*.11f,.88f,.38f,-32f,39f);
                        if(frame==130){
                            View(a,"Ankles",center,.75f,.15f,24f,42f);
                            View(a,"Arms",(lh+rh)*.5f,1.08f,.48f,-24f,42f);
                            View(a,"Side",target,1.9f,.09f,-89);
                        }
                    }
                }
            }finally{graph.Destroy();File.WriteAllText(path+"pose.tsv",log.ToString());}
            string report=$"hips={hip:F3} ankleCross={cross:F3} stagger={stagger:F3} maxRoot={maxShift:F4} standDiff={upError:F4}";
            File.WriteAllText(path+"check.txt",report);
            if(revised && !r3 && cross>.08f && stagger>.06f && hip>.06f&&hip<.4f && maxShift<.005f && upError<.015f) File.WriteAllText(Cap+"pose-pass.txt",report);
            return report;
        });
    }
}
