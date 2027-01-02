using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;

public static class CourtyardMotionSetup
{
    const string Src="Assets/Models/Human/Lobby/";
    const string Dest="Assets/Lobby/Animators/";
    const string Prefab="Assets/CourtyardMotion/Resources/CourtyardCast.prefab";
    static AnimationClip Clip(string path)
    {
        var c=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(x=>!x.name.StartsWith("__preview__"));
        if (!c || !c.humanMotion) throw new Exception("Missing Humanoid clip: "+path);
        return c;
    }
    static AnimationClip Import(string name, bool loop)
    {
        string path=Src+name+".fbx";
        var m=AssetImporter.GetAtPath(path) as ModelImporter;
        if(!m) throw new FileNotFoundException(path);
        m.importAnimation=true;
        m.animationType=ModelImporterAnimationType.Human;
        m.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
        m.importCameras=false; m.importLights=false;
        m.SaveAndReimport();
        m=(ModelImporter)AssetImporter.GetAtPath(path);
        var clips=m.defaultClipAnimations;
        if(clips.Length!=1) throw new Exception("Expected a single take: "+path);
        var a=clips[0];
        a.name=name; a.loopTime=loop; a.loopPose=loop;
        a.lockRootRotation=a.lockRootHeightY=a.lockRootPositionXZ=true;
        a.keepOriginalOrientation=a.keepOriginalPositionY=a.keepOriginalPositionXZ=true;
        if(name=="Elder_Rise"){a.keepOriginalPositionY=false;a.heightFromFeet=true;}
        m.clipAnimations=clips;
        m.SaveAndReimport();
        return Clip(path);
    }

    static AnimatorController Build(string name,AnimationClip rest, AnimationClip point=null,
        AnimationClip listen=null, AnimationClip rise=null, AnimationClip down=null, AnimationClip wave=null)
    {
        string path=Dest+name+".controller";
        var c=AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if(!c) c=AnimatorController.CreateAnimatorControllerAtPath(path);
        var graph=c.layers[0].stateMachine;
        var idle=graph.states.Select(x=>x.state).FirstOrDefault(x=>x.name=="Loop")??graph.AddState("Loop",new Vector3(260,50));
        idle.motion=rest; graph.defaultState=idle;
        void Add(string id,AnimationClip clip,int row,float speed=1f)
        {
            if(!clip)return;
            var state=graph.AddState(id,new Vector3(540,50+row*75));
            state.motion=clip; state.speed=speed;
        }
        Add("Point",point,0); Add("Nod",listen,1);
        Add("Rise",rise,2,1.35f); Add("Return",down,3,down==rise?-1.35f:1.35f);
        if(wave)
        {
            c.AddParameter("Wave",AnimatorControllerParameterType.Trigger);
            var w=graph.AddState("Wave",new Vector3(540,50));w.motion=wave;
            var t=idle.AddTransition(w);t.hasExitTime=false;t.duration=.06f;t.AddCondition(AnimatorConditionMode.If,0,"Wave");
            t=w.AddTransition(idle);t.hasExitTime=true;t.exitTime=.93f;t.duration=.07f;
        }
        EditorUtility.SetDirty(idle);EditorUtility.SetDirty(graph);EditorUtility.SetDirty(c);
        return c;
    }

    [MenuItem("Tools/VRitual/Courtyard/Install NPC motions")]
    public static void Install()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Exit Play Mode first");
        if(File.Exists(Prefab)) { Debug.Log("CourtyardCast already installed.");return; }
        Directory.CreateDirectory(Dest);
        Directory.CreateDirectory(Path.GetDirectoryName(Prefab));
        AssetDatabase.Refresh();
        foreach(string name in new[]{"Guide_Lobby","Villager_Talk_F","Villager_Talk_M","Elder_Meditate","Stargazer"})
        {
            var c=AssetDatabase.LoadAssetAtPath<AnimatorController>(Dest+name+".controller");
            if(!c)continue;
            var g=c.layers[0].stateMachine;
            if(c.layers.Length!=1||c.parameters.Length!=0||g.states.Length!=1||g.states[0].state.name!="Loop"||
                g.states[0].state.transitions.Length!=0||g.stateMachines.Length>0||g.anyStateTransitions.Length>0)
                throw new Exception("Review non-placeholder controller before installing: "+name);
        }
        var guide=Import("Guide_Idle",true);var meditate=Import("Elder_Meditate",true);
        var a=Import("Villager_Talk_F",true);var b=Import("Villager_Talk_M",true);
        var nod=Import("Villager_Nod",true);var point=Import("Villager_Point",false);
        var lie=Import("Stargazer_Lying",true);var stand=Import("Elder_Rise",false);
        var up=Import("Stargazer_Rise",false);
        var down=AssetDatabase.LoadAllAssetsAtPath("Assets/Models/Human/Idle To Situp.fbx").OfType<AnimationClip>().Single(x=>x.humanMotion&&x.name=="mixamo.com");
        var wave=Clip("Assets/MoCapCentral/MC_Idles/Animations/Greet/MCU_am_Stand_Idle_Greet_03_Wave.FBX");
        var temp=new GameObject("CourtyardCast");
        try
        {
            var cast=temp.AddComponent<CourtyardCast>();
            cast.guide=Build("Guide_Lobby",guide,wave:wave);
            cast.female=Build("Villager_Talk_F",a,point,nod);
            cast.male=Build("Villager_Talk_M",b,point,nod);
            cast.elder=Build("Elder_Meditate",meditate,point,rise:stand,down:stand);
            cast.gazer=Build("Stargazer",lie,point,rise:up,down:down);
            cast.stool=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/RitualProps/CeremonialStool.fbx");
            if(!PrefabUtility.SaveAsPrefabAsset(temp,Prefab))throw new Exception("Could not save cast");
            foreach(var c in new[]{cast.guide,cast.female,cast.male,cast.elder,cast.gazer}) AssetDatabase.SaveAssetIfDirty(c);
            Debug.Log("Courtyard NPC motions installed. Preview in Play Mode.");
        }
        finally { UnityEngine.Object.DestroyImmediate(temp); }
    }
}

