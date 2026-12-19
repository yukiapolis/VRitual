using UnityEngine;

// A handle is held in the palm, not at the wrist joint. Retains the existing animation rotation.
public static class RitualPropGrip
{
    public static Vector3 Center(Animator animator,bool left)
    {
        var hand=animator.GetBoneTransform(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);
        var index=animator.GetBoneTransform(left?HumanBodyBones.LeftIndexProximal:HumanBodyBones.RightIndexProximal);
        var little=animator.GetBoneTransform(left?HumanBodyBones.LeftLittleProximal:HumanBodyBones.RightLittleProximal);
        return index&&little?(index.position+little.position)*.5f:hand.position;
    }
    // Express the anatomical wrist-to-palm vector in the tracked wrist frame.
    // Never feed the IK solver's reach error back into the next controller position.
    public static Vector3 TrackedPalmOffset(Animator animator, bool left, Transform target)
    {
        var wrist = animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        return target.rotation * (Quaternion.Inverse(wrist.rotation) * (Center(animator,left)-wrist.position));
    }

    public static Vector3 WristForGrip(Animator animator,bool left,Vector3 desiredGrip)
    {
        var hand=animator.GetBoneTransform(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);
        return desiredGrip-(Center(animator,left)-hand.position);
    }
}
