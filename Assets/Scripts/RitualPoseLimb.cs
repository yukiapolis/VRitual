using UnityEngine;

// Two-bone rotation solver shared by the first forehead and foot greetings.
// Never translate a joint or scale the skeleton to force contact.
internal sealed class RitualPoseLimb
{
    readonly Transform upper, lower, end;
    public Vector3 Pole { get; set; }
    Quaternion a, b, c, facing;
    Vector3 goal;
    float lenA, lenB;

    public RitualPoseLimb(Animator body, HumanBodyBones first, HumanBodyBones second, HumanBodyBones last, Vector3 bend)
    {
        upper = body.GetBoneTransform(first);
        lower = body.GetBoneTransform(second);
        end = body.GetBoneTransform(last);
        Pole = bend;
    }

    public void Capture()
    {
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
    }

    public void Restore()
    {
        if (upper) upper.localRotation = a;
        if (lower) lower.localRotation = b;
        if (end) end.localRotation = c;
    }
}
