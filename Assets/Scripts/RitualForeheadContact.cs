using UnityEngine;

// Additive pose for both greeting contacts. Restore in Update, then Tick
// in LateUpdate after Animator IK. The player, XR camera and agent never move here.
public sealed class RitualForeheadContact
{
    const float LookTime = .35f, LeanTime = .70f, WaitTime = .60f, CloseTime = .70f;
    readonly float holdTime;
    const float ReleaseTime = .85f, Tolerance = .009f;
    const float WaitFraction = .56f;
    const float ApproachEnd = LookTime + LeanTime, WaitEnd = ApproachEnd + WaitTime;
    const float CloseEnd = WaitEnd + CloseTime;

    public string Phase { get; private set; } = "Eyes";
    public bool Touched => ContactCount > 0;
    public bool Finished => Phase == "Done";
    public bool Retreated { get; private set; }
    public bool Unreachable { get; private set; }
    public int ContactCount { get; private set; }
    public float Gap { get; private set; }
    public float MinimumGap { get; private set; } = float.PositiveInfinity;
    public float PlayerAdvance { get; private set; }
    public float ContactSeconds { get; private set; }
    public float Progress { get; private set; }
    public Vector3 HostPoint { get; private set; }
    public Vector3 PlayerPoint { get; private set; }

    readonly Transform eye, head, gaze, spine, hips;
    readonly Quaternion headBasis, presentation;
    readonly float maxLean;
    readonly Vector3 forward, firstEye, initialTarget;
    readonly RitualPoseLimb[] limbs;
    Quaternion spineBase, headBase;
    Vector3 hipBase, target, releaseTarget;
    float elapsed, blend, releaseBlend, releaseElapsed, contactAge;
    bool written, releasing;

    // Landmarks are estimates in metres relative to the center of the eyes.
    // The host point stays on the animated skull throughout the lean.
    Vector3 Brow => gaze.position + head.rotation * headBasis * new Vector3(0, .065f, .015f);
    Vector3 TrackedBrow => eye.position + eye.rotation * new Vector3(0, .065f, .04f);

    public RitualForeheadContact(Animator body, Transform actor, Transform trackedEye, float duration = .65f)
    {
        holdTime = Mathf.Max(.1f, duration);
        eye = trackedEye;
        head = body.GetBoneTransform(HumanBodyBones.Head);
        gaze = head.Find("GazeOrigin");
        hips = body.GetBoneTransform(HumanBodyBones.Hips);
        spine = body.GetBoneTransform(HumanBodyBones.Spine);
        headBasis = Quaternion.Inverse(head.rotation) * actor.rotation;
        forward = Vector3.ProjectOnPlane(actor.forward, Vector3.up).normalized;

        firstEye = eye.position;
        PlayerPoint = target = initialTarget = TrackedBrow;
        HostPoint = Brow;
        Gap = Vector3.Distance(HostPoint, PlayerPoint);
        // Keep the host more upright for taller participants. A fixed deep bow
        // puts their forehead above the maximum reachable height.
        float lower = Mathf.InverseLerp(.03f, .175f, HostPoint.y - PlayerPoint.y);
        float pitch = Mathf.Lerp(1f, 28f, lower);
        maxLean = Mathf.Lerp(14f, 39f, lower);
        presentation = Quaternion.LookRotation(forward) * Quaternion.Euler(pitch, 0, 0) * Quaternion.Inverse(headBasis);
        limbs = new[] {
            new RitualPoseLimb(body, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, forward),
            new RitualPoseLimb(body, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, forward),
            new RitualPoseLimb(body, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, Vector3.down - actor.right * .35f),
            new RitualPoseLimb(body, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, Vector3.down + actor.right * .35f)
        };
    }

    public void Restore()
    {
        if (!written) return;
        written = false;
        if (hips) hips.localPosition = hipBase;
        if (spine) spine.localRotation = spineBase;
        if (head) head.localRotation = headBase;
        foreach (var limb in limbs) limb.Restore();
    }

