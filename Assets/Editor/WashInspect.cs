using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class WashInspect
{
    [MenuItem("Tools/VRitual/Wash/Inspect Props")]
    static void Run() => Report("/private/tmp/wash-props.txt", "RitualBasin", "RitualTowel");

    internal static void Report(string path, params string[] keys)
    {
        var area = Object.FindFirstObjectByType<RitualSpaceBindings>();
        if (!area) { Debug.LogError("Load the ritual area first"); return; }
        var report = new StringBuilder();
        foreach (var key in keys)
        {
            var root = area.transform.Find("Props/" + key);
            if (!root && area.Props)
                foreach (var child in area.GetComponentsInChildren<Transform>(true))
                    if (child.name == key) { root = child; break; }
            if (!root) { report.AppendLine("Missing " + key); continue; }
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                report.AppendLine($"{t.name} parent={t.parent.name} active={t.gameObject.activeInHierarchy} position={t.position:F3}");
        }
        File.WriteAllText(path,report.ToString());
    }
}
