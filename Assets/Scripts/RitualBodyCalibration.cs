using UnityEngine;
using UnityEngine.XR;
using Unity.XR.CoreUtils;

// Session-only standing eye height. Never scales or writes tracked device poses.
public static class RitualBodyCalibration
{
    public static bool Calibrated { get; private set; }
    public static float StandingHeight { get; private set; }
    public static float SeatedHeight { get; private set; }
    public static float Height(Transform head, Transform rig) => head.position.y-rig.position.y;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { Calibrated=false; StandingHeight=0; SeatedHeight=0; }
    public static void RequestFloor(Transform rig)
    {
        var origin=rig.GetComponent<XROrigin>();
        if(origin) origin.RequestedTrackingOriginMode=XROrigin.TrackingOriginMode.Floor;
    }
    public static bool CanMeasure(Transform head,Transform rig)
    {
        var origin=rig.GetComponent<XROrigin>();
        bool floor=origin&&origin.CurrentTrackingOriginMode==TrackingOriginModeFlags.Floor;
#if UNITY_EDITOR
        floor |= !Application.isBatchMode && RitualXRInput.IsTracked(XRNode.Head);
#endif
        float h=Height(head,rig);
        return floor&&RitualXRInput.IsTracked(XRNode.Head)&&h>=.9f&&h<=2.3f;
    }
    public static bool CaptureStanding(Transform head,Transform rig)
    {
        if(!CanMeasure(head,rig)) return false;
        StandingHeight=Height(head,rig); SeatedHeight=0; Calibrated=true; return true;
    }
    public static void CaptureSeated(float height) { SeatedHeight=height; }
    public static bool Standing(float height,float seated) => Calibrated ? height>=StandingHeight-.15f&&height<=StandingHeight+.20f : height-seated>.22f;
    public static bool Sitting(float height,float standing) => standing-height>.2f&&(!Calibrated||SeatedHeight<=0||height<=SeatedHeight+.15f);
}
