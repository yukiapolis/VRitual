using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Isolated prototype: the woman drives her own bow; the man's hand only follows her head.
[DefaultExecutionOrder(200)]
public class RitualFirstBowPreview : MonoBehaviour
{
    public RitualOpeningPreview opening;
    public RitualWashPreview washing;
    public string Stage { get; private set; }="WaitingForWash";
    public string Failure { get; private set; }
    public int BowCount { get; private set; }
    float groundedPalmSeconds;
    int groundedBows;
    public int CompletionCount { get; private set; }
    public float BowProgress { get; private set; }
    public float FemaleHeadHeight { get; private set; }
    public Vector3 HeadContactTarget {get;private set;}
    public float AssistanceError { get; private set; }
    public float MaxAssistanceError { get; private set; }
    public float MinimumHeadHeight { get; private set; }=float.PositiveInfinity;
    public float UprightHeadHeight { get; private set; }
    public float LowestKneeHeight { get; private set; }=float.PositiveInfinity;
    public bool PoseRestored { get; private set; }
    KneelPose femalePose,malePose;float blend;bool posing;float floorY,maleRadius,femaleRadius;NavMeshAgent maleAgent,femaleAgent;UniversalIKController maleIK,femaleIK;
    protected virtual string Label=>"FirstRitual";
    protected virtual bool FemaleHostReturnsToSeat => false;
    protected void SetStage(string s){Stage=s;Debug.Log("["+Label+"] "+s,this);}
    protected void Block(string s)
    {
        RestoreNavRadius();
        Failure = s;
        SetStage("Blocked");
        Debug.LogError("[" + Label + "] " + s, this);
    }

