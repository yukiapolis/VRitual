using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class FemaleHandsTestSetup
{
    private const string Path = "Assets/Scenes/Diagnostics/FemaleHandsTest.unity";
    private const string PriorEntry = "VRitual.FemaleHandsTest.PriorEntry";
    [MenuItem("Tools/VRitual/Validation/Prepare Female Hands Test")]
    public static void Prepare()
    {
        if (Application.isPlaying) throw new System.Exception("Stop Play first.");
        if (SceneManager.GetSceneByPath(Path).isLoaded) throw new System.Exception("Test already open.");
        if (!AssetDatabase.IsValidFolder("Assets/Scenes/Diagnostics")) AssetDatabase.CreateFolder("Assets/Scenes", "Diagnostics");
        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(Path) && !AssetDatabase.CopyAsset("Assets/Scenes/Select.unity", Path)) throw new System.Exception("Cannot create test copy.");
        var scene = EditorSceneManager.OpenScene(Path, OpenSceneMode.Additive);
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        var rig = all.First(t => t.name == "XR Origin (XR Rig)1");
        foreach (var t in all.Where(t => t.name == "Canvas" || t.name == "Lobby_Unisex_Test")) t.gameObject.SetActive(false);
        var left = all.First(t => t.name == "Left Controller");
        var right = all.First(t => t.name == "Right Controller");
        var body = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/albatross/albatrossWoman.fbx"), scene);
        body.name = "FemaleHandsPreviewBody"; body.transform.SetParent(rig, false);
        body.transform.localPosition = new Vector3(0,0,-0.08f);
        body.transform.localRotation = Quaternion.identity;
        var a = body.GetComponent<Animator>(); if (!a) a = body.AddComponent<Animator>();
        a.avatar = AssetDatabase.LoadAllAssetsAtPath("Assets/Models/Human/Idle.fbx").OfType<Avatar>().First();
        a.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Models/Human/Npc_男.controller");
        a.applyRootMotion = false; a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var ik = body.AddComponent<UniversalIKController>(); ik.ikSmoothDuration = 0.05f;
        var binding = body.AddComponent<FemaleHandTrackingPreview>();
        binding.ik = ik; binding.leftController = left; binding.rightController = right;
        EditorSceneManager.SaveScene(scene);
        SessionState.SetString(PriorEntry, EditorSceneManager.playModeStartScene ? AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) : "");
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Path);
        Debug.Log("[FemaleHandsTest] Isolated scene ready; Play enters test only.");
    }

    [MenuItem("Tools/VRitual/Validation/Check Female Hand Tracking")]
    public static void Check()
    {
        if (!Application.isPlaying || SceneManager.GetActiveScene().path != Path) throw new System.Exception("Play the isolated test scene first.");
        var binding = Object.FindFirstObjectByType<FemaleHandTrackingPreview>();
        if (!binding || !binding.LeftTarget || !binding.RightTarget) throw new System.Exception("Tracking has not initialized.");
        var a = binding.GetComponent<Animator>();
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
            Debug.Log($"[FemaleHandsTest] wristRotationError={wristError:F3} degrees");
            if (wristError > 8) throw new System.Exception("Wrist rotation mismatch.");
            Debug.Log("[FemaleHandsTest] PASS: independent sides, lift, reach and 35-degree wrist rotation using simulated controller poses. Hardware calibration pending.");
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
        Debug.Log($"[FemaleHandsTest] {stage}: leftError={le:F4}m; rightError={re:F4}m");
        if (le>0.035f || re>0.035f) throw new System.Exception("Hand position mismatch: " + stage);
    }
    [MenuItem("Tools/VRitual/Validation/Close Female Hands Test")]
    public static void Close()
    {
        if (Application.isPlaying) throw new System.Exception("Stop Play first.");
        var previous = SessionState.GetString(PriorEntry,"Assets/Scenes/Select.unity");
        EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(previous) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(previous);
        var scene = SceneManager.GetSceneByPath(Path);
        if (scene.isLoaded) EditorSceneManager.CloseScene(scene,true);
    }
}
