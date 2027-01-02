using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Keep the source FBX intact. Only omit skin beneath the fixed costume on import.
public sealed class RitualHostSkinMask : AssetPostprocessor
{
    void OnPostprocessModel(GameObject root)
    {
        if (assetPath != "Assets/albatross/Refined/AlbatrossWoman_Refined.fbx") return;
        foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (renderer.name != "bod") continue;
            var mesh = renderer.sharedMesh;
            if (!mesh || mesh.subMeshCount != 3 || mesh.bounds.size.z < 1.55f || mesh.bounds.size.z > 1.75f)
            {
                Debug.LogWarning("VRitual: review host skin mask for changed body mesh.");
                continue;
            }
            // In this FBX's body-local bind pose Z points up. Stop above the
            // trouser cuffs and below the neckline. Preserve arms and seam borders.
            var vertices = mesh.vertices;
            var covered = new bool[vertices.Length];
            for (int i = 0; i < vertices.Length; ++i)
            {
                var p = vertices[i];
                covered[i] = p.z > .39f && p.z < 1.19f && Mathf.Abs(p.x) < .26f;
            }
            var triangles = mesh.GetTriangles(0);
            var keep = new List<int>(triangles.Length);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i+1], c = triangles[i+2];
                if (covered[a] && covered[b] && covered[c]) continue;
                keep.Add(a);
                keep.Add(b);
                keep.Add(c);
            }
            mesh.SetTriangles(keep, 0, false);
        }
    }
}
