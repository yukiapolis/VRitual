using UnityEngine;
using UnityEngine.XR;
using TMPro;

// Advisory text only: never pauses the ritual, changes pose or moves tracked devices.
public sealed class RitualSeatReminder : MonoBehaviour
{
    PlayerController player;RitualArrivalPlacement arrival;
    Vector3 home;bool captured;float outside;Transform ui;TMP_Text text;
    public bool Showing=>text&&!string.IsNullOrEmpty(text.text);
    public static string Message(float horizontal)
    {
        if(horizontal>.35f)return "Please stay in your place during the ritual.";
        return "";
    }
    void Start()
    {
        player=FindFirstObjectByType<PlayerController>();arrival=GetComponent<RitualArrivalPlacement>();
        var go=new GameObject("StayInPlaceReminder",typeof(RectTransform),typeof(Canvas));go.transform.SetParent(transform,false);ui=go.transform;
        var c=go.GetComponent<Canvas>();c.renderMode=RenderMode.WorldSpace;
        var rect=go.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(680,100);rect.localScale=Vector3.one*.001f;
        var label=new GameObject("Text",typeof(RectTransform));label.transform.SetParent(ui,false);text=label.AddComponent<TextMeshProUGUI>();text.rectTransform.sizeDelta=rect.sizeDelta;text.fontSize=25;text.alignment=TextAlignmentOptions.Center;text.raycastTarget=false;text.text="";
    }
    void Update()
    {
        if(!player||!arrival||!arrival.Ready||!text)return;
        var head=player.controlledCamera;
        if(!captured){home=head.position;captured=true;}
        float distance=Vector3.ProjectOnPlane(head.position-home,Vector3.up).magnitude;
        string message=RitualXRInput.IsTracked(XRNode.Head)?Message(distance):"";
        outside=string.IsNullOrEmpty(message)?0:outside+Time.unscaledDeltaTime;text.text=outside>=1?message:"";
        ui.position=head.position+head.forward*.9f-head.up*.40f;ui.rotation=head.rotation;
    }
    void OnDisable(){if(text)text.text="";}
}
