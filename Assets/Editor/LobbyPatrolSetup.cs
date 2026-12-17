using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class LobbyPatrolSetup
{
    [MenuItem("Tools/VRitual/Lobby/Configure Short Patrol")]
    public static void Configure()
    {
        if (Application.isPlaying || EditorSceneManager.GetActiveScene().path != "Assets/Scenes/Select.unity")
            throw new System.InvalidOperationException("Open Select in edit mode.");
        var go = GameObject.Find("Lobby_Unisex_Test");
        if (!go) throw new System.Exception("Test character missing.");
        var p = go.transform.position;
        // Keep the route alongside the panel, away from the player and central rock.
        var end = p + Vector3.back * 2;
        for (int i = 0; i <= 8; i++)
        {
            var sample = Vector3.Lerp(p, end, i / 8f);
            if (!Physics.Raycast(sample + Vector3.up * 2, Vector3.down, out var hit, 4, ~0, QueryTriggerInteraction.Ignore))
                throw new System.Exception("Route has no ground.");
            Debug.Log($"[LobbyPatrolSetup] ground[{i}]={hit.point.y:F3}; collider={hit.collider.name}");
        }
        const string path = "Assets/Lobby/LobbyShortPatrol.controller";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (!controller)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("Walking", AnimatorControllerParameterType.Bool);
            var sm = controller.layers[0].stateMachine;
            var idle = sm.AddState("Idle"); idle.motion = Clip("Assets/Models/Human/Idle.fbx");
            var walk = sm.AddState("Walk"); walk.motion = Clip("Assets/Models/Human/Walking.fbx"); walk.speed = 0.8f;
            sm.defaultState = idle;
            var a = idle.AddTransition(walk); a.hasExitTime = false; a.duration = 0.2f;
            a.AddCondition(AnimatorConditionMode.If, 0, "Walking");
            var b = walk.AddTransition(idle); b.hasExitTime = false; b.duration = 0.2f;
            b.AddCondition(AnimatorConditionMode.IfNot, 0, "Walking");
        }
        Undo.RecordObject(go.GetComponent<Animator>(), "Configure patrol animation");
        go.GetComponent<Animator>().runtimeAnimatorController = controller;
        var patrol = go.GetComponent<LobbyShortPatrol>();
        if (!patrol) patrol = Undo.AddComponent<LobbyShortPatrol>(go);
        Undo.RecordObject(patrol, "Configure short route");
        patrol.firstPoint = p; patrol.secondPoint = end;
        EditorUtility.SetDirty(patrol);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Debug.Log($"[LobbyPatrolSetup] Saved 2m route: {p} -> {end}.");
    }
    private static AnimationClip Clip(string p) => AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));
}
