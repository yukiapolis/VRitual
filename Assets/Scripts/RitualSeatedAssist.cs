using UnityEngine;
using UnityEngine.AI;

// Called synchronously by the active bow's LateUpdate, after the female pose and Animator IK.
[DisallowMultipleComponent, RequireComponent(typeof(RitualHostRigBindings))]
public sealed class RitualSeatedAssist : MonoBehaviour
{
    public const float MeasuredArmLength = .5114f;
    [Range(5f,15f)] public float maximumLean = 15f;
    [Range(.8f,.92f)] public float reachFraction = .92f;
    [Range(0f,.025f)] public float palmThickness = .019f;
    [Range(.005f,.035f)] public float contactTolerance = .018f;
    public float ReachRatio { get; private set; }
    public float Gap { get; private set; }
    public bool Touching { get; private set; }
    public bool Active { get; private set; }
    public Vector3 Target { get; private set; }

    Animator body;
    Transform spine, upper, elbow, hand, head, crown, root, nearThigh;
    RitualSeatedHostHands resting;
    NavMeshAgent agent;
    bool updatePosition, updateRotation, stopped, poseWritten;
    Quaternion thighBase, spineBase, upperBase, elbowBase, handBase, gripToBone;
    Vector3 seatPosition, gripLocal;
    float lean;
    Vector3 previousBend;

    public bool Begin(RitualSpaceBindings space)
    {
        if (Active || !isActiveAndEnabled) return false;
        body = space.maleRig.Body;
        root = space.opening.male;
        agent = root.GetComponent<NavMeshAgent>();
        head = space.femaleRig.Head;
        crown = space.femaleRig.AssistCrown;
        nearThigh = body.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        spine = body.GetBoneTransform(HumanBodyBones.Spine);
        upper = body.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        elbow = body.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        hand = body.GetBoneTransform(HumanBodyBones.LeftHand);
        if (!spine || !upper || !elbow || !hand || !crown || !agent || !agent.isOnNavMesh ||
            !body.enabled || !body.GetBool("Sit") || !FemaleHandTrackingPreview.TryGripToBone(body,true,out gripToBone))
            return false;

        gripLocal = Quaternion.Inverse(hand.rotation) * (RitualPropGrip.Center(body,true) - hand.position);
        seatPosition = root.position;
        updatePosition = agent.updatePosition;
        updateRotation = agent.updateRotation;
        stopped = agent.isStopped;
        agent.isStopped = true;
        agent.updatePosition = agent.updateRotation = false;
        resting = GetComponent<RitualSeatedHostHands>();
        if (resting) resting.SetAssisting(true);
        previousBend = Vector3.zero;
        lean = 0f;
        Active = true;
        return true;
    }

    // Undo only the previous additive pass before the Animator evaluates the next frame.
    void Update() => RestoreBones();

    void RestoreBones()
    {
        if (!poseWritten) return;
        poseWritten = false;
        if (nearThigh) nearThigh.localRotation = thighBase;
        if (spine) spine.localRotation = spineBase;
        if (upper) upper.localRotation = upperBase;
        if (elbow) elbow.localRotation = elbowBase;
        if (hand) hand.localRotation = handBase;
    }

    public void End()
    {
        if (!Active) return;
        RestoreBones();
        if (agent)
        {
            if (agent.isOnNavMesh)
            {
                agent.nextPosition = root.position;
                agent.isStopped = stopped;
            }
            agent.updatePosition = updatePosition;
            agent.updateRotation = updateRotation;
        }
        if (resting) resting.SetAssisting(false);
        Active = Touching = false;
    }

    void OnDisable() => End();