    void RestoreNavRadius()
    {
        if (maleAgent) maleAgent.radius = maleRadius;
        if (femaleAgent) femaleAgent.radius = femaleRadius;
    }
    protected virtual IEnumerator WaitForPredecessor(){while(washing.Stage!="Complete"){if(washing.Failure!=null){Block("Washing failed");yield break;}yield return null;}}
    protected IEnumerator Start(){yield return WaitForPredecessor();if(Failure!=null)yield break;SetStage("Preparing");maleAgent=opening.male.GetComponent<NavMeshAgent>();femaleAgent=opening.female.GetComponent<NavMeshAgent>();maleRadius=maleAgent.radius;femaleRadius=femaleAgent.radius;maleAgent.radius=.2f;femaleAgent.radius=.2f;
        Stand(opening.male);
        Stand(opening.female);
        yield return new WaitForSeconds(1.5f);
        var player = FindFirstObjectByType<PlayerController>();
        var guestSeat = RitualArrivalPlacement.SeatPosition(player);
        var towardGuest = Vector3.ProjectOnPlane(guestSeat - opening.femaleSeat.position, Vector3.up).normalized;
        var stepAside = Vector3.Cross(Vector3.up, towardGuest);
        yield return Move(opening.female, opening.femaleSeat.position + stepAside * .15f);
        if (Failure != null) yield break;

        // Measure the audience direction from the actual kneeling position.
        var direction = Vector3.ProjectOnPlane(guestSeat - opening.female.position, Vector3.up).normalized;
        yield return Face(opening.female, direction);
        var right = Vector3.Cross(Vector3.up, direction);
        var maleSpot = opening.female.position + right * .34f + direction * .10f;
        // Keep the man's left shoulder beside her while leaving his pose open toward the guest.
        var maleToGuest = Vector3.ProjectOnPlane(guestSeat - maleSpot, Vector3.up).normalized;
        var toContact = Vector3.ProjectOnPlane(opening.female.position + direction * .18f - maleSpot, Vector3.up);
        var maleFacing = Vector3.RotateTowards(maleToGuest, toContact.normalized, 25f * Mathf.Deg2Rad, 0f);
        yield return ApproachBowPartner(maleSpot, maleFacing);
        if (Failure != null) yield break;
        NavMeshHit hit;floorY=NavMesh.SamplePosition(opening.female.position,out hit,.3f,NavMesh.AllAreas)?hit.position.y:opening.female.position.y;
        maleIK = opening.maleVisible.GetComponent<UniversalIKController>();
        femaleIK = opening.femaleVisible.GetComponent<UniversalIKController>();
        malePose = new KneelPose(opening.maleVisible, opening.male, floorY);
        femalePose = new KneelPose(opening.femaleVisible, opening.female, floorY);
        if (!femalePose.PrepareGroundHands())
        {
            Block("No ground support for both palms at the kneeling position");
            yield break;
        }

        maleIK.enabled = femaleIK.enabled = false;
        malePose.Pause();
        femalePose.Pause();
        posing = true;
        SetStage("Kneeling");
        float t = 0f;
        while (t < 2f)
        {
            t += Time.deltaTime;
            blend = Mathf.SmoothStep(0f, 1f, t / 2f);
            yield return null;
        }
        blend = 1f;
        yield return new WaitForSeconds(1f);
        for (int i = 0; i < 3; i++)
        {
            groundedPalmSeconds = 0f;
            SetStage("Bow" + (i + 1));
            for (t = 0f; t < 2f;)
            {
                t += Time.deltaTime;
                BowProgress = Mathf.SmoothStep(0f, 1f, t / 2f);
                yield return null;
            }
            BowProgress = 1f;
            yield return new WaitForSeconds(.7f);
            if (groundedPalmSeconds >= .18f) groundedBows++;

            SetStage("Recover" + (i + 1));
            for (t = 0f; t < 2f;)
            {
                t += Time.deltaTime;
                BowProgress = 1f - Mathf.SmoothStep(0f, 1f, t / 2f);
                yield return null;
            }
            BowProgress = 0f;
            BowCount++;
            yield return new WaitForSeconds(1f);
        }
        bool contactFailed = MaxAssistanceError > .16f || MinimumHeadHeight < .06f
            || UprightHeadHeight - MinimumHeadHeight < .14f || groundedBows != BowCount;
        SetStage("StandingUp");t=0;while(t<2){t+=Time.deltaTime;blend=1-Mathf.SmoothStep(0,1,t/2);yield return null;}posing=false;femalePose.Restore();malePose.Restore();maleIK.enabled=true;femaleIK.enabled=true;PoseRestored=true;
        if (contactFailed)
        {
            Block("Pose/contact validation failed: assist=" + MaxAssistanceError + " head min=" + MinimumHeadHeight
                + " descent=" + (UprightHeadHeight - MinimumHeadHeight) + " grounded bows=" + groundedBows + "/" + BowCount);
            yield break;
        }
        SetStage("Returning");
        yield return Move(opening.male, opening.maleSeat.position);
        if (Failure != null) yield break;
        yield return Face(opening.male, Vector3.ProjectOnPlane(guestSeat - opening.male.position, Vector3.up));
        Bool(opening.male, "Sit", true);
        if (FemaleHostReturnsToSeat)
        {
            yield return Move(opening.female, opening.femaleSeat.position);
            if (Failure != null) yield break;
            yield return Face(opening.female, towardGuest);
            Bool(opening.female, "SitDown", true);
        }
        RestoreNavRadius();
        yield return new WaitForSeconds(1.5f);
        CompletionCount++;
        SetStage("Complete");
    }
    protected void LateUpdate(){if(!posing)return;femalePose.Apply(BowProgress,blend,false);malePose.Apply(BowProgress,blend,true);var head=femalePose.Bone(HumanBodyBones.Head);var crown=head.TransformPoint(femalePose.ScalpLocal);var normal=head.up.normalized;HeadContactTarget=crown+normal*.015f;
        if (blend > .99f && BowProgress >= .97f && Stage.StartsWith("Bow", StringComparison.Ordinal))
            groundedPalmSeconds = femalePose.PalmsGrounded ? groundedPalmSeconds + Time.deltaTime : 0f;
        // The man's assisting hand follows the head pose already set by the woman.
        var hand=malePose.Bone(HumanBodyBones.LeftHand);var originalRotation=hand.rotation;
        var desired=Quaternion.LookRotation(head.forward,normal)*malePose.LeftGripToBone;
        hand.rotation=desired;
        var wristGoal=malePose.ReachableContact(true,RitualPropGrip.WristForGrip(opening.maleVisible,true,HeadContactTarget),normal);
        malePose.Arm(true,Vector3.Lerp(hand.position,wristGoal,blend),opening.male.position-opening.male.right*.4f+Vector3.up*.8f);
        hand.rotation=Quaternion.Slerp(originalRotation,desired,blend);
        malePose.BlendRightArmSupport(blend);
        FemaleHeadHeight=head.position.y-floorY;AssistanceError=Vector3.Distance(RitualPropGrip.Center(opening.maleVisible,true),HeadContactTarget);
        if(blend>.99f){UprightHeadHeight=Mathf.Max(UprightHeadHeight,FemaleHeadHeight);MinimumHeadHeight=Mathf.Min(MinimumHeadHeight,FemaleHeadHeight);LowestKneeHeight=Mathf.Min(LowestKneeHeight,Mathf.Min(femalePose.Bone(HumanBodyBones.LeftLowerLeg).position.y,femalePose.Bone(HumanBodyBones.RightLowerLeg).position.y)-floorY);MaxAssistanceError=Mathf.Max(MaxAssistanceError,AssistanceError);}}
    IEnumerator ApproachBowPartner(Vector3 destination, Vector3 facing)
    {
        const float closeApproachRadius = .16f;
        float previousMaleRadius = maleAgent.radius;
        float previousFemaleRadius = femaleAgent.radius;
        maleAgent.radius = closeApproachRadius;
        femaleAgent.radius = closeApproachRadius;
        try
        {
            var arrivalFacing = Quaternion.LookRotation(facing);
            if (TryBowApproachPoint(destination, facing, out var approach))
            {
                yield return Move(opening.male, approach);
                if (Failure != null) yield break;
                yield return Move(opening.male, destination, arrivalFacing);
                yield break;
            }

            yield return Move(opening.male, destination, arrivalFacing, useQuickPivot: true);
        }
        finally
        {
            if (Failure == null)
            {
                maleAgent.radius = previousMaleRadius;
                femaleAgent.radius = previousFemaleRadius;
            }
        }
    }

