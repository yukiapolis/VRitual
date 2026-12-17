using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class LobbyRolePanelSetup
{
    [MenuItem("Tools/VRitual/Lobby/Configure Nearby Role Panel")]
    public static void Configure()
    {
        if (Application.isPlaying || EditorSceneManager.GetActiveScene().path != "Assets/Scenes/Select.unity")
            throw new System.InvalidOperationException("Open Select in edit mode first.");
        var canvas = GameObject.Find("Canvas");
        var guide = GameObject.Find("Lobby_Unisex_Test");
        var camera = Camera.main;
        if (!canvas || !guide || !camera) throw new System.Exception("Lobby references missing.");
        Undo.RecordObject(canvas.transform, "Place role panel beside guide");
        canvas.transform.position = new Vector3(0.95f, 1.55f, -2.6f);
        var direction = camera.transform.position - canvas.transform.position; direction.y = 0;
        canvas.transform.rotation = Quaternion.LookRotation(-direction);
        var group = canvas.GetComponent<CanvasGroup>();
        if (!group) group = Undo.AddComponent<CanvasGroup>(canvas);
        Undo.RecordObject(group, "Hide initial panel");
        group.alpha = 0; group.interactable = false; group.blocksRaycasts = false;
        var gate = canvas.GetComponent<LobbyRolePanelProximity>();
        if (!gate) gate = Undo.AddComponent<LobbyRolePanelProximity>(canvas);
        Undo.RecordObject(gate, "Assign guide and viewer");
        gate.guide = guide.transform; gate.viewer = camera.transform;
        gate.showDistance = 1.8f; gate.hideDistance = 2.4f;
        EditorUtility.SetDirty(group); EditorUtility.SetDirty(gate);
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Debug.Log("[LobbyPanel] Saved: hidden at spawn; show at 1.8m, hide beyond 2.4m.");
    }

    [MenuItem("Tools/VRitual/Lobby/Validate Nearby Role Panel")]
    public static void Validate()
    {
        if (!Application.isPlaying) throw new System.InvalidOperationException("Play Select first.");
        var gate = Object.FindFirstObjectByType<LobbyRolePanelProximity>();
        if (!gate) throw new System.Exception("Proximity component missing.");
        var rig = gate.viewer.root;
        var initial = rig.position;
        try
        {
            Check(gate, false, "spawn hidden");
            MoveViewer(gate, rig, 1.7f); Check(gate, true, "near visible");
            MoveViewer(gate, rig, 2.1f); Check(gate, true, "boundary remains visible");
            MoveViewer(gate, rig, 2.5f); Check(gate, false, "far hidden");
            MoveViewer(gate, rig, 2.1f); Check(gate, false, "boundary remains hidden");
            Debug.Log("[LobbyPanelTest] PASS: spawn, approach, retreat, hysteresis, and raycast gating.");
        }
        finally { rig.position = initial; gate.RefreshVisibility(); }
    }
    private static void MoveViewer(LobbyRolePanelProximity gate, Transform rig, float distance)
    {
        var desired = gate.guide.position + Vector3.forward * distance;
        var offset = desired - gate.viewer.position; offset.y = 0;
        rig.position += offset;
    }
    private static void Check(LobbyRolePanelProximity gate, bool expected, string label)
    {
        gate.RefreshVisibility();
        var group = gate.GetComponent<CanvasGroup>();
        if (gate.IsVisible != expected || group.blocksRaycasts != expected || group.interactable != expected || group.alpha != (expected ? 1 : 0))
            throw new System.Exception("[LobbyPanelTest] FAIL: " + label);
    }
}
