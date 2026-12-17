using UnityEngine;

// Legacy scene attachment retained for compatibility. Action-wide bars are intentionally retired.
// Existing gesture, contact, audio, prop handover and delayed text feedback remain with their owners.
public sealed class RitualInteractionProgress : MonoBehaviour
{
    public string CurrentLabel=>"";
    public float CurrentValue=>0;
    void Start(){enabled=false;}
    public void Show(string text,float value,bool binary=false){}
}
