using System;
using UnityEngine;
using UnityEngine.SceneManagement;

// Presentation bindings for the two original hosts. Never replace the NPCs,
// their Animators, Avatars, skeletons or interaction transforms.
public sealed class B37HostLook : ScriptableObject
{
    const string Ritual = "Assets/Scenes/Diagnostics/OpeningRitualPreview.unity";

    [Serializable]
    public struct Part
    {
        public string rendererName;
        public Mesh expected;
        public Mesh replacement;
        public Mesh garmentR3;
        public Material material;
    }

    public Part[] man, woman;
    public RuntimeAnimatorController original, crossSeat;
    public bool applyHosts;
    public bool applySeat;
    public bool manClothesR3, womanClothesR3;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Listen()
    {
        // Also works when the editor enters play without reloading the domain.
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
    }

    static void Loaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.path == B37Dunes.Courtyard)
        {
            B37Dunes.Apply(scene);
            return;
        }
        if (scene.path != Ritual) return;
        var look = Resources.Load<B37HostLook>("Art37/Hosts");
        if (!look)
        {
            Debug.LogError("[Art37] Missing host bindings. Original visuals retained.");
            return;
        }
        if (!look.applyHosts) return;
        foreach (var root in scene.GetRootGameObjects())
        {
            var opening = root.GetComponentInChildren<RitualOpeningPreview>(true);
            if (!opening) continue;
            look.Apply(opening, look.applySeat);
            return;
        }
        Debug.LogError("[Art37] No ritual opening found. Original visuals retained.");
    }

    static SkinnedMeshRenderer[] Resolve(Animator animator, Part[] parts, bool wearR3)
    {
        if (!animator || !animator.isHuman || !animator.avatar || !animator.avatar.isValid
            || parts == null || parts.Length == 0) return null;

        var renderers = animator.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var resolved = new SkinnedMeshRenderer[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            var part = parts[i];
            if (wearR3 && part.garmentR3 && (!part.expected || part.garmentR3.bindposeCount != part.expected.bindposeCount)) return null;
            if (!part.expected || !part.replacement || !part.material ||
                !part.material.shader || !part.material.shader.isSupported) return null;
            foreach (var r in renderers)
            {
                if (r.name != part.rendererName || r.sharedMesh != part.expected) continue;
                if (!r.rootBone || r.bones.Length != part.replacement.bindposeCount) return null;
                resolved[i] = r;
                break;
            }
            if (!resolved[i]) return null;
        }
        return resolved;
    }

    static void Bind(SkinnedMeshRenderer[] renderers, Part[] parts, bool wearR3)
    {
        for (int i = 0; i < parts.Length; i++)
        {
            var r = renderers[i];
            var bounds = r.localBounds;
            r.sharedMesh = wearR3 && parts[i].garmentR3 ? parts[i].garmentR3 : parts[i].replacement;
            r.sharedMaterial = parts[i].material;
            r.localBounds = bounds;
        }
    }

    public void Apply(RitualOpeningPreview opening, bool useAnimation, bool useClothing = true)
    {
        // Resolve both sets first so a mismatched rig can't leave a partial swap.
        bool dressM = useClothing && manClothesR3, dressF = useClothing && womanClothesR3;
        var male = Resolve(opening.maleVisible, man, dressM);
        var female = Resolve(opening.femaleVisible, woman, dressF);
        if (male == null || female == null ||
            (useAnimation && (!crossSeat || opening.femaleVisible.runtimeAnimatorController != original)))
        {
            Debug.LogError("[Art37] Host rig, controller or material mismatch. Original host visuals retained.", opening);
            return;
        }
        Bind(male, man, dressM);
        Bind(female, woman, dressF);
        if (useAnimation)
        {
            opening.femaleVisible.runtimeAnimatorController = crossSeat;
            if (Application.isPlaying)
            {
                opening.femaleVisible.gameObject.AddComponent<B37SeatVisual>();
                if (dressM) B37SeatedWardrobe.Install(opening.maleVisible, false);
                if (dressF) B37SeatedWardrobe.Install(opening.femaleVisible, true);
            }
        }
        Debug.Log($"[Art37] Host skins {male.Length}/{female.Length}, R2 animation {useAnimation}.", opening);
    }
}
