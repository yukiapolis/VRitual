using UnityEngine;
using UnityEngine.AI;

// Called synchronously by the active bow's LateUpdate, after the female pose and Animator IK.
[DisallowMultipleComponent, RequireComponent(typeof(RitualHostRigBindings))]
public sealed class RitualSeatedAssist : MonoBehaviour
{
    // Upper arm to wrist on the ceremony host at unit scale.
    public const float MeasuredArmLength = .45684f;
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


    public float CrownOffset { get; private set; }
    public float PalmClearance { get; private set; }
    public float ForearmClearance { get; private set; }
    readonly Transform[] digits = new Transform[15];
    readonly Quaternion[] digitBase = new Quaternion[15];
    readonly Vector3[] offsets = new Vector3[25];
    readonly float[] radii = new float[25];
    int probeCount;
    Transform fitted;
    Vector3 normal, apex, restWrist, restElbow;
    Quaternion restRotation;
    float skullRadius, pad;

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
        if (!spine || !upper || !elbow || !hand || !head || !crown || !agent || !agent.isOnNavMesh ||
            !body.enabled || !body.GetBool("Sit") || !FemaleHandTrackingPreview.TryGripToBone(body,true,out gripToBone))
            return false;

        gripLocal = Quaternion.Inverse(hand.rotation) * (RitualPropGrip.Center(body,true) - hand.position);
        FitCrown();
        // The pad below the thumb is thicker than the knuckles. A small
        // wrist pitch puts that pad against the hair without burying it.
        pad = Mathf.Max(palmThickness,.031f);
        restWrist = hand.position;
        restRotation = hand.rotation;
        restElbow = elbow.position;
        for (int i=0;i<digits.Length;i++)
            digits[i] = body.GetBoneTransform((HumanBodyBones)((int)HumanBodyBones.LeftThumbProximal+i));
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
        for (int i=0;i<digits.Length;i++)
            if (digits[i]) digits[i].localRotation = digitBase[i];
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

