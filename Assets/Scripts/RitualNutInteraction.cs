using UnityEngine;
using UnityEngine.XR;

// The controller grip pose controls pickup. The visible pinch follows thumb and index
// when both bones are available. No writes to the player's rig or controller transforms.
public sealed class RitualNutInteraction
{
    readonly Transform piece, pinch, bite, pick;
    readonly Renderer[] pile;
    Renderer reserved;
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
        if (Held || !piece.gameObject.activeInHierarchy || Vector3.Distance(position,pinch.position) > .095f)
            return false;
        Left = left;
        Held = true;
        Detach(owner);
        return true;
    }

    public bool TryTake(FemaleHandTrackingPreview hands, bool left, Transform owner)
    {
        var node = left ? XRNode.LeftHand : XRNode.RightHand;
        var target = left ? hands.LeftTarget : hands.RightTarget;
        return target && (left ? hands.TracksLeftWrist : hands.TracksRightWrist) &&
            RitualXRInput.IsTracked(node) && RitualXRInput.PinchPressed(node) &&
            TryPinch(left,target.position,owner);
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
        if (reserved) reserved.enabled = true;
        if (piece) Object.Destroy(piece.gameObject);
    }
}
