using System;using System.Linq;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.SceneManagement;

public static class RitualEntrySetup
{
    [MenuItem("Tools/VRitual/Configure Unified Entry")]
    public static void Configure()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Stop Play first");
        var s=SceneManager.GetSceneByPath(RitualPlayModeEntry.Courtyard);
        if(!s.isLoaded)s=EditorSceneManager.OpenScene(RitualPlayModeEntry.Courtyard,OpenSceneMode.Additive);
        var panels=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<SelectPanel>(true)).ToArray();
        if(panels.Length!=1)throw new Exception("Courtyard must contain exactly one role panel");
        if(!AssetDatabase.LoadAssetAtPath<SceneAsset>(RitualPlayModeEntry.Ceremony))throw new Exception("Latest ceremony scene missing");
        var serialized=new SerializedObject(panels[0]);serialized.FindProperty("ritualScenePath").stringValue=RitualPlayModeEntry.Ceremony;serialized.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(s);EditorSceneManager.SaveScene(s);
        // Keep legacy entries recoverable, but prevent accidentally building the old flow.
        var active=new[]{new EditorBuildSettingsScene(RitualPlayModeEntry.Courtyard,true),new EditorBuildSettingsScene(RitualPlayModeEntry.Ceremony,true)};
        var others=EditorBuildSettings.scenes.Where(x=>x.path!=RitualPlayModeEntry.Courtyard&&x.path!=RitualPlayModeEntry.Ceremony).Select(x=>new EditorBuildSettingsScene(x.path,false));
        EditorBuildSettings.scenes=active.Concat(others).ToArray();
        RitualPlayModeEntry.UseInteractive();
        Debug.Log("[RitualEntry] Courtyard → runtime role selection → latest ceremony. Same enabled scene pair for Play and builds.");
    }
}
