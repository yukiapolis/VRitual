using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class LobbyTestSetup
{
    [MenuItem("Tools/VRitual/Lobby/Add Single Animation Test")]
    public static void Build()
    {
        if (Application.isPlaying || EditorSceneManager.GetActiveScene().path != "Assets/Scenes/Select.unity")
            throw new System.InvalidOperationException("Open Select in edit mode first.");
        if (GameObject.Find("Lobby_Unisex_Test") != null) return;
        var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/albatross/unisex-walking.fbx");
        var idle = Clip("Assets/Models/Human/Idle.fbx");
        var walk = Clip("Assets/Models/Human/Walking.fbx");
        if (!model || !idle || !walk) throw new System.Exception("Required model/clips missing.");
        if (!AssetDatabase.IsValidFolder("Assets/Lobby")) AssetDatabase.CreateFolder("Assets", "Lobby");
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Lobby/LobbyAnimationTest.controller");
        if (!controller)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath("Assets/Lobby/LobbyAnimationTest.controller");
            var sm = controller.layers[0].stateMachine;
            var a = sm.AddState("Idle"); a.motion = idle;
            var b = sm.AddState("Walk In Place"); b.motion = walk;
            sm.defaultState = a;
            var ab = a.AddTransition(b); ab.hasExitTime = true; ab.exitTime = 0.25f; ab.duration = 0.25f;
            var ba = b.AddTransition(a); ba.hasExitTime = true; ba.exitTime = 4; ba.duration = 0.25f;
        }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
        Undo.RegisterCreatedObjectUndo(go, "Add lobby animation test");
        go.name = "Lobby_Unisex_Test";
        go.transform.position = new Vector3(2.2f, 0.125f, -3f);
        go.transform.rotation = Quaternion.Euler(0, 180, 0);
        go.transform.localScale = Vector3.one * 0.1f;
        var animator = go.GetComponent<Animator>();
        if (!animator || !animator.avatar || !animator.avatar.isValid || !animator.avatar.isHuman)
            throw new System.Exception("Unisex humanoid Avatar invalid.");
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.Rebind(); animator.Update(0);
        var bounds = go.GetComponentsInChildren<Renderer>().Select(r => r.bounds).ToArray();
        if (bounds.Length > 0)
        {
            var all = bounds[0]; foreach (var b in bounds.Skip(1)) all.Encapsulate(b);
            var origin = new Vector3(2.2f, 5, -3f);
            var hits = Physics.RaycastAll(origin, Vector3.down, 10).Where(h => !h.transform.IsChildOf(go.transform)).OrderBy(h => h.distance).ToArray();
            if (hits.Length > 0) go.transform.position += Vector3.up * (hits[0].point.y - all.min.y);
            Debug.Log($"[LobbyTest] Avatar valid; height={all.size.y:F2}m; idle={idle.length:F2}s; walk={walk.length:F2}s; groundHits={hits.Length}");
        }
        EditorUtility.SetDirty(go);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = go;
    }
    private static AnimationClip Clip(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));

    [MenuItem("Tools/VRitual/Lobby/Report Animation Test")]
    public static void Report()
    {
        var go = GameObject.Find("Lobby_Unisex_Test");
        if (!go) { Debug.LogError("[LobbyTest] Test object missing"); return; }
        var a = go.GetComponent<Animator>();
        var state = a.GetCurrentAnimatorStateInfo(0);
        Debug.Log($"[LobbyTest] playing={Application.isPlaying}; human={a.isHuman}; idle={state.IsName("Idle")}; walking={state.IsName("Walk In Place")}; time={state.normalizedTime:F2}; position={go.transform.position}");
    }
}
