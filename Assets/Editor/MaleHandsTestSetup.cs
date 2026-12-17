using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class MaleHandsTestSetup
{
    private const string Path = "Assets/Scenes/Diagnostics/MaleHandsTest.unity";
    private const string PriorEntry = "VRitual.MaleHandsTest.PriorEntry";
    [MenuItem("Tools/VRitual/Validation/Prepare Male Hands Test")]
    public static void Prepare()
    {
        if (Application.isPlaying) throw new System.Exception("Stop Play first.");
        if (SceneManager.GetSceneByPath(Path).isLoaded) throw new System.Exception("Test already open.");
        if (!AssetDatabase.IsValidFolder("Assets/Scenes/Diagnostics")) AssetDatabase.CreateFolder("Assets/Scenes", "Diagnostics");
        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(Path) && !AssetDatabase.CopyAsset("Assets/Scenes/Diagnostics/FemaleHandsTest.unity", Path)) throw new System.Exception("Cannot create male test copy.");
        var scene = EditorSceneManager.OpenScene(Path, OpenSceneMode.Additive);
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        var rig = all.First(t => t.name == "XR Origin (XR Rig)1");
        var left = all.First(t => t.name == "Left Controller");
        var right = all.First(t => t.name == "Right Controller");
        var old = all.FirstOrDefault(t => t.name == "FemaleHandsPreviewBody");
        if (old) Object.DestroyImmediate(old.gameObject);
        if (all.Any(t => t && t.name == "MaleHandsPreviewBody")) throw new System.Exception("Male body already configured.");
        var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/albatross/unisex-walking.fbx");
        var body = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
        body.name = "MaleHandsPreviewBody"; body.transform.SetParent(rig, false);
        body.transform.localPosition = new Vector3(0,0,-0.08f);
        body.transform.localRotation = Quaternion.identity;
        body.transform.localScale = Vector3.one * 0.1f;
        var a = body.GetComponent<Animator>(); if (!a) a = body.AddComponent<Animator>();
        a.avatar = AssetDatabase.LoadAllAssetsAtPath("Assets/albatross/unisex-walking.fbx").OfType<Avatar>().First();
        a.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Models/Human/Npc_男.controller");
        a.applyRootMotion = false; a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var ik = body.GetComponent<UniversalIKController>(); if (!ik) ik = body.AddComponent<UniversalIKController>();
        ik.ikSmoothDuration = 0.05f;
        // Reuse the isolated tracking prototype already verified on the female model.
        var binding = body.AddComponent<FemaleHandTrackingPreview>();
        binding.ik = ik; binding.leftController = left; binding.rightController = right;
        EditorSceneManager.SaveScene(scene);
        SessionState.SetString(PriorEntry, EditorSceneManager.playModeStartScene ? AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) : "");
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Path);
        Debug.Log("[MaleHandsTest] Isolated scene ready; Play enters test only.");
    }

    [MenuItem("Tools/VRitual/Validation/Check Male Hand Tracking")]
    public static void Check()
    {
        if (!Application.isPlaying || SceneManager.GetActiveScene().path != Path) throw new System.Exception("Play the isolated test scene first.");
        var binding = Object.FindFirstObjectByType<FemaleHandTrackingPreview>();
        if (!binding || !binding.LeftTarget || !binding.RightTarget) throw new System.Exception("Tracking has not initialized.");
        var a = binding.GetComponent<Animator>();
        if (binding.name != "MaleHandsPreviewBody" || !a.avatar || !a.avatar.isValid || !a.isHuman)
            throw new System.Exception("Male body/Avatar mismatch.");
        var l = binding.leftController; var r = binding.rightController;
        var lp = l.position; var rp = r.position; var lr = l.rotation; var rr = r.rotation;
        var drivers = new[] {l,r}.SelectMany(t => t.GetComponents<Behaviour>()).Where(b => b.GetType().Name == "TrackedPoseDriver").ToArray();
        var states = drivers.Select(d => d.enabled).ToArray();
        try
        {
            foreach (var driver in drivers) driver.enabled = false;
            var leftBone = a.GetBoneTransform(HumanBodyBones.LeftHand);
            var rightBone = a.GetBoneTransform(HumanBodyBones.RightHand);
            var forward = binding.transform.forward;
            var side = binding.transform.right;
            l.SetPositionAndRotation(a.GetBoneTransform(HumanBodyBones.LeftUpperArm).position + forward * 0.3f - side * 0.12f - Vector3.up * 0.2f, leftBone.rotation);
            r.SetPositionAndRotation(a.GetBoneTransform(HumanBodyBones.RightUpperArm).position + forward * 0.3f + side * 0.12f - Vector3.up * 0.2f, rightBone.rotation);
            Settle(binding,a); AssertHands(binding,a,"neutral");
            var stationaryRight = rightBone.position;
            l.position += Vector3.up * 0.18f;
            Settle(binding,a); AssertHands(binding,a,"left raise");
            if (Vector3.Distance(stationaryRight,rightBone.position) > 0.03f) throw new System.Exception("Right hand moved during left-only test.");
            r.position += forward * 0.09f;
            Settle(binding,a); AssertHands(binding,a,"right reach");
            l.rotation = Quaternion.AngleAxis(35, forward) * l.rotation;
            Settle(binding,a); AssertHands(binding,a,"left wrist turn");
            float wristError = Quaternion.Angle(leftBone.rotation,l.rotation * Quaternion.Euler(binding.leftRotationOffset));
            Debug.Log($"[MaleHandsTest] wristRotationError={wristError:F3} degrees");
            if (wristError > 8) throw new System.Exception("Wrist rotation mismatch.");
            Debug.Log("[MaleHandsTest] PASS: independent sides, lift, reach and 35-degree wrist rotation using simulated controller poses. Hardware calibration pending.");
        }
        finally
        {
            l.SetPositionAndRotation(lp,lr); r.SetPositionAndRotation(rp,rr);
            for (int i=0;i<drivers.Length;i++) drivers[i].enabled=states[i];
        }
    }
    private static void Settle(FemaleHandTrackingPreview b, Animator a)
    { b.ApplyTargets(); for (int i=0;i<100;i++) { a.Update(1f/60); b.ApplyWristRotations(); } }
    private static void AssertHands(FemaleHandTrackingPreview b, Animator a, string stage)
    {
        float le = Vector3.Distance(a.GetBoneTransform(HumanBodyBones.LeftHand).position,b.LeftTarget.position);
        float re = Vector3.Distance(a.GetBoneTransform(HumanBodyBones.RightHand).position,b.RightTarget.position);
        Debug.Log($"[MaleHandsTest] {stage}: leftError={le:F4}m; rightError={re:F4}m");
        if (le>0.035f || re>0.035f) throw new System.Exception("Hand position mismatch: " + stage);
    }
    [MenuItem("Tools/VRitual/Validation/Close Male Hands Test")]
    public static void Close()
    {
        if (Application.isPlaying) throw new System.Exception("Stop Play first.");
        var previous = SessionState.GetString(PriorEntry,"Assets/Scenes/Select.unity");
        EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(previous) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(previous);
        var scene = SceneManager.GetSceneByPath(Path);
        if (scene.isLoaded) EditorSceneManager.CloseScene(scene,true);
    }
}
