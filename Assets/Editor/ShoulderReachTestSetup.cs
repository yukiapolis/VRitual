using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

public static class ShoulderReachTestSetup
{
    private const string Path="Assets/Scenes/Diagnostics/ShoulderReachTest.unity";
    private const string Prior="VRitual.ShoulderReach.PriorEntry";
    [MenuItem("Tools/VRitual/Shoulders/Prepare Shoulder Marker Test")]
    public static void Prepare()
    {
        if(Application.isPlaying || SceneManager.GetSceneByPath(Path).isLoaded)throw new Exception("Stop or close previous shoulder test first.");
        if(AssetDatabase.LoadAssetAtPath<SceneAsset>(Path))throw new Exception("Refusing to overwrite existing test.");
        if(!AssetDatabase.CopyAsset("Assets/Scenes/Diagnostics/MaleHandsTest.unity",Path))throw new Exception("Cannot copy hand-test scene.");
        var scene=EditorSceneManager.OpenScene(Path,OpenSceneMode.Additive);
        var all=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
        var player=all.First(t=>t.name=="MaleHandsPreviewBody");
        var actor=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/albatross/unisex-walking.fbx"),scene);
        actor.name="ShoulderTestHost";
        actor.transform.SetPositionAndRotation(player.position+player.forward*0.4f,Quaternion.LookRotation(-player.forward));
        actor.transform.localScale=player.lossyScale;
        var animator=actor.GetComponent<Animator>();if(!animator)animator=actor.AddComponent<Animator>();
        animator.avatar=AssetDatabase.LoadAllAssetsAtPath("Assets/albatross/unisex-walking.fbx").OfType<Avatar>().First();
        animator.runtimeAnimatorController=AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Models/Human/Npc_男.controller");
        animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        animator.Rebind();animator.Update(0);
        var gate=actor.AddComponent<ShoulderReachPreview>();
        gate.hands=player.GetComponent<FemaleHandTrackingPreview>();gate.playerAnimator=player.GetComponent<Animator>();
        gate.leftGoal=Goal(animator.GetBoneTransform(HumanBodyBones.RightUpperArm),actor.transform.forward,"PlayerLeftHandGoal_NpcRightShoulder",scene);
        gate.rightGoal=Goal(animator.GetBoneTransform(HumanBodyBones.LeftUpperArm),actor.transform.forward,"PlayerRightHandGoal_NpcLeftShoulder",scene);
        if(!AssetDatabase.IsValidFolder("Assets/Scenes/Diagnostics/ShoulderMaterials"))AssetDatabase.CreateFolder("Assets/Scenes/Diagnostics","ShoulderMaterials");
        gate.waitingMaterial=Material("Waiting",new Color(1,0.62f,0.12f));
        gate.readyMaterial=Material("HandReady",new Color(0.1f,0.75f,1));
        gate.completeMaterial=Material("Complete",new Color(0.15f,1,0.4f));
        gate.leftMarker=Marker(gate.leftGoal,gate.waitingMaterial,scene);
        gate.rightMarker=Marker(gate.rightGoal,gate.waitingMaterial,scene);
        var text=new GameObject("ShoulderTestInstruction");SceneManager.MoveGameObjectToScene(text,scene);
        text.transform.SetPositionAndRotation((gate.leftGoal.position+gate.rightGoal.position)/2+actor.transform.forward*0.03f-Vector3.up*0.05f,player.rotation);
        text.transform.localScale=Vector3.one*0.05f;
        var tmp=text.AddComponent<TextMeshPro>();tmp.font=TMP_Settings.defaultFontAsset;
        tmp.fontSize=3.6f;tmp.alignment=TextAlignmentOptions.Center;tmp.rectTransform.sizeDelta=new Vector2(12,4);
        tmp.text="Place both hands near the shoulder markers";gate.status=tmp;
        EditorSceneManager.SaveScene(scene);
        SessionState.SetString(Prior,EditorSceneManager.playModeStartScene?AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene):"");
        EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(Path);
        Debug.Log("[ShoulderReachTest] Independent test ready: 13cm tolerance, 1 second continuous hold. Markers shown immediately for this test; no invitation animation or ritual advancement.");
    }
    [MenuItem("Tools/VRitual/Shoulders/Adjust Test Reach And Text")]
    public static void Adjust()
    {
        if(Application.isPlaying)throw new Exception("Stop Play first.");
        var scene=SceneManager.GetSceneByPath(Path);if(!scene.isLoaded)throw new Exception("Open shoulder test first.");
        var all=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
        var player=all.First(t=>t.name=="MaleHandsPreviewBody");
        var actor=all.First(t=>t.name=="ShoulderTestHost");
        actor.position=player.position+player.forward*0.4f;
        var gate=actor.GetComponent<ShoulderReachPreview>();
        gate.status.fontSize=3.6f;
        gate.status.transform.position=(gate.leftGoal.position+gate.rightGoal.position)/2+actor.forward*0.03f-Vector3.up*0.05f;
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[ShoulderReachTest] Test host moved within virtual arm reach; instruction text enlarged. Production positions unchanged.");
    }
    private static Transform Goal(Transform bone,Vector3 forward,string name,Scene scene)
    {
        var go=new GameObject(name);SceneManager.MoveGameObjectToScene(go,scene);
        go.transform.position=bone.position+forward*0.07f;go.transform.SetParent(bone,true);return go.transform;
    }
    private static Renderer Marker(Transform target,Material material,Scene scene)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);SceneManager.MoveGameObjectToScene(go,scene);
        go.name="ShoulderMarker";Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(target,false);go.transform.localScale=Vector3.one;
        // Bone transforms inherit model scale; specify a 6cm world diameter.
        var scale=go.transform.lossyScale;go.transform.localScale=new Vector3(0.06f/scale.x,0.06f/scale.y,0.06f/scale.z);
        var r=go.GetComponent<Renderer>();r.sharedMaterial=material;return r;
    }
    private static Material Material(string name,Color color)
    {
        string path="Assets/Scenes/Diagnostics/ShoulderMaterials/"+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){var shader=Shader.Find("Standard");if(!shader)throw new Exception("Standard shader unavailable.");m=new Material(shader);AssetDatabase.CreateAsset(m,path);}
        m.color=color;m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",color*0.5f);return m;
    }
    [MenuItem("Tools/VRitual/Shoulders/Validate Shoulder Detection")]
    public static void Validate()
    {
        if(!Application.isPlaying || SceneManager.GetActiveScene().path!=Path)throw new Exception("Play shoulder test first.");
        var g=Object.FindFirstObjectByType<ShoulderReachPreview>();
        var left=g.leftGoal.position;var right=g.rightGoal.position;var away=left+Vector3.up*2;
        int events=0;UnityEngine.Events.UnityAction listener=()=>events++;
        g.onReached.AddListener(listener);
        try
        {
            g.ResetAttempt();g.Evaluate(2,true,left,away,left,away);Assert(!g.Completed && g.HeldTime==0,"one hand cannot finish");
            g.Evaluate(0.4f,true,left,right,left,right);Assert(!g.Completed && g.HeldTime>0,"partial hold");
            g.Evaluate(0.2f,true,away,right,away,right);Assert(g.HeldTime==0,"leaving resets timer");
            g.Evaluate(0.7f,true,left,right,left,right);g.Evaluate(0.4f,false,left,right,left,right);Assert(!g.Completed && g.HeldTime==0,"tracking loss resets timer");
            g.Evaluate(2,true,right,left,right,left);Assert(!g.Completed,"crossed hands rejected");
            g.Evaluate(2,true,left,right,away,right);Assert(!g.Completed,"controller alone cannot finish if visible hand is not there");
            g.Evaluate(0.6f,true,left,right,left,right);g.Evaluate(0.5f,true,left,right,left,right);g.Evaluate(2,true,left,right,left,right);
            Assert(g.Completed && events==1,"continuous hold completes once");
            Debug.Log("[ShoulderReachTest] PASS: one hand, interrupted hold, tracking loss, crossed hands, visible-hand check, continuous hold and one completion event.");
        }
        finally{g.onReached.RemoveListener(listener);g.ResetAttempt();}
    }
    [MenuItem("Tools/VRitual/Shoulders/Validate Actual Hand Reach")]
    public static void ValidateReach()
    {
        if(!Application.isPlaying || SceneManager.GetActiveScene().path!=Path)throw new Exception("Play shoulder test first.");
        var g=Object.FindFirstObjectByType<ShoulderReachPreview>();var b=g.hands;var a=g.playerAnimator;
        var l=b.leftController;var r=b.rightController;
        var lp=l.position;var rp=r.position;var lr=l.rotation;var rr=r.rotation;
        var drivers=new[]{l,r}.SelectMany(t=>t.GetComponents<Behaviour>()).Where(d=>d.GetType().Name=="TrackedPoseDriver").ToArray();
        var flags=drivers.Select(d=>d.enabled).ToArray();
        try
        {
            foreach(var driver in drivers)driver.enabled=false;
            l.SetPositionAndRotation(g.leftGoal.position,a.GetBoneTransform(HumanBodyBones.LeftHand).rotation);
            r.SetPositionAndRotation(g.rightGoal.position,a.GetBoneTransform(HumanBodyBones.RightHand).rotation);
            b.ApplyTargets();b.RefreshHandOwnership();
            for(int i=0;i<160;i++){a.Update(1f/60);b.ApplyWristRotations();}
            var visibleL=a.GetBoneTransform(HumanBodyBones.LeftHand).position;
            var visibleR=a.GetBoneTransform(HumanBodyBones.RightHand).position;
            float le=Vector3.Distance(visibleL,g.leftGoal.position),re=Vector3.Distance(visibleR,g.rightGoal.position);
            Debug.Log($"[ShoulderReachTest] reach measurements: leftError={le:F3}; rightError={re:F3}; player={b.transform.position:F3}; leftGoal={g.leftGoal.position:F3}; leftWrist={visibleL:F3}; leftShoulder={a.GetBoneTransform(HumanBodyBones.LeftUpperArm).position:F3}");
            g.ResetAttempt();
            g.Evaluate(0.5f,true,b.LeftTarget.position,b.RightTarget.position,visibleL,visibleR);
            Assert(!g.Completed,"actual hands must hold first");
            g.Evaluate(0.6f,true,b.LeftTarget.position,b.RightTarget.position,visibleL,visibleR);
            Assert(g.Completed,"actual IK hands must reach both shoulder zones");
            Debug.Log($"[ShoulderReachTest] PASS actual IK reach with simulated controllers: leftError={le:F3}m; rightError={re:F3}m; no ritual hand takeover.");
        }
        finally
        {
            g.ResetAttempt();l.SetPositionAndRotation(lp,lr);r.SetPositionAndRotation(rp,rr);
            for(int i=0;i<drivers.Length;i++)drivers[i].enabled=flags[i];
        }
    }
    private static void Assert(bool value,string message){if(!value)throw new Exception("[ShoulderReachTest] FAIL: "+message);}
    [MenuItem("Tools/VRitual/Shoulders/Use Existing Shoulder Test")]
    public static void UseExisting()
    {
        if(Application.isPlaying)throw new Exception("Stop Play first.");
        var current=EditorSceneManager.playModeStartScene?AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene):"";
        if(current!=Path)SessionState.SetString(Prior,current);
        EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(Path);
    }
    [MenuItem("Tools/VRitual/Shoulders/Close Shoulder Test")]
    public static void Close()
    {
        if(Application.isPlaying)throw new Exception("Stop Play first.");
        string prior=SessionState.GetString(Prior,"Assets/Scenes/Select.unity");
        EditorSceneManager.playModeStartScene=string.IsNullOrEmpty(prior)?null:AssetDatabase.LoadAssetAtPath<SceneAsset>(prior);
        var scene=SceneManager.GetSceneByPath(Path);if(scene.isLoaded)EditorSceneManager.CloseScene(scene,true);
    }
}
