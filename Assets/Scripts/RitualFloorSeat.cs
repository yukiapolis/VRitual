using UnityEngine;

// A seated leg layer for the opening's SitDown animation. The pelvis, hands,
// root and tracked camera stay under their existing controllers. Seated hands
// read the previous frame's knee positions before we restore the animation.
[DefaultExecutionOrder(270)]
public sealed class RitualFloorSeat : MonoBehaviour
{
    Animator body;
    Leg left, right;
    float blend;
    bool written;

    public static void Begin(Animator animator)
    {
        if (!animator || !animator.isHuman || !animator.GetBool("SitDown")) return;
        if (animator.TryGetComponent<RitualFloorSeat>(out _)) return;
        var seat = animator.gameObject.AddComponent<RitualFloorSeat>();
        seat.body = animator;
        seat.left = new Leg(animator, true);
        seat.right = new Leg(animator, false);
    }

    void Update() => Restore();

    void LateUpdate()
    {
        if (!body) return;
        bool seated = body.GetBool("SitDown");
        blend = Mathf.MoveTowards(blend, seated ? 1f : 0f, Time.deltaTime / (seated ? .85f : .32f));
        if (!seated && blend <= 0f) { Destroy(this); return; }
        var forward = Vector3.ProjectOnPlane(body.transform.forward, Vector3.up).normalized;
        var origin = (left.Thigh + right.Thigh) * .5f;
        float weight = Mathf.SmoothStep(0f, 1f, blend);
        left.Fold(origin, forward, weight);
        right.Fold(origin, forward, weight);
        written = true;
    }

    void Restore()
    {
        if (!written) return;
        written = false;
        left.Restore();
        right.Restore();
    }

    void OnDisable() => Restore();

    sealed class Leg
    {
        readonly Transform thigh, knee, ankle, toes;
        readonly bool left;
        readonly RitualPoseLimb limb;
        public Vector3 Thigh => thigh.position;

        public Leg(Animator body, bool left)
        {
            this.left = left;
            var upper = left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg;
            var lower = left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg;
            var foot = left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot;
            thigh = body.GetBoneTransform(upper);
            knee = body.GetBoneTransform(lower);
            ankle = body.GetBoneTransform(foot);
            toes = body.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            limb = new RitualPoseLimb(body, upper, lower, foot, Vector3.zero);
        }

        public void Fold(Vector3 origin, Vector3 forward, float weight)
        {
            limb.Capture();
            float length = Vector3.Distance(thigh.position, knee.position) + Vector3.Distance(knee.position, ankle.position);
            var inward = Vector3.Cross(Vector3.up, forward) * (left ? 1 : -1);
            // Stagger the shins in depth so the ankles pass each other without overlap.
            var goal = origin + length * (inward * .13f + forward * (left ? .32f : .49f)
                + Vector3.up * (left ? .012f : .015f));
            var rotation = ankle.rotation;
            if (toes) rotation = Quaternion.FromToRotation(toes.position - ankle.position,
                inward + forward * .22f - Vector3.up * .39f) * rotation;
            limb.Pole = -inward + forward * .58f + Vector3.up * .29f;
            limb.Reach(goal, rotation, weight);
        }

        public void Restore() => limb.Restore();
    }
}
