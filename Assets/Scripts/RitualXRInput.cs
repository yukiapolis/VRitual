using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.OpenXR.Features.Interactions;
#endif

// Shared input boundary for ritual interactions; includes simulated and hardware XR devices.
public static class RitualXRInput
{
    public static bool IsSimulated
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            return FindDevice(XRNode.Head) is UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation.XRSimulatedHMD;
#else
            return false;
#endif
        }
    }

    public static bool IsTracked(XRNode node)
    {
#if ENABLE_INPUT_SYSTEM
        var device=FindDevice(node);
        // An explicitly untracked Input System device must not be rescued by a stale legacy pose.
        if(device!=null) return device.isTracked.isPressed;
#endif
        var legacy=InputDevices.GetDeviceAtXRNode(node);
        return legacy.isValid&&legacy.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked,out bool tracked)&&tracked;
    }
    // OpenXR grip/device pose only. Never use the pointer/aim pose for an anatomical wrist.
    public static bool TryGripPose(XRNode node,out UnityEngine.Vector3 position,out UnityEngine.Quaternion rotation)
    {
        position=UnityEngine.Vector3.zero;rotation=UnityEngine.Quaternion.identity;
#if ENABLE_INPUT_SYSTEM
        var device=FindDevice(node);
        if(device!=null)
        {
            if(!device.isTracked.isPressed)return false;
            var p=device.TryGetChildControl<Vector3Control>("devicePosition");
            var r=device.TryGetChildControl<QuaternionControl>("deviceRotation");
            if(p!=null&&r!=null){position=p.ReadValue();rotation=r.ReadValue();return true;}
        }
#endif
        var legacy=InputDevices.GetDeviceAtXRNode(node);
        return legacy.isValid&&legacy.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked,out bool tracked)&&tracked
            &&legacy.TryGetFeatureValue(UnityEngine.XR.CommonUsages.devicePosition,out position)
            &&legacy.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation,out rotation);
    }
    public static bool PrimaryPressed(XRNode node)
    {
#if ENABLE_INPUT_SYSTEM
        var device=FindDevice(node);
        if(device!=null)
        {
            if (!device.isTracked.isPressed) return false;
            if (device is HTCViveControllerProfile.ViveController vive)
                return vive.triggerPressed.isPressed || vive.menu.isPressed;
            var button = device.TryGetChildControl<ButtonControl>("primaryButton");
            if (button != null) return button.isPressed;
        }
#endif
        var legacy=InputDevices.GetDeviceAtXRNode(node);
        return legacy.isValid&&legacy.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton,out bool pressed)&&pressed;
    }
    // A dedicated decline button. Never alias the trigger or primary action.
    public static bool TryGreetingDecline(XRNode node, out bool down)
    {
        down = false;
#if ENABLE_INPUT_SYSTEM
        var device = FindDevice(node);
        if (device != null)
        {
            if (!device.isTracked.isPressed) return false;
            var button = device.TryGetChildControl<ButtonControl>(
                device is HTCViveControllerProfile.ViveController ? "gripPressed" : "secondaryButton");
            if (button == null) return false;
            down = button.isPressed;
            return true;
        }
#endif
        var legacy = InputDevices.GetDeviceAtXRNode(node);
        return legacy.isValid && IsTracked(node)
            && legacy.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out down);
    }

    // Vive reserves the grip for refusal. Dwell remains available there.
    public static bool TryGripPressed(XRNode node, out bool down)
    {
        down=false;
#if ENABLE_INPUT_SYSTEM
        var device=FindDevice(node);
        if (device!=null)
        {
            if (!device.isTracked.isPressed || device is HTCViveControllerProfile.ViveController) return false;
            var button=device.TryGetChildControl<ButtonControl>("gripPressed");
            if (button==null) return false;
            down=button.isPressed;
            return true;
        }
#endif
        var legacy=InputDevices.GetDeviceAtXRNode(node);
        return legacy.isValid && IsTracked(node)
            && legacy.TryGetFeatureValue(UnityEngine.XR.CommonUsages.gripButton, out down);
    }

    public static bool PinchPressed(XRNode node)
    {
#if ENABLE_INPUT_SYSTEM
        var device = FindDevice(node);
        if (device != null)
        {
            if (!device.isTracked.isPressed) return false;
            var trigger = device.TryGetChildControl<AxisControl>("trigger");
            return (trigger != null && trigger.ReadValue() >= .55f) || PrimaryPressed(node);
        }
#endif
        var legacy = InputDevices.GetDeviceAtXRNode(node);
        return (legacy.isValid && legacy.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton,out bool pressed)
            && pressed) || PrimaryPressed(node);
    }

    public static bool AnyPrimaryPressed()=>PrimaryPressed(XRNode.LeftHand)||PrimaryPressed(XRNode.RightHand);

    public static bool UsesViveControllers
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            return FindDevice(XRNode.LeftHand) is HTCViveControllerProfile.ViveController
                || FindDevice(XRNode.RightHand) is HTCViveControllerProfile.ViveController;
#else
            return false;
#endif
        }
    }
#if ENABLE_INPUT_SYSTEM
    static TrackedDevice FindDevice(XRNode node)
    {
        foreach(var device in InputSystem.devices)
        {
            if(!device.enabled) continue;
            if(node==XRNode.Head&&device is XRHMD head) return head;
            if(!(device is XRController controller)) continue;
            var usage=node==XRNode.LeftHand?UnityEngine.InputSystem.CommonUsages.LeftHand:UnityEngine.InputSystem.CommonUsages.RightHand;
            if(node!=XRNode.LeftHand&&node!=XRNode.RightHand) continue;
            foreach(var assigned in controller.usages) if(assigned==usage) return controller;
        }
        return null;
    }
#endif
}
