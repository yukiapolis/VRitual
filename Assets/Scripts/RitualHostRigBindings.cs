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

    // Refined Mixamo rigs use local Y along the arm. Give only the skin
    // renderer narrower deformation frames under sleeves, leaving the IK
    // bones, bone lengths, head and the shared FBX mesh untouched.
    internal void FitSleeves()
    {
        if (IsPlayer) return;
        var body=Body;
        var left=body.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        var right=body.GetBoneTransform(HumanBodyBones.RightUpperArm);
        var spine=body.GetBoneTransform(HumanBodyBones.Spine);
        var chest=body.GetBoneTransform(HumanBodyBones.Chest);
        var upperChest=body.GetBoneTransform(HumanBodyBones.UpperChest);
        var collarL=body.GetBoneTransform(HumanBodyBones.LeftShoulder);
        var collarR=body.GetBoneTransform(HumanBodyBones.RightShoulder);
        foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skin.name!="bod" && skin.name!="Body") continue;
            var bones=skin.bones;
            for (int i=0;i<bones.Length;i++)
            {
                var joint=bones[i];
                if (!joint) continue;
                bool arm=joint==left || joint==right;
                bool torso=joint==spine || joint==chest || joint==upperChest;
                if (!arm && !torso && joint!=collarL && joint!=collarR) continue;
                var frame=new GameObject("SleeveSkin").transform;
                frame.SetParent(joint,false);
                float radius=arm ? .75f : torso ? .91f : .78f;
                frame.localScale=new Vector3(radius,1,radius);
                bones[i]=frame;
            }
            skin.bones=bones;
        }
    }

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