    bool TryBowApproachPoint(Vector3 destination, Vector3 facing, out Vector3 approach)
    {
        approach = default;
        var from = opening.male.position;
        var filter = new NavMeshQueryFilter { agentTypeID = maleAgent.agentTypeID, areaMask = maleAgent.areaMask };
        if (!NavMesh.SamplePosition(destination, out var finish, .35f, filter)) return false;
        var right = Vector3.Cross(Vector3.up, facing);
        var route = new NavMeshPath();
        foreach (var offset in new[] { Vector2.zero, new Vector2(.22f, 0f), new Vector2(-.22f, 0f),
            new Vector2(.32f, -.17f), new Vector2(-.32f, -.17f), new Vector2(.38f, .20f), new Vector2(-.38f, .20f) })
        {
            var point = finish.position - facing * (.65f + offset.y) + right * offset.x;
            if (!NavMesh.SamplePosition(point, out var hit, .14f, filter)
                || NavMesh.Raycast(hit.position, finish.position, out _, filter)
                || !NavMesh.CalculatePath(from, hit.position, filter, route)
                || route.status != NavMeshPathStatus.PathComplete)
                continue;

            // Avoid walking through the kneeling position before doubling back to the approach.
            bool passesFinish = false;
            var corners = route.corners;
            for (int i = 1; i < corners.Length; i++)
            {
                var segment = Vector3.ProjectOnPlane(corners[i] - corners[i - 1], Vector3.up);
                var toFinish = Vector3.ProjectOnPlane(finish.position - corners[i - 1], Vector3.up);
                if (segment.sqrMagnitude < .0001f) continue;
                float fraction = Mathf.Clamp01(Vector3.Dot(toFinish, segment) / segment.sqrMagnitude);
                passesFinish |= (toFinish - segment * fraction).sqrMagnitude < .0625f;
            }
            if (passesFinish) continue;
            approach = hit.position;
            return true;
        }
        return false;
    }

