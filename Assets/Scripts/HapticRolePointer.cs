using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

// A UI Button's onClick has no event data. Keep only the releasing XR ray,
// and consume it on the accepted click in the same frame.
public sealed class HapticRolePointer : MonoBehaviour, IPointerUpHandler
{
    int frame = -1;
    InteractorHandedness side;
    public void OnPointerUp(PointerEventData e)
    {
        frame = Time.frameCount;
        side = e is TrackedDeviceEventData xr && xr.interactor is IXRInteractor source
            ? source.handedness : InteractorHandedness.None;
    }
    public void Accepted()
    {
        if (frame != Time.frameCount) return;
        frame = -1;
        if (side == InteractorHandedness.Left || side == InteractorHandedness.Right)
            RitualHaptics.Pulse(side == InteractorHandedness.Left, RitualHaptics.Cue.Role);
    }
}
