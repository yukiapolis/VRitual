using System.Collections;
using UnityEngine;
using UnityEngine.XR;

// Silent, role-specific exchange after the cup has been returned. The player's
// head direction records attention; the following three bows are observation.
public sealed class RitualFinalConversationPreview : MonoBehaviour
{
    public RitualOpeningPreview opening;
    public RitualDrinkPreview drinking;
    public string Stage {get; private set;}="WaitingForDrink";
    public string Failure {get; private set;}
    public Transform GazeTarget {get; private set;}
    public float GazeSeconds => attention.GazeSeconds;
    public bool AttentionObserved {get; private set;}
    public bool BowObserved {get; private set;}
    public int ReminderCount => 0;
    public AudioSource Reminder => null;
    public int CompletionCount {get; private set;}

    readonly RitualAttentionState attention = new RitualAttentionState();
    readonly RitualAttentionState bowAttention = new RitualAttentionState();
    Transform eyes, bow;
    bool maleSpeaker;

    public Transform FocusFor(bool male)
    {
        if (Stage != "Conversation3") return null;
        if (male != maleSpeaker) return bow;
        return attention.Elapsed < 1.15f ? eyes : bow;
    }

    IEnumerator Start()
    {
        if (!drinking || !opening || !opening.Space) { Block("Missing cup or host bindings"); yield break; }
        while (drinking.Stage != "Complete")
        {
            if (drinking.Failure != null) { Block("Drinking failed"); yield break; }
            yield return null;
        }
        var space=opening.Space;
        if (!space.Props.CupDocked) { Block("Cup must be docked before conversation"); yield break; }
        maleSpeaker=RitualSession.SelectedGender==Gender.Male;
        GazeTarget=(maleSpeaker ? space.maleRig : space.femaleRig).Head;
        bow=space.Bow;
        eyes=space.player.controlledCamera;
        if (!eyes || !bow || !GazeTarget) { Block("Missing head or bow anchor"); yield break; }
        Stage="Conversation3";
        // Keep the eye-to-head lead and the glance toward the bow even if the
        // participant is already looking there. No replay, sound or gaze gate.
        while (attention.Elapsed < (AttentionObserved ? 2.4f : 3f)) yield return null;
        CompletionCount++;
        Stage="Complete";
        Debug.Log($"[Conversation3] Complete speaker={(maleSpeaker ? "male" : "female")} attended={AttentionObserved} bow={BowObserved}",this);
    }

    void LateUpdate()
    {
        if (Stage!="Conversation3") return;
        if (!eyes || !bow || !GazeTarget) { Block("Exchange target was lost"); StopAllCoroutines(); return; }
        bool tracked=!RitualWatchAgain.SuppressInput && RitualXRInput.IsTracked(XRNode.Head);
        float dt=Mathf.Min(Time.deltaTime,.1f);
        var face=GazeTarget.position + Vector3.up*.06f - eyes.position;
        // Include where the head will be while kneeling, as well as the floor.
        var kneel=bow.position + Vector3.up*.65f - eyes.position;
        float towardBow=Mathf.Min(Vector3.Angle(eyes.forward,kneel),Vector3.Angle(eyes.forward,bow.position-eyes.position));
        bowAttention.Sample(dt,tracked,towardBow);
        attention.Sample(dt,tracked,Mathf.Min(Vector3.Angle(eyes.forward,face),towardBow));
        BowObserved |= bowAttention.GazeSeconds >= .45f;
        AttentionObserved |= attention.GazeSeconds >= .45f;
    }

    void Block(string message)
    {
        Failure=message;
        Stage="Blocked";
        Debug.LogError("[Conversation3] "+message,this);
    }
}
