using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using static B37Import;

public static class B37Build
{
    const string LookPath="Assets/Resources/Art37/Hosts.asset";
    public const string Controller="Assets/Art37/Animation/Host_R2.controller";
    public static B37HostLook Look => AssetDatabase.LoadAssetAtPath<B37HostLook>(LookPath);
    static T Save<T>(T obj,string path) where T:UnityEngine.Object {
        var old=AssetDatabase.LoadAssetAtPath<T>(path);
        if(!old){AssetDatabase.CreateAsset(obj,path);return obj;}
        EditorUtility.CopySerialized(obj,old);
        UnityEngine.Object.DestroyImmediate(obj);
        EditorUtility.SetDirty(old);
        return old;
    }

    static Material Surface(SkinnedMeshRenderer original,bool female)
    {
        string part=original.name,who=female?"Woman":"Man";
        string color=null,normal=null;
        float strength=.28f;
        if(part=="Object_3.004" || part=="bod"){color=who+"_Complexion";normal="Skin_Pore_N";strength=.16f;}
        if(part=="Body"){normal="Skin_Pore_N";strength=.16f;}
        if(part=="Eye_L"||part=="Eye_R")color=who+"_Iris";
        if(part=="Object_2"||part.StartsWith("Lisa - Woman Head")){color=who+"_Chestnut";normal="Hair_Fibres_N";}
        if(part=="clothePadme"){color="Robe_Linen";normal="Flax_Weave_N";}
        if(part.StartsWith("Drape ")){color=female?"Woman_Mantle":"Mantle_Ochre";normal="Flax_Weave_N";}
        if(part=="Object_29" || part=="pants.001"){color="Trouser_Twill";normal="Flax_Weave_N";}
        if(color==null&&normal==null)return original.sharedMaterial;
        string label=color??"Man_Body";
        var m=new Material(original.sharedMaterial){name=label};
        Texture2D Load(string file)=>AssetDatabase.LoadAssetAtPath<Texture2D>(Tex+file+".png")??throw new Exception("Missing "+file);
        if(color!=null){
            m.mainTexture=Load(color);
            m.color=Color.white;
            m.mainTextureScale=Vector2.one;
            m.mainTextureOffset=Vector2.zero;
        }
        if(normal!=null){
            m.SetTexture("_BumpMap",Load(normal));m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_BumpScale",strength);
        }
        m.SetFloat("_Metallic",0f);
        m.SetFloat("_Glossiness",part.StartsWith("Eye_")?.40f:.17f);
        return Save(m,Mat+label+".mat");
    }

