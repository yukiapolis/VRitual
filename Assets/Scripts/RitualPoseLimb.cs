using UnityEngine;

// Two-bone rotation solver shared by the first forehead and foot greetings.
// Never translate a joint or scale the skeleton to force contact.
internal sealed class RitualPoseLimb
{
    readonly Transform upper, lower, end, toes;
    Quaternion toeBase, toeFacing;
    bool rising;
    public Vector3 Pole { get; set; }
    Quaternion a, b, c, facing;
    Vector3 goal;
    float lenA, lenB;

    public RitualPoseLimb(Animator body, HumanBodyBones first, HumanBodyBones second, HumanBodyBones last, Vector3 bend)
        : this(body.GetBoneTransform(first), body.GetBoneTransform(second), body.GetBoneTransform(last), bend)
    {
        if (last == HumanBodyBones.LeftFoot) toes = body.GetBoneTransform(HumanBodyBones.LeftToes);
        if (last == HumanBodyBones.RightFoot) toes = body.GetBoneTransform(HumanBodyBones.RightToes);
    }

    public RitualPoseLimb(Transform first, Transform second, Transform last, Vector3 bend)
    {
        upper = first;
        lower = second;
        end = last;
        Pole = bend;
    }

    public void Capture()
    {
        rising = false;
        a = upper.localRotation;
        b = lower.localRotation;
        c = end.localRotation;
        goal = end.position;
        facing = end.rotation;
        lenA = Vector3.Distance(upper.position, lower.position);
        lenB = Vector3.Distance(lower.position, end.position);
    }

    public Vector3 LimitShift(Vector3 delta)
    {
        var origin = upper.position - goal;
        return Vector3.ClampMagnitude(origin + delta, lenA + lenB) - origin;
    }

    // Roll onto the ball of the foot only for the part of a reach that
    // exceeds the planted leg length. Keep the toes fixed against the tile.
    public void LiftHeel(Vector3 shift, float weight)
    {
        if (!toes) return;
        float deficit = (shift - LimitShift(shift)).magnitude;
        if (deficit < .0001f) return;
        Vector3 radius = goal - toes.position;
        Vector3 axis = Vector3.Cross(radius, Vector3.up);
        if (axis.sqrMagnitude < .0001f) return;
        float angle = Mathf.Min(32f * weight, Mathf.Rad2Deg * deficit / axis.magnitude);
        var roll = Quaternion.AngleAxis(angle, axis.normalized);
        goal = toes.position + roll * radius;
        facing = roll * facing;
        toeBase = toes.localRotation;
        toeFacing = toes.rotation;
        rising = true;
    }

    public void Reach(Vector3 wrist, Quaternion rotation, float weight)
    {
        goal = Vector3.Lerp(end.position, wrist, weight);
        facing = Quaternion.Slerp(end.rotation, rotation, weight);
        Pin(weight);
    }

    public void Pin(float weight)
    {
        var line = goal - upper.position;
        if (line.sqrMagnitude < .000001f) return;
        var axis = line.normalized;
        float d = Mathf.Clamp(line.magnitude, Mathf.Abs(lenA - lenB) + .0001f, lenA + lenB - .0001f);
        float depth = (lenA * lenA - lenB * lenB + d * d) / (2f * d);
        float height = Mathf.Sqrt(Mathf.Max(0f, lenA * lenA - depth * depth));
        var current = lower.position - upper.position;
        var bend = Vector3.ProjectOnPlane(current, axis).normalized;
        var prefer = Vector3.ProjectOnPlane(Pole, axis).normalized;
        bend = Vector3.Slerp(bend, prefer, weight).normalized;
        if (bend.sqrMagnitude < .0001f) bend = prefer;
        upper.rotation = Quaternion.FromToRotation(current, axis * depth + bend * height) * upper.rotation;
        lower.rotation = Quaternion.FromToRotation(end.position - lower.position, goal - lower.position) * lower.rotation;
        end.rotation = facing;
        if (rising) toes.rotation = toeFacing;
    }

    public void Restore()
    {
        if (upper) upper.localRotation = a;
        if (lower) lower.localRotation = b;
        if (end) end.localRotation = c;
        if (rising && toes) toes.localRotation = toeBase;
    }
}
