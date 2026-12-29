using UnityEngine;

// Remove last frame's offsets before animation, including on culled rigs.
internal sealed class LobbySocialPose
{
    struct Bone
    {
        public Transform node;
        Quaternion before, after;
        bool applied;
        public void Rotate(Quaternion rotation)
        {
            if (!node) return;
            before = node.localRotation;
            node.rotation = rotation * node.rotation;
            after = node.localRotation;
            applied = true;
        }
        public void Restore()
        {
            if (node && applied && node.localRotation == after) node.localRotation = before;
            applied = false;
        }
    }

    readonly Transform root, hand;
    Bone head, chest, arm, elbow, spine;
    float yaw, pitch, body;
    public Transform Head => head.node;

    public LobbySocialPose(Transform actor)
    {
        root = actor;
        var animator = actor.GetComponent<Animator>();
        if (!animator || !animator.isHuman) return;
        head.node = animator.GetBoneTransform(HumanBodyBones.Head);
        spine.node = animator.GetBoneTransform(HumanBodyBones.Spine);
        chest.node = animator.GetBoneTransform(HumanBodyBones.Chest);
        arm.node = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        elbow.node = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
        hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
    }

    public void Restore()
    {
        elbow.Restore();
        arm.Restore();
        head.Restore();
        chest.Restore();
        spine.Restore();
    }

    // Aim the elbow and the actual contact marker, preserving the clip's wrist and finger pose.
    public void PlacePalm(Transform palm, Vector3 contact, float weight)
    {
        if (weight <= 0 || !arm.node || !elbow.node || !palm) return;
        Vector3 toward = Vector3.ProjectOnPlane(contact - arm.node.position, Vector3.up).normalized;
        if (toward.sqrMagnitude > .01f)
            spine.Rotate(Quaternion.AngleAxis(17f * weight, Vector3.Cross(Vector3.up, toward)));
        Vector3 shoulder = arm.node.position;
        Vector3 goal = contact - shoulder;
        float upper = Vector3.Distance(shoulder, elbow.node.position);
        float lower = Vector3.Distance(elbow.node.position, palm.position);
        if (upper < .001f || lower < .001f || goal.sqrMagnitude < .0001f) return;
        float distance = Mathf.Clamp(goal.magnitude, Mathf.Abs(upper - lower) + .001f, upper + lower - .001f);
        Vector3 axis = goal.normalized;
        Vector3 bend = Vector3.ProjectOnPlane(Vector3.down + root.right * .35f, axis).normalized;
        float along = (upper * upper + distance * distance - lower * lower) / (2 * distance);
        Vector3 elbowVector = axis * along + bend * Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along));
        var shoulderTurn = Quaternion.FromToRotation(elbow.node.position - shoulder, elbowVector);
        arm.Rotate(Quaternion.Slerp(Quaternion.identity, shoulderTurn, weight));
        var elbowTurn = Quaternion.FromToRotation(palm.position - elbow.node.position, contact - elbow.node.position);
        elbow.Rotate(Quaternion.Slerp(Quaternion.identity, elbowTurn, weight));
    }

    public void Apply(Transform target, float weight, float open, float nod, float waveTime = -1, float speed = 120, float pitchLimit = 25, Vector3? indicate = null, float reach = 0)
    {
        if (!root || !head.node) return;
        Vector3 local = target ? root.InverseTransformDirection(target.position - head.node.position) : Vector3.forward;
        float wanted = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
        float elevation = Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
        float step = speed * Time.deltaTime;
        body = Mathf.MoveTowards(body, chest.node ? Mathf.Clamp(wanted * .35f, -32, 32) * open : 0, step * .55f);
        yaw = Mathf.MoveTowards(yaw, Mathf.Clamp(wanted * weight - body, -55, 55), step);
        pitch = Mathf.MoveTowards(pitch, Mathf.Clamp(-elevation, -pitchLimit, 20) * weight, step * .6f);
        chest.Rotate(Quaternion.AngleAxis(body, Vector3.up));
        head.Rotate(Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(pitch + nod, root.right));
        float w = LobbySocialCues.Pulse(waveTime, 1.05f);
        if (indicate.HasValue) w = Mathf.Clamp01(reach);
        if (w <= 0 || !arm.node || !elbow.node || !hand) return;
        // Aim the actual bone segments in world space so mirrored FBX axes do not invert the wave.
        var upper = root.right * .65f + root.forward * .55f - Vector3.up * .32f;
        var lower = Vector3.up + root.right * (.28f * Mathf.Sin(waveTime * 12));
        if (indicate.HasValue)
        {
            var toward = (indicate.Value - arm.node.position).normalized;
            upper = toward + Vector3.down * .42f;
            lower = toward + Vector3.up * .18f;
        }
        arm.Rotate(Quaternion.Slerp(Quaternion.identity,
            Quaternion.FromToRotation(elbow.node.position - arm.node.position, upper), w));
        elbow.Rotate(Quaternion.Slerp(Quaternion.identity,
            Quaternion.FromToRotation(hand.position - elbow.node.position, lower), w));
    }
}
