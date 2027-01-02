using UnityEngine;

// Visual only. This component lives on the R2 host, never on a participant.
// Run before RitualSeatedHostHands (235) and the old leg overlay (270).
[DefaultExecutionOrder(230)]
public sealed class B37SeatVisual : MonoBehaviour
{
    static readonly int Sit = Animator.StringToHash("SitDown");
    static readonly int Down = Animator.StringToHash("CrossSeat_Down");
    Animator body;
    Behaviour prior;
    RitualSeatedHostHands paused;

    void Awake() => body = GetComponent<Animator>();

    void Update()
    {
        // The old descent was one transition. The new descent is a motion
        // between two short transitions. Do not start the resting-hand timer
        // in that gap. Prop IK and all animation parameters stay untouched.
        if (body && body.isActiveAndEnabled && body.GetBool(Sit)
            && body.GetCurrentAnimatorStateInfo(0).shortNameHash == Down)
        {
            if (!paused && TryGetComponent<RitualSeatedHostHands>(out var hands) && hands.enabled)
            {
                paused = hands;
                paused.enabled = false;
            }
        }
        else ResumeHands();
    }

    void ResumeHands()
    {
        if (paused) paused.enabled = true;
        paused = null;
    }

    static readonly int Up = Animator.StringToHash("CrossSeat_Up");
    Transform seat, guestMark;
    RitualWashPreview wash;
    Sole leftSole, rightSole;

    internal void BindFloor(RitualOpeningPreview opening)
    {
        seat = opening.femaleSeat;
        guestMark = opening.Space.ServePlayer;
        wash = opening.GetComponent<RitualWashPreview>();
        leftSole = new Sole(body, true);
        rightSole = new Sole(body, false);
    }

    // Keep the soles above the raised guest tile after the last planted step.
    // The folded pose, prop targets, root motion and paired bows stay authored.
    void ClearFloor()
    {
        if (!seat || !body.isActiveAndEnabled) return;
        var state = body.GetCurrentAnimatorStateInfo(0).shortNameHash;
        bool moving = state == Down || state == Up;
        bool serving = wash && wash.ClickCount > 0 && wash.CompletionCount==0 &&
            wash.Failure == null && !body.GetBool(Sit);
        bool offering = guestMark && !body.GetBool(Sit) &&
            Vector3.ProjectOnPlane(body.transform.position-guestMark.position,Vector3.up).sqrMagnitude < .04f;
        if (!moving && !serving && !offering) return;
        if (moving && ((state == Down && body.GetCurrentAnimatorStateInfo(0).normalizedTime > .94f) ||
                       (state == Up && body.GetCurrentAnimatorStateInfo(0).normalizedTime < .21f))) return;
        leftSole.Clear(seat.position.y, body.transform.forward);
        rightSole.Clear(seat.position.y, body.transform.forward);
    }

    sealed class Sole
    {
        readonly Transform thigh, knee, foot, toes;
        readonly RitualPoseLimb leg;
        readonly float sign;

        public Sole(Animator actor, bool left)
        {
            sign = left ? 1f : -1f;
            thigh = actor.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            knee = actor.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            foot = actor.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            toes = actor.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            leg = new RitualPoseLimb(thigh, knee, foot, Vector3.zero);
        }

        // The visible stone edge is at world X 11.2655. The navmesh spans both
        // slabs. Ease into the higher slab before the leading toe crosses it.
        static float Deficit(Vector3 point, float floor)
        {
            float edge = Mathf.InverseLerp(11.329f, 11.2655f, point.x);
            return floor + Mathf.SmoothStep(RitualSpaceBindings.RearTile, RitualSpaceBindings.FrontTile, edge) - point.y;
        }

        public void Clear(float floor, Vector3 forward)
        {
            if (!foot || !toes) return;
            // Heel, sole and toe pads in R2 bone axes, measured in metres.
            Vector3 Heel(float x, float y, float z) => foot.position + foot.rotation * new Vector3(x * sign, y, z);
            Vector3 Toe(float x, float y, float z) => toes.position + toes.rotation * new Vector3(x * sign, y, z);
            float lift = Deficit(Heel(.024f, .036f, -.076f), floor);
            lift = Mathf.Max(lift, Deficit(Heel(.047f, .025f, -.065f), floor));
            lift = Mathf.Max(lift, Deficit(Heel(.040f, .092f, -.042f), floor));
            lift = Mathf.Max(lift, Deficit(Heel(.050f, .118f, -.030f), floor));
            lift = Mathf.Max(lift, Deficit(Toe(.040f, -.009f, -.004f), floor));
            lift = Mathf.Max(lift, Deficit(Toe(.017f, .055f, -.010f), floor));
            lift = Mathf.Min(.095f, lift + .0055f);
            if (lift <= 0f) return;
            Vector3 bend = Vector3.ProjectOnPlane(knee.position - thigh.position, foot.position - thigh.position);
            leg.Capture();
            leg.Pole = bend.sqrMagnitude > .0004f ? bend : forward;
            leg.Reach(foot.position + Vector3.up * lift, foot.rotation, 1f);
        }
    }

    void LateUpdate()
    {
        ClearFloor();
        if (prior || !body || !body.GetBool(Sit)) return;
        // The older procedural leg pose is optional in earlier builds.
        var overlay = body.GetComponent("RitualFloorSeat") as Behaviour;
        if (!overlay || !overlay.enabled) return;
        prior = overlay;
        prior.enabled = false;
    }

    void OnDisable()
    {
        ResumeHands();
        if (prior) prior.enabled = true;
        prior = null;
    }
}
