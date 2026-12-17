using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class WoodenChairInspectionSetup
{
    private const string Folder="Assets/ImportedFurniture/RusticWoodenChair/";
    [MenuItem("Tools/VRitual/Furniture/Preview Wooden Chair Replacement")]
    public static void Prepare()
    {
        if(Application.isPlaying) throw new System.Exception("Stop Play first.");
        const string path="Assets/Scenes/Diagnostics/WoodenChairInspection.unity";
        if(SceneManager.GetSceneByPath(path).isLoaded) throw new System.Exception("Preview already open.");
        if(!AssetDatabase.LoadAssetAtPath<SceneAsset>(path) && !AssetDatabase.CopyAsset("Assets/Scenes/Main.unity",path)) throw new System.Exception("Cannot create test scene.");
        var scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        var normal=AssetImporter.GetAtPath(Folder+"Wood_Normal.png") as TextureImporter;
        normal.textureType=TextureImporterType.NormalMap; normal.SaveAndReimport();
        var metallic=AssetImporter.GetAtPath(Folder+"Wood_MetallicSmoothness.png") as TextureImporter;
        metallic.sRGBTexture=false; metallic.alphaSource=TextureImporterAlphaSource.FromInput; metallic.SaveAndReimport();
        var shader=Shader.Find("Standard");
        if(!shader) throw new System.Exception("Existing built-in Standard shader unavailable.");
        var material=AssetDatabase.LoadAssetAtPath<Material>(Folder+"RusticWood.mat");
        if(!material){material=new Material(shader);AssetDatabase.CreateAsset(material,Folder+"RusticWood.mat");}
        material.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Wood_BaseColor.png");
        material.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Wood_Normal.png"));
        material.EnableKeyword("_NORMALMAP");
        material.SetTexture("_MetallicGlossMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Wood_MetallicSmoothness.png"));
        material.EnableKeyword("_METALLICGLOSSMAP");material.SetFloat("_GlossMapScale",1);
        var model=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"RusticWoodenChair.obj");
        if(!model) throw new System.Exception("Converted model was not imported.");
        var chairs=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Renderer>(true)).Where(r=>r.gameObject.activeInHierarchy && (r.name=="Chair (13)" || r.name=="Chair (12)")).ToArray();
        if(chairs.Length!=2) throw new System.Exception("Expected the two original orange chairs, found "+chairs.Length);
        foreach(var old in chairs)
        {
            var oldBounds=old.bounds;
            var root=new GameObject(old.name+"_RusticWood"); SceneManager.MoveGameObjectToScene(root,scene);
            root.transform.position=old.transform.position;root.transform.rotation=Quaternion.Euler(0,old.transform.eulerAngles.y,0);
            var go=(GameObject)PrefabUtility.InstantiatePrefab(model,scene);
            go.transform.SetParent(root.transform,false);
            foreach(var r in go.GetComponentsInChildren<Renderer>())r.sharedMaterial=material;
            var bounds=BoundsOf(go);
            root.transform.localScale=Vector3.one*(oldBounds.size.y/bounds.size.y);
            bounds=BoundsOf(go);
            root.transform.position+=new Vector3(oldBounds.center.x-bounds.center.x,oldBounds.min.y-bounds.min.y,oldBounds.center.z-bounds.center.z);
            // Keep originals as disabled visual backups; replacement follows their transform.
            root.transform.SetParent(old.transform,true);
            old.enabled=false;
            foreach(var collider in old.GetComponents<Collider>())collider.enabled=false;
            bounds=BoundsOf(go);
            Debug.Log($"[WoodenChair] Replaced {old.name} in test scene only; bounds={bounds}; original retained.");
        }
        EditorUtility.SetDirty(material);AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[WoodenChair] PASS: two replacements saved in independent test scene. Full-resolution source; no decimation.");
    }
    [MenuItem("Tools/VRitual/Furniture/Fix Preview Chair Orientation")]
    public static void Fix()
    {
        var scene=SceneManager.GetSceneByPath("Assets/Scenes/Diagnostics/WoodenChairInspection.unity");
        if(!scene.isLoaded || Application.isPlaying) throw new System.Exception("Open test in edit mode.");
        foreach(var root in scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).Where(t=>t.name.EndsWith("_RusticWood")).ToArray())
        {
            var old=root.parent.GetComponent<Renderer>(); var target=old.bounds; var parent=root.parent;
            root.SetParent(null,true);root.rotation=Quaternion.Euler(0,parent.eulerAngles.y,0);root.localScale=Vector3.one;
            var b=BoundsOf(root.gameObject);root.localScale=Vector3.one*(target.size.y/b.size.y);
            b=BoundsOf(root.gameObject);
            root.position+=new Vector3(target.center.x-b.center.x,target.min.y-b.min.y,target.center.z-b.center.z);
            root.SetParent(parent,true);
            Debug.Log($"[WoodenChair] Upright {root.name}: {BoundsOf(root.gameObject)}");
        }
        EditorSceneManager.SaveScene(scene);
    }
    [MenuItem("Tools/VRitual/Furniture/Check Preview Chair Facing")]
    public static void CheckFacing()
    {
        var scene=SceneManager.GetSceneByPath("Assets/Scenes/Diagnostics/WoodenChairInspection.unity");
        if(!scene.isLoaded || Application.isPlaying) throw new System.Exception("Open test in edit mode.");
        var all=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
        foreach(var t in all.Where(t=>t.name=="Chair (12)" || t.name=="Chair (13)"))
        {
            var original=t.GetComponent<Renderer>();
            var replacement=t.GetComponentsInChildren<Transform>().FirstOrDefault(c=>c.name.EndsWith("_RusticWood"));
            if(!original || !replacement)continue;
            var oldFront=GeometryFacing(new[]{original});
            var newFront=GeometryFacing(replacement.GetComponentsInChildren<Renderer>());
            Debug.Log($"[ChairFacing] {t.name}: originalFront={oldFront:F3}; woodFront={newFront:F3}; signedCorrection={Vector3.SignedAngle(newFront,oldFront,Vector3.up):F2} degrees; center={original.bounds.center:F3}");
        }
    }
    private static Vector3 GeometryFacing(Renderer[] renderers)
    {
        var bounds=renderers[0].bounds; foreach(var r in renderers.Skip(1))bounds.Encapsulate(r.bounds);
        var sum=Vector3.zero;int count=0;
        foreach(var r in renderers)
        {
            var filter=r.GetComponent<MeshFilter>(); if(!filter || !filter.sharedMesh)continue;
            foreach(var v in filter.sharedMesh.vertices)
            {
                var world=filter.transform.TransformPoint(v);
                if(world.y>bounds.max.y-bounds.size.y*0.18f){sum+=world;count++;}
            }
        }
        if(count==0)throw new System.Exception("No chair-back geometry.");
        var direction=bounds.center-sum/count;direction.y=0;return direction.normalized;
    }
    private static Bounds BoundsOf(GameObject go)
    {
        var rs=go.GetComponentsInChildren<Renderer>();var b=rs[0].bounds;
        foreach(var r in rs.Skip(1))b.Encapsulate(r.bounds);
        return b;
    }
}
