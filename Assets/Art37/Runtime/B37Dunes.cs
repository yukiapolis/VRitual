using UnityEngine;
using UnityEngine.SceneManagement;

// This layer is installed only by the courtyard's visual bootstrap.
// Retain the environment transform, original collider and shared source assets.
public static class B37Dunes
{
    const string Root = "Art37/Dunes/";
    public const string Courtyard = "Assets/Scenes/Diagnostics/OpeningCourtyardPreview.unity";

    public static MeshFilter Original(Scene scene)
    {
        if (scene.path != Courtyard) return null;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                if (mf.name == "Environment Dunes" && mf.sharedMesh && mf.GetComponent<MeshRenderer>()) return mf;
        return null;
    }

    public static bool GetVisual(out Mesh mesh, out Material material)
    {
        var model = Resources.Load<GameObject>(Root + "Dunes_Moonlight");
        var mf = model ? model.GetComponentInChildren<MeshFilter>(true) : null;
        mesh = mf ? mf.sharedMesh : null;
        material = Resources.Load<Material>(Root + "MoonlitDunes");
        return mesh && material && material.shader && material.shader.isSupported && material.mainTexture
            && mesh.subMeshCount == 1 && mesh.GetIndexCount(0) == 221184
            && (mesh.bounds.min - Vector3.zero).sqrMagnitude < .0001f
            && (mesh.bounds.size - new Vector3(200, 33.39364f, 200)).sqrMagnitude < .0001f;
    }

    public static void Apply(Scene scene)
    {
        if (scene.path != Courtyard || !Application.isPlaying) return;
        var mf = Original(scene);
        if (!mf || !GetVisual(out var mesh, out var mat))
        {
            Debug.LogError("[Art37] Courtyard dunes or verified moonlight assets unavailable. Retained existing dunes.");
            return;
        }
        var original = mf.GetComponent<MeshRenderer>();
        if (mf.sharedMesh == mesh && original.sharedMaterial == mat) return;
        if ((mf.transform.localScale - Vector3.one).sqrMagnitude > .00001f)
        {
            Debug.LogError("[Art37] Unexpected scale on Environment Dunes. Refusing to scale baked terrain again.", mf);
            return;
        }

        // A combined static batch cannot safely have its submesh swapped.
        if (original.isPartOfStaticBatch)
        {
            const string child = "Moonlit Dunes Visual";
            if (mf.transform.Find(child)) return;
            var go = new GameObject(child);
            go.layer = mf.gameObject.layer;
            go.transform.SetParent(mf.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var display = go.AddComponent<MeshRenderer>();
            display.sharedMaterial = mat;
            display.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            display.receiveShadows = false;
            display.enabled = original.enabled;
            original.forceRenderingOff = true;
        }
        else
        {
            mf.sharedMesh = mesh;
            original.sharedMaterial = mat;
        }
        Debug.Log("[Art37] Moonlit dunes active, baked 200 x 33.394 x 200 m. " + mf.transform.position, mf);
    }
}
