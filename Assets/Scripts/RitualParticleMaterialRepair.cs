using UnityEngine;
using UnityEngine.SceneManagement;

// Repair only the confirmed missing Firefiles materials in the two ritual entry scenes.
public static class RitualParticleMaterialRepair
{
    public static int LastRepairCount {get;private set;}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install(){LastRepairCount=0;SceneManager.sceneLoaded-=Loaded;SceneManager.sceneLoaded+=Loaded;}
    static void Loaded(Scene scene,LoadSceneMode mode)
    {
        LastRepairCount=0;
        if(scene.name!="OpeningCourtyardPreview"&&scene.name!="OpeningRitualPreview")return;
        var material=Resources.Load<Material>("Visuals/RitualFirefly");if(!material)return;
        foreach(var root in scene.GetRootGameObjects())foreach(var renderer in root.GetComponentsInChildren<ParticleSystemRenderer>(true))
        {
            if(!renderer.name.StartsWith("Firefiles"))continue;
            var materials=renderer.sharedMaterials;bool changed=false;
            for(int i=0;i<materials.Length;i++)if(!materials[i]){materials[i]=material;changed=true;}
            if(changed){renderer.sharedMaterials=materials;LastRepairCount++;}
        }
    }
}
