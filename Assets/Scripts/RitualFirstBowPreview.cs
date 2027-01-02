using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Shared choreography. Female pose first, then the seated crown contact in the same frame.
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
    [Header("Bow timing (seconds)")]
    [Min(.1f)] public float kneelSeconds = 3f;
    [Min(.1f)] public float descendSeconds = 3f;
    [Min(.2f)] public float holdSeconds = 1.2f;
    [Min(.1f)] public float recoverSeconds = 3.2f;
    [Min(.25f)] public float uprightSeconds = 1.2f;
    [Min(.1f)] public float standSeconds = 3f;
    public AnimationCurve kneelCurve = AnimationCurve.EaseInOut(0,0,1,1);
    public AnimationCurve descendCurve = AnimationCurve.EaseInOut(0,0,1,1);
    public AnimationCurve recoverCurve = AnimationCurve.EaseInOut(0,0,1,1);

    public int CrownContacts { get; private set; }
    public float MaxReachRatio { get; private set; }
    public float MinimumPalmClearance { get; private set; }=float.PositiveInfinity;
    public float MinimumForearmClearance { get; private set; }=float.PositiveInfinity;
    public float VisibleCrownOffset { get; private set; }
    public int ClearanceSamples { get; private set; }
    public string ClosestPass { get; private set; }
    public bool MaleRemainedSeated { get; private set; }=true;
    bool observingSeat;
    public float MaxHoverGap { get; private set; }
    public float LongestHover { get; private set; }
    float hover, contact, blend, floorY;
    bool posing, trackingBow, touched, ikWasEnabled;
    KneelPose femalePose;
    UniversalIKController femaleIK;
    RitualSeatedAssist assist;
    RitualBowDuet duet;
    int duetFrame=1;
    float release;
    public bool UsesPairedClip { get; private set; }
    public float ReachLimit => UsesPairedClip ? RitualBowDuet.MaxReach : .921f;

    protected virtual string Label => "FirstRitual";
    protected virtual bool FemaleHostReturnsToSeat => false;
    protected void SetStage(string s) { Stage=s; Debug.Log("["+Label+"] "+s,this); }

    protected void Block(string message)
    {
        if (Failure != null) return;
        observingSeat = false;
        RestorePose();
        Failure = message;
        SetStage("Blocked");
        Debug.LogError("[" + Label + "] " + message,this);
    }

    void RestorePose()
    {
        if (!posing) return;
        posing = trackingBow = false;
        duet?.Dispose();
        duet=null;
        femalePose.Restore();
        if (femaleIK) femaleIK.enabled = ikWasEnabled;
        if (assist) assist.End();
        PoseRestored = true;
    }

    protected virtual IEnumerator WaitForPredecessor()
    {
        if (!washing) { Block("Missing washing predecessor"); yield break; }
        while (washing.Stage != "Complete")
        {
            if (washing.Failure != null) { Block("Washing failed"); yield break; }
            yield return null;
        }
    }

    IEnumerator AwaitPosture(string name)
    {
        // TurnTowards can finish with a walk step. Do not freeze that
        // intermediate pose into the kneel, or walk while still rising.
        int wanted=Animator.StringToHash(name);
        float until=Time.time+4f;
        yield return null;
        while (opening.femaleVisible && opening.femaleVisible.isActiveAndEnabled && Time.time<until)
        {
            var a=opening.femaleVisible;
            if (!a.IsInTransition(0) && a.GetCurrentAnimatorStateInfo(0).shortNameHash==wanted) yield break;
            yield return null;
        }
        Block("Female host did not settle into "+name);
    }

    IEnumerator Animate(float duration, AnimationCurve curve, bool wholePose, bool reverse)
    {
        for (float t=0; t<duration && posing; t+=Time.deltaTime)
        {
            float u = Mathf.Clamp01(curve.Evaluate(t/duration));
            float value = reverse ? 1f-u : u;
            if (wholePose) blend = value;
            else BowProgress = value;
            yield return null;
        }
        if (wholePose) blend = reverse ? 0f : 1f;
        else BowProgress = reverse ? 0f : 1f;
    }

    protected IEnumerator Start()
    {
        if (!opening || !opening.Space) { Block("Missing ritual area"); yield break; }
        yield return WaitForPredecessor();
        if (Failure != null) yield break;
        SetStage("Preparing");
        if (!opening.maleVisible.GetBool("Sit"))
        {
            Block("Male host must already be seated before the ritual");
            yield break;
        }
        observingSeat=true;
        if (RitualHostMotion.BeginStanding(opening.female))
        {
            yield return AwaitPosture("idle");
            if (Failure != null) yield break;
        }
        yield return ApproachBow(opening,Block,()=>Failure!=null);
        if (Failure != null) yield break;
        yield return AwaitPosture("idle");
        if (Failure != null) yield break;
        if (GetType()==typeof(RitualFirstBowPreview)) yield return new WaitForSeconds(.45f);
        if (Failure != null) yield break;
        floorY = opening.female.position.y;
        femaleIK = opening.femaleVisible.GetComponent<UniversalIKController>();
        femalePose = new KneelPose(opening.femaleVisible,opening.female,floorY);
        if (!femalePose.PrepareGroundHands())
        {
            Block("No ground support for both palms at HostFemaleBow");
            yield break;
        }
        assist = opening.Space.assist;
        if (!assist.Begin(opening.Space))
        {
            Block("Check male Sit, left hand bones, agent and AssistCrown");
            yield break;
        }
        VisibleCrownOffset = assist.CrownOffset;
        posing = true;
        ikWasEnabled = femaleIK.enabled;
        femaleIK.enabled = false;
        femalePose.Pause();
        try
        {
            // Both the shoes and the kneeling partner's hands are on the front
            // tile. Translate the pair together, preserving palm-to-hair contact.
            float support = opening.maleSeat.position.y + RitualSpaceBindings.FrontTile;
            duet=new RitualBowDuet(opening,support);
            UsesPairedClip=true;
        }
        catch(Exception ex)
        {
            Debug.LogWarning("Paired bow unavailable, using existing poses. "+ex.Message,this);
        }
        SetStage("Kneeling");
        yield return Animate(kneelSeconds,kneelCurve,true,false);
        if (Failure != null) yield break;
        if(duet!=null) yield return PlayDuet();
        else yield return PlayProcedural();
        if(Failure!=null) yield break;
        SetStage("StandingUp");
        if(duet!=null)
        {
            for(float t=0;t<.9f && posing;t+=Time.deltaTime)
            {
                release=t/.9f;
                yield return null;
            }
            release=1;
        }
        yield return Animate(standSeconds,kneelCurve,true,true);
        RestorePose();
        if(Failure!=null) yield break;
        yield return FinishRitual();
    }

    IEnumerator PlayDuet()
    {
        int[] down={1,164,279}, low={79,213,327}, rise={101,229,343}, up={155,269,383};
        for(int i=0;i<3 && posing;i++)
        {
            touched=false;
            groundedPalmSeconds=0;
            trackingBow=true;
            SetStage("Bow"+(i+1));
            int next=i==2?397:down[i+1];
            bool recovering=false;
            for(float elapsed=0;elapsed<(next-down[i])/24f && posing;elapsed+=Time.deltaTime)
            {
                duetFrame=down[i]+Mathf.FloorToInt(elapsed*24);
                if(!recovering && duetFrame>=rise[i])
                {
                    recovering=true;
                    SetStage("Recover"+(i+1));
                }
                BowProgress=recovering ? 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(rise[i],up[i],duetFrame))
                    : Mathf.SmoothStep(0,1,Mathf.InverseLerp(i==0?14:down[i],low[i],duetFrame));
                yield return null;
            }
            if(!posing) yield break;
            trackingBow=false;
            if(groundedPalmSeconds>=.18f) groundedBows++;
            if(touched) CrownContacts++;
            BowCount++;
        }
        duetFrame=396;
    }

    IEnumerator PlayProcedural()
    {
        yield return new WaitForSeconds(uprightSeconds);
        for (int i=1; i<=3; i++)
        {
            if (Failure != null) yield break;
            groundedPalmSeconds = contact = hover = 0f;
            touched = false;
            trackingBow = true;
            SetStage("Bow" + i);
            yield return Animate(descendSeconds,descendCurve,false,false);
            if (Failure != null) yield break;
            yield return new WaitForSeconds(holdSeconds);
            if (Failure != null) yield break;
            if (groundedPalmSeconds >= .18f) groundedBows++;
            SetStage("Recover" + i);
            yield return Animate(recoverSeconds,recoverCurve,false,true);
            if (Failure != null) yield break;
            yield return new WaitForSeconds(uprightSeconds);
            if (Failure != null) yield break;
            trackingBow = false;
            if (touched) CrownContacts++;
            BowCount++;
        }
    }

    IEnumerator FinishRitual()
    {
        if (CrownContacts != 3 || MaxReachRatio > ReachLimit || MinimumHeadHeight < .06f ||
            UprightHeadHeight - MinimumHeadHeight < .14f || groundedBows != 3)
        {
            Block($"Contact validation: crown={CrownContacts}/3 palms={groundedBows}/3 headMin={MinimumHeadHeight:F3} maxGap={MaxHoverGap:F3}");
            yield break;
        }
        // SEQ 4: a visually verified deep bow released for 2.50s with a 1.2s hold.
        // Scale the entry/exit allowance with tempo, while still flagging excessive separation.
        if (LongestHover > holdSeconds + .25f*(descendSeconds+recoverSeconds) || MaxHoverGap > .10f)
            Debug.LogWarning($"[{Label}] Long crown release ({LongestHover:F2}s). Review seat and bow spacing.",this);
        SetStage("Returning");
        if (FemaleHostReturnsToSeat)
        {
            yield return Move(opening.female,opening.femaleSeat.position);
            if (Failure != null) yield break;
            yield return Face(opening.female,opening.femaleSeat.forward);
            yield return AwaitPosture("idle");
            if (Failure != null) yield break;
            Bool(opening.female,"SitDown",true);
            RitualFloorSeat.Begin(opening.femaleVisible);
            yield return AwaitPosture("SitDown");
            if (Failure != null) yield break;
            yield return new WaitForSeconds(1.2f);
            if (Failure != null) yield break;
        }
        Debug.Log($"[{Label}] crown={CrownContacts}/3 reach={MaxReachRatio:F3} maxHover={MaxHoverGap:F3}m longestHover={LongestHover:F2}s",this);
        observingSeat=false;
        Debug.Log($"[{Label}] visibleCrownOffset={VisibleCrownOffset:F4}m palmMargin={MinimumPalmClearance:F4}m armMargin={MinimumForearmClearance:F4}m closest={ClosestPass} samples={ClearanceSamples} seated={MaleRemainedSeated}",this);
        CompletionCount++;
        SetStage("Complete");
    }

    protected void LateUpdate()
    {
        if (observingSeat && (!opening.maleVisible || !opening.maleVisible.enabled || !opening.maleVisible.GetBool("Sit")))
        {
            MaleRemainedSeated=false;
            Block("Male host left his seat during the ritual");
            StopAllCoroutines();
            return;
        }
        if (!posing) return;
        if(duet!=null)
        {
            duet.Apply(duetFrame,blend,release);
            if(!trackingBow) return;
            FemaleHeadHeight=duet.HeadHeight;
            UprightHeadHeight=Mathf.Max(UprightHeadHeight,FemaleHeadHeight);
            MinimumHeadHeight=Mathf.Min(MinimumHeadHeight,FemaleHeadHeight);
            MaxReachRatio=Mathf.Max(MaxReachRatio,duet.Reach);
            if(BowProgress>=1 && Stage.StartsWith("Bow",StringComparison.Ordinal))
            {
                HeadContactTarget=duet.Target;
                LowestKneeHeight=Mathf.Min(LowestKneeHeight,duet.KneeHeight);
                AssistanceError=duet.Gap;
                MaxAssistanceError=Mathf.Max(MaxAssistanceError,AssistanceError);
                MinimumPalmClearance=Mathf.Min(MinimumPalmClearance,AssistanceError);
                MinimumForearmClearance=Mathf.Min(MinimumForearmClearance,duet.ForearmGap);
                ClearanceSamples++;
                ClosestPass=Stage;
                if(duet.Grounded) groundedPalmSeconds+=Time.deltaTime;
                if(AssistanceError<.005f) touched=true;
            }
            return;
        }
        femalePose.Apply(BowProgress,blend);
        if (!assist || !assist.ApplyAfterPose(blend))
        {
            Block("Seated assist lost its seat, rig or target");
            return;
        }
        ClearanceSamples++;
        if (Mathf.Min(assist.PalmClearance,assist.ForearmClearance) <
            Mathf.Min(MinimumPalmClearance,MinimumForearmClearance)) ClosestPass=Stage;
        MinimumPalmClearance = Mathf.Min(MinimumPalmClearance,assist.PalmClearance);
        MinimumForearmClearance = Mathf.Min(MinimumForearmClearance,assist.ForearmClearance);
        MaxReachRatio = Mathf.Max(MaxReachRatio,assist.ReachRatio);
        HeadContactTarget = assist.Target;
        AssistanceError = assist.Gap;
        FemaleHeadHeight = femalePose.Bone(HumanBodyBones.Head).position.y - floorY;
        if (blend < 1f) return;
        UprightHeadHeight = Mathf.Max(UprightHeadHeight,FemaleHeadHeight);
        MinimumHeadHeight = Mathf.Min(MinimumHeadHeight,FemaleHeadHeight);
        LowestKneeHeight = Mathf.Min(LowestKneeHeight,Mathf.Min(
            femalePose.Bone(HumanBodyBones.LeftLowerLeg).position.y,
            femalePose.Bone(HumanBodyBones.RightLowerLeg).position.y)-floorY);
        if (!trackingBow) return;
        if (BowProgress >= .97f && Stage.StartsWith("Bow",StringComparison.Ordinal))
            groundedPalmSeconds = femalePose.PalmsGrounded ? groundedPalmSeconds + Time.deltaTime : 0f;
        if (assist.Touching)
        {
            hover = 0f;
            contact = BowProgress > .001f ? contact + Time.deltaTime : 0f;
            MaxAssistanceError = Mathf.Max(MaxAssistanceError,AssistanceError);
            if (contact >= .15f) touched = true;
        }
        else
        {
            contact = 0f;
            hover += Time.deltaTime;
            LongestHover = Mathf.Max(LongestHover,hover);
            MaxHoverGap = Mathf.Max(MaxHoverGap,AssistanceError);
        }
    }

    internal static IEnumerator ApproachBow(RitualOpeningPreview opening,System.Action<string> fail,System.Func<bool> abort)
    {
        var mark=opening.Space.Bow;
        var actor=opening.female;
        if(Vector3.ProjectOnPlane(mark.position-actor.position,Vector3.up).magnitude>.06f)
            yield return RitualNavigationClearance.MoveSafe(opening,actor,mark.position,fail,abort,
                serviceFocus:mark.position+mark.forward);
        if(!abort()) yield return RitualHostMotion.TurnTowards(actor,mark.forward);
    }

    IEnumerator Move(Transform host, Vector3 destination) =>
        RitualNavigationClearance.MoveSafe(opening, host, destination, Block, () => Failure != null);

    IEnumerator Face(Transform host, Vector3 direction) => RitualHostMotion.TurnTowards(host, direction);
    static void Bool(Transform host,string name,bool v){foreach(var a in host.GetComponentsInChildren<Animator>(true))foreach(var p in a.parameters)if(p.name==name&&p.type==AnimatorControllerParameterType.Bool){a.SetBool(name,v);break;}}
    protected void OnDisable()
    {
        StopAllCoroutines();
        observingSeat=false;
        RestorePose();
    }
    class KneelPose{
        Animator animator;Transform root;float floor;Dictionary<HumanBodyBones,Transform> bones=new Dictionary<HumanBodyBones,Transform>();Dictionary<Transform,Quaternion> rotations=new Dictionary<Transform,Quaternion>();Dictionary<Transform,Vector3> positions=new Dictionary<Transform,Vector3>();Quaternion hipRest,headRest;
        Quaternion rightGripToBone;
        Vector3 leftPalmOffset, rightPalmOffset;
        Vector3 leftGroundPalm, rightGroundPalm;
        bool leftGroundFound, rightGroundFound;
        public bool PalmsGrounded => leftGroundFound && rightGroundFound
            && PalmWithinGroundTolerance(true, leftGroundPalm)
            && PalmWithinGroundTolerance(false, rightGroundPalm);
        bool wasEnabled,paused;float thigh;Vector3 upperOffset;
        public KneelPose(Animator a,Transform r,float y){animator=a;root=r;floor=y;wasEnabled=a.enabled;for(int i=0;i<(int)HumanBodyBones.LastBone;i++){var t=a.GetBoneTransform((HumanBodyBones)i);if(t){bones[(HumanBodyBones)i]=t;rotations[t]=t.localRotation;positions[t]=t.localPosition;}}hipRest=Quaternion.Inverse(r.rotation)*Bone(HumanBodyBones.Hips).rotation;headRest=Quaternion.Inverse(r.rotation)*Bone(HumanBodyBones.Head).rotation;thigh=Vector3.Distance(Bone(HumanBodyBones.LeftUpperLeg).position,Bone(HumanBodyBones.LeftLowerLeg).position);upperOffset=Quaternion.Inverse(r.rotation)*(Bone(HumanBodyBones.LeftUpperLeg).position-Bone(HumanBodyBones.Hips).position);MeasureContacts();}
        public Quaternion LeftGripToBone {get;private set;}
        void MeasureContacts()
        {
            FemaleHandTrackingPreview.TryGripToBone(animator, true, out var leftGrip);
            FemaleHandTrackingPreview.TryGripToBone(animator, false, out rightGripToBone);
            LeftGripToBone = leftGrip;
            leftPalmOffset = PalmOffset(true);
            rightPalmOffset = PalmOffset(false);
        }
        public Transform Bone(HumanBodyBones b)=>bones.ContainsKey(b)?bones[b]:null;
        public void Pause(){paused=true;animator.enabled=false;}
        public void Restore(){if(!paused)return;foreach(var kv in rotations)kv.Key.localRotation=kv.Value;foreach(var kv in positions)kv.Key.localPosition=kv.Value;animator.enabled=wasEnabled;paused=false;}
        public void Apply(float bow,float blend)
        {
            foreach(var kv in rotations) kv.Key.localRotation=kv.Value;
            foreach(var kv in positions) kv.Key.localPosition=kv.Value;
            var hips=Bone(HumanBodyBones.Hips);
            hips.rotation=root.rotation*hipRest;
            float kneeAngle=55f*bow*Mathf.Deg2Rad;
            hips.position=new Vector3(root.position.x,floor+.09f+thigh*Mathf.Cos(kneeAngle)-upperOffset.y,root.position.z)
                -root.forward*(thigh*Mathf.Sin(kneeAngle)+upperOffset.z);
            Leg(true,kneeAngle);Leg(false,kneeAngle);float pitch=101f*bow*Mathf.Deg2Rad;Torso(root.forward*Mathf.Sin(pitch)+Vector3.up*Mathf.Cos(pitch));var head=Bone(HumanBodyBones.Head);head.rotation=root.rotation*Quaternion.AngleAxis(42f*bow,Vector3.right)*headRest;
            if (blend < 1f)
            {
                foreach(var kv in rotations) kv.Key.localRotation=Quaternion.Slerp(kv.Value,kv.Key.localRotation,blend);
                hips.localPosition=Vector3.Lerp(positions[hips],hips.localPosition,blend);
            }
            // Solve after the torso blend so rising and lowering follow the same clear path.
            if (blend > 0f)
            {
                float plant=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.03f,.87f,bow));
                PlantPalm(true,plant,blend);
                PlantPalm(false,plant,blend);
            }
        }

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

        void PlantPalm(bool left, float weight, float blend)
        {
            float side = left ? -1f : 1f;
            var hand = Bone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            var fingers = (root.forward + side * root.right * .13f).normalized;
            var flatRotation = Quaternion.LookRotation(fingers, Vector3.up)
                * (left ? LeftGripToBone : rightGripToBone);
            var palm = left ? leftGroundPalm : rightGroundPalm;
            // Keep the palm in front of the robe, then plant it beyond the kneecap.
            var airborne = root.position + root.forward*.245f + root.right*(side*.165f);
            airborne.y = floor+.455f;
            float arc = 4f*weight*(1f-weight);
            var center = Vector3.Lerp(airborne,palm,weight)
                       + (root.forward*.058f + root.right*(side*.045f))*arc;
            var relaxed = Quaternion.LookRotation(fingers-Vector3.up*.92f, Vector3.up)
                        * (left ? LeftGripToBone : rightGripToBone);
            var rotation = Quaternion.Slerp(relaxed,flatRotation,weight);
            var wrist = center - rotation*(left ? leftPalmOffset : rightPalmOffset);
            var target = Vector3.Lerp(hand.position,wrist,blend)
                       + root.right*(side*.095f*4f*blend*(1f-blend));
            rotation=Quaternion.Slerp(hand.rotation,rotation,blend);
            var upper = Bone(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            var elbow = Bone(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            float reach = Vector3.Distance(upper.position, elbow.position) + Vector3.Distance(elbow.position, hand.position) - .005f;
            var delta = target - upper.position;
            // Keep the reach in front of the knees. Lower the palms only as the
            // shoulder descends, rather than snapping the wrist under the shoulder.
            var horizontal = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(delta,Vector3.up),reach*.86f);
            float drop = Mathf.Sqrt(Mathf.Max(0f,reach*reach-horizontal.sqrMagnitude));
            target = upper.position + horizontal + Vector3.up*Mathf.Clamp(delta.y,-drop,drop);

            var elbowPole = root.position + root.right * (side * .34f) - root.forward*.12f;
            elbowPole.y=floor+.42f;
            elbowPole=Vector3.Lerp(elbow.position,elbowPole,blend);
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
        public void Arm(bool left,Vector3 target,Vector3 hint){var up=Bone(left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm);var low=Bone(left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm);var hand=Bone(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);var a=up.position;float l1=Vector3.Distance(a,low.position),l2=Vector3.Distance(low.position,hand.position);var to=target-a;float dist=Mathf.Clamp(to.magnitude,.02f,l1+l2-.001f);var axis=to.normalized;float along=(l1*l1-l2*l2+dist*dist)/(2*dist);var bend=Vector3.ProjectOnPlane(hint-a,axis).normalized;if(bend.sqrMagnitude<.1f)bend=Vector3.Cross(axis,root.forward).normalized;var elbow=a+axis*along+bend*Mathf.Sqrt(Mathf.Max(0,l1*l1-along*along));Aim(up,low,elbow-a);Aim(low,hand,a+axis*dist-low.position);}
    }
}
