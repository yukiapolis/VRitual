using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Listens to the existing final departure event; never advances the ritual.
public sealed class RitualEndPanel : MonoBehaviour
{
    RitualDeparturePreview departure;RitualArrivalPlacement arrival;RectTransform panel;Button exit;
    public bool IsVisible=>panel&&panel.gameObject.activeSelf;
    public bool ExitRequested {get;private set;}
    void Awake()
    {
        departure=GetComponent<RitualDeparturePreview>();
        arrival=FindFirstObjectByType<RitualArrivalPlacement>();
        if(departure)departure.experienceEnded.AddListener(Show);
    }
    void Start(){if(departure&&departure.Stage=="ExperienceComplete")Show();}
    void Update()
    {
        if (!panel && ((arrival && arrival.Failure != null) || (departure && departure.Failure != null)))
            ShowPanel(completed: false);
    }

    public void Show()
    {
        if (!departure || departure.Stage != "ExperienceComplete" || departure.Failure != null) return;
        ShowPanel(completed: true);
    }

    void ShowPanel(bool completed)
    {
        if (panel) return;
        var player = FindFirstObjectByType<PlayerController>();
        var camera = player && player.controlledCamera ? player.controlledCamera.GetComponent<Camera>() : Camera.main;
        if (!camera) camera = FindFirstObjectByType<Camera>();
        if (!camera) return;
        var head = camera.transform;
        TMP_Text title,body,label;
        panel=RitualOrientationPanel.Create(transform,camera,out title,out body,out exit,out label);panel.name="RitualEndPanel";
        title.text = completed ? "The ritual has ended." : "The ritual could not continue.";
        body.text = completed ? "Thank you for participating." : "Please select Exit and tell the session facilitator.";
        label.text="Exit";exit.name="Exit";
        var forward=Vector3.ProjectOnPlane(head.forward,Vector3.up).normalized;
        if (forward.sqrMagnitude < .01f)
            forward = player && player.playerRigRoot ? player.playerRigRoot.forward : Vector3.forward;
        panel.position=head.position+forward*1.6f-Vector3.up*.12f;panel.rotation=Quaternion.LookRotation(forward);
        exit.onClick.AddListener(ExitGame);
        var reminder=GetComponent<RitualSeatReminder>();if(reminder)reminder.enabled=false;
    }
    public void ExitGame()
    {
        if(!IsVisible||ExitRequested)return;ExitRequested=true;exit.interactable=false;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying=false;
#else
        Application.Quit();
#endif
    }
    void OnDestroy(){if(departure)departure.experienceEnded.RemoveListener(Show);}
}
