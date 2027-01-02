using UnityEngine;

// A slow, one-way dusk within this performance only. Waiting for the
// participant lets the current colour settle, without advancing the story.
[DisallowMultipleComponent]
public sealed class RitualSkyTime : MonoBehaviour
{
    static readonly int Twilight = Shader.PropertyToID("_RitualTwilight");
    Renderer backdrop;
    MaterialPropertyBlock block;
    RitualOpeningPreview opening;
    RitualWashPreview wash;
    RitualFirstBowPreview first;
    RitualHostMealPreview meal;
    RitualSecondBowPreview second;
    RitualDrinkPreview drink;
    RitualFinalConversationPreview conversation;
    RitualThirdBowPreview third;
    float progress, target, velocity;

    void Awake()
    {
        opening = GetComponent<RitualOpeningPreview>();
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            foreach (var candidate in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (candidate.name != "Environment Sunset" || !candidate.sharedMaterial ||
                    !candidate.sharedMaterial.HasProperty(Twilight)) continue;
                backdrop = candidate;
                break;
            }
            if (backdrop) break;
        }
        if (!backdrop || !opening) { enabled=false; return; }
        block = new MaterialPropertyBlock();
        wash = GetComponent<RitualWashPreview>();
        foreach (var bow in GetComponents<RitualFirstBowPreview>())
            if (bow.GetType()==typeof(RitualFirstBowPreview)) first=bow;
        meal = GetComponent<RitualHostMealPreview>();
        second = GetComponentInChildren<RitualSecondBowPreview>(true);
        drink = GetComponent<RitualDrinkPreview>();
        conversation = GetComponent<RitualFinalConversationPreview>();
        third = GetComponentInChildren<RitualThirdBowPreview>(true);
    }

    float Milestone()
    {
        if (third && third.Stage=="Complete") return 1f;
        if (conversation && conversation.Stage=="Complete") return .94f;
        if (drink && drink.Stage=="Complete") return .85f;
        if (second && second.Stage=="Complete") return .74f;
        if (meal && meal.Stage=="Complete") return .64f;
        if (first && first.Stage=="Complete") return .53f;
        if (wash && wash.Stage=="Complete") return .41f;
        if (wash && wash.greeting && wash.greeting.Stage=="Complete") return .30f;
        if (opening.Stage=="GreetingReady") return .18f;
        if (opening.Stage=="Conversation") return .10f;
        return 0f;
    }

    void Update()
    {
        target=Mathf.Max(target,Milestone());
        if (!backdrop || progress==target) return;
        progress=Mathf.SmoothDamp(progress,target,ref velocity,9f,.012f,Time.deltaTime);
        if (target-progress<.0001f) progress=target;
        backdrop.GetPropertyBlock(block);
        block.SetFloat(Twilight,progress);
        backdrop.SetPropertyBlock(block);
    }
}
