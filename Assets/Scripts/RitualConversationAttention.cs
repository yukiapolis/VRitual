using UnityEngine;
using TMPro;

// Head-direction proxy, not eye tracking. Short natural glances pause rather than erase attention.
public sealed class RitualAttentionState
{
    public const float EnterAngle = 18f, ExitAngle = 24f, GlanceGrace = .45f, RequiredSeconds = 3f;
    public const float HintDelay = 24f;
    public float GazeSeconds {get;private set;}
    public float AwaySeconds {get;private set;}
    public float Elapsed {get;private set;}
    public bool Attending {get;private set;}
    float interruptionSeconds;
    public bool ShowHint => !Attending && GazeSeconds < RequiredSeconds && Elapsed >= HintDelay;
    public void Sample(float dt,bool tracked,float angle)
    {
        dt = Mathf.Max(0f, dt);
        // Brief glances do not restart the text timer; tracking loss pauses it.
        if (tracked) Elapsed += dt;
        Attending = tracked && angle <= (Attending ? ExitAngle : EnterAngle);
        AwaySeconds = tracked && !Attending ? AwaySeconds + dt : 0f;
        if (Attending)
        {
            interruptionSeconds = 0f;
            GazeSeconds += dt;
            return;
        }

        interruptionSeconds += dt;
        if (interruptionSeconds > GlanceGrace) GazeSeconds = 0f;
    }
}

// One shared implementation for all three conversations, with an independent mouth audio object.
public sealed class RitualConversationAttention : MonoBehaviour
{
    public const string NeutralHint = "Should I look at the host who made that sound?";
    public RitualAttentionState State {get;private set;}=new RitualAttentionState();
    public Transform ActiveHead {get;private set;}
    public AudioSource Reminder {get;private set;}
    public int ReminderCount {get;private set;}
    UniversalIKController activeIK;
    Transform activeLook, oldActive;
    bool oldActiveEnabled, running;
    const float ReminderInterval = 4f;
    float nextReminder, firstReminderAt;
    public bool TextHintVisible {get;private set;}
    Transform ui;TMP_Text text;
    public RitualProgressCue ProgressCue {get;private set;}
    public bool Begin(RitualOpeningPreview opening, PlayerController player)
    {
        bool maleSpeaker = RitualSession.SelectedGender == Gender.Male;
        var active = maleSpeaker ? opening.maleVisible : opening.femaleVisible;
        if (!active || !player || !opening.reminderClip) return false;
        ActiveHead = active.GetBoneTransform(HumanBodyBones.Head);
        activeIK = active.GetComponent<UniversalIKController>();
        if (!ActiveHead || !activeIK) return false;
        oldActive = activeIK.headTarget;
        oldActiveEnabled = activeIK.enableHeadIK;
        activeLook = new GameObject("ConversationPlayerLook").transform;
        activeLook.SetParent(transform, false);
        var sound=new GameObject("ConversationMouthPssst");sound.transform.SetParent(ActiveHead,false);sound.transform.position=ActiveHead.position+Vector3.up*.02f+active.transform.forward*.06f;
        Reminder=sound.AddComponent<AudioSource>();Reminder.clip=opening.reminderClip;Reminder.playOnAwake=false;Reminder.loop=false;Reminder.spatialBlend=1;Reminder.minDistance=.3f;Reminder.maxDistance=8;Reminder.dopplerLevel=0;
        var go=new GameObject("ConversationDelayedCue",typeof(RectTransform),typeof(Canvas));go.transform.SetParent(transform,false);var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=player.controlledCamera.GetComponent<Camera>();
        var rect=go.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(650,140);rect.localScale=Vector3.one*.001f;ui=rect;
        var label=new GameObject("NeutralHint");label.transform.SetParent(rect,false);text=label.AddComponent<TextMeshProUGUI>();text.rectTransform.sizeDelta=new Vector2(650,140);text.fontSize=28;text.alignment=TextAlignmentOptions.Center;text.color=Color.white;text.raycastTarget=false;text.text="";
        ProgressCue = RitualProgressCue.Create(transform, ringOnly: true);
        running=true;nextReminder=ReminderInterval;return true;
    }
    public void Tick(bool tracked, Vector3 headPosition, Vector3 headForward)
    {
        if (!running) return;
        if (RitualWatchAgain.SuppressInput)
        {
            if (ProgressCue)
                ProgressCue.Display(ProgressCue.Value, false, ProgressCue.transform.position, headPosition);
            TextHintVisible = false;
            text.text = "";
            return;
        }
        var face=ActiveHead.position+Vector3.up*.06f;
        activeLook.position = headPosition;
        activeIK.enableIK = true;
        activeIK.SetHeadTarget(activeLook);
        var direction=face-headPosition;State.Sample(Time.unscaledDeltaTime,tracked,direction.sqrMagnitude>.001f?Vector3.Angle(headForward,direction):180f);
        bool needsReminder = State.AwaySeconds >= 1.25f || State.GazeSeconds < .2f;
        if (tracked && !State.Attending && needsReminder && State.Elapsed >= nextReminder && !Reminder.isPlaying)
        {
            RitualAmbience.PrioritizeConversationCue(Reminder);
            Reminder.Play();
            if (ReminderCount == 0) firstReminderAt = State.Elapsed;
            ReminderCount++;
            nextReminder = State.Elapsed + ReminderInterval;
        }
        TextHintVisible = tracked && State.ShowHint && ReminderCount > 0 && State.Elapsed - firstReminderAt >= ReminderInterval;
        text.text = TextHintVisible ? NeutralHint : "";
        if (ProgressCue)
        {
            bool showProgress = tracked && State.Attending;
            ProgressCue.Display(State.GazeSeconds / RitualAttentionState.RequiredSeconds, showProgress,
                ActiveHead.position + Vector3.up * .36f, headPosition, State.Attending);
        }
        if(ui){ui.position=headPosition+headForward*.85f-Vector3.up*.25f;if(headForward.sqrMagnitude>.01f)ui.rotation=Quaternion.LookRotation(headForward);}
    }
    public void End()
    {
        if(!running)return;running=false;
        if(activeIK&&activeIK.headTarget==activeLook)activeIK.SetHeadTarget(oldActive,oldActiveEnabled);
        if(Reminder){Reminder.Stop();Destroy(Reminder.gameObject);}
        if (ProgressCue) Destroy(ProgressCue.gameObject);
        if(activeLook)Destroy(activeLook.gameObject);if(ui)Destroy(ui.gameObject);
        Destroy(this);
    }
    void OnDisable(){End();}
}
