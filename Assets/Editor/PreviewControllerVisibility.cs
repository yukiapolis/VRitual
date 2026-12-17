using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class PreviewControllerVisibility
{
    private const string Path="Assets/Scenes/Diagnostics/FemaleHandsTest.unity";
    [MenuItem("Tools/VRitual/Validation/Hide Test Controller Renderers")]
    public static void Hide()
    {
        if(Application.isPlaying)throw new System.Exception("Stop Play first.");
        var scene=SceneManager.GetSceneByPath(Path);
        if(!scene.isLoaded)throw new System.Exception("Open hand test first.");
        var objects=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
        var visuals=objects.Where(t=>t.name=="Left Controller Visual" || t.name=="Right Controller Visual").ToArray();
        if(visuals.Length!=2)throw new System.Exception("Expected two controller visual roots.");
        int count=0;
        foreach(var visual in visuals)
        {
            visual.gameObject.SetActive(true);
            foreach(var renderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                if(renderer is LineRenderer)continue;
                renderer.enabled=false;count++;
            }
        }
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[ControllerVisibility] Hidden {count} model renderers in test scene; visual objects and interactors retained.");
    }
    [MenuItem("Tools/VRitual/Validation/Check Test Controller Visibility")]
    public static void Check()
    {
        if(!Application.isPlaying || SceneManager.GetActiveScene().path!=Path)throw new System.Exception("Play hand test first.");
        var binding=Object.FindFirstObjectByType<FemaleHandTrackingPreview>();
        foreach(var controller in new[]{binding.leftController,binding.rightController})
        {
            if(!controller.gameObject.activeInHierarchy)throw new System.Exception("Controller disabled.");
            var visual=controller.GetComponentsInChildren<Transform>(true).First(t=>t.name.EndsWith("Controller Visual"));
            if(!visual.gameObject.activeInHierarchy || visual.GetComponentsInChildren<Renderer>(true).Any(r=>!(r is LineRenderer) && r.enabled))throw new System.Exception("Visual hiding failed.");
            foreach(var name in new[]{"Poke Interactor","Near-Far Interactor","Teleport Interactor"})
            {
                var interactor=controller.Find(name);
                if(!interactor || (name != "Teleport Interactor" && !interactor.gameObject.activeInHierarchy))throw new System.Exception("Interactor object missing/disabled: "+name);
            }
            if(!controller.GetComponents<Behaviour>().Any(b=>b.GetType().Name=="TrackedPoseDriver" && b.enabled))throw new System.Exception("Pose tracking disabled.");
        }
        Debug.Log("[ControllerVisibility] PASS: hidden controller models; tracking and all interactor objects retained. Physical button input requires headset test.");
    }
}
