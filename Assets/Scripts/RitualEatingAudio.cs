using System.Collections;
using UnityEngine;

// One serving per eater per ceremony. Replays never enter this live consumption path.
[DisallowMultipleComponent]
public sealed class RitualEatingAudio : MonoBehaviour
{
    public enum Eater { Host, Hostess, Participant }
    public AudioClip[] crunch = new AudioClip[3];
    [Range(.2f,.8f)] public float quietSeconds = .4f;
    public bool playHostResponses = true;
    public int CrunchCount { get; private set; }
    public string Failure { get; private set; }
    public bool Busy { get; private set; }
    public double LastEndDsp { get; private set; }
    readonly AudioSource[] sources = new AudioSource[3];
    readonly bool[] eaten = new bool[3];
    int previous = -1;

#if UNITY_EDITOR
    void Reset()
    {
        crunch = new AudioClip[3];
        for (int i=0;i<crunch.Length;i++)
            crunch[i] = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/Eating/NutCrunch_{i+1:00}.wav");
    }
#endif

    public string Problem()
    {
        if (crunch == null || crunch.Length != 3) return "Assign three NutCrunch clips";
        for (int i=0;i<3;i++)
            if (!crunch[i] || crunch[i].length <= 0 || crunch[i] == crunch[(i+1)%3])
                return "Assign three distinct NutCrunch clips";
        return (enabled && gameObject.activeInHierarchy) ? null : "Enable RitualEatingAudio";
    }

    public static AudioSource Source(Transform parent,string label,bool spatial)
    {
        var source = new GameObject(label).AddComponent<AudioSource>();
        source.transform.SetParent(parent,false);
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = spatial ? 1f : 0f;
        source.minDistance = .45f;
        source.maxDistance = 8f;
        source.dopplerLevel = 0f;
        return source;
    }

    public void Initialize(RitualSpaceBindings space)
    {
        sources[0] = Source(space.maleRig.Mouth,"HostCrunch",true);
        sources[1] = Source(space.femaleRig.Mouth,"HostessCrunch",true);
        sources[2] = Source(transform,"ParticipantCrunch",false);
        foreach (var clip in crunch) clip.LoadAudioData();
    }

    public IEnumerator Chew(Eater eater, RitualMealResponse gate)
    {
        int id = (int)eater;
        if (Busy || eaten[id]) { Failure = "Repeated consumption for " + eater; yield break; }
        gate.Cancel();
        Busy = true;
        int choice = previous < 0 ? Random.Range(0,3) : (previous + Random.Range(1,3)) % 3;
        var source = sources[id];
        var clip = crunch[choice];
        float timeout = Time.realtimeSinceStartup + 5f;
        while (clip.loadState != AudioDataLoadState.Loaded && Time.realtimeSinceStartup < timeout &&
            clip.loadState != AudioDataLoadState.Failed) yield return null;
        if (clip.loadState != AudioDataLoadState.Loaded || !source || !source.isActiveAndEnabled)
        {
            Failure = "Crunch source or clip unavailable for " + eater;
            Busy = false;
            yield break;
        }
        previous = choice;
        source.clip = clip;
        source.volume = id == 2 ? .54f : .85f;
        double start = AudioSettings.dspTime;
        source.Play();
        eaten[id] = true;
        CrunchCount++;
        yield return null;
        while (source && source.isPlaying) yield return null;
        LastEndDsp = AudioSettings.dspTime;
        if (!Busy || LastEndDsp-start < clip.length-.08) Failure = "Interrupted crunch for " + eater;
        // Capture will start fresh after the physical speaker tail, independent of simulation speed.
        yield return new WaitForSecondsRealtime(quietSeconds);
        Busy = false;
    }

    public void StopEating()
    {
        foreach (var source in sources) if (source) source.Stop();
        Busy = false;
    }
    void OnDisable() => StopEating();
}