    IEnumerator Move(Transform host, Vector3 destination, Quaternion? arrivalFacing = null, bool useQuickPivot = false)
    {
        const float turnSpeed = 195f;
        var agent = host.GetComponent<NavMeshAgent>();
        var path = new NavMeshPath();
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        if (!NavMesh.SamplePosition(destination, out var hit, .35f, filter)
            || !NavMesh.CalculatePath(host.position, hit.position, filter, path)
            || path.status != NavMeshPathStatus.PathComplete)
        {
            Block(host.name + " has no ritual route");
            yield break;
        }

        bool previousAutoRotation = agent.updateRotation;
        if (arrivalFacing.HasValue) agent.updateRotation = false;
        agent.isStopped = false;
        Bool(host, "Walk", true);
        try
        {
            if (!agent.SetPath(path))
            {
                Block(host.name + " could not start the ritual route");
                yield break;
            }

            float deadline = Time.time + 25f;
            while (agent.pathPending || agent.remainingDistance > .08f)
            {
                if (Time.time > deadline)
                {
                    Block(host.name + " ritual route timeout");
                    yield break;
                }

                if (arrivalFacing.HasValue && !agent.pathPending)
                {
                    var forward = Vector3.ProjectOnPlane(agent.velocity, Vector3.up);
                    if (forward.sqrMagnitude >= .01f)
                    {
                        var travelRotation = Quaternion.LookRotation(forward);
                        float turn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.75f, .15f, agent.remainingDistance));
                        var target = Quaternion.RotateTowards(travelRotation, arrivalFacing.Value, 30f * turn);
                        host.rotation = Quaternion.RotateTowards(host.rotation, target, turnSpeed * Time.deltaTime);
                    }
                }
                yield return null;
            }

