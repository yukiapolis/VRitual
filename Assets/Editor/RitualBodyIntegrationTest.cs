using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

// Editor-only test routing: production Select and build settings are unchanged.
[InitializeOnLoad]
public static class RitualBodyIntegrationTest
{
    private const string Entry="Assets/Scenes/Diagnostics/RitualBodyTestEntry.unity";
    private const string Ritual="Assets/Scenes/Diagnostics/RitualBodyIntegration.unity";
    private const string Prior="VRitual.BodyIntegration.PriorEntry";
    static RitualBodyIntegrationTest(){ SceneManager.sceneLoaded+=OnLoaded; }
    private static void OnLoaded(Scene scene,LoadSceneMode mode)
    {
        if(!Application.isPlaying)return;
        if(scene.path==Ritual)
        {
            // Navigation is outside this paused hand-ownership test (known NavMesh issue).
            foreach(var nav in Objects(scene).Select(t=>t.GetComponent<NPCNavController>()).Where(n=>n)) nav.enabled=false;
            return;
        }
        if(scene.path!=Entry)return;
        var panel=Objects(scene).Select(t=>t.GetComponent<SelectPanel>()).First(p=>p);
        panel.MaleBtn.onClick.RemoveAllListeners();panel.WomanBtn.onClick.RemoveAllListeners();
        panel.MaleBtn.onClick.AddListener(()=>Choose(Gender.Male));
        panel.WomanBtn.onClick.AddListener(()=>Choose(Gender.Woman));
        Debug.Log("[BodyIntegration] Test menu ready; buttons route to ritual copy only.");
    }
    private static void Choose(Gender gender)
    {
        if(RitualSession.HasSelection)return;
        RitualSession.SelectRole(gender);
        EditorSceneManager.LoadSceneInPlayMode(Ritual,new LoadSceneParameters(LoadSceneMode.Single));
    }
    [MenuItem("Tools/VRitual/Integration/Prepare Body Integration Test")]
    public static void Prepare()
    {
        if(Application.isPlaying)throw new Exception("Stop Play first.");
        foreach(var pair in new[]{new[]{"Assets/Scenes/Select.unity",Entry},new[]{"Assets/Scenes/Main.unity",Ritual}})
        {
            if(AssetDatabase.LoadAssetAtPath<SceneAsset>(pair[1]))throw new Exception("Integration copy already exists; refusing to overwrite.");
            if(!AssetDatabase.CopyAsset(pair[0],pair[1]))throw new Exception("Cannot create test copy.");
        }
        var scene=EditorSceneManager.OpenScene(Ritual,OpenSceneMode.Additive);
        var objects=Objects(scene);
        var role=objects.Select(t=>t.GetComponent<PublicAtribuite>()).First(r=>r);
        var player=objects.Select(t=>t.GetComponent<PlayerController>()).First(p=>p);
        var flow=objects.Select(t=>t.GetComponent<StepController>()).First(p=>p);
        // Keep the copied ritual paused so setup tests do not start unattended interactions.
        flow.enabled=false;
        var rig=player.playerRigRoot;
        var left=rig.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Left Controller");
        var right=rig.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Right Controller");
        foreach(var gender in new[]{Gender.Male,Gender.Woman})
        {
            string donorPath=gender==Gender.Male?"Assets/Scenes/Diagnostics/MaleHandsTest.unity":"Assets/Scenes/Diagnostics/FemaleHandsTest.unity";
            var donor=EditorSceneManager.OpenScene(donorPath,OpenSceneMode.Additive);
            try
            {
                var source=Objects(donor).First(t=>t.name==(gender==Gender.Male?"MaleHandsPreviewBody":"FemaleHandsPreviewBody"));
                var target=gender==Gender.Male?role.PlayerMaleModel:role.PlayerWomanModel;
                foreach(var from in source.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var relative=AnimationUtility.CalculateTransformPath(from.transform,source);
                    var to=target.transform.Find(relative)?.GetComponent<SkinnedMeshRenderer>();
                    if(!to)throw new Exception("Missing body mesh: "+relative);
                    to.sharedMesh=from.sharedMesh;to.shadowCastingMode=from.shadowCastingMode;
                }
                var binding=target.AddComponent<FemaleHandTrackingPreview>();
                binding.ik=target.GetComponent<UniversalIKController>();
                binding.ik.ikSmoothDuration=0.05f;
                binding.leftController=left;binding.rightController=right;
                // Body scale/position stays specific to this ritual rig; never copy courtyard eye height.
            }
            finally{EditorSceneManager.CloseScene(donor,true);}
        }
        foreach(var controller in new[]{left,right})
        {
            var visual=controller.GetComponentsInChildren<Transform>(true).First(t=>t.name.EndsWith("Controller Visual"));
            foreach(var r in visual.GetComponentsInChildren<Renderer>(true).Where(r=>!(r is LineRenderer)))r.enabled=false;
        }
        EditorSceneManager.SaveScene(scene);
        EditorSceneManager.CloseScene(scene,true);
        SessionState.SetString(Prior,EditorSceneManager.playModeStartScene?AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene):"");
        EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(Entry);
        Debug.Log("[BodyIntegration] Copies ready; production scenes and build settings unchanged. Ritual progression paused in test.");
    }
    [MenuItem("Tools/VRitual/Integration/Choose Girl")]
    public static void Girl()=>Press(Gender.Woman);
    [MenuItem("Tools/VRitual/Integration/Choose Boy")]
    public static void Boy()=>Press(Gender.Male);
    private static void Press(Gender gender)
    {
        if(!Application.isPlaying || SceneManager.GetActiveScene().path!=Entry)throw new Exception("Play test entry first.");
        var panel=Object.FindFirstObjectByType<SelectPanel>();
        if(gender==Gender.Male)panel.MaleBtn.onClick.Invoke();else panel.WomanBtn.onClick.Invoke();
    }
    [MenuItem("Tools/VRitual/Integration/Check Body And Hand Ownership")]
    public static void Check()
    {
        if(!Application.isPlaying || SceneManager.GetActiveScene().path!=Ritual)throw new Exception("Select a role in test first.");
        var objects=Objects(SceneManager.GetActiveScene());
        var role=Object.FindFirstObjectByType<PublicAtribuite>();
        var player=Object.FindFirstObjectByType<PlayerController>();
        var body=role.CurrentGender==Gender.Male?role.PlayerMaleModel:role.PlayerWomanModel;
        var other=role.CurrentGender==Gender.Male?role.PlayerWomanModel:role.PlayerMaleModel;
        var binding=body.GetComponent<FemaleHandTrackingPreview>();
        var ik=body.GetComponent<UniversalIKController>();
        var pose=new SerializedObject(player.poseController);
        if(!RitualSession.HasSelection || role.CurrentGender!=RitualSession.SelectedGender || role.enableRuntimeSwitch ||
            !body.activeInHierarchy || other.activeSelf || player.playerAnimator!=body.GetComponent<Animator>() ||
            player.playerIK!=ik || player.playerVisualRoot!=body.transform ||
            pose.FindProperty("playerAnimator").objectReferenceValue!=player.playerAnimator ||
            !binding.LeftTarget || !binding.RightTarget || !ik.enableLeftHandIK || !ik.enableRightHandIK ||
            ik.leftHandTarget!=binding.LeftTarget || ik.rightHandTarget!=binding.RightTarget)
            throw new Exception("[BodyIntegration] Role/body/tracking binding mismatch.");
        Debug.Log($"[BodyIntegration] PASS role={role.CurrentGender}; correct visible body, animator, pose driver and left/right tracked targets in ritual copy.");
        if(role.CurrentGender!=Gender.Male)return;
        foreach(var state in objects.Select(t=>t.GetComponent<MonoBehaviour>()).Where(s=>s is State_2 || s is State_6))
        {
            var type=state.GetType();var field=type.GetField("PlayerIK");
            var saved=field.GetValue(state);var savedL=ik.leftHandTarget;var savedR=ik.rightHandTarget;
            bool enabledL=ik.enableLeftHandIK,enabledR=ik.enableRightHandIK;
            float rotL=ik.leftHandRotationWeight,rotR=ik.rightHandRotationWeight;
            var method=type.GetMethod("SetPlayerIKHandTargets",BindingFlags.Instance|BindingFlags.NonPublic);
            try
            {
                field.SetValue(state,ik);
                for(int repeat=0;repeat<2;repeat++)
                {
                    method.Invoke(state,new object[]{true});
                    var ritualL=ik.leftHandTarget;var ritualR=ik.rightHandTarget;
                    binding.RefreshHandOwnership();
                    if(!ritualL || !ritualR || binding.TracksLeftWrist || binding.TracksRightWrist ||
                        ik.leftHandTarget!=ritualL || ik.rightHandTarget!=ritualR)
                        throw new Exception("Ritual did not retain both hands: "+type.Name);
                    var wristL=player.playerAnimator.GetBoneTransform(HumanBodyBones.LeftHand);
                    var wristR=player.playerAnimator.GetBoneTransform(HumanBodyBones.RightHand);
                    var oldL=wristL.rotation;var oldR=wristR.rotation;
                    var ritualRotationL=Quaternion.Euler(15,25,35);var ritualRotationR=Quaternion.Euler(35,15,25);
                    try
                    {
                        wristL.rotation=ritualRotationL;wristR.rotation=ritualRotationR;
                        binding.ApplyWristRotations();
                        if(Quaternion.Angle(wristL.rotation,ritualRotationL)>0.1f || Quaternion.Angle(wristR.rotation,ritualRotationR)>0.1f)
                            throw new Exception("Tracking overwrote ritual wrist rotation: "+type.Name);
                    }
                    finally{wristL.rotation=oldL;wristR.rotation=oldR;}
                    method.Invoke(state,new object[]{false});
                    binding.RefreshHandOwnership();
                    if(!binding.TracksLeftWrist || !binding.TracksRightWrist || ik.leftHandTarget!=savedL || ik.rightHandTarget!=savedR)
                        throw new Exception("Tracked hands not restored after ritual: "+type.Name);
                }
                // A one-hand action must leave the other hand independently tracked.
                var leftOnly=(Transform)type.GetField("PlayerLeftHandTarget").GetValue(state);
                ik.SetHandTarget(true,leftOnly,true,0);
                binding.RefreshHandOwnership();
                if(binding.TracksLeftWrist || !binding.TracksRightWrist)throw new Exception("Independent hand ownership failed.");
                ik.SetHandTarget(true,leftOnly,false,0);binding.RefreshHandOwnership();
                Debug.Log($"[BodyIntegrationOwnership] PASS {type.Name}: two repeated takeovers, no competing wrist writes, restored tracked targets, independent hand release.");
            }
            finally
            {
                field.SetValue(state,saved);
                ik.SetHandTarget(true,savedL,enabledL,rotL);ik.SetHandTarget(false,savedR,enabledR,rotR);
            }
        }
    }
    [MenuItem("Tools/VRitual/Integration/Use Existing Test Entry")]
    public static void UseExisting()
    {
        if(Application.isPlaying)throw new Exception("Stop Play first.");
        if(!AssetDatabase.LoadAssetAtPath<SceneAsset>(Entry))throw new Exception("Prepare integration copies first.");
        string current=EditorSceneManager.playModeStartScene?AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene):"";
        if(current!=Entry)SessionState.SetString(Prior,current);
        EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(Entry);
    }
    [MenuItem("Tools/VRitual/Integration/Restore Normal Play Entry")]
    public static void Restore()
    {
        if(Application.isPlaying)throw new Exception("Stop Play first.");
        string path=SessionState.GetString(Prior,"Assets/Scenes/Select.unity");
        EditorSceneManager.playModeStartScene=string.IsNullOrEmpty(path)?null:AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
    }
    private static Transform[] Objects(Scene scene)=>scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
}
