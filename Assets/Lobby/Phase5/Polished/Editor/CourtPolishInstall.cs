using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

// Editor only. Never unpack or write the source prefab. Only swap the mesh on the three named actors.
public static class CourtPolishInstall
{
    const string Root="Assets/Lobby/Phase5/Polished/";
    const string ScenePath="Assets/Scenes/Diagnostics/OpeningCourtyardPreview.unity";
    static readonly string[] Names={"Lobby_Unisex_Test","Villager_CompanionA","Villager_CompanionB"};
    static readonly string[] Models={"UnisexGuide","AlbatrossWoman","AlbatrossMan"};
    static readonly string[] MaterialNames={"AncientBoulderRubble","BrickworkAncientA","BrickworkAncientBigFlat","TrimAncientDecorDetails","TrimStoneSideElementsAncient"};
    static void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    static void Mark(Object target){
        EditorUtility.SetDirty(target);
        if(PrefabUtility.IsPartOfPrefabInstance(target))PrefabUtility.RecordPrefabInstancePropertyModifications(target);
    }
    static void Guard(){
        Check(!EditorApplication.isPlayingOrWillChangePlaymode && SceneManager.sceneCount==1 && SceneManager.GetActiveScene().path==ScenePath,"Use only in the courtyard in Edit Mode");
    }
    static long Tris(Mesh m){long n=0;for(int i=0;i<m.subMeshCount;i++)n+=m.GetIndexCount(i)/3;return n;}
    static string ModelPath(int i)=>Root+"Characters/"+Models[i]+"_Refined_Court.fbx";
    static void ModelsToScene(StringBuilder log){
        var swaps=new Dictionary<SkinnedMeshRenderer,Mesh>();
        for(int i=0;i<Names.Length;i++){
            var orig=GameObject.Find(Names[i]);
            var avatar=orig.GetComponent<Animator>();
            var path=ModelPath(i);
            var dst=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var imported=AssetDatabase.LoadAssetAtPath<Avatar>(path);
            Check(dst && imported && imported.isHuman && imported.isValid && avatar && avatar.isHuman && avatar.avatar.isValid,path);
            var source=dst.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(s=>s.name);
            var current=orig.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Check(current.Length==source.Count,orig.name);
            long before=0,after=0;float diff=0;
            foreach(var r in current){
                var replacement=source[r.name];
                var b=replacement.sharedMesh; var a=r.sharedMesh;
                Check(a.subMeshCount==b.subMeshCount && r.bones.Select(x=>x.name).SequenceEqual(replacement.bones.Select(x=>x.name)),r.name+" bone order or submesh");
                var ma=a.bindposes;var mb=b.bindposes;Check(ma.Length==mb.Length,r.name+" bindpose count");
                for(int k=0;k<ma.Length;k++)for(int j=0;j<16;j++)diff=Mathf.Max(diff,Mathf.Abs(ma[k][j]-mb[k][j]));
                Check(diff<.03f && (a.bounds.center-b.bounds.center).magnitude<Mathf.Max(.002f,a.bounds.extents.magnitude*.04f) && (a.bounds.extents-b.bounds.extents).magnitude<Mathf.Max(.002f,a.bounds.extents.magnitude*.12f),r.name+" unit mismatch "+diff);
                for(int k=0;k<a.blendShapeCount;k++)Check(b.GetBlendShapeIndex(a.GetBlendShapeName(k))==k,r.name+" blendshape mismatch");
                if(r.name=="bod.003")foreach(string name in new[]{"Mouth_Open","Mouth_Ooh","Eye_Blink"})Check(b.GetBlendShapeIndex(name)>=0,name);
                before+=Tris(a);after+=Tris(b);swaps.Add(r,b);
            }
            log.AppendLine(orig.name+" renderers="+current.Length+" triangles="+before+" -> "+after+" bindDelta="+diff+" bones="+current[0].bones.Length+" avatar="+AssetDatabase.GetAssetPath(avatar.avatar));
        }
        foreach(var pair in swaps){
            pair.Key.sharedMesh=pair.Value;
            Mark(pair.Key);
        }
    }
    static Material Copy(Material old,string name){
        var dest=Root+"Materials/"+name+".mat";var clone=AssetDatabase.LoadAssetAtPath<Material>(dest);
        if(!clone){clone=new Material(old);AssetDatabase.CreateAsset(clone,dest);}
        else clone.CopyPropertiesFromMaterial(old);
        return clone;
    }
    static void Buildings(StringBuilder log){
        var map=new Dictionary<Material,Material>();
        foreach(var name in MaterialNames){
            var original=AssetDatabase.LoadAssetAtPath<Material>("Assets/new/Prefabs/Materials/1-KB3D_SOL_"+name+".mat");
            Check(original,name);
            var c=Copy(original,"Court_"+name);
            var so=new SerializedObject(c);var props=so.FindProperty("m_SavedProperties.m_TexEnvs");
            int slots=0;
            for(int i=0;i<props.arraySize;i++){
                var p=props.GetArrayElementAtIndex(i).FindPropertyRelative("second.m_Texture");
                var t=p.objectReferenceValue as Texture;
                if(!t||!t.name.StartsWith("KB3D_SOL_"+name+"_"))continue;
                bool hi=(name=="BrickworkAncientBigFlat"||name=="TrimAncientDecorDetails")&&!t.name.EndsWith("_emissive");
                var dest=Root+"Textures/"+t.name+(hi?"_Court2K.png":"_Court1K.png");
                var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(dest);Check(tex,dest);
                p.objectReferenceValue=tex;slots++;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            Check(slots>=2,"Missing maps "+name);
            c.enableInstancing=true;EditorUtility.SetDirty(c);AssetDatabase.SaveAssetIfDirty(c);map.Add(original,c);
            log.AppendLine(c.name+" slots="+slots+" instancing="+c.enableInstancing);
        }
        int count=0;
        foreach(var r in SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<MeshRenderer>(true))){
            var ms=r.sharedMaterials;bool changed=false;
            for(int i=0;i<ms.Length;i++)if(ms[i] && map.TryGetValue(ms[i],out var copy)){ms[i]=copy;changed=true;}
            if(changed){r.sharedMaterials=ms;Mark(r);++count;}
        }
        log.AppendLine("courtyard renderer overrides="+count);
        var sky=AssetDatabase.LoadAssetAtPath<Material>("Assets/EnvironmentStudy/Sky_NightGalaxy.mat");
        // The 512-face conversion lost the point stars in the matched sky pass. Keep the original HDR on the courtyard copy.
        var cube=sky.GetTexture("_Tex") as Cubemap;
        Check(cube&&sky&&sky.HasProperty("_Tex"),"missing skybox or cubemap");
        var custom=Copy(sky,"Court_NightGalaxy");
        custom.shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Lobby/Phase5/Polished/Materials/CourtNight.shader");
        custom.SetTexture("_Tex",cube);
        EditorUtility.SetDirty(custom);AssetDatabase.SaveAssetIfDirty(custom);RenderSettings.skybox=custom;
        log.AppendLine("Sky face="+cube.width+" "+cube.graphicsFormat+" exposure="+custom.GetFloat("_Exposure")+" rotation="+custom.GetFloat("_Rotation"));
    }
    public static string Bind(){
        Guard();var scene=SceneManager.GetActiveScene();Check(!scene.isDirty,"Check unsaved courtyard edits");
        var log=new StringBuilder();ModelsToScene(log);CourtyardPolishUIBinding.Apply();
        var panel=Object.FindFirstObjectByType<SelectPanel>(FindObjectsInactive.Include);
        foreach(var comp in panel.GetComponentsInChildren<Component>(true))if(comp)Mark(comp);
        CourtyardPolishAudioBinding.Apply();Buildings(log);
        EditorSceneManager.MarkSceneDirty(scene);
        File.WriteAllText("Captures/Phase5/Polish/Setup.txt",log.ToString());
        return log.ToString();
    }
    public static string Verify(bool save=false){
        Guard();var scene=SceneManager.GetActiveScene();
        var log=new StringBuilder();
        var roots=scene.GetRootGameObjects();
        int missing=roots.SelectMany(go=>go.GetComponentsInChildren<Transform>(true)).Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
        Check(missing==0,"Missing scripts="+missing);
        foreach(var a in roots.SelectMany(g=>g.GetComponentsInChildren<Animator>(true))){
            int i=Array.IndexOf(Names,a.name);
            bool original=a.name=="Villager_Stargazer"||a.name=="Villager_Elder"||a.name=="LobbyPlayerBody";
            if(i<0&&!original)continue;
            Check(a.avatar && a.avatar.isValid && a.isHuman && a.runtimeAnimatorController,a.name+" animator");
            var meshes=a.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach(var sm in meshes){
                var f=AssetDatabase.GetAssetPath(sm.sharedMesh);
                Check(original?!f.StartsWith(Root):f==ModelPath(i),a.name+"/"+sm.name+" "+f);
                Check(sm.bones.All(x=>x)&&sm.sharedMaterials.All(x=>x),sm.name+" missing bone or material");
            }
            log.AppendLine(a.name+" count="+meshes.Length+" "+a.runtimeAnimatorController.name+" "+AssetDatabase.GetAssetPath(meshes[0].sharedMesh));
        }
        var audio=Object.FindFirstObjectByType<CourtyardPolishAudio>();
        var ui=Object.FindFirstObjectByType<CourtyardPolishUI>();
        Check(audio&&audio.guidePalm&&audio.lobby&&audio.mirror&&audio.ambience&&ui&&ui.orientationPanel,"Missing courtyard setup");
        var all=roots.SelectMany(o=>o.GetComponentsInChildren<MeshRenderer>(true)).SelectMany(r=>r.sharedMaterials).Where(m=>m&&AssetDatabase.GetAssetPath(m).StartsWith(Root+"Materials/Court_")).ToArray();
        Check(all.Distinct().Count()==5,"Materials count "+all.Length);
        log.AppendLine("Material slots="+all.Length+" sky="+RenderSettings.skybox.name+" missing="+missing);
        foreach(var v in new[]{audio.demo,audio.touch,audio.opening,audio.recover,audio.ambience}){
            Check(v.clip && v.clip.frequency==48000 && v.clip.channels==1 && v.dopplerLevel==0,v.name);
            log.AppendLine(v.clip.name+" "+v.clip.length+"s "+v.spatialBlend+" "+v.minDistance+"-"+v.maxDistance+"m loop="+v.loop);
        }
        if(save)Check(EditorSceneManager.SaveScene(scene,ScenePath),"courtyard save failed");
        File.WriteAllText("Captures/Phase5/Polish/Verify.txt",log.ToString());
        return log.ToString();
    }
}