    // The marker is on the original skull. Art37's hair extends beyond it.
    // Measure the rendered cap once, then carry its height with the head bone.
    void FitCrown()
    {
        if (fitted == head) return;
        fitted = head;
        var axis = (crown.position - head.position).normalized;
        float nominal = Vector3.Distance(crown.position, head.position);
        float highest = nominal;
        Mesh baked = null;
        try
        {
            foreach (var renderer in head.GetComponentInParent<Animator>().GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!renderer.enabled || !renderer.sharedMesh ||
                    !renderer.sharedMesh.name.StartsWith("R2_Lisa",System.StringComparison.Ordinal)) continue;
                if (!baked) baked = new Mesh { hideFlags = HideFlags.HideAndDontSave };
                // BakeMesh(false) gives metre offsets in the renderer's rotated
                // frame. TransformPoint would apply the FBX's 0.01 scale twice.
                renderer.BakeMesh(baked,false);
                var frame=renderer.transform.rotation;
                var origin=renderer.transform.position-head.position;
                foreach (var v in baked.vertices)
                {
                    var offset = origin + frame*v;
                    if (Vector3.ProjectOnPlane(offset, axis).sqrMagnitude <= .105f * .105f)
                        highest = Mathf.Max(highest, Vector3.Dot(offset, axis));
                }
            }
        }
        finally { if (baked) Destroy(baked); }
        CrownOffset = highest - nominal;
        // The R2 head and hair span 24.7 cm across the widest ring.
        skullRadius = Mathf.Clamp(.60f*highest, .128f, .145f);
    }

    // Conservative bevel enclosing the temples, hair and visible top. The
    // outward normal also tells the wrist solver how to leave the shell.
    float Clearance(Vector3 point, float thickness, out Vector3 outward)
    {
        var offset = point - apex;
        float height = Vector3.Dot(offset, normal);
        var side = offset - normal*height;
        float width = side.magnitude;
        float radial = width - skullRadius;
        float chamfer = .8f*radial + .6f*(height + .48f*skullRadius);
        float below = Vector3.Dot(head.position - point, normal) - .025f;
        outward = normal;
        float best = height;
        if (below > best) { best = below; outward = -normal; }
        if (width > .0001f)
        {
            if (radial > best) { best = radial; outward = side/width; }
            if (chamfer > best) { best = chamfer; outward = .8f*side/width + .6f*normal; }
        }
        return best - thickness;
    }

    // Resolve the complete forearm segment. Prefer the previous elbow side.
    // Only search the elbow circle when the unconstrained bend hits the head.
    float ArmGap(Vector3 a, Vector3 b)
    {
        float gap = float.PositiveInfinity;
        for (int i=0; i<=12; i++)
        {
            float t = i/12f;
            float radius = Mathf.Lerp(.054f,.027f,t);
            gap = Mathf.Min(gap, Clearance(Vector3.Lerp(a,b,t),radius,out _));
        }
        return gap;
    }

    Vector3 SafePole(Vector3 center, Vector3 wrist, Vector3 dir, float radius, Vector3 preferred)
    {
        var best = preferred;
        float gap = ArmGap(center + best * radius,wrist);
        if (gap >= .001f) return best;
        var tangent = Vector3.Cross(dir, preferred);
        for (int i=1;i<=18;i++)
        {
            float radians = i * 10f * Mathf.Deg2Rad;
            var a = preferred*Mathf.Cos(radians);
            var b = tangent*Mathf.Sin(radians);
            float plus = ArmGap(center+(a+b)*radius,wrist);
            float minus = ArmGap(center+(a-b)*radius,wrist);
            if (Mathf.Max(plus,minus) <= gap) continue;
            best = plus >= minus ? a+b : a-b;
            gap = Mathf.Max(plus,minus);
            if (gap < .001f) continue;
            // Keep the correction continuous as the arm clears the hairline.
            float lo=0f, hi=1f;
            for (int step=0;step<6;step++)
            {
                float t=(lo+hi)*.5f;
                var candidate=Vector3.Slerp(preferred,best,t);
                if (ArmGap(center+candidate*radius,wrist)>=.001f) hi=t;
                else lo=t;
            }
            return Vector3.Slerp(preferred,best,hi);
        }
        return best;
    }

    void RelaxFingers(float weight)
    {
        for (int i=0;i<digits.Length;i++)
        {
            var joint=digits[i];
            if (!joint) continue;
            if (i%3==2 || !digits[i+1] || weight<=0f) continue;
            var delta=digits[i+1].position - joint.position;
            var level=Vector3.ProjectOnPlane(delta,normal);
            if (Vector3.Dot(delta,normal)<0f && level.sqrMagnitude>.000001f)
                joint.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(delta,level),weight)*joint.rotation;
        }
    }

    // Offsets do not change during the two-bone solve. Cache them in world
    // axes already oriented for this frame, including all five fingertips.
    void SampleHand()
    {
        probeCount=0;
        var wrist=hand.position;
        var palm=RitualPropGrip.Center(body,true);
        Probe(Vector3.zero,.022f);
        Probe((palm-wrist)*.5f,.024f);
        Probe(palm-wrist,.016f);
        // B_Body bind-pose samples in the canonical left grip frame.
        var grip = hand.rotation * Quaternion.Inverse(gripToBone);
        Probe(palm-wrist + grip*new Vector3(.024f,-.035f,-.055f), .001f);
        Probe(palm-wrist + grip*new Vector3(.034f,-.033f,-.041f), .001f);
        for (int i=0;i<digits.Length;i++)
        {
            var joint=digits[i];
            if (!joint) continue;
            var offset=joint.position-wrist;
            Probe(offset,i%3==0 ? .013f : .011f);
            if (i%3==2 && digits[i-1])
                Probe(offset+(joint.position-digits[i-1].position).normalized*.026f,.010f);
        }
    }

    void Probe(Vector3 offset,float radius)
    {
        offsets[probeCount]=offset;
        radii[probeCount++]=radius;
    }

    float HandGap(Vector3 wrist,out Vector3 direction)
    {
        direction=normal;
        float gap=float.PositiveInfinity;
        for (int i=0;i<probeCount;i++)
        {
            float d=Clearance(wrist+offsets[i],radii[i],out var n);
            if (d>=gap) continue;
            gap=d;
            direction=n;
        }
        return gap;
    }

    // Preserve the outward component before spending reach on lateral travel.
    static Vector3 Reach(Vector3 delta, Vector3 outward, float limit)
    {
        float depth=Vector3.Dot(delta,outward);
        if (depth<=0f) return Vector3.ClampMagnitude(delta,limit);
        if (depth>=limit) return outward*limit;
        float lateral=Mathf.Sqrt(Mathf.Max(0,limit*limit-depth*depth));
        return outward*depth+Vector3.ClampMagnitude(delta-outward*depth,lateral);
    }

    public bool ApplyAfterPose(float weight)
    {
        if (!Active || !body || !body.enabled || !body.GetBool("Sit") || !head || !crown ||
            !root || (root.position - seatPosition).sqrMagnitude > .0001f) return false;
        if (nearThigh)
        {
            thighBase = nearThigh.localRotation;
            nearThigh.rotation = Quaternion.AngleAxis(14f*weight,Vector3.up)*nearThigh.rotation;
        }
        spineBase = spine.localRotation;
        upperBase = upper.localRotation;
        elbowBase = elbow.localRotation;
        handBase = hand.localRotation;
        for (int i=0;i<digits.Length;i++)
            if (digits[i]) digitBase[i] = digits[i].localRotation;
        poseWritten = true;

        normal = (crown.position - head.position).normalized;
        if (normal.sqrMagnitude < .5f) return false;
        apex = crown.position + normal*CrownOffset;
        Target = apex + normal*pad;
        var toward = Vector3.ProjectOnPlane(Target - spine.position, Vector3.up).normalized;
        var axis = Vector3.Cross(Vector3.up, toward);
        float a = Vector3.Distance(upper.position,elbow.position);
        float b = Vector3.Distance(elbow.position,hand.position);
        float length=a+b;
        float limit = Mathf.Min(length, MeasuredArmLength) * Mathf.Min(.92f, reachFraction);
        float min = Mathf.Abs(a-b)+.01f;
        if (min >= limit) return false;
        float demand = Mathf.InverseLerp(limit * .76f, limit + .09f, Vector3.Distance(upper.position,Target));
        lean = Mathf.MoveTowards(lean, Mathf.Lerp(5f,maximumLean,demand), 30f * Time.deltaTime);
        if (axis.sqrMagnitude > .001f)
            spine.rotation = Quaternion.AngleAxis(lean * weight,axis) * spine.rotation;

        Vector3 shoulder = upper.position;
        var fingers = Vector3.ProjectOnPlane(Target - shoulder,normal);
        if (fingers.sqrMagnitude < .001f) fingers = Vector3.ProjectOnPlane(root.forward,normal);
        if (fingers.sqrMagnitude < .001f) fingers = Vector3.ProjectOnPlane(root.right,normal);
        fingers = (fingers.normalized + Vector3.ProjectOnPlane(root.forward,normal)*.38f).normalized;

        // Lift beside her head before crossing the hairline, and reverse this
        // path as she stands. Never blend solved joints through her skull.
        float lift = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.08f,.72f,weight));
        float approach = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.60f,1f,weight));
        var rotation = Quaternion.Slerp(restRotation,Quaternion.LookRotation(fingers-normal*.09f,normal)*gripToBone,lift);
        hand.rotation=rotation;
        RelaxFingers(lift);
        SampleHand();
        var staging = (normal*.085f - fingers*.245f)*(1f-approach);
        var target = Vector3.Lerp(restWrist,Target-rotation*gripLocal+staging,lift);
        var delta = Reach(target-shoulder,normal,limit);
        for (int pass=0;pass<6;pass++)
        {
            float gap=HandGap(shoulder+delta,out var outward);
            if (gap>=.001f) break;
            delta=Reach(delta+outward*(.0018f-gap),outward,limit);
        }
        if (delta.sqrMagnitude < .000001f) return false;
        float d = Mathf.Clamp(delta.magnitude,min,limit);
        var dir = delta.normalized;
        float along = (a*a-b*b+d*d)/(2*d);
        // Rest the elbow below the shoulder-wrist line, away from her head.
        var supportPole = Vector3.down*.68f - root.forward - root.right*.24f;
        var pole = Vector3.ProjectOnPlane(Vector3.Lerp(restElbow-shoulder,supportPole,lift),dir);
        if (previousBend.sqrMagnitude > 0f)
        {
            var prior = Vector3.ProjectOnPlane(previousBend,dir);
            if (prior.sqrMagnitude > .001f)
                pole = Vector3.RotateTowards(prior.normalized,pole.normalized,4f*Time.deltaTime,0f);
        }
        if (pole.sqrMagnitude < .001f) pole = Vector3.ProjectOnPlane(root.forward,dir);
        if (pole.sqrMagnitude < .001f) pole = Vector3.ProjectOnPlane(root.right,dir);
        float radius = Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
        previousBend = SafePole(shoulder+dir*along,shoulder+dir*d,dir,radius,pole.normalized);
        var bend = dir*along + previousBend*radius;
        upper.rotation = Quaternion.FromToRotation(elbow.position-shoulder,bend) * upper.rotation;
        elbow.rotation = Quaternion.FromToRotation(hand.position-elbow.position,shoulder+dir*d-elbow.position) * elbow.rotation;
        hand.rotation = rotation;
        ReachRatio = Vector3.Distance(shoulder,hand.position) / length;

        // Validate the final pose during entry, contact, release and exit.
        PalmClearance=HandGap(hand.position,out _);
        ForearmClearance=ArmGap(elbow.position,hand.position);
        var error = RitualPropGrip.Center(body,true) - Target;
        Gap = error.magnitude;
        Touching = weight >= .999f && Gap <= contactTolerance &&
            Mathf.Abs(Vector3.Dot(error,normal))<=.005f && PalmClearance>=-.002f && ForearmClearance>=-.002f;
        return true;
    }
}
