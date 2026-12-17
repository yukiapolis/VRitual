using UnityEditor;
using UnityEditor.SceneManagement;

// The same scene pair is used by ordinary Play and the player build.
[InitializeOnLoad]
internal static class RitualPlayModeEntry
{
    public const string Courtyard="Assets/Scenes/Diagnostics/OpeningCourtyardPreview.unity";
    public const string Ceremony="Assets/Scenes/Diagnostics/OpeningRitualPreview.unity";
    static RitualPlayModeEntry()
    {
        EditorApplication.delayCall+=Configure;
        EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredEditMode)EditorApplication.delayCall+=Configure;};
    }
    public static void Configure()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        var entry=AssetDatabase.LoadAssetAtPath<SceneAsset>(Courtyard);
        if(entry)EditorSceneManager.playModeStartScene=entry;
    }
    [MenuItem("Tools/VRitual/Start Here")]
    [MenuItem("Tools/VRitual/Use Role Selection As Play Entry")]
    public static void UseInteractive()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        foreach(var key in new[]{"SimulatorAudit.Run","Arrival.Auto","Opening.Auto","Greeting.Auto","Wash.Auto","FirstRitual.Auto","HostMmm.Auto","SecondRitual.Auto","Drink.Auto","Conversation3.Auto","ThirdRitual.Auto","Farewell.Auto","Departure.Auto","VRitual.LayoutCheck"})SessionState.SetBool(key,false);
        Configure();
    }
}
