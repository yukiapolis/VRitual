using UnityEngine;
using UnityEngine.XR;

// The controller grip pose controls pickup. The visible pinch follows thumb and index
// when both bones are available. No writes to the player's rig or controller transforms.
public sealed class RitualNutInteraction
{
    readonly Transform piece, pinch, bite, pick;
    readonly Renderer[] pile;
    Renderer reserved;
    bool leftReady, rightReady;
    public bool Held { get; private set; }
    public bool Left { get; private set; }
    public int Consumed { get; private set; }
    public Vector3 Bite => bite.position;
    public Transform Piece => piece;

    public RitualNutInteraction(RitualPropSet props)
    {
        pick = props.NutPick;
        pile = props.bowl.GetComponentsInChildren<Renderer>(true);
        piece = Object.Instantiate(props.nutPrefab,props.transform).transform;
        piece.name = "ActiveWalnut";
        pinch = piece.Find("Pinch");
        bite = piece.Find("BitePoint");
        piece.gameObject.SetActive(false);
    }

    public void Present()
    {
        if (!reserved)
        {
            foreach (var r in pile)
            {
                if (!r || !r.enabled || !r.name.StartsWith("Walnut",System.StringComparison.OrdinalIgnoreCase)) continue;
                reserved = r;
                r.enabled = false;
                break;
            }
        }
        ResetPickup();
        Held = false;
        piece.SetParent(pick,true);
        piece.rotation = pick.rotation;
        Place(pick.position);
        piece.gameObject.SetActive(true);
    }

    public void Place(Vector3 grip)
    {
        piece.position += grip - pinch.position;
    }

    public void Detach(Transform owner) => piece.SetParent(owner,true);

    public bool TryPinch(bool left,Vector3 position,Transform owner)
    {
        if (Held || !piece.gameObject.activeInHierarchy || !(Vector3.Distance(position,pinch.position) <= .095f))
            return false;
        Left = left;
        Held = true;
        Detach(owner);
        return true;
    }

    // A squeeze outside the bowl is spent. A held button, including one held
    // through loss of tracking or another invitation, must first be released.
    public void ResetPickup() => leftReady = rightReady = false;

    public static bool Tracked(FemaleHandTrackingPreview hands, bool left)
    {
        if (!hands || !hands.isActiveAndEnabled || !(left ? hands.TracksLeftWrist : hands.TracksRightWrist))
            return false;
        return RitualXRInput.TryGripPose(left ? XRNode.LeftHand : XRNode.RightHand, out _, out _);
    }

    public bool TryTake(FemaleHandTrackingPreview hands, bool left, Transform owner)
    {
        var node = left ? XRNode.LeftHand : XRNode.RightHand;
        bool tracked = Tracked(hands,left);
        bool down = tracked && RitualXRInput.PinchPressed(node);
        bool ready = left ? leftReady : rightReady;
        if (left) leftReady = tracked && !down;
        else rightReady = tracked && !down;
        return ready && down && TryPinch(left,(left ? hands.LeftTarget : hands.RightTarget).position,owner);
    }

    public void ReturnUneaten()
    {
        Held = false;
        if (piece) piece.gameObject.SetActive(false);
        if (reserved) reserved.enabled = true;
        reserved = null;
    }

    public void Follow(Animator body,Transform target)
    {
        var thumb = body.GetBoneTransform(Left ? HumanBodyBones.LeftThumbDistal : HumanBodyBones.RightThumbDistal);
        var index = body.GetBoneTransform(Left ? HumanBodyBones.LeftIndexDistal : HumanBodyBones.RightIndexDistal);
        var grip = thumb && index ? (thumb.position+index.position)*.5f : target.position;
        // Preserve the tracked path when the animated arm is limited by furniture.
        Place(target.position + Vector3.ClampMagnitude(grip-target.position,.06f));
    }

    public void Consume()
    {
        if (!piece.gameObject.activeSelf) return;
        piece.gameObject.SetActive(false);
        Held = false;
        reserved = null;
        Consumed++;
    }

    public void Dispose()
    {
        ReturnUneaten();
        if (piece) Object.Destroy(piece.gameObject);
    }
}