    // Keep the forearm outside the scalp even when a short wrist path would cut
    // through the head. Move the elbow around the shoulder-wrist axis, never scale bones.
    static Vector3 ClearScalp(Vector3 shoulder, Vector3 dir, float distance, float along,
        float radius, Vector3 pole, Vector3 center, float clearance)
    {
        var elbow = shoulder + dir * along + pole * radius;
        var wrist = shoulder + dir * distance;
        var segment = elbow - wrist;
        float t = Vector3.Dot(center - wrist, segment) / Mathf.Max(.000001f,segment.sqrMagnitude);
        var nearest = Vector3.Lerp(wrist,elbow,Mathf.Clamp01(t));
        float gap = Vector3.Distance(nearest,center);
        if (gap >= clearance) return pole;
        var away = Vector3.ProjectOnPlane(shoulder - center,dir);
        if (away.sqrMagnitude < .000001f) return pole;
        float correction = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(clearance,clearance-.025f,gap));
        return Vector3.Slerp(pole,away.normalized,correction).normalized;
    }

    public bool ApplyAfterPose(float weight)
    {
        if (!Active || !body || !body.enabled || !body.GetBool("Sit") || !crown ||
            !root || (root.position - seatPosition).sqrMagnitude > .0001f) return false;
        // Narrow the seated stance on the side where the woman kneels.
        // Rotate around vertical to move knee and foot together without lifting the sole.
        if (nearThigh)
        {
            thighBase = nearThigh.localRotation;
            nearThigh.rotation = Quaternion.AngleAxis(14f*weight,Vector3.up)*nearThigh.rotation;
        }
        spineBase = spine.localRotation;
        upperBase = upper.localRotation;
        elbowBase = elbow.localRotation;
        handBase = hand.localRotation;
        poseWritten = true;

        // Use the physical scalp direction, independent of the FBX head bone axes.
        Vector3 normal = (crown.position - head.position).normalized;
        if (normal.sqrMagnitude < .5f) return false;
        Target = crown.position + normal * palmThickness;
        var toward = Vector3.ProjectOnPlane(Target - spine.position, Vector3.up).normalized;
        var axis = Vector3.Cross(Vector3.up, toward);
        var length = Vector3.Distance(upper.position,elbow.position) + Vector3.Distance(elbow.position,hand.position);
        if (length < .1f) return false;
        float limit = Mathf.Min(length, MeasuredArmLength) * Mathf.Min(.92f, reachFraction);
        float demand = Mathf.InverseLerp(limit * .76f, limit + .09f, Vector3.Distance(upper.position,Target));
        lean = Mathf.MoveTowards(lean, Mathf.Lerp(5f,maximumLean,demand), 30f * Time.deltaTime);
        if (axis.sqrMagnitude > .001f)
            spine.rotation = Quaternion.AngleAxis(lean * weight,axis) * spine.rotation;

        Vector3 shoulder = upper.position;
        var fingers = Vector3.ProjectOnPlane(Target - shoulder,normal);
        if (fingers.sqrMagnitude < .001f) fingers = Vector3.ProjectOnPlane(root.forward,normal);
        if (fingers.sqrMagnitude < .001f) fingers = Vector3.ProjectOnPlane(root.right,normal);
        var rotation = Quaternion.LookRotation(fingers,normal) * gripToBone;
        Vector3 wrist = Target - rotation * gripLocal;
        // Keep the wrist on the outside of the crown tangent plane. When the plane
        // is out of reach, stop short instead of pulling the arm through the head.
        var delta = wrist - shoulder;
        float depth = Vector3.Dot(delta,normal);
        if (depth <= 0f) delta = Vector3.ClampMagnitude(delta,limit);
        else if (depth < limit)
        {
            float lateral = Mathf.Sqrt(Mathf.Max(0,limit*limit-depth*depth));
            delta = normal*depth + Vector3.ClampMagnitude(Vector3.ProjectOnPlane(delta,normal),lateral);
        }
        else
        {
            // While the woman is still standing the scalp can be above the seated
            // shoulder's entire reach sphere. Keep the arm at rest until it clears.
            weight *= 1f - Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(limit,limit+.12f,depth));
            delta = normal * limit;
        }

        float a = Vector3.Distance(shoulder,elbow.position);
        float b = Vector3.Distance(elbow.position,hand.position);
        float min = Mathf.Abs(a-b)+.01f;
        if (min >= limit || delta.sqrMagnitude < .000001f) return false;
        float d = Mathf.Clamp(delta.magnitude,min,limit);
        var dir = delta.normalized;
        float along = (a*a-b*b+d*d)/(2*d);
        var pole = Vector3.ProjectOnPlane(-root.right - Vector3.up*.85f - root.forward*.32f,dir);
        if (previousBend.sqrMagnitude > 0f)
        {
            var prior = Vector3.ProjectOnPlane(previousBend,dir);
            if (prior.sqrMagnitude > .001f)
                pole = Vector3.RotateTowards(prior.normalized,pole.normalized,4f*Time.deltaTime,0f);
        }
        if (pole.sqrMagnitude < .001f) pole = Vector3.ProjectOnPlane(root.forward,dir);
        float radius = Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
        var scalpCenter = crown.position - normal * .09f;
        previousBend = ClearScalp(shoulder,dir,d,along,radius,pole.normalized,scalpCenter,.134f);
        var bend = dir*along + previousBend*radius;
        upper.rotation = Quaternion.FromToRotation(elbow.position-shoulder,bend) * upper.rotation;
        elbow.rotation = Quaternion.FromToRotation(hand.position-elbow.position,shoulder+dir*d-elbow.position) * elbow.rotation;
        hand.rotation = rotation;
        upper.localRotation = Quaternion.Slerp(upperBase,upper.localRotation,weight);
        elbow.localRotation = Quaternion.Slerp(elbowBase,elbow.localRotation,weight);
        hand.localRotation = Quaternion.Slerp(handBase,hand.localRotation,weight);
        ReachRatio = Vector3.Distance(shoulder,hand.position) / length;
        var error = RitualPropGrip.Center(body,true) - Target;
        if (weight >= .999f && error.sqrMagnitude < .01f && Vector3.Dot(error,normal) < -.006f)
        {
            Debug.LogError("[SeatedAssist] Palm crossed the crown contact plane. Check seat and crown offsets.",this);
            return false;
        }
        Gap = error.magnitude;
        Touching = weight >= .999f && Gap <= contactTolerance && Vector3.Dot(error,normal) >= -.003f;
        return true;
    }
}
