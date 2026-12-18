using UnityEngine;

// Opt-in marker on the visible NPC Animator only. No global name matching.
[DisallowMultipleComponent, RequireComponent(typeof(Animator))]
public sealed class RitualHostRigBindings : MonoBehaviour
{
    public Animator Body => GetComponent<Animator>();
    public Transform Head => Body.GetBoneTransform(HumanBodyBones.Head);
    public Transform LeftEye => Body.GetBoneTransform(HumanBodyBones.LeftEye);
    public Transform RightEye => Body.GetBoneTransform(HumanBodyBones.RightEye);
    public Transform GazeOrigin => Head.Find("GazeOrigin");
    public Transform Mouth => Head.Find("Mouth");
    public Transform AssistCrown => Head.Find("AssistCrown");
    public bool IsPlayer => GetComponent<FemaleHandTrackingPreview>() || GetComponent<LobbyPlayerBody>();

    public string Problem()
    {
        if (IsPlayer) return "Host binding on a player body";
        if (!Body.avatar || !Body.avatar.isValid || !Body.isHuman) return name + ": invalid Humanoid Avatar";
        if (!Head || !LeftEye || !RightEye || !GazeOrigin || !Mouth || !AssistCrown)
            return name + ": check Head mounts and Humanoid eye mapping";
        if (!GetComponent<UniversalIKController>()) return name + ": missing UniversalIKController";
        return null;
    }
}
