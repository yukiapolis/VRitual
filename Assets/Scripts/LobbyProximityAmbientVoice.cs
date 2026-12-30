using System.Collections;
using UnityEngine;

/// <summary>
/// Plays a soft, periodic ambient vocal cue (e.g., meditating Elder's slow hum/chant)
/// when the player walks nearby, paired with a gentle meditative breathing sway.
/// </summary>
public sealed class LobbyProximityAmbientVoice : MonoBehaviour
{
    public AudioClip[] clips;
    public float triggerDistance = 2.1f;
    public float stopDistance = 3.0f;
    public float minInterval = 5.5f;
    public float maxInterval = 9.0f;

    private AudioSource source;
    private Transform spineBone;
    private bool active;
    Quaternion spineBefore, spineAfter;
    bool applied;
    LobbySocialPerception social;
    private Coroutine routine;

    private void Start()
    {
        social = GetComponent<LobbySocialPerception>();
        if (social && social.Phase4 && !GetComponent<LobbyElderBehavior>())
            gameObject.AddComponent<LobbyElderBehavior>();
        source = CourtyardPolishAudio.VoiceAnchor(gameObject).AddComponent<AudioSource>();
        source.spatialBlend = 1.0f;
        source.minDistance = 0.7f;
        source.maxDistance = 3.5f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.volume = 0.42f;
        source.playOnAwake = false;

        var anim = GetComponent<Animator>();
        if (anim) spineBone = anim.GetBoneTransform(HumanBodyBones.Spine);
    }

    private void Update()
    {
        RestoreBreath();
        if (!Camera.main) return;
        if (social && social.Phase4)
            source.volume = Mathf.MoveTowards(source.volume, social.Encounter.Engaged ? 0f : .42f, Time.deltaTime);
        Vector3 d = Camera.main.transform.position - transform.position;
        d.y = 0f;
        float dist = d.magnitude;

        if (!active && dist <= triggerDistance)
        {
            active = true;
            routine = StartCoroutine(Loop());
        }
        else if (active && dist > stopDistance)
        {
            active = false;
            if (routine != null) { StopCoroutine(routine); routine = null; }
        }
    }

    private IEnumerator Loop()
    {
        yield return new WaitForSeconds(0.5f);
        while (active)
        {
            float wait = Random.Range(minInterval, maxInterval);
            if (source && clips != null && clips.Length > 0)
            {
                var c = clips[Random.Range(0, clips.Length)];
                if (c)
                {
                    source.pitch = Random.Range(0.95f, 1.04f);
                    source.PlayOneShot(c, 0.88f);
                    wait = c.length + Random.Range(minInterval, maxInterval);
                }
            }
            yield return new WaitForSeconds(wait);
        }
    }

    void RestoreBreath()
    {
        if (applied && spineBone && spineBone.localRotation == spineAfter) spineBone.localRotation = spineBefore;
        applied = false;
    }

    void OnDisable()
    {
        RestoreBreath();
        if (routine != null) StopCoroutine(routine);
        if (source) source.Stop();
        routine = null;
        active = false;
    }

    private void LateUpdate()
    {
        if (!spineBone) return;
        float breath = Mathf.Sin(Time.time * 1.15f) * 2.5f;
        spineBefore = spineBone.localRotation;
        spineBone.localRotation *= Quaternion.Euler(breath, 0f, 0f);
        spineAfter = spineBone.localRotation;
        applied = true;
    }
}
