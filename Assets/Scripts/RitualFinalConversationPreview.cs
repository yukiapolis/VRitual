using System.Collections;
using UnityEngine;

// Head-direction approximation, matching the first two non-verbal conversations.
public sealed class RitualFinalConversationPreview : MonoBehaviour
{
    public RitualOpeningPreview opening;
    public RitualDrinkPreview drinking;
    public string Stage {get; private set;}="WaitingForDrink";
    public string Failure {get; private set;}
    public Transform GazeTarget {get; private set;}
    public float GazeSeconds {get; private set;}
    public int ReminderCount {get; private set;}
    public int CompletionCount {get; private set;}
    public AudioSource Reminder {get; private set;}
    PlayerController player;UniversalIKController ik;Transform lookTarget;
    RitualConversationAttention attention;
    IEnumerator Start()
    {
        while(drinking.Stage!="Complete")
        {
            if(drinking.Failure!=null){Failure="Drinking failed";Stage="Blocked";yield break;}
            yield return null;
        }
        player=FindFirstObjectByType<PlayerController>();
        var host=RitualSession.SelectedGender==Gender.Male?opening.maleVisible:opening.femaleVisible;
        if(!player||!host||!opening.reminderClip){Failure="Missing player, host or reminder";Stage="Blocked";yield break;}
        GazeTarget=host.GetBoneTransform(HumanBodyBones.Head);ik=host.GetComponent<UniversalIKController>();
        if(!GazeTarget||!ik){Failure="Missing visible host head or IK";Stage="Blocked";yield break;}
        attention=gameObject.AddComponent<RitualConversationAttention>();
        if(!attention.Begin(opening,player)){Failure="Missing conversation host setup";Stage="Blocked";yield break;}
        Reminder=attention.Reminder;Stage="Conversation3";Debug.Log("[Conversation3] Started with "+RitualSession.SelectedGender,this);
        while(GazeSeconds<RitualAttentionState.RequiredSeconds)yield return null;
        attention.End();attention=null;CompletionCount++;Stage="Complete";
        Debug.Log("[Conversation3] Complete",this);
    }
    void LateUpdate()
    {
        if(Stage!="Conversation3")return;
        attention.Tick(RitualXRInput.IsTracked(UnityEngine.XR.XRNode.Head),player.controlledCamera.position,player.controlledCamera.forward);
        GazeSeconds=attention.State.GazeSeconds;ReminderCount=attention.ReminderCount;
    }
    void OnDisable(){if(attention)attention.End();if(Reminder)Reminder.Stop();}
}
