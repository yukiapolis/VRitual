#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Read-only snapshot of live or serialized courtyard references.
// This never instantiates materials, moves objects or starts an interaction.
public static class B37Audit
{
    const string Polish = "Assets/Lobby/Phase5/Polished/";
    const string ScenePath = "Assets/Scenes/Diagnostics/OpeningCourtyardPreview.unity";

    static string Ref(Object value)
    {
        if (!value) return "(none)";
        string path = AssetDatabase.GetAssetPath(value);
        return string.IsNullOrEmpty(path) ? value.name + " [scene/runtime]" :
            path + "#" + value.name + " " + AssetDatabase.AssetPathToGUID(path);
    }

    static string Location(Component obj)
    {
        var path = obj.name;
        for (Transform t = obj.transform.parent; t; t = t.parent)
            path = t.name + "/" + path;
        return path;
    }

    public static string Report()
    {
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.isLoaded) return "No loaded courtyard";
        bool play = Application.isPlaying;
        var roots = scene.GetRootGameObjects();
        T[] All<T>() where T : Component => roots.SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();
        var report = new StringBuilder();
        void Line(string text) => report.AppendLine(text);
        var renderers = All<Renderer>();
        var levels = All<LODGroup>();
        Line($"{scene.path} play={play} dirty={scene.isDirty} frame={Time.frameCount} engine={Application.unityVersion}");
        Line($"Renderers={renderers.Length} LODGroups={levels.Length} activeLOD={levels.Count(x=>x.enabled && x.gameObject.activeInHierarchy)}");
        foreach (var group in levels.GroupBy(g => g.lodCount))
            Line($"LOD levels={group.Key} groups={group.Count()} first={Location(group.First())}");
        var meshes = All<MeshFilter>().Where(m => m.sharedMesh).GroupBy(m => AssetDatabase.GetAssetPath(m.sharedMesh));
        foreach (var g in meshes.Where(g => g.Key.Contains("Prefabs/") || g.Key.Contains("LOD") || g.Key.Contains("Dune")))
            Line($"ENV {g.Key} filters={g.Count()} LODparent={g.Count(m => m.GetComponentInParent<LODGroup>(true))}");
        var mats = renderers.SelectMany(r=>r.sharedMaterials).Where(m=>m).ToLookup(m=>m);
        var sky = RenderSettings.skybox;
        Line("Skybox " + Ref(sky));
        foreach (var m in mats.Select(g=>g.Key).Append(sky).Where(m=>m &&
                     (m == sky || AssetDatabase.GetAssetPath(m).StartsWith(Polish) || m.name.StartsWith("Court_"))).Distinct())
        {
            Line($"Material {Ref(m)} slots={mats[m].Count()} shader={m.shader.name}");
            foreach (var prop in m.GetTexturePropertyNames())
            {
                var tex = m.GetTexture(prop);
                if (tex) Line($"  {prop} {Ref(tex)} {tex.width}x{tex.height} format={tex.graphicsFormat} mips={tex.mipmapCount}");
            }
        }
        foreach (var a in All<Animator>().Where(a => a.name.StartsWith("Villager_") || a.name=="Lobby_Unisex_Test"))
        {
            var skins = a.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Line($"Actor {Location(a)} enabled={a.isActiveAndEnabled} humanoid={a.isHuman} validAvatar={a.avatar && a.avatar.isValid} controller={Ref(a.runtimeAnimatorController)} avatar={Ref(a.avatar)}");
            foreach (var g in skins.GroupBy(x => AssetDatabase.GetAssetPath(x.sharedMesh)))
                Line($"  Skin source={g.Key} count={g.Count()} enabled={g.Count(x=>x.enabled && x.gameObject.activeInHierarchy)}");
            foreach (var skin in skins.Where(x=>x.sharedMesh && (x.name.Contains("clothe") || x.name.Contains("pants") || x.sharedMesh.blendShapeCount>0)))
            {
                var mesh = skin.sharedMesh;
                Line($"  {skin.name} mesh={Ref(mesh)} root={skin.rootBone} nullBones={skin.bones.Count(b=>!b)} materials={string.Join(",",skin.sharedMaterials.Select(Ref))} shapes={string.Join(",",Enumerable.Range(0,mesh.blendShapeCount).Select(mesh.GetBlendShapeName))}");
            }
        }
        foreach (var b in All<MonoBehaviour>().Where(b=>b))
        {
            var n = b.GetType().Name;
            if (!(n.StartsWith("Lobby") || n.StartsWith("CourtyardPolish") || n.Contains("Telemetr") || n.Contains("Study"))) continue;
            Line($"Script {Location(b)} {n} enabled={b.isActiveAndEnabled}");
            using (var obj = new SerializedObject(b))
            {
                var p = obj.GetIterator();
                while (p.NextVisible(true))
                {
                    if (p.propertyType!=SerializedPropertyType.ObjectReference || !p.objectReferenceValue) continue;
                    var value = p.objectReferenceValue;
                    if (value is AudioClip || value is Sprite || value is AudioSource || n=="LobbyStarFeedback" || n=="LobbyStarTarget")
                        Line($"  {p.propertyPath}={Ref(value)}");
                }
            }
        }
        foreach (var star in All<LobbyStarTarget>())
        {
            var f = star.feedback;
            Line($"Star {star.name} feedback={f} glow={(f ? f.glow : null)}");
            foreach (var r in star.GetComponentsInChildren<Renderer>(true))
                Line($"  Star renderer {r.name} {Ref(r.sharedMaterial)}");
        }
        foreach (var src in All<AudioSource>())
        {
            var resource = src.resource;
            Line($"Audio {Location(src)} {Ref(resource)} active={src.isActiveAndEnabled} playing={src.isPlaying} loop={src.loop} 3D={src.spatialBlend:F2} doppler={src.dopplerLevel:F2}");
        }
        foreach (var mix in All<CourtyardPolishAudio>())
            Line($"Mirror counts demo={mix.DemoCount} touch={mix.TouchCount} open={mix.OpenCount} recover={mix.RecoveryCount}");
        foreach (var img in All<Image>().Where(i => i.sprite && AssetDatabase.GetAssetPath(i.sprite).StartsWith(Polish)))
        {
            Line($"Image {Location(img)} active={img.isActiveAndEnabled} sprite={Ref(img.sprite)} type={img.type} border={img.sprite.border} size={img.rectTransform.rect.size}");
            var button = img.GetComponent<Button>();
            if (button) Line($"  {button.transition} highlighted={Ref(button.spriteState.highlightedSprite)} pressed={Ref(button.spriteState.pressedSprite)}");
        }
        string output = "Captures/Art37/audit_" + (play ? "play" : "edit") + ".txt";
        Directory.CreateDirectory("Captures/Art37");
        File.WriteAllText(output, report.ToString());
        return output + " LOD=" + levels.Length + " images=" + All<Image>().Length;
    }
}
#endif
