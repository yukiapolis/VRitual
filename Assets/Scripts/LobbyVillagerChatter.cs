using UnityEngine;

public sealed class LobbyVillagerChatter : MonoBehaviour
{
    public Transform speakerA;
    public Transform speakerB;
    public AudioClip[] clipsA;
    public AudioClip[] clipsB;
    public AudioClip[] voiceClips;
    public float triggerDistance = 2.1f;
    public float stopDistance = 3.0f;

    private static AudioSource AddVoiceSource(GameObject go)
    {
        var s = CourtyardPolishAudio.VoiceAnchor(go).AddComponent<AudioSource>();
        s.spatialBlend = 1.0f;
        s.minDistance = 0.7f;
        s.maxDistance = 3.5f;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.volume = 0.42f;
        s.playOnAwake = false;
        return s;
    }

    LobbySocialPerception social;
    LobbySocialPose a, b;
    AudioSource sourceA, sourceB;
    float nextTurn, glance, pauseTime, follow;
    bool nextA = true, leadB, paused, glanced, wasEngaged, legacyNear;

    void Start()
    {
        if (!speakerA || !speakerB) { enabled = false; return; }
        sourceA = AddVoiceSource(speakerA.gameObject);
        sourceB = AddVoiceSource(speakerB.gameObject);
        if (social && social.Phase4) social.PairWith(speakerB, b.Head);
    }

    void OnEnable()
    {
        if (!speakerA || !speakerB) { enabled = false; return; }
        // Pose helpers are not serialized across an Editor domain reload.
        a = new LobbySocialPose(speakerA);
        b = new LobbySocialPose(speakerB);
        social = speakerA.GetComponent<LobbySocialPerception>();
        if (social && social.Phase4) social.PairWith(speakerB, b.Head);
    }

    void OnDisable()
    {
        a?.Restore();
        b?.Restore();
        if (sourceA) sourceA.Stop();
        if (sourceB) sourceB.Stop();
        if (social) social.PairWith(null, null);
        paused = glanced = wasEngaged = false;
        nextTurn = glance = follow = pauseTime = 0;
    }

    void Update()
    {
        a.Restore();
        b.Restore();
        if (!speakerA || !speakerB) { enabled = false; return; }
        float dt = Time.deltaTime;
        glance = Mathf.Max(0, glance - dt);
        follow = Mathf.Max(0, follow - dt);
        if (social && social.Phase4)
        {
            var e = social.Encounter;
            if (e.State == LobbySocialState.Idle)
            {
                glanced = false;
                glance = 0;
            }
            if (!social.IsOccupied && !glanced && e.State == LobbySocialState.Attend && social.Distance < 3.8f)
            {
                glanced = true;
                glance = .65f;
                leadB = social.PartnerLeads;
            }
            if (e.Engaged && !wasEngaged)
            {
                leadB = social.PartnerLeads;
                pauseTime = 0;
                follow = 0;
            }
            if (wasEngaged && !e.Engaged)
            {
                if (e.State == LobbySocialState.Resume) follow = .55f;
                nextTurn = .65f;
            }
            wasEngaged = paused = e.Engaged;
        }
        else
        {
            paused = wasEngaged = false;
            var camera = Camera.main;
            if (!camera) return;
            Vector3 offset = camera.transform.position - (speakerA.position + speakerB.position) * .5f;
            offset.y = 0;
            legacyNear = offset.magnitude <= (legacyNear ? stopDistance : triggerDistance);
            if (!legacyNear) return;
        }

        if (paused) pauseTime += dt;
        float targetVolume = paused ? 0 : glance > 0 ? .18f : .42f;
        float volume = Mathf.MoveTowards(sourceA.volume, targetVolume, dt * 1.4f);
        sourceA.volume = sourceB.volume = volume;
        if (paused)
        {
            if (volume <= 0) { sourceA.Stop(); sourceB.Stop(); }
            return;
        }
        nextTurn -= dt;
        if (nextTurn > 0 || sourceA.isPlaying || sourceB.isPlaying) return;
        var source = nextA ? sourceA : sourceB;
        var pool = nextA ? clipsA : clipsB;
        if (pool == null || pool.Length == 0) pool = voiceClips;
        var clip = pool != null && pool.Length > 0 ? pool[Random.Range(0, pool.Length)] : null;
        source.pitch = Random.Range(.96f, 1.04f);
        if (clip) source.PlayOneShot(clip, Random.Range(.8f, .96f));
        nextTurn = (clip ? clip.length / source.pitch : .9f) + Random.Range(.45f, .95f);
        nextA = !nextA;
    }

    void LateUpdate()
    {
        Transform viewer = social && social.Phase4 ? social.Viewer : null;
        float first = paused ? 1 : glance > 0 || follow > 0 ? .55f : 0;
        float second = paused && pauseTime >= .35f ? 1 : 0;
        float opening = paused && pauseTime > .25f ? 1 : 0;
        bool exchange = paused && pauseTime > 1.2f && pauseTime % 2.6f < .7f;
        a.Apply(exchange && leadB ? b.Head : viewer, leadB ? second : first, leadB ? (pauseTime > .65f ? second : 0) : opening, 0);
        b.Apply(exchange && !leadB ? a.Head : viewer, leadB ? first : second, leadB ? opening : (pauseTime > .65f ? second : 0), 0);
    }
}
