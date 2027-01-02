using UnityEngine;

// Fit the guest's bare feet to the rendered tile without moving the tracked
// origin, camera, or pelvis. Run after RitualFloorSeat (270) so the crossed
// ankles keep their authored spacing and orientation.
[DefaultExecutionOrder(275)]
public sealed class RitualGuestFeet : MonoBehaviour
{
    Animator body;
    Leg left, right;
    float height, rightHeight, foldedHeight;
    bool floorGuest;
    static readonly int Fold = Animator.StringToHash("SitDown");

    // Shared by the greeting hand targets and the visible planted stance.
    public static float StandingAnkle(float ratio, bool left) => RitualSpaceBindings.FrontTile + (left ? .106f : .1015f) * ratio;

    public static void Bind(Animator actor, Transform seat)
    {
        if (!actor || !seat || !actor.isHuman) return;
        if (!actor.TryGetComponent<RitualGuestFeet>(out var feet))
            feet = actor.gameObject.AddComponent<RitualGuestFeet>();
        feet.body = actor;
        feet.left = new Leg(actor, true);
        feet.right = new Leg(actor, false);
        // Ankle to sole measured on the calibrated guest mesh at 1.70 m.
        float ratio = RitualBodyCalibration.Calibrated ? RitualBodyCalibration.StandingHeight / 1.70f : 1f;
        feet.floorGuest = RitualSession.SelectedGender == Gender.Woman;
        feet.height = seat.position.y + (feet.floorGuest ? StandingAnkle(ratio,true) : RitualSpaceBindings.FrontTile + .074f * ratio);
        feet.rightHeight = feet.floorGuest ? seat.position.y + StandingAnkle(ratio,false) : feet.height;
        feet.foldedHeight = seat.position.y + RitualSpaceBindings.FrontTile + .109f * ratio;
    }

    // Convert the guest mesh's Z-up rest frame into seat space. Preserve
    // animation on other avatars, and do not flatten the folded pose.
    public static void AlignSole(Animator actor, bool left, Vector3 forward, float weight)
    {
        if (!actor.TryGetComponent<RitualGuestFeet>(out var feet) || !feet.floorGuest) return;
        (left ? feet.left : feet.right).Align(forward, weight);
    }

    void LateUpdate()
    {
        if (!body || !body.isActiveAndEnabled) return;
        bool folded = floorGuest && body.GetBool(Fold);
        float y = folded ? foldedHeight : height;
        if (floorGuest && !folded && !body.GetBool("DunXia"))
        {
            left.Align(body.transform.forward,1);
            right.Align(body.transform.forward,1);
        }
        left.Plant(y);
        right.Plant(folded ? foldedHeight : rightHeight);
    }

    sealed class Leg
    {
        readonly Transform foot, knee, thigh, toes;
        readonly Quaternion flat, toeFacing;
        readonly bool fitted;
        readonly RitualPoseLimb limb;

        public Leg(Animator actor, bool left)
        {
            var a = left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg;
            var b = left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg;
            var c = left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot;
            thigh = actor.GetBoneTransform(a);
            knee = actor.GetBoneTransform(b);
            foot = actor.GetBoneTransform(c);
            limb = new RitualPoseLimb(actor, a, b, c, Vector3.zero);
            toes = actor.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            if (!toes || RitualSession.SelectedGender != Gender.Woman) return;
            foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!skin.sharedMesh || skin.sharedMesh.name != "FemaleGuestBody") continue;
                var bones = skin.bones;
                int ankle = System.Array.IndexOf(bones, foot);
                int tip = System.Array.IndexOf(bones, toes);
                if (ankle < 0 || tip < 0) continue;
                var rest = skin.sharedMesh.bindposes;
                var axes = Quaternion.Euler(-90,0,0);
                float sign = left ? 1 : -1;
                // The skinned heels differ slightly even in the bind pose.
                float pitch = left ? 10.24f : 8.64f;
                flat = Quaternion.AngleAxis(pitch,Vector3.right) * Quaternion.Euler(0,12*sign,0) * axes * rest[ankle].inverse.rotation;
                toeFacing = Quaternion.AngleAxis(pitch-1.24f,Vector3.right) * Quaternion.Euler(0,9*sign,0) * axes * rest[tip].inverse.rotation;
                fitted = true;
                break;
            }
        }

        public void Align(Vector3 forward, float weight)
        {
            if (!fitted) return;
            var facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(forward,Vector3.up));
            foot.rotation = Quaternion.Slerp(foot.rotation,facing*flat,weight);
            toes.rotation = Quaternion.Slerp(toes.rotation,facing*toeFacing,weight);
        }

        public void Plant(float y)
        {
            var goal = foot.position;
            if (goal.y >= y) return;
            goal.y = y;
            limb.Capture();
            limb.Pole = knee.position - thigh.position;
            limb.Reach(goal, foot.rotation, 1f);
        }
    }
}
