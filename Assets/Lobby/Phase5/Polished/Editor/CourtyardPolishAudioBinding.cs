using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class CourtyardPolishAudioBinding
{
    const string Folder = "Assets/Lobby/Phase5/Polished/Audio/";

    static T One<T>(Scene scene) where T : Component
    {
        var all = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
        if (all.Length != 1) throw new InvalidOperationException($"Expected one {typeof(T).Name}, found {all.Length}.");
        return all[0];
    }

    static void Changed(Object obj)
    {
        if (PrefabUtility.IsPartOfPrefabInstance(obj))
            PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
        EditorUtility.SetDirty(obj);
    }

    static AudioSource BindSource(Transform parent, AudioClip clip, float near, float far, bool loop = false)
    {
        Transform child = parent.Find(clip.name);
        if (!child)
        {
            child = new GameObject(clip.name).transform;
            child.SetParent(parent, false);
        }
        var src = child.GetComponent<AudioSource>();
        if (!src) src = child.gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.clip = clip;
        src.volume = loop ? 0f : 1f;
        src.loop = loop;
        src.dopplerLevel = 0f;
        src.spatialBlend = loop ? 0f : 1f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = near;
        src.maxDistance = far;
        Changed(src);
        return src;
    }

    public static void Apply()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != "Assets/Scenes/Diagnostics/OpeningCourtyardPreview.unity")
            throw new InvalidOperationException("Run the audio binding only in the courtyard in Edit Mode.");

        var guide = One<LobbyGuideBehavior>(scene);
        var chat = One<LobbyVillagerChatter>(scene);
        var elder = One<LobbyProximityAmbientVoice>(scene);
        var star = One<LobbyStargazerBehavior>(scene);
        var lobby = One<LobbyOrientation>(scene);
        var mirror = One<LobbyPlanarMirror>(scene);
        var palm = guide.GetComponentsInChildren<Transform>(true).Single(t => t.name == "RightPalmContact");
        if (!chat.speakerA || !chat.speakerB || !star.voice || !mirror.mirrorSurface)
            throw new InvalidOperationException("Missing an original voice or mirror anchor.");
        var named = new Dictionary<string, AudioClip>();
        AudioClip Clip(string key)
        {
            if (named.TryGetValue(key, out var cached)) return cached;
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Folder + key + ".wav");
            if (!clip || clip.channels != 1 || clip.frequency != 48000)
                throw new InvalidOperationException("Expected 48 kHz mono " + key + ".wav");
            named.Add(key, clip);
            return clip;
        }

        // Resolve all 18 clips before writing any scene references. Preserve the order of
        // all existing random pools, including the guide's legacy dormant voice pool.
        AudioClip Replacement(AudioClip original)
        {
            if (!original) throw new InvalidOperationException("A voice reference is missing.");
            return Clip(original.name);
        }
        var guidePool = guide.humClips.Select(Replacement).ToArray();
        var poolA = chat.clipsA.Select(Replacement).ToArray();
        var poolB = chat.clipsB.Select(Replacement).ToArray();
        var meditation = elder.clips.Select(Replacement).ToArray();
        var click = Clip("Albatross_AttentionClick");
        var hum = Clip("Albatross_ApprovalHum");
        var demo = Clip("Mirror_DemoRipple");
        var touch = Clip("Mirror_PlayerTouchRipple");
        var open = Clip("Mirror_PortalOpen_GoldResonance");
        var recover = Clip("Mirror_PortalRecover");
        var ambience = Clip("Courtyard_NightAmbience_Loop");
        if (named.Count != 18) throw new InvalidOperationException($"Expected 18 distinct WAVs, found {named.Count}.");

        guide.humClips = guidePool;
        guide.attentionClick = star.attentionClick = click;
        guide.approvalHum = star.approvalHum = hum;
        chat.clipsA = poolA;
        chat.clipsB = poolB;
        elder.clips = meditation;
        star.voice.spatialBlend = 1;
        star.voice.dopplerLevel = 0;
        star.voice.minDistance = .9f;
        star.voice.maxDistance = 7f;
        star.voice.rolloffMode = AudioRolloffMode.Linear;
        foreach (var obj in new Object[] { guide, chat, elder, star, star.voice }) Changed(obj);

        var root = scene.GetRootGameObjects().SingleOrDefault(go => go.name == "CourtyardPolishAudio");
        if (!root) root = new GameObject("CourtyardPolishAudio");
        var audio = root.GetComponent<CourtyardPolishAudio>();
        if (!audio) audio = root.AddComponent<CourtyardPolishAudio>();
        audio.mirror = mirror;
        audio.lobby = lobby;
        audio.guidePalm = palm;
        audio.guide = guide.transform;
        audio.companionA = chat.speakerA;
        audio.companionB = chat.speakerB;
        audio.elder = elder.transform;
        audio.stargazer = star.voice;
        audio.demo = BindSource(root.transform, demo, .6f, 5f);
        audio.touch = BindSource(root.transform, touch, .6f, 6f);
        audio.opening = BindSource(root.transform, open, 1.4f, 10f);
        audio.recover = BindSource(root.transform, recover, .9f, 6f);
        audio.ambience = BindSource(root.transform, ambience, 1f, 7f, true);
        Changed(audio);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[CourtyardAudio] Bound 13 voice masters, 4 mirror one-shots and one ambient loop in courtyard.");
    }
}
