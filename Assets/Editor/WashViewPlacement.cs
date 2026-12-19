using UnityEditor;
using UnityEngine;

public static class WashViewPlacement
{
    [MenuItem("Tools/VRitual/Wash/Inspect Table Props")]
    static void Inspect() => WashInspect.Report("/private/tmp/table-props-inspect.txt",
        "RitualTray","RitualLunchBox","RitualNutBowl","RitualCup");

    [MenuItem("Tools/VRitual/Wash/Align Tray To Fountain")]
    static void Place()
    {
        if (Application.isPlaying) throw new System.InvalidOperationException("Stop first");
        var area = Object.FindFirstObjectByType<RitualSpaceBindings>();
        if (!area || area.Problem()!=null) throw new System.InvalidOperationException("Validate Ritual Area first");
        var props = area.GetComponent<RitualPropSet>();
        var tray = props.Resolve(props.tray,"RitualTray");
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Align(tray,area.Altar("TrayDock"));
        Align(props.Resolve(props.lunchBox,"RitualLunchBox"),tray.Find("SlotLunchBox"));
        Align(props.Resolve(props.bowl,"RitualNutBowl"),tray.Find("SlotBowl"));
        Align(props.Resolve(props.cup,"RitualCup"),tray.Find("SlotCup"));
        Undo.CollapseUndoOperations(group);
    }

    static void Align(Transform item, Transform slot)
    {
        Undo.RecordObject(item,"Align tray to fountain");
        item.SetPositionAndRotation(slot.position,slot.rotation);
        PrefabUtility.RecordPrefabInstancePropertyModifications(item);
    }
}