            agent.isStopped = true;
            if (arrivalFacing.HasValue)
            {
                Bool(host, "Walk", false);
                yield return RitualHostMotion.TurnTowards(host, arrivalFacing.Value * Vector3.forward, useQuickPivot ? 205f : 155f);
            }
        }
        finally
        {
            if (agent && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
                agent.updateRotation = previousAutoRotation;
            }
            Bool(host, "Walk", false);
        }
    }

    IEnumerator Face(Transform host, Vector3 direction) => RitualHostMotion.TurnTowards(host, direction);
    static void Stand(Transform h){Bool(h,"Sit",false);Bool(h,"SitDown",false);Bool(h,"DunXia",false);}
    static void Bool(Transform host,string name,bool v){foreach(var a in host.GetComponentsInChildren<Animator>(true))foreach(var p in a.parameters)if(p.name==name&&p.type==AnimatorControllerParameterType.Bool){a.SetBool(name,v);break;}}
    protected void OnDisable(){if(femalePose!=null)femalePose.Restore();if(malePose!=null)malePose.Restore();if(maleIK)maleIK.enabled=true;if(femaleIK)femaleIK.enabled=true;RestoreNavRadius();}
    class KneelPose{
        Animator animator;Transform root;float floor;Dictionary<HumanBodyBones,Transform> bones=new Dictionary<HumanBodyBones,Transform>();Dictionary<Transform,Quaternion> rotations=new Dictionary<Transform,Quaternion>();Dictionary<Transform,Vector3> positions=new Dictionary<Transform,Vector3>();Quaternion hipRest,headRest;
        Quaternion[] restingArms;
        Quaternion rightGripToBone;
        Vector3 leftPalmOffset, rightPalmOffset;
        Vector3 leftGroundPalm, rightGroundPalm;
        bool leftGroundFound, rightGroundFound;
        public bool PalmsGrounded => leftGroundFound && rightGroundFound
            && PalmWithinGroundTolerance(true, leftGroundPalm)
            && PalmWithinGroundTolerance(false, rightGroundPalm);
        static readonly HumanBodyBones[] ArmBones={HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm};bool wasEnabled,paused;float thigh;Vector3 upperOffset;
        public KneelPose(Animator a,Transform r,float y){animator=a;root=r;floor=y;wasEnabled=a.enabled;for(int i=0;i<(int)HumanBodyBones.LastBone;i++){var t=a.GetBoneTransform((HumanBodyBones)i);if(t){bones[(HumanBodyBones)i]=t;rotations[t]=t.localRotation;positions[t]=t.localPosition;}}hipRest=Quaternion.Inverse(r.rotation)*Bone(HumanBodyBones.Hips).rotation;headRest=Quaternion.Inverse(r.rotation)*Bone(HumanBodyBones.Head).rotation;thigh=Vector3.Distance(Bone(HumanBodyBones.LeftUpperLeg).position,Bone(HumanBodyBones.LeftLowerLeg).position);upperOffset=Quaternion.Inverse(r.rotation)*(Bone(HumanBodyBones.LeftUpperLeg).position-Bone(HumanBodyBones.Hips).position);MeasureContacts();}
        public Vector3 ScalpLocal {get;private set;}
        public Quaternion LeftGripToBone {get;private set;}
        void MeasureContacts()
        {
            FemaleHandTrackingPreview.TryGripToBone(animator, true, out var leftGrip);
            FemaleHandTrackingPreview.TryGripToBone(animator, false, out rightGripToBone);
            LeftGripToBone = leftGrip;
            leftPalmOffset = PalmOffset(true);
            rightPalmOffset = PalmOffset(false);
            var head=Bone(HumanBodyBones.Head);var scale=head.lossyScale;
            float sx=Mathf.Abs(scale.x),sy=Mathf.Abs(scale.y),sz=Mathf.Abs(scale.z);
            var points=new List<Vector3>();float top=float.NegativeInfinity;
            var mesh=new Mesh();
            try{foreach(var r in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if(!r.enabled||!r.gameObject.activeInHierarchy||r.GetComponentInParent<Animator>()!=animator)continue;
                if(r.name!="bod"&&r.name.IndexOf("Head",StringComparison.OrdinalIgnoreCase)<0)continue;
                r.BakeMesh(mesh);
                foreach(var v in mesh.vertices){var p=head.InverseTransformPoint(r.transform.TransformPoint(v));
                    if(Mathf.Abs(p.x)*sx>.11f||p.z*sz<-.12f||p.z*sz>.16f||p.y*sy<0||p.y*sy>.35f)continue;
                    points.Add(p);top=Mathf.Max(top,p.y);}
            }}finally{UnityEngine.Object.Destroy(mesh);}
            var sum=Vector3.zero;int count=0;
            foreach(var p in points)if(p.y>=top-.006f/Mathf.Max(.001f,sy)){sum+=p;count++;}
            ScalpLocal=count>0?new Vector3(sum.x/count,top+.003f/Mathf.Max(.001f,sy),sum.z/count):new Vector3(0,.19f/Mathf.Max(.001f,sy),0);
        }
        public Transform Bone(HumanBodyBones b)=>bones.ContainsKey(b)?bones[b]:null;
        public void Pause(){paused=true;animator.enabled=false;}
        public void Restore(){if(!paused)return;foreach(var kv in rotations)kv.Key.localRotation=kv.Value;foreach(var kv in positions)kv.Key.localPosition=kv.Value;animator.enabled=wasEnabled;paused=false;}
        public void Apply(float bow,float blend,bool man){foreach(var kv in rotations)kv.Key.localRotation=kv.Value;foreach(var kv in positions)kv.Key.localPosition=kv.Value;var hips=Bone(HumanBodyBones.Hips);hips.rotation=root.rotation*hipRest;float kneeAngle=(man?30:55)*bow*Mathf.Deg2Rad;hips.position=new Vector3(root.position.x,floor+.09f+thigh*Mathf.Cos(kneeAngle)-upperOffset.y,root.position.z)-root.forward*(thigh*Mathf.Sin(kneeAngle)+upperOffset.z);
            Leg(true,kneeAngle);Leg(false,kneeAngle);float pitch=(man?31:101)*bow*Mathf.Deg2Rad;Torso(root.forward*Mathf.Sin(pitch)+Vector3.up*Mathf.Cos(pitch));var head=Bone(HumanBodyBones.Head);head.rotation=root.rotation*Quaternion.AngleAxis((man?5:42)*bow,Vector3.right)*headRest;
            if(!man)
            {
                // Capture one relaxed bend, then keep the elbow plane fixed relative to the torso.
                if(restingArms==null)
                {
                    restingArms=new Quaternion[ArmBones.Length];
                    foreach(bool left in new[]{true,false})
                    {
                        float side=left?-1:1;
                        var thighBone=Bone(left?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg);
                        Arm(left,thighBone.position+root.forward*.18f+root.right*side*.04f,
                            root.position+root.right*side*.46f+Vector3.up*.48f);
                    }
                    for(int i=0;i<ArmBones.Length;i++)restingArms[i]=Bone(ArmBones[i]).localRotation;
                }
                else for(int i=0;i<ArmBones.Length;i++)Bone(ArmBones[i]).localRotation=restingArms[i];

                float handPlant = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.18f, .87f, bow));
                if (handPlant > 0f)
                {
                    PlantPalm(true, handPlant);
                    PlantPalm(false, handPlant);
                }
            }
            if(blend<1){foreach(var kv in rotations)kv.Key.localRotation=Quaternion.Slerp(kv.Value,kv.Key.localRotation,blend);hips.localPosition=Vector3.Lerp(positions[hips],hips.localPosition,blend);}}
        Vector3 PalmOffset(bool left)
        {
            var wrist = Bone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            return Quaternion.Inverse(wrist.rotation) * (RitualPropGrip.Center(animator, left) - wrist.position);
        }

        public bool PrepareGroundHands()
        {
            leftGroundPalm = FindGroundPalm(-1f, out leftGroundFound);
            rightGroundPalm = FindGroundPalm(1f, out rightGroundFound);
            return leftGroundFound && rightGroundFound;
        }

        bool PalmWithinGroundTolerance(bool left, Vector3 expected)
        {
            var difference = RitualPropGrip.Center(animator, left) - expected;
            return Mathf.Abs(difference.y) <= .018f
                && Vector3.ProjectOnPlane(difference, Vector3.up).sqrMagnitude <= .035f * .035f;
        }

        Vector3 FindGroundPalm(float side, out bool found)
        {
            var palm = root.position + root.forward * .24f + root.right * (side * .17f);
            palm.y = floor + .06f;
            float closest = float.PositiveInfinity;
            float surface = floor;
            foreach (var hit in Physics.RaycastAll(palm, Vector3.down, .16f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= closest || hit.normal.y < .8f || hit.collider.transform.IsChildOf(root)) continue;
                closest = hit.distance;
                surface = hit.point.y;
            }
            found = !float.IsPositiveInfinity(closest);
            palm.y = surface + .06f;
            return palm;
        }

        void PlantPalm(bool left, float weight)
        {
            float side = left ? -1f : 1f;
            var hand = Bone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            var fingers = (root.forward + side * root.right * .13f).normalized;
            var flatRotation = Quaternion.LookRotation(fingers, Vector3.up)
                * (left ? LeftGripToBone : rightGripToBone);
            var palm = left ? leftGroundPalm : rightGroundPalm;
            var plantedWrist = palm - flatRotation * (left ? leftPalmOffset : rightPalmOffset);
            var target = Vector3.Lerp(hand.position, plantedWrist, weight);
            var upper = Bone(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            var elbow = Bone(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            float reach = Vector3.Distance(upper.position, elbow.position) + Vector3.Distance(elbow.position, hand.position) - .005f;
            var delta = target - upper.position;
            Vector3 vertical = Vector3.up * Mathf.Clamp(delta.y, -reach, reach);
            float lateralReach = Mathf.Sqrt(Mathf.Max(0f, reach * reach - vertical.sqrMagnitude));
            target = upper.position + vertical + Vector3.ClampMagnitude(Vector3.ProjectOnPlane(delta, Vector3.up), lateralReach);
            var rotation = Quaternion.Slerp(hand.rotation, flatRotation, weight);
            var elbowPole = root.position + root.right * (side * .46f) + Vector3.up * .39f;
            Arm(left, target, elbowPole);
            hand.rotation = rotation;
            float fingerWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.6f, 1f, weight));
            StraightenGroundFingers(left, fingerWeight);
        }

        void StraightenGroundFingers(bool left, float weight)
        {
            if (weight <= 0f) return;
            int first = (int)(left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal);
            for (int finger = 0; finger < 5; finger++)
            {
                for (int joint = 0; joint < 2; joint++)
                {
                    int index = first + finger * 3 + joint;
                    var parent = Bone((HumanBodyBones)index);
                    var child = Bone((HumanBodyBones)(index + 1));
                    if (!parent || !child) continue;
                    var direction = child.position - parent.position;
                    if (direction.y >= 0f) continue;
                    var level = Vector3.ProjectOnPlane(direction, Vector3.up);
                    if (level.sqrMagnitude > .000001f) Aim(parent, child, Vector3.Lerp(direction, level, weight));
                }
            }
        }

        void Leg(bool left,float angle){var up=Bone(left?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg);var knee=Bone(left?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg);var foot=Bone(left?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot);var toe=Bone(left?HumanBodyBones.LeftToes:HumanBodyBones.RightToes);Aim(up,knee,root.forward*Mathf.Sin(angle)-Vector3.up*Mathf.Cos(angle));Aim(knee,foot,-root.forward+Vector3.up*.025f);if(toe)Aim(foot,toe,-root.forward-Vector3.up*.10f);}
        void Torso(Vector3 direction){var spine=Bone(HumanBodyBones.Spine);var chest=Bone(HumanBodyBones.Chest);var upper=Bone(HumanBodyBones.UpperChest);var neck=Bone(HumanBodyBones.Neck);var head=Bone(HumanBodyBones.Head);if(chest)Aim(spine,chest,direction);if(upper)Aim(chest,upper,direction);if(neck)Aim(upper?upper:chest,neck,direction);if(neck)Aim(neck,head,direction);}
        static void Aim(Transform a,Transform b,Vector3 d){if(a&&b&&(b.position-a.position).sqrMagnitude>.00001f)a.rotation=Quaternion.FromToRotation(b.position-a.position,d.normalized)*a.rotation;}
        public void BlendRightArmSupport(float weight)
        {
            if (weight <= 0f) return;
            var upper = Bone(HumanBodyBones.RightUpperArm);
            var forearm = Bone(HumanBodyBones.RightLowerArm);
            var upperRest = upper.localRotation;
            var forearmRest = forearm.localRotation;
            var support = Bone(HumanBodyBones.RightUpperLeg).position
                + root.forward * .15f - Vector3.up * .18f;
            var elbowPole = root.position + root.right * .4f + Vector3.up * .7f;
            Arm(false, support, elbowPole);

            // Blend the joints so a nearly straight wrist target cannot flip the elbow.
            upper.localRotation = Quaternion.Slerp(upperRest, upper.localRotation, weight);
            forearm.localRotation = Quaternion.Slerp(forearmRest, forearm.localRotation, weight);
        }

        public Vector3 ReachableContact(bool left,Vector3 target,Vector3 normal)
        {
            var shoulder=Bone(left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm).position;
            var elbow=Bone(left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm).position;
            var wrist=Bone(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand).position;
            float reach=Vector3.Distance(shoulder,elbow)+Vector3.Distance(elbow,wrist)-.003f;
            if(Vector3.Distance(shoulder,target)<=reach)return target;
            float depth=Vector3.Dot(target-shoulder,normal);
            if(Mathf.Abs(depth)>=reach)return target;
            var center=shoulder+normal*depth;
            return center+Vector3.ClampMagnitude(Vector3.ProjectOnPlane(target-center,normal),Mathf.Sqrt(reach*reach-depth*depth));
        }
        public void Arm(bool left,Vector3 target,Vector3 hint){var up=Bone(left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm);var low=Bone(left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm);var hand=Bone(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);var a=up.position;float l1=Vector3.Distance(a,low.position),l2=Vector3.Distance(low.position,hand.position);var to=target-a;float dist=Mathf.Clamp(to.magnitude,.02f,l1+l2-.001f);var axis=to.normalized;float along=(l1*l1-l2*l2+dist*dist)/(2*dist);var bend=Vector3.ProjectOnPlane(hint-a,axis).normalized;if(bend.sqrMagnitude<.1f)bend=Vector3.Cross(axis,root.forward).normalized;var elbow=a+axis*along+bend*Mathf.Sqrt(Mathf.Max(0,l1*l1-along*along));Aim(up,low,elbow-a);Aim(low,hand,a+axis*dist-low.position);}
    }
}
