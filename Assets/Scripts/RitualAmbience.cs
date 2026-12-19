using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class RitualAmbience : MonoBehaviour
{
    const float BedVolume = .12f;
    const float FadeInSeconds = 4f;
    const float CueGain = .08f;
    const float ListeningGain = .025f;

    static RitualAmbience instance;
    AudioSource bed;
    AudioSource conversationCue;
    RitualHostMealPreview meal;
    RitualMealResponse response;
    RitualDrinkPreview drink;
    bool enabledScene;
    float fade;
    float duck = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance) return;
        var clip = Resources.Load<AudioClip>("Interaction/NatureAmbience");
        if (!clip)
        {
            Debug.LogWarning("[RitualAmbience] Missing nature ambience.");
            return;
        }

        var root = new GameObject("Ritual Nature Ambience");
        DontDestroyOnLoad(root);
        instance = root.AddComponent<RitualAmbience>();
        instance.bed = root.AddComponent<AudioSource>();
        var source = instance.bed;
        source.clip = clip;
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;
        source.dopplerLevel = 0f;
        source.priority = 160;
        source.volume = 0f;
        SceneManager.activeSceneChanged += instance.OnSceneChanged;
        instance.OnSceneChanged(default, SceneManager.GetActiveScene());
    }

    public static void PrioritizeConversationCue(AudioSource cue)
    {
        if (instance) instance.conversationCue = cue;
    }

    void OnSceneChanged(Scene previous, Scene next)
    {
        enabledScene = next.IsValid() && next.buildIndex >= 0;
        conversationCue = null;
        meal = null;
        response = null;
        drink = null;

        if (!enabledScene) return;
        foreach (var root in next.GetRootGameObjects())
        {
            meal ??= root.GetComponentInChildren<RitualHostMealPreview>(true);
            response ??= root.GetComponentInChildren<RitualMealResponse>(true);
            drink ??= root.GetComponentInChildren<RitualDrinkPreview>(true);
        }

        // Both build scenes share this source and its current playback position.
        if (!bed.isPlaying) bed.Play();
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        fade = Mathf.MoveTowards(fade, enabledScene ? 1f : 0f, dt / FadeInSeconds);
        bool mealCue = meal && (meal.Stage == "HostEating" || meal.Stage == "HostessChewing" || meal.Stage == "PlayerChewing"
            || (meal.Voice && meal.Voice.isPlaying) || (meal.FemaleVoice && meal.FemaleVoice.isPlaying));
        float targetGain = 1f;
        if (response && (response.Waiting || response.PreparingMicrophone)) targetGain = ListeningGain;
        else if ((conversationCue && conversationCue.isPlaying)
            || mealCue || (drink && drink.HasAudibleDrinkCue)) targetGain = CueGain;
        duck = Mathf.MoveTowards(duck, targetGain, dt / (targetGain < duck ? .05f : 1.2f));

        bed.volume = BedVolume * Mathf.SmoothStep(0f, 1f, fade) * duck;
        if (!enabledScene && fade <= 0f && bed.isPlaying) bed.Stop();
    }

    void OnDestroy()
    {
        SceneManager.activeSceneChanged -= OnSceneChanged;
        if (instance == this) instance = null;
    }
}