    public void Tick(float dt, bool canAdvance, bool cancel)
    {
        if (Finished) return;
        dt = Mathf.Clamp(dt, 0f, .08f);
        if (cancel) Release();
        if (!releasing && canAdvance)
        {
            PlayerPoint = TrackedBrow;
            var delta = eye.position - firstEye;
            float advance = -Vector3.Dot(delta, forward);
            PlayerAdvance = Mathf.Max(PlayerAdvance, advance);
            float sideways = Mathf.Abs(Vector3.Dot(delta, Vector3.Cross(Vector3.up, forward)));
            if (PlayerAdvance - advance > .075f || sideways > .18f)
            {
                Retreated = true;
                Release();
            }
            else if (Touched)
            {
                // Yield to added player motion but never follow a retreat.
                contactAge += dt;
                if (Vector3.Dot(PlayerPoint - target, forward) < 0f) target = PlayerPoint;
                if (contactAge >= holdTime) Release();
            }
            else
            {
                elapsed += dt;
                Approach();
            }
        }

        if (releasing)
        {
            releaseElapsed += dt;
            float t = Mathf.Clamp01(releaseElapsed / ReleaseTime);
            blend = Mathf.SmoothStep(releaseBlend, 0f, t);
            target = releaseTarget;
            if (t >= 1f || releaseBlend <= 0f) { Phase = "Done"; Progress = 1f; return; }
        }

        if (blend > 0f) Pose();
        HostPoint = Brow;
        Gap = Vector3.Distance(HostPoint, PlayerPoint);
        if (!canAdvance || releasing) return;

        MinimumGap = Mathf.Min(MinimumGap, Gap);
        if (Gap <= Tolerance && elapsed > LookTime)
        {
            if (!Touched)
            {
                ContactCount = 1;
                Phase = "Contact";
                // Hold at the measured contact, never drive past it.
                target = HostPoint;
                blend = 1f;
            }
            ContactSeconds += dt;
        }
        else if (!Touched && elapsed > CloseEnd + .45f)
        {
            Unreachable = true;
            Release();
        }
        Progress = Mathf.Clamp01((elapsed + contactAge) / (CloseEnd + holdTime));
    }

    void Approach()
    {
        if (elapsed < LookTime) return;
        float close = Mathf.Clamp01((elapsed - WaitEnd) / CloseTime);
        if (elapsed < ApproachEnd) Phase = "Approach";
        else if (elapsed < WaitEnd) Phase = "Wait";
        else Phase = "Close";
        blend = elapsed < ApproachEnd
            ? Mathf.SmoothStep(0f, WaitFraction, (elapsed - LookTime) / LeanTime)
            : Mathf.SmoothStep(WaitFraction, 1f, close);

        // Stay at the invitation pose during the pause. The second lean covers
        // only the remaining space. Never advance past an approaching brow.
        target = Vector3.Lerp(initialTarget, PlayerPoint, Mathf.SmoothStep(0f, 1f, close));
        var proposed = Vector3.Lerp(Brow, target, blend);
        if (Vector3.Dot(proposed - PlayerPoint, forward) >= 0f)
        {
            target = PlayerPoint;
            blend = 1f;
        }
    }

    void Release()
    {
        if (releasing) return;
        releasing = true;
        Phase = "Release";
        releaseTarget = target;
        releaseBlend = blend;
    }

    void Pose()
    {
        written = true;
        hipBase = hips.localPosition;
        spineBase = spine.localRotation;
        headBase = head.localRotation;
        foreach (var limb in limbs) limb.Capture();

        var goal = Vector3.Lerp(Brow, target, blend);
        var facing = Quaternion.Slerp(head.rotation, presentation, blend);
        head.rotation = facing;
        var radius = head.position - spine.position;
        var bend = Quaternion.FromToRotation(radius, radius + (goal - Brow));
        spine.rotation = Quaternion.RotateTowards(Quaternion.identity, bend, maxLean * blend) * spine.rotation;
        head.rotation = facing;

        // A small weight shift and knee flexion accommodate different eye heights.
        // Never stretch the legs or detach the feet to force an unreachable hit.
        Vector3 shift = Vector3.ClampMagnitude(goal - Brow, .29f * blend);
        for (int i = 0; i < 2; i++) limbs[i].LiftHeel(shift, blend);
        for (int i = 0; i < 2; i++) shift = limbs[i].LimitShift(shift);
        hips.position += shift;
        foreach (var limb in limbs) limb.Pin(blend);
    }
}