    static B37HostLook.Part[] Make(Animator original,bool female,StringBuilder report)
    {
        var old=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(original.avatar));
        var input=AssetDatabase.LoadAssetAtPath<GameObject>(female?Woman:Man);
        var source=input.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(r=>r.name);
        var defaults=old.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(r=>r.name);
        var parts=new List<B37HostLook.Part>();
        foreach(var target in original.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var n=source[target.name];
            var prior=defaults[target.name];
            if(target.sharedMesh!=prior.sharedMesh || target.sharedMaterials.Length!=1 ||
                target.sharedMesh.blendShapeCount!=n.sharedMesh.blendShapeCount)
                throw new Exception("Renderer changed "+target.name);
            var mesh=ConvertSkin(old,input,target,prior,n,(female?"R2_":"B_")+target.name,out var conversion);
            var saved=Save(mesh,"Assets/Art37/Geometry/"+mesh.name+".asset");
            var mat=Surface(target,female);
            parts.Add(new B37HostLook.Part{rendererName=target.name,expected=target.sharedMesh,replacement=saved,material=mat});
            report.AppendLine($"{saved.name}\t{saved.vertexCount}\t{saved.GetIndexCount(0)/3}\t{mat.name}\t{conversion.lossyScale}\t{saved.bindposeCount}");
        }
        return parts.ToArray();
    }
    public static Mesh ConvertSkin(GameObject old,GameObject input,SkinnedMeshRenderer target,SkinnedMeshRenderer prior,SkinnedMeshRenderer n,string label,out Matrix4x4 conversion)
    {
        var priorBones=target.bones;
        var inputBones=n.bones;
        var remap=inputBones.Select(b=>Array.FindIndex(priorBones,t=>t.name==b.name)).ToArray();
        if(remap.Length!=67||remap.Any(j=>j<0)||remap.Distinct().Count()!=67)
            throw new Exception("Rig mismatch "+target.name);
        var mesh=UnityEngine.Object.Instantiate(n.sharedMesh);
        mesh.name=label;
        // Resolve the new local vertex basis against the authored rest meshes.
        // Neither the guest nor the live skeleton is rescaled or reparented.
        conversion=prior.transform.worldToLocalMatrix*old.transform.localToWorldMatrix*
            input.transform.worldToLocalMatrix*n.transform.localToWorldMatrix;
        if(conversion.determinant<=0f)throw new Exception("Mirrored basis "+target.name);
        var normal=conversion.inverse.transpose;
        var v=mesh.vertices;var ns=mesh.normals;var ts=mesh.tangents;
        for(int i=0;i<v.Length;i++){
            v[i]=conversion.MultiplyPoint3x4(v[i]);
            if(i<ns.Length)ns[i]=normal.MultiplyVector(ns[i]).normalized;
            if(i<ts.Length){
                Vector3 t=conversion.MultiplyVector(ts[i]).normalized;
                ts[i]=new Vector4(t.x,t.y,t.z,ts[i].w);
            }
        }
        mesh.vertices=v;mesh.normals=ns;mesh.tangents=ts;
        var weights=mesh.boneWeights;
        for(int i=0;i<weights.Length;i++){
            weights[i].boneIndex0=remap[weights[i].boneIndex0];weights[i].boneIndex1=remap[weights[i].boneIndex1];
            weights[i].boneIndex2=remap[weights[i].boneIndex2];weights[i].boneIndex3=remap[weights[i].boneIndex3];
        }
        mesh.boneWeights=weights;
        mesh.bindposes=prior.sharedMesh.bindposes;
        mesh.RecalculateBounds();
        if(mesh.bounds.size.magnitude>prior.sharedMesh.bounds.size.magnitude*1.35f+.001f ||
            mesh.bounds.size.magnitude<prior.sharedMesh.bounds.size.magnitude*.7f)
            throw new Exception("Size mismatch "+mesh.name+" "+mesh.bounds+" vs "+prior.sharedMesh.bounds);
        return mesh;
    }

    static void EnsureFolder(string parent,string name)
    {
        if(!AssetDatabase.IsValidFolder(parent+"/"+name)) AssetDatabase.CreateFolder(parent,name);
    }
    public static string Build()
    {
        Safe();
        foreach(var folder in new[]{"Materials","Geometry","Animation"})EnsureFolder("Assets/Art37",folder);
        return B37Check.InScene((o,scene)=>{
            var report=new StringBuilder("mesh\tvertices\ttriangles\tmaterial\tbasis\tbones\n");
            var look=Look;
            if(!look)look=ScriptableObject.CreateInstance<B37HostLook>();
            look.applyHosts=look.applySeat=false;
            look.original=o.femaleVisible.runtimeAnimatorController;
            look.man=Make(o.maleVisible,false,report);
            look.woman=Make(o.femaleVisible,true,report);
            if(!AssetDatabase.Contains(look))AssetDatabase.CreateAsset(look,LookPath);
            EditorUtility.SetDirty(look);
            AssetDatabase.SaveAssetIfDirty(look);
            File.WriteAllText(Cap+"skins.tsv",report.ToString());
            return $"Prepared only: {look.man.Length} man / {look.woman.Length} woman";
        });
    }
    public static string Motions()
    {
        Safe();
        var look=Look;
        if(!look||look.applyHosts)throw new Exception("Prepare the inactive visual asset first.");
        if(!File.Exists(Controller)&&!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(look.original),Controller))
            throw new Exception("Controller copy failed");
        var copy=AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
        var sm=copy.layers[0].stateMachine;
        var sit=sm.states.Single(x=>x.state.name=="SitDown").state;
        var idle=sm.states.Single(x=>x.state.name=="idle").state;
        var clips=AssetDatabase.LoadAllAssetsAtPath(Seat).OfType<AnimationClip>().Where(c=>c.humanMotion).ToArray();
        AnimationClip Clip(string name)=>clips.Single(c=>c.name=="Woman_CrossSeat_"+name);
        var down=sm.states.FirstOrDefault(x=>x.state.name=="CrossSeat_Down").state;
        if(!down){
            var enter=idle.transitions.Single(t=>t.destinationState==sit);
            var exit=sit.transitions.Single(t=>t.destinationState==idle);
            var enterTime=enter.duration;
            var exitTime=exit.duration;
            down=sm.AddState("CrossSeat_Down",new Vector3(550,360));
            var up=sm.AddState("CrossSeat_Up",new Vector3(550,440));
            down.motion=Clip("Down");up.motion=Clip("Up");
            sit.motion=Clip("Idle");
            enter.destinationState=down;exit.destinationState=up;
            enter.duration=exit.duration=.065f;
            void Through(AnimatorState state,AnimatorState end,float window)
            {
                state.speed=state.motion.averageDuration/window;
                var t=state.AddTransition(end);
                t.hasExitTime=true;t.hasFixedDuration=true;t.duration=.06f;
                t.exitTime=1f-t.duration/window;t.canTransitionToSelf=false;
            }
            Through(down,sit,enterTime);Through(up,idle,exitTime);
            foreach(var x in new UnityEngine.Object[]{enter,exit,down,up,sit,sm,copy})EditorUtility.SetDirty(x);
            AssetDatabase.SaveAssetIfDirty(copy);
        }
        look.crossSeat=copy;
        EditorUtility.SetDirty(look);AssetDatabase.SaveAssetIfDirty(look);
        return "R2 controller prepared, disabled "+copy.parameters.Length;
    }
    public static string Activate(bool models,bool animation)
    {
        Safe();var look=Look;
        if(animation&&(!look.crossSeat || !models || !File.Exists(Cap+"pose-pass.txt")))
            throw new Exception("Animation needs preview verification");
        look.applyHosts=models;look.applySeat=animation;
        EditorUtility.SetDirty(look);AssetDatabase.SaveAssetIfDirty(look);
        return $"Hosts {models}, motion {animation}";
    }
}
