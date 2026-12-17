using UnityEngine;
using UnityEngine.SceneManagement;

// Baked lightweight query surfaces: no runtime mesh reads, solid physics or NavMesh changes.
public sealed class RitualFurnitureContact : MonoBehaviour
{
    [System.Serializable] class Box {public string label;public Vector3 center,size;}
    [System.Serializable] class Chair {public string name;public Vector3 sourceScale;public Box[] boxes;}
    [System.Serializable] class Database {public Chair[] chairs;}
    static Database data;
    public int QueryBoxCount {get;private set;}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook(){data=null;SceneManager.sceneLoaded-=Loaded;SceneManager.sceneLoaded+=Loaded;}
    static void Loaded(Scene scene,LoadSceneMode mode){foreach(var root in scene.GetRootGameObjects())foreach(var t in root.GetComponentsInChildren<Transform>(true))if(t.name.Contains("_RusticWood")&&t.gameObject.activeInHierarchy&&!t.GetComponent<RitualFurnitureContact>())t.gameObject.AddComponent<RitualFurnitureContact>();}
    void Awake(){Build();}
    public void Build()
    {
        if(QueryBoxCount>0)return;
        if(data==null){var asset=Resources.Load<TextAsset>("Collision/RusticChairContacts");if(!asset)return;data=JsonUtility.FromJson<Database>(asset.text);}
        if(data==null||data.chairs==null)return;
        foreach(var chair in data.chairs)if(chair.name==gameObject.name)
        {
            var scale=transform.lossyScale;var ratio=new Vector3(Mathf.Abs(scale.x/chair.sourceScale.x),Mathf.Abs(scale.y/chair.sourceScale.y),Mathf.Abs(scale.z/chair.sourceScale.z));
            foreach(var item in chair.boxes){var go=new GameObject("HandContact_"+item.label);go.layer=2;go.transform.SetPositionAndRotation(transform.position+transform.rotation*Vector3.Scale(item.center,ratio),transform.rotation);go.transform.SetParent(transform,true);var box=go.AddComponent<BoxCollider>();box.isTrigger=true;box.size=Vector3.Scale(item.size,ratio);QueryBoxCount++;}return;
        }
    }
}
