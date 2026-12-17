using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class FemaleBodyPreview
{
    private static Scene preview;
    [MenuItem("Tools/VRitual/Validation/Preview Female Body")]
    public static void Open()
    {
        if (Application.isPlaying || AnimationMode.InAnimationMode()) throw new System.Exception("Stop other previews first.");
        preview = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        preview.name = "FemaleBodyInspection_Unsaved";
        var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/albatross/albatrossWoman.fbx");
        var avatar = AssetDatabase.LoadAllAssetsAtPath("Assets/Models/Human/Idle.fbx").OfType<Avatar>().First();
        Debug.Log($"[FemaleBodyCheck] copiedAvatar={avatar.name}; valid={avatar.isValid}; humanoid={avatar.isHuman}");
        var paths = new[] { "Assets/Models/Human/Idle.fbx", "Assets/Models/Human/TaiShou.fbx", "Assets/Models/Human/Sitting Idle.fbx" };
        AnimationMode.StartAnimationMode();
        for (int i = 0; i < paths.Length; i++)
        {
            var go = Object.Instantiate(model); go.name = "FemalePreview_" + i;
            SceneManager.MoveGameObjectToScene(go, preview);
            go.transform.position = new Vector3(30 + i * 2, 0, 0);
            var a = go.GetComponent<Animator>(); if (!a) a = go.AddComponent<Animator>();
            a.avatar = avatar;
            a.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Models/Human/Npc_男.controller");
            a.applyRootMotion = false;
            var clip = AssetDatabase.LoadAllAssetsAtPath(paths[i]).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));
            var bones = new[] { HumanBodyBones.Head, HumanBodyBones.Hips, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot };
            if (bones.Any(b => a.GetBoneTransform(b) == null)) throw new System.Exception("Missing mapped bones.");
            float maxStretch = 1; float[] first = null; float bestHandHeight = float.MinValue; float bestTime = clip.length * 0.5f;
            for (int n = 0; n <= 20; n++)
            {
                float time = clip.length * n / 21f;
                AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(go, clip, time); AnimationMode.EndSampling();
                var lengths = new[] {
                    Distance(a, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm), Distance(a, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand),
                    Distance(a, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm), Distance(a, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand),
                    Distance(a, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg), Distance(a, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot),
                    Distance(a, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg), Distance(a, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot) };
                if (first == null) first = lengths;
                for (int j = 0; j < lengths.Length; j++)
                {
                    if (float.IsNaN(lengths[j]) || lengths[j] < 0.001f) throw new System.Exception("Invalid limb length.");
                    maxStretch = Mathf.Max(maxStretch, lengths[j] / first[j], first[j] / lengths[j]);
                }
                float handHeight = a.GetBoneTransform(HumanBodyBones.LeftHand).position.y + a.GetBoneTransform(HumanBodyBones.RightHand).position.y;
                if (handHeight > bestHandHeight) { bestHandHeight = handHeight; if (i == 1) bestTime = time; }
            }
            AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(go, clip, bestTime); AnimationMode.EndSampling();
            Debug.Log($"[FemaleBodyCheck] clip={paths[i]}; samples=21; mappedBones=14/14; maxLimbLengthRatio={maxStretch:F4}; previewTime={bestTime:F2}; leftHand={a.GetBoneTransform(HumanBodyBones.LeftHand).position-go.transform.position:F3}; rightHand={a.GetBoneTransform(HumanBodyBones.RightHand).position-go.transform.position:F3}");
        }
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "InspectionFloor";
        SceneManager.MoveGameObjectToScene(floor, preview);
        floor.transform.position = new Vector3(32,-0.05f,0); floor.transform.localScale = new Vector3(8,0.1f,3);
        SceneView.RepaintAll();
    }
    private static float Distance(Animator a, HumanBodyBones x, HumanBodyBones y) => Vector3.Distance(a.GetBoneTransform(x).position,a.GetBoneTransform(y).position);
    [MenuItem("Tools/VRitual/Validation/Close Female Body Preview")]
    public static void Close()
    {
        if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
        if (preview.IsValid() && preview.isLoaded) EditorSceneManager.CloseScene(preview,true);
    }
}
