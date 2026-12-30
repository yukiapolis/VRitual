using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Read-only observer, active only while Art37Full is running.
public sealed class B37Live
{
    readonly string folder, file;
    int last=-1, state;
    bool button;
    float start;
    bool entered, left, right, resting, seenMirror;
    readonly HashSet<string> photos = new HashSet<string>();
    RitualOpeningPreview host;
    RitualSeatedHostHands hands, maleHands;
    string lastHands;
    float restingSince;
    int sessions, sampled;
    RitualWashPreview wash;
    RitualHostGazeController gm, gf;
    LobbyOrientation lobby;
    static readonly int Down=Animator.StringToHash("CrossSeat_Down"), Up=Animator.StringToHash("CrossSeat_Up"),
        Sit=Animator.StringToHash("SitDown");
    public B37Live(string path)
    {
        folder=path+"/";
        file=folder+"visuals.txt";
        File.WriteAllText(file,"Unity "+Application.unityVersion+" visual observer\n");
    }
    void Log(string text)=>File.AppendAllText(file,$"[{Time.time:F3}] {text}\n");
    static bool IsSeat(int id)=> id==Down || id==Up || id==Sit;
    string Name(int id)=>id==Down?"Down":id==Up?"Up":id==Sit?"Idle":"other";
    void Check(Scene scene)
    {
        int n=0;
        foreach(var t in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true))){
            int count=GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
            if(count==0)continue;
            string path=t.name;
            for(var p=t.parent;p;p=p.parent)path=p.name+"/"+path;
            Log($"Missing script x{count}: {path} (active={t.gameObject.activeInHierarchy})");
            n+=count;
        }
        Log($"{scene.name} missingScripts={n}");
    }
    public void Observe()
    {
        if(Time.frameCount==last)return;
        last=Time.frameCount;
        var scene=SceneManager.GetActiveScene();
        if(scene.path==B37Dunes.Courtyard){
            if(!lobby) lobby=Object.FindFirstObjectByType<LobbyOrientation>();
            if(!lobby)return;
            if(!entered){entered=true;Check(scene);}
            if(!seenMirror && lobby.Flow.Stage==LobbyMirrorFlow.Step.Observe){
                var result=B37DunesEditor.Reflection(folder,"Observe-mirror");
                if(result.StartsWith("Mirror RT")){seenMirror=true;Log(result);ScreenCapture.CaptureScreenshot(folder+"Observe.png");}
            }
            return;
        }
        if(scene.path!=RitualPlayModeEntry.Ceremony)return;
        if(!host){
            host=Object.FindFirstObjectByType<RitualOpeningPreview>();
            if(!host)return;
            Check(scene);
            wash=Object.FindFirstObjectByType<RitualWashPreview>();
            gf=host.female.GetComponentInChildren<RitualHostGazeController>(true);
            gm=host.male.GetComponentInChildren<RitualHostGazeController>(true);
        }
        var a=host.femaleVisible;
        if(!a || !a.isActiveAndEnabled || !a.isInitialized)return;
        if(!hands) hands=a.GetComponent<RitualSeatedHostHands>();
        if(!maleHands)maleHands=host.maleVisible.GetComponent<RitualSeatedHostHands>();
        if(maleHands){
            var ownership="L="+maleHands.LeftResting+" R="+maleHands.RightResting;
            if(ownership!=lastHands){
                Log($"Man hands {ownership} sit={host.maleVisible.GetBool("Sit")} wash={wash?.Stage}");
                lastHands=ownership;
                if(maleHands.LeftResting && maleHands.RightResting)
                {
                    restingSince=Time.time; sessions++; sampled=0;
                }
            }
        }
        if(maleHands && maleHands.LeftResting && maleHands.RightResting && sessions>0 &&
           sampled<3 && Time.time-restingSince >= (sampled==0?.95f:sampled==1?1.55f:2.5f)){
            var man=host.maleVisible;
            string sample="Seat"+sessions+"-"+(++sampled);
            using(var fit=new B38Fit(man,folder+sample+".tsv"))fit.Sample(Time.frameCount);
            Log($"{sample} at {Time.time-restingSince:F3}s");
            if(sessions==2 && sampled==2){
                var p=(man.GetBoneTransform(HumanBodyBones.Hips).position+a.GetBoneTransform(HumanBodyBones.Hips).position)*.5f+Vector3.up*.39f;
                var front=(host.female.forward+host.male.forward).normalized;
                B37Bench.Photo(folder+"Pair-Angle.png",p+Quaternion.AngleAxis(-15f,Vector3.up)*front*2.15f+Vector3.up*.32f,p,54);
            }
        }
        if(host.Stage=="Conversation" && host.FirstExchangeSeconds>1.3f && photos.Add("Chair")){
            var m=host.maleVisible;
            var restHands=m.GetComponent<RitualSeatedHostHands>();
            Log($"Male resting with ownership L={restHands.LeftResting} R={restHands.RightResting}");
            using(var fit=new B38Fit(m,folder+"chair.tsv"))fit.Sample(Time.frameCount);
            var pair=(m.GetBoneTransform(HumanBodyBones.Hips).position+a.GetBoneTransform(HumanBodyBones.Hips).position)*.5f+Vector3.up*.38f;
            B37Bench.Photo(folder+"Pair.png",pair+(host.female.forward+host.male.forward).normalized*2.9f+Vector3.up*.32f,pair,41f);
            var p=m.GetBoneTransform(HumanBodyBones.Hips).position;
            var f=Vector3.ProjectOnPlane(m.transform.forward,Vector3.up).normalized;
            var center=p+f*.23f+Vector3.up*.21f;
            B37Bench.Photo(folder+"Knees.png",center+f*1.29f+Vector3.up*.41f,center,41);
            B37Bench.Photo(folder+"Knees-Side.png",center+Quaternion.AngleAxis(-68f,Vector3.up)*f*1.32f+Vector3.up*.15f,center,42);
        }
        var info=a.GetCurrentAnimatorStateInfo(0);
        int id=info.shortNameHash;
        bool buttonNow=a.GetBool(Sit);
        if(buttonNow!=button){button=buttonNow;start=Time.time; Log($"request sit={button}");}
        bool rest=hands && (hands.LeftResting||hands.RightResting);
        if((state!=id && (IsSeat(state)||IsSeat(id)))||rest!=resting)
            Log($"{Name(state)} -> {Name(id)} rest={rest} sit={a.GetBool(Sit)} hipY={a.GetBoneTransform(HumanBodyBones.Hips).position.y-a.transform.position.y:F3} pos={a.transform.position:F3} requestAge={Time.time-start:F3}");
        if(id==Down && rest)throw new System.Exception("Resting IK took ownership during descent");
        state=id;resting=rest;
        if(!left && gm && gm.BlinkAmount>.85f){left=true;Log($"Man blink closure={gm.BlinkAmount:F3}");}
        if(!right && gf && gf.BlinkAmount>.85f){right=true;Log($"Woman blink closure={gf.BlinkAmount:F3}");}
        // One still per phase in addition to the precise raw-frame preview.
        if(id==Down && info.normalizedTime>=.414f && info.normalizedTime<.56f) Photo("Live-Down",a,info);
        if(id==Down && info.normalizedTime>=.61f && info.normalizedTime<.81f) Photo("Live-Fold",a,info);
        if(id==Sit && hands && hands.LeftResting && hands.RightResting && info.normalizedTime>.5f) Photo("Live-Sit",a,info);
        if(id==Up && info.normalizedTime>=.45f && info.normalizedTime<.7f) Photo("Live-Up",a,info);
    }
    void Photo(string label, Animator a, AnimatorStateInfo info)
    {
        if(!photos.Add(label))return;
        Vector3 head=a.GetBoneTransform(HumanBodyBones.Head).position;
        Vector3 center=(head+a.transform.position)*.5f+Vector3.up*.085f;
        Vector3 normal=Quaternion.AngleAxis(-14f,Vector3.up)*Vector3.ProjectOnPlane(a.transform.forward,Vector3.up).normalized;
        Log($"{label} normalized={info.normalizedTime:F4} rest={resting}");
        B37Bench.Photo(folder+label+".png",center+normal*((head.y-a.transform.position.y)*1.58f+.48f)+Vector3.up*.28f,center,41);
    }
}
