using UnityEngine;
using UnityEngine.UI;

// Gaze-only, world-space feedback. Never changes interaction success conditions.
public sealed class RitualProgressCue : MonoBehaviour
{
    CanvasGroup group;RitualEyeGraphic icon;float targetAlpha,targetValue,shownValue;
    bool finishing,ringOnly;float completedAt;
    public float Value {get;private set;}
    public bool Visible=>group&&group.alpha>.02f;
    public static RitualProgressCue Create(Transform owner, bool ringOnly = false)
    {
        var go=new GameObject(ringOnly ? "ConversationProgressRing" : "ConversationEyeCue",typeof(RectTransform),typeof(Canvas),typeof(CanvasGroup));
        go.transform.SetParent(owner,false);go.layer=2;
        var rect=go.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(100,100);rect.localScale=Vector3.one*.001f;
        var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;
        var cue=go.AddComponent<RitualProgressCue>();cue.group=go.GetComponent<CanvasGroup>();cue.group.blocksRaycasts=false;cue.group.interactable=false;cue.group.alpha=0;
        var visual=new GameObject(ringOnly ? "ProgressRing" : "EyeSymbol",typeof(RectTransform),typeof(CanvasRenderer),typeof(RitualEyeGraphic));visual.transform.SetParent(go.transform,false);
        var visualRect=visual.GetComponent<RectTransform>();visualRect.anchorMin=Vector2.zero;visualRect.anchorMax=Vector2.one;visualRect.offsetMin=visualRect.offsetMax=Vector2.zero;
        cue.icon=visual.GetComponent<RitualEyeGraphic>();cue.icon.raycastTarget=false;
        cue.ringOnly = ringOnly;
        if (ringOnly) cue.icon.HideEye();
        return cue;
    }
    public void Display(float fraction,bool visible,Vector3 position,Vector3 viewer,bool active=false)
    {
        if(finishing)return;
        Value=Mathf.Clamp01(fraction);targetValue=Value;targetAlpha=visible?(active?.68f:.26f):0;
        if (ringOnly && !visible)
        {
            group.alpha = 0f;
            shownValue = Value;
            icon.SetFill(shownValue);
        }
        transform.position=position;var direction=position-viewer;if(direction.sqrMagnitude>.0001f)transform.rotation=Quaternion.LookRotation(direction,Vector3.up);
    }
    void Update()
    {
        float dt=Time.unscaledDeltaTime;
        if(finishing)targetAlpha=Time.unscaledTime-completedAt<.2f?.68f:0;
        float seconds=targetAlpha>group.alpha?.45f:.7f;
        group.alpha=Mathf.MoveTowards(group.alpha,targetAlpha,dt/seconds);
        shownValue=Mathf.MoveTowards(shownValue,targetValue,dt*2.5f);icon.SetFill(shownValue);
        if(finishing&&Time.unscaledTime-completedAt>.2f&&group.alpha<=.001f)Destroy(gameObject);
    }
    public void Finish(){Value=targetValue=1;finishing=true;completedAt=Time.unscaledTime;transform.SetParent(null,true);}
}
