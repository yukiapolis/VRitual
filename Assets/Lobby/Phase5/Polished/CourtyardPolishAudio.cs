using UnityEngine;
using Step = LobbyMirrorFlow.Step;

// A read-only observer. LobbyOrientation owns the flow; LobbyGuideBehavior finishes its palm IK in LateUpdate.
[DisallowMultipleComponent, DefaultExecutionOrder(500)]
public sealed class CourtyardPolishAudio : MonoBehaviour
{
    public LobbyOrientation lobby;
    public LobbyPlanarMirror mirror;
    public Transform guidePalm;
    public Transform guide, companionA, companionB, elder;
    public AudioSource stargazer;
    public AudioSource demo, touch, opening, recover, ambience;

    public int DemoCount { get; private set; }
    public int TouchCount { get; private set; }
    public int OpenCount { get; private set; }
    public int RecoveryCount { get; private set; }

    readonly AudioSource[] voices = new AudioSource[5];
    MaterialPropertyBlock ripple;
    int rippleCenter;
    const float RoomLevel = .70f, Duck = .70795f;
    bool started, demoRequested, portalActive, fading, fadeLogged;
    float level, mix = 1f;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    readonly bool[] spoke = new bool[5];
    float closest;
#endif

    // Existing voice controllers keep ownership of timing, random selection, pitch and lip sync.
    public static GameObject VoiceAnchor(GameObject actor)
    {
        if (actor.scene.name != "OpeningCourtyardPreview") return actor;
        var body = actor.GetComponent<Animator>();
        if (!body || !body.isHuman) return actor;
        var bone = body.GetBoneTransform(HumanBodyBones.Jaw) ?? body.GetBoneTransform(HumanBodyBones.Head);
        return bone ? bone.gameObject : actor;
    }

    static AudioSource Configure(Transform actor, float near, float far)
    {
        if (!actor) return null;
        var source = VoiceAnchor(actor.gameObject).GetComponent<AudioSource>();
        if (!source) source = actor.GetComponent<AudioSource>();
        if (!source) return null;
        source.minDistance = near;
        source.maxDistance = far;
        source.dopplerLevel = 0;
        source.spatialBlend = 1;
        source.rolloffMode = AudioRolloffMode.Linear;
        return source;
    }

    void Start()
    {
        if (!lobby || !mirror || !guidePalm || !ambience || !demo || !touch || !opening || !recover ||
            gameObject.scene.name != "OpeningCourtyardPreview")
        {
            Debug.LogError("[CourtyardAudio] Missing courtyard bindings or incorrect scene.", this);
            enabled = false;
            return;
        }
        ripple = new MaterialPropertyBlock();
        rippleCenter = Shader.PropertyToID("_RippleCenter");
        // The NPCs construct their own AudioSources during Start, before this component.
        voices[0] = Configure(guide, .9f, 7f);
        voices[1] = Configure(companionA, .7f, 5f);
        voices[2] = Configure(companionB, .7f, 5f);
        voices[3] = Configure(elder, .7f, 4f);
        voices[4] = stargazer;
        started = true;
        BeginRoom();
    }

    // The existing NatureAmbience is persistent across scenes. Silence it only for this
    // courtyard, preserving its playback position, mix settings and prior mute state.
    AudioSource legacy;
    bool wasMuted;
    void BeginRoom()
    {
        var original=FindFirstObjectByType<RitualAmbience>();
        legacy=original ? original.GetComponent<AudioSource>() : null;
        if(legacy){wasMuted=legacy.mute;legacy.mute=true;}
        level = 0;
        ambience.volume = 0;
        ambience.Play();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log($"[CourtyardAudio] {ambience.clip.name} loop={ambience.loop} playing={ambience.isPlaying} 2D={ambience.spatialBlend==0}", this);
#endif
    }

    void OnEnable() { if (started) BeginRoom(); }
    void OnDisable()
    {
        if (!started) return;
        if(legacy)legacy.mute=wasMuted;
        foreach (var src in new[] { demo, touch, opening, recover, ambience })
            if (src) src.Stop();
    }

