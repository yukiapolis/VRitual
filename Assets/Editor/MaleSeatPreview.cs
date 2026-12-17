using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class MaleSeatPreview
{
    private static Scene preview;
    [MenuItem("Tools/VRitual/Validation/Preview Male Seat")]
    public static void Preview()
    {
        if (Application.isPlaying) throw new System.Exception("Stop Play first.");
        const string path = "Assets/Scenes/MaleSeatInspection.unity";
        if (SceneManager.GetSceneByPath(path).isLoaded) throw new System.Exception("Preview already open.");
        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(path) && !AssetDatabase.CopyAsset("Assets/Scenes/Main.unity", path))
            throw new System.Exception("Cannot create inspection copy.");
        preview = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        var objects = preview.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        var role = objects.Select(t => t.GetComponent<PublicAtribuite>()).First(r => r);
        var body = role.PlayerMaleModel;
        role.PlayerWomanModel.SetActive(false); body.SetActive(true);
        var seat = objects.First(t => t.name == "Player_MaleSeatPoint");
        var clipPath = AssetDatabase.GUIDToAssetPath("ffa6e67dd6c46a9488549d48f0356a0f");
        var clip = AssetDatabase.LoadAllAssetsAtPath(clipPath).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));
        AnimationMode.StartAnimationMode();
        AnimationMode.BeginSampling();
        AnimationMode.SampleAnimationClip(body, clip, Mathf.Min(1, clip.length * 0.5f));
        AnimationMode.EndSampling();
        var animator = role.PlayerMaleAnimator;
        var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        var left = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        var right = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        // Reproduce the existing runtime seat block, solely as a measurement reference.
        var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
        marker.name = "INSPECTION_RuntimeSeatReference";
        SceneManager.MoveGameObjectToScene(marker, preview);
        marker.transform.position = seat.position + new Vector3(0, 0.2f, -0.42f);
        marker.transform.localScale = new Vector3(0.45f, 0.4f, 0.45f);
        var center = marker.transform.position;
        var horizontal = new Vector2(hips.position.x-center.x, hips.position.z-center.z).magnitude;
        Debug.Log($"[SeatInspection] clip={clipPath}; bodyRoot={body.transform.position:F3}; hips={hips.position:F3}; leftFoot={left.position:F3}; rightFoot={right.position:F3}; seatAnchor={seat.position:F3}; referenceSeatCenter={center:F3}; seatTop={center.y+0.2f:F3}; hipHorizontalDistance={horizontal:F3}; hipAboveSeat={hips.position.y-center.y-0.2f:F3}");
        foreach (var r in objects.Select(t => t.GetComponent<Renderer>()).Where(r => r && r.gameObject.activeInHierarchy && (r.name.ToLower().Contains("chair") || r.name.Contains("椅"))).OrderBy(r => Vector3.Distance(r.bounds.center, seat.position)).Take(4))
            Debug.Log($"[SeatInspection] Nearby chair: {r.name}; bounds={r.bounds}");
        Selection.activeGameObject = body;
        SceneView.RepaintAll();
    }
    [MenuItem("Tools/VRitual/Validation/Close Male Seat Preview")]
    public static void Close()
    {
        if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
        if (preview.IsValid() && preview.isLoaded) EditorSceneManager.CloseScene(preview, true);
    }
}
