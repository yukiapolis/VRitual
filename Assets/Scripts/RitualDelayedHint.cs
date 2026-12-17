using TMPro;
using UnityEngine;

// A cue for a stalled interaction; does not complete, skip or repeat ritual actions.
public sealed class RitualDelayedHint : MonoBehaviour
{
    public const float DefaultDelaySeconds = 6f;
    public float delaySeconds = DefaultDelaySeconds;
    public float fallbackDelaySeconds=4f;
    TMP_Text text;string instruction="",fallback="";float requestedAt;
    public void Bind(TMP_Text target){text=target;RitualFeedbackText.Apply(target);Clear();}
    public void Request(string message,string buttonFallback="",bool immediate=false)
    {
        Clear();if(string.IsNullOrEmpty(message))return;
        instruction=message;fallback=buttonFallback;requestedAt=Time.unscaledTime-(immediate?delaySeconds:0);
        if(immediate&&text)text.text=instruction;
    }
    public void UpdateInstruction(string message)
    {
        if (!string.IsNullOrEmpty(instruction)) instruction = message;
    }
    public void Clear(){instruction=fallback="";if(text)text.text="";}
    public void ShowImmediate(string message){Clear();if(text)text.text=message;}
    void Update()
    {
        if(!text||string.IsNullOrEmpty(instruction))return;
        float waited=Time.unscaledTime-requestedAt;
        text.text=waited<delaySeconds?"":instruction+(waited>=delaySeconds+fallbackDelaySeconds&&!string.IsNullOrEmpty(fallback)?"\n"+fallback:"");
    }
    void OnDisable(){Clear();}
}