    void LateUpdate()
    {
        if (!lobby || !lobby.isActiveAndEnabled || !mirror || !mirror.mirrorSurface) return;
        var flow = lobby.Flow;
        if (flow.Stage == Step.Demonstrate)
        {
            // The one-frame visual cue arms the sound. Require the actual palm at the glass.
            if (flow.DemoRipple)
            {
                demoRequested = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                closest = float.MaxValue;
#endif
            }
            if (demoRequested && guidePalm)
            {
                // Match the mirror's depth tolerance, independently of sideways
                // variation in the hand pose near the designated ripple point.
                var offset = guidePalm.position - mirror.DemoPoint;
                float depth = Vector3.Dot(offset, mirror.Front);
                float distance = offset.magnitude;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                closest = Mathf.Min(closest, distance);
#endif
                if (depth >= -.09f && depth <= .065f && distance <= .10f)
                {
                    demoRequested = false;
                    Play(demo, guidePalm.position - depth * mirror.Front, ++DemoCount, 0, depth);
                }
            }
        }
        else
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (demoRequested) Debug.LogWarning($"[CourtyardAudio] Demo had no palm contact, nearest={closest:F3}m", this);
#endif
            demoRequested = false;
        }

        // TouchHand is only set on an accepted contact. Holding a palm, retries after load
        // failure and a hand already resting on the glass do not generate a new opening.
        if (!portalActive && flow.Stage == Step.Opening && flow.TouchHand != 0)
        {
            portalActive = true;
            mirror.mirrorSurface.GetPropertyBlock(ripple);
            Vector4 uv = ripple.GetVector(rippleCenter);
            float x = (mirror.flipU ? .5f - uv.x : uv.x - .5f) * mirror.Width;
            float y = (mirror.flipV ? .5f - uv.y : uv.y - .5f) * mirror.mirrorSurface.bounds.size.y;
            Play(touch, mirror.Center + mirror.Side * x + Vector3.up * y, ++TouchCount, flow.TouchHand);
            Play(opening, mirror.frame ? mirror.frame.bounds.center : mirror.Center, ++OpenCount);
        }
        else if (portalActive && flow.Stage < Step.Opening)
        {
            portalActive = false;
            Play(recover, mirror.Center, ++RecoveryCount);
        }

        bool loading = flow.Stage == Step.Loading;
        if (loading != fading) { fading = loading; fadeLogged = false; }
        Mix(Time.unscaledDeltaTime);
    }

    void Play(AudioSource src, Vector3 position, int count, int hand = 0, float gap = 0)
    {
        src.transform.position = position;
        src.PlayOneShot(src.clip);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log($"[CourtyardAudio] {src.clip.name} #{count} hand={hand} gap={gap:F3}m playing={src.isPlaying} xyz={position:F2} frame={Time.frameCount}", this);
#endif
    }

    void Mix(float dt)
    {
        bool speaking = false;
        for (int i = 0; i < voices.Length; i++)
        {
            var v = voices[i];
            if (!v || !v.isPlaying || v.volume < .01f || !lobby.viewer) continue;
            if ((v.transform.position - lobby.viewer.transform.position).sqrMagnitude >= v.maxDistance * v.maxDistance) continue;
            speaking = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!spoke[i])
            {
                spoke[i] = true;
                Debug.Log($"[CourtyardAudio] voice {i} audible at {v.name} range={v.minDistance:F1}–{v.maxDistance:F1}m", this);
            }
#endif
        }

        // Match the existing .35 s transition; no cross-scene objects or listener changes.
        mix = Mathf.MoveTowards(mix, fading ? 0f : 1f, dt / .26f);
        level = Mathf.MoveTowards(level, RoomLevel * (speaking ? Duck : 1f), dt * 1.4f);
        ambience.volume = level * mix;
        demo.volume = touch.volume = opening.volume = recover.volume = mix;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (fading && mix == 0 && !fadeLogged)
        {
            fadeLogged = true;
            Debug.Log("[CourtyardAudio] courtyard fade complete before scene load; ambience=0", this);
        }
#endif
    }
}
