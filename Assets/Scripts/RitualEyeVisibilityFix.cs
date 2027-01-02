using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.XR.CoreUtils;

// One pair per owning Animator. Iris offsets use the eye's head-local bounds,
// so head rotation and calibrated body scale cannot detach them from the eye whites.
public sealed class RitualEyeVisibilityFix : MonoBehaviour
{
    readonly List<GameObject> additions=new List<GameObject>();
    readonly List<Renderer> sources=new List<Renderer>();
    readonly List<Material> materials=new List<Material>();
    readonly Dictionary<Renderer,int> originalLayers=new Dictionary<Renderer,int>();
    public int AdditionCount=>additions.Count;
    public bool FirstPersonBody {get;private set;}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install(){SceneManager.sceneLoaded-=Loaded;SceneManager.sceneLoaded+=Loaded;}
    static bool IsEye(SkinnedMeshRenderer r)=>r.name.StartsWith("eye.")&&r.sharedMaterial&&
        (r.sharedMaterial.name=="eyes"||r.sharedMaterial.name.StartsWith("albatrossWoman-eyes"));
    static void Loaded(Scene scene,LoadSceneMode mode)
    {
        foreach(var root in scene.GetRootGameObjects())
            foreach(var animator in root.GetComponentsInChildren<Animator>(true))
                if(!animator.GetComponent<RitualEyeVisibilityFix>()&&animator.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .Any(r=>IsEye(r)&&r.GetComponentInParent<Animator>()==animator))
                    animator.gameObject.AddComponent<RitualEyeVisibilityFix>();
    }
    IEnumerator Start()
    {
        yield return null;yield return null;
        var animator=GetComponent<Animator>();if(!animator||!animator.isHuman)yield break;
        var head=animator.GetBoneTransform(HumanBodyBones.Head);if(!head)yield break;
        var lobby=GetComponent<LobbyPlayerBody>();
        FirstPersonBody=GetComponent<FemaleHandTrackingPreview>()||lobby;
        if(FirstPersonBody)
        {
            // Only the owner's camera excludes this layer. NPCs, body and hands keep rendering.
            int layer=LayerMask.NameToLayer("VRitualFirstPersonEyes");
            var origin=GetComponentInParent<XROrigin>();
            var camera=origin?origin.Camera:lobby&&lobby.viewer?lobby.viewer.GetComponent<Camera>():null;
            if(layer<0||!camera){Debug.LogError("[RitualEyes] Missing first-person eye layer or owner camera",this);yield break;}
            camera.cullingMask&=~(1<<layer);
            foreach(var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if(r.GetComponentInParent<Animator>()==animator&&(IsEye(r)||r.name.StartsWith("iris.")||r.name.StartsWith("eyelash")||r.name.StartsWith("Lisa - Woman Head with BlendShapes")))
                {originalLayers[r]=r.gameObject.layer;r.gameObject.layer=layer;}
            yield break;
        }
        // The first-person branch above always wins, even on a misconfigured rig.
        if (GetComponent<RitualHostRigBindings>()) yield break;
        var seen=new HashSet<string>();
        foreach(var eye in GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r=>IsEye(r)&&r.GetComponentInParent<Animator>()==animator))
        {
            string side=eye.name.StartsWith("eye.L")?"L":"R";
            if(!eye.enabled||!eye.gameObject.activeInHierarchy||!seen.Add(side))continue;
            // Confirmed imported eye meshes are weighted entirely to this Head bone.
            // Do not guess an attachment for a different skinning structure.
            if(eye.rootBone!=head||eye.bones.Length!=1||eye.bones[0]!=head)continue;
            var b=eye.localBounds;float radius=Mathf.Min(b.extents.x,b.extents.y);float depth=b.extents.z;
            if(radius<=0)continue;
            Make("Visible iris "+side,head,b.center+Vector3.forward*(depth*.98f),
                new Vector3(radius*.85f,radius*.85f,depth*.12f),new Color(.15f,.065f,.025f),eye);
            Make("Visible pupil "+side,head,b.center+Vector3.forward*(depth*1.045f),
                new Vector3(radius*.36f,radius*.36f,depth*.035f),new Color(.012f,.009f,.007f),eye);
        }
    }
    void Make(string label,Transform parent,Vector3 position,Vector3 size,Color color,Renderer source)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Sphere);g.name=label;g.layer=source.gameObject.layer;
        var collider=g.GetComponent<Collider>();collider.enabled=false;Destroy(collider);
        g.transform.SetParent(parent,false);g.transform.localPosition=position;g.transform.localRotation=Quaternion.identity;g.transform.localScale=size;
        var shader=Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat=new Material(shader);mat.name=label;
        if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",color);else mat.color=color;
        if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",.35f);
        if(mat.HasProperty("_Glossiness"))mat.SetFloat("_Glossiness",.35f);
        g.GetComponent<Renderer>().sharedMaterial=mat;additions.Add(g);sources.Add(source);materials.Add(mat);
    }
    void LateUpdate(){for(int i=0;i<additions.Count;i++)if(additions[i])additions[i].SetActive(sources[i]&&sources[i].enabled&&sources[i].gameObject.activeInHierarchy);}
    void OnDestroy()
    {
        foreach(var pair in originalLayers)if(pair.Key)pair.Key.gameObject.layer=pair.Value;
        foreach(var g in additions)if(g)Destroy(g);
        foreach(var m in materials)if(m)Destroy(m);
    }
}
