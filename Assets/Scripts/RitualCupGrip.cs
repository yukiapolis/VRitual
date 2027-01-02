using UnityEngine;

// A temporary pose, applied after tracked/animated arms. No changes to the XR targets.
internal sealed class RitualCupGrip
{
    readonly RitualPoseLimb arm;
    readonly Transform shoulder, elbow, wrist;
    readonly Transform[] joints = new Transform[15];
    readonly Quaternion[] saved = new Quaternion[15];
    readonly Quaternion correction;
    readonly Vector3 knuckles;
    readonly float side, padding, size;
    bool posed;
    float blend;
    Quaternion lastUpper, lastLower, lastWrist;
    readonly Quaternion[] lastFingers = new Quaternion[15];

    // Fade back into the current animation or tracked pose, without writing XR targets.
    public void Release()
    {
        if (blend <= 0f) return;
        blend = Mathf.MoveTowards(blend,0f,Time.deltaTime/.20f);
        if (blend <= 0f) return;
        arm.Capture();
        posed = true;
        float weight = Mathf.SmoothStep(0f,1f,blend);
        shoulder.localRotation = Quaternion.Slerp(shoulder.localRotation,lastUpper,weight);
        elbow.localRotation = Quaternion.Slerp(elbow.localRotation,lastLower,weight);
        wrist.localRotation = Quaternion.Slerp(wrist.localRotation,lastWrist,weight);
        for (int i=0; i<joints.Length; i++)
        {
            if (!joints[i]) continue;
            saved[i] = joints[i].localRotation;
            joints[i].localRotation = Quaternion.Slerp(saved[i],lastFingers[i],weight*weight);
        }
    }

    public RitualCupGrip(Animator actor, bool left)
    {
        side = left ? -1 : 1;
        shoulder = actor.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
        elbow = actor.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
        wrist = actor.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        arm = new RitualPoseLimb(actor, left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm,
            left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm,
            left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand, Vector3.down);
        FemaleHandTrackingPreview.TryGripToBone(actor, left, out correction);
        knuckles = Quaternion.Inverse(wrist.rotation) * (RitualPropGrip.Center(actor,left) - wrist.position);
        // The player has larger hands and thicker finger pads than the serving NPC.
        size = Mathf.InverseLerp(.079f,.091f,knuckles.magnitude);
        padding = Mathf.Lerp(.0023f,.0042f,size);
        var first = left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal;
        for (int i=0; i<joints.Length; i++)
            joints[i] = actor.GetBoneTransform(first+i);
    }

    public void Restore()
    {
        if (!posed) return;
        arm.Restore();
        for (int i=0; i<joints.Length; i++)
            if (joints[i]) joints[i].localRotation = saved[i];
        posed = false;
    }

    public Vector3 Hold(Vector3 center, Vector3 axis, float radius, Vector3 heading, Vector3 pole, float closure = 1f)
    {
        // Treat the forearm and palm as one link while choosing the grip. The knuckle
        // contact can slide around the cylinder without changing the cup or XR targets.
        var approach = Vector3.ProjectOnPlane(heading,axis).normalized;
        var tangent = approach;
        var palm = center;
        var along = tangent;
        float upperLength = Vector3.Distance(shoulder.position,elbow.position);
        float lowerLength = Vector3.Distance(elbow.position,wrist.position)+knuckles.magnitude;
        for (int pass=0; pass<4; pass++)
        {
            palm = center + Vector3.Cross(axis,tangent)*side*(radius+.011f+padding)
                - tangent*.009f - axis*.006f;
            var reach = palm-shoulder.position;
            float distance = Mathf.Clamp(reach.magnitude,Mathf.Abs(lowerLength-upperLength)+.0001f,
                upperLength+lowerLength);
            float depth = (upperLength*upperLength-lowerLength*lowerLength+distance*distance)/(2*distance);
            float height = Mathf.Sqrt(Mathf.Max(0,upperLength*upperLength-depth*depth));
            var bend = Vector3.ProjectOnPlane(pole,reach).normalized;
            along = (reach.normalized*(distance-depth)-bend*height).normalized;
            if (pass==3) break;
            var planar = Vector3.ProjectOnPlane(along,axis);
            float yaw = Mathf.Clamp(Vector3.SignedAngle(approach,planar,axis),-65f,65f);
            tangent = Quaternion.AngleAxis(yaw*.88f,axis)*approach;
        }

        // Allow a little flexion, keeping the wrist within the vertical extent of the grip.
        var outward = Vector3.Cross(axis,tangent)*side;
        float pitch = Mathf.Clamp(Vector3.Dot(axis,along)*.91f,-.64f,.76f);
        var fingers = tangent*Mathf.Sqrt(1-pitch*pitch) + axis*pitch;
        var rotation = Quaternion.LookRotation(fingers,outward)*correction;
        // As the wrist pitches down, the web of the thumb approaches the wall first.
        // Slide the base of the palm back before curling the fingers around the cup.
        var hand = rotation*knuckles;
        float slope = Vector3.Dot(axis,hand.normalized);
        float clearance = Mathf.Clamp01((size*.28f-slope)*2f);
        palm += (outward*.0025f-tangent*.005f)*clearance;
        var goal = palm - hand;
        arm.Capture();
        arm.Pole = pole;
        blend = Mathf.MoveTowards(blend,1f,Time.deltaTime/.14f);
        float weight = Mathf.SmoothStep(0f,1f,blend);
        arm.Reach(goal,rotation,weight);
        lastUpper = shoulder.localRotation;
        lastLower = elbow.localRotation;
        lastWrist = wrist.localRotation;
        posed = true;

        // Wrap each phalanx along a chord of the cup. The thumb opposes the other fingers.
        for(int i=0; i<joints.Length; i++)
        {
            var joint=joints[i];
            if (!joint) continue;
            saved[i]=joint.localRotation;
            lastFingers[i] = saved[i];
            if (joint.childCount==0) continue;
            var bone=joint.GetChild(0).position-joint.position;
            var radial=Vector3.ProjectOnPlane(joint.position-center,axis);
            bool thumb=i<3;
            float pad = Mathf.Lerp(thumb ? .009f : .0065f, (thumb ? .0115f : .0117f), size);
            // Reduce fingertip clearance as the larger hand tips up to drink.
            float contact = radius + pad - size*.0012f*Mathf.InverseLerp(.28f,.48f,slope);
            float angle=2*Mathf.Asin(Mathf.Clamp01(bone.magnitude/(2*contact)))*Mathf.Rad2Deg;
            // The longer thumb starts behind the cup. Bring it inward before curling its tip.
            if (i == 0) angle *= Mathf.Lerp(1f,.54f,size);
            var target=Quaternion.AngleAxis(angle*side*(thumb?1:-1),axis)*radial.normalized*contact;
            var bend = Quaternion.FromToRotation(bone,target-radial);
            joint.rotation = Quaternion.Slerp(Quaternion.identity,bend,closure*weight)*joint.rotation;
            lastFingers[i] = joint.localRotation;
        }
        return goal;
    }
}
