using System.Collections;
using UnityEngine;
using UnityEngine.AI;

// Keeps walking animation speed and footstep cues aligned with the host's movement.
[DefaultExecutionOrder(-75)]
public sealed class RitualHostMotion : MonoBehaviour
{
    NavMeshAgent agent;Animator animator;float rate=1;
    bool controlsWalkSpeed, steppingInTurn;
    float turnStepPlaybackRate = .58f;
    static readonly int Walk = Animator.StringToHash("Walk");
    static readonly int WalkState = Animator.StringToHash("walk");
    // Contact points measured in the shared walk.com clip used by both hosts.
    const float LeftFootContact = .34f;
    const float RightFootContact = .84f;
    static AudioClip[] stepClips;
    AudioSource leftStep, rightStep;
    float? lastWalkPhase;
    int nextStep;
    int walkSpeed = Animator.StringToHash("WalkPlaybackSpeed");
    const float ClipMetresPerSecond=1.552f;
    public float PlaybackRate=>rate;
    public void Configure(NavMeshAgent source, Animator visible, bool male)
    {
        agent = source;
        animator = visible;
        stride = RitualHostStride.Load(transform,visible,male);
        previousPosition = transform.position;
        weight = phase = 0f;
        controlsWalkSpeed = false;
        foreach (var parameter in animator.parameters)
            if (parameter.nameHash == walkSpeed && parameter.type == AnimatorControllerParameterType.Float)
                controlsWalkSpeed = true;
        ConfigureFootsteps();
    }

    void ConfigureFootsteps()
    {
        if (leftStep) return;
        if (stepClips == null)
        {
            var clips = new AudioClip[4];
            for (int i = 0; i < clips.Length; i++)
                clips[i] = Resources.Load<AudioClip>("Interaction/Footsteps/BarefootStep" + (i + 1));
            stepClips = System.Array.FindAll(clips, clip => clip);
        }
        if (stepClips.Length == 0) return;

        var leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        var rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        if (!leftFoot || !rightFoot) return;
        leftStep = CreateMovementAudio(leftFoot, "LeftFootstepAudio", .22f);
        rightStep = CreateMovementAudio(rightFoot, "RightFootstepAudio", .22f);
        nextStep = (transform.GetInstanceID() & int.MaxValue) % stepClips.Length;
    }

    internal static AudioSource CreateMovementAudio(Transform emitter, string sourceName, float volume)
    {
        var root = new GameObject(sourceName);
        root.transform.SetParent(emitter, false);
        var source = root.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.minDistance = .7f;
        source.maxDistance = 7f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.dopplerLevel = 0f;
        source.volume = volume;
        return source;
    }

    RitualHostStride stride;
    Vector3 previousPosition;
    float phase,weight,turnFrame,turnAngle;
    float yawRate;
    public bool HasStride => stride != null;

    void ApplyStride()
    {
        var delta=transform.position-previousPosition;
        previousPosition=transform.position;
        delta.y=0f;
        bool walking=animator.GetBool(Walk);
        bool moving=walking && agent && agent.isOnNavMesh && !agent.isStopped;
        float oldPhase=phase;
        if (moving && !steppingInTurn && delta.magnitude < .5f)
        {
            phase += delta.magnitude / stride.Cycle;
            // Do not chase the last few centimetres of avoidance steering.
            Vector3 v = agent.velocity;
            if (v.x*v.x+v.z*v.z > .025f && agent.remainingDistance > .16f)
            {
                float target = Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg;
                float yaw = Mathf.SmoothDampAngle(transform.eulerAngles.y,target,ref yawRate,.105f,agent.angularSpeed);
                transform.rotation = Quaternion.Euler(0,yaw,0);
            }
            else yawRate = 0;
        }
        else yawRate = 0;
        weight=Mathf.MoveTowards(weight,steppingInTurn || moving ? 1f : 0f,Time.deltaTime/.16f);
        if(weight<=0) { stride.ResetBlend(); return; }
        stride.Pose(phase,Mathf.SmoothStep(0,1,weight),steppingInTurn,turnFrame,turnAngle);
        if(leftStep && rightStep && !steppingInTurn && Mathf.Floor(oldPhase*2+.45f)<Mathf.Floor(phase*2+.45f))
            PlayStep(Mathf.Repeat(phase,1)>=.5f);
    }

    RitualServiceSteps service, planted;
    Vector3 plantedAt;
    Quaternion plantedFacing;
    internal IEnumerator Serve(Vector3 destination,Vector3 focus,float floor,System.Func<bool> abort)
    {
        agent.isStopped=true;
        agent.ResetPath();
        animator.SetBool(Walk,false);
        weight=yawRate=0;
        stride.ResetBlend();
        service=new RitualServiceSteps(animator,agent,left=>{if(leftStep && rightStep) PlayStep(left);});
        planted=null;
        try
        {
            yield return service.Walk(destination,focus,floor,abort);
            if(agent && agent.isOnNavMesh && !(abort?.Invoke()??false))
            {
                // Move() can resume the agent, even without an active path.
                agent.isStopped=true;
                planted=service;
                plantedAt=transform.position;
                plantedFacing=transform.rotation;
            }
        }
        finally { service=null; previousPosition=transform.position; }
    }

    void LateUpdate()
    {
        if(service!=null) { service.Apply(stride); return; }
        // Keep both ankles down through the offer. Release them as soon as
        // a new motion, kneel, turn, or navigation command takes ownership.
        if(planted!=null)
        {
            if(animator && animator.isActiveAndEnabled && agent && agent.isOnNavMesh && !agent.hasPath &&
                !steppingInTurn && !animator.GetBool(Walk) && !animator.GetBool("SitDown") &&
                !animator.GetBool("DunXia") && Quaternion.Angle(transform.rotation,plantedFacing)<.5f &&
                (transform.position-plantedAt).sqrMagnitude<.0004f)
            {
                planted.Apply(stride);
                return;
            }
            planted=null;
        }
        if(stride!=null && animator && animator.isActiveAndEnabled) { ApplyStride(); return; }
        LegacySteps();
    }

    void LegacySteps()
    {
        if (!leftStep || !rightStep || !animator.isActiveAndEnabled) return;
        if (!animator.GetBool(Walk))
        {
            lastWalkPhase = null;
            return;
        }

        var state = animator.GetCurrentAnimatorStateInfo(0);
        if (animator.IsInTransition(0))
        {
            var next = animator.GetNextAnimatorStateInfo(0);
            if (next.shortNameHash == WalkState) state = next;
        }
        if (state.shortNameHash != WalkState)
        {
            lastWalkPhase = null;
            return;
        }

        float phase = state.normalizedTime;
        float previous = lastWalkPhase ?? 0f;
        lastWalkPhase = phase;
        if (phase <= previous || (!steppingInTurn
            && (!agent || !agent.isOnNavMesh || agent.velocity.sqrMagnitude < .01f))) return;

        float left = Mathf.Floor(phase - LeftFootContact) + LeftFootContact;
        float right = Mathf.Floor(phase - RightFootContact) + RightFootContact;
        if (Mathf.Max(left, right) <= previous) return;

        PlayStep(left>right);
    }

    void PlayStep(bool left)
    {
        var source = left ? leftStep : rightStep;
        source.pitch = nextStep % 2 == 0 ? .98f : 1.02f;
        source.PlayOneShot(stepClips[nextStep], steppingInTurn ? .6f : 1f);
        nextStep = (nextStep + 1) % stepClips.Length;
    }

    // Keep the ankles in front of the cushion as the seated pose moves
    // them forward relative to the hips. Only the clear final half metre
    // between the standing mark and its own stool uses this transfer.
    public static IEnumerator SettleOnStool(Transform actor, Animator body, Transform seat, float duration)
    {
        var nav = actor.GetComponent<NavMeshAgent>();
        var left = body.GetBoneTransform(HumanBodyBones.LeftFoot);
        var right = body.GetBoneTransform(HumanBodyBones.RightFoot);
        var start = actor.position;
        var back = Vector3.ProjectOnPlane(seat.position-start, Vector3.up);
        if (!nav || !nav.isOnNavMesh || !left || !right || back.magnitude > .62f ||
            nav.Raycast(seat.position, out _))
        {
            yield return new WaitForSeconds(duration);
            yield break;
        }
        float progress = 0f;
        for (float t=0; t<duration; t+=Time.deltaTime)
        {
            var ankles = (left.position+right.position)*.5f - actor.position;
            float bend = Mathf.InverseLerp(.025f,.385f,Vector3.Dot(ankles,seat.forward));
            float finish = Mathf.SmoothStep(0,1,Mathf.InverseLerp(duration*.55f,duration*.93f,t));
            float goal = Mathf.Max(progress, Mathf.Max(bend,finish));
            progress = Mathf.MoveTowards(progress,goal,Time.deltaTime*2.9f);
            nav.Move(Vector3.ProjectOnPlane(start+back*progress-nav.nextPosition,Vector3.up));
            yield return null;
        }
    }

    public static bool BeginStanding(Transform actor)
    {
        bool wasSeated = false;
        foreach (var animator in actor.GetComponentsInChildren<Animator>(true))
        {
            foreach (var parameter in animator.parameters)
            {
                if (parameter.type != AnimatorControllerParameterType.Bool
                    || (parameter.name != "Sit" && parameter.name != "SitDown" && parameter.name != "DunXia"))
                    continue;

                if (!animator.GetBool(parameter.nameHash)) continue;
                wasSeated = true;
                animator.SetBool(parameter.nameHash, false);
            }
        }
        return wasSeated;
    }

    public static IEnumerator TurnTowards(Transform actor, Vector3 direction, float degreesPerSecond = 85f)
    {
        direction = Vector3.ProjectOnPlane(direction, Vector3.up);
        if (direction.sqrMagnitude < .0001f) yield break;

        var start = actor.rotation;
        var target = Quaternion.LookRotation(direction);
        float angle = Quaternion.Angle(start, target);
        if (angle < 1f) yield break;

        float duration = Mathf.Max(.18f, angle / degreesPerSecond);
        var motion = actor.GetComponent<RitualHostMotion>();
        bool useSteps = angle >= 55f && motion && motion.controlsWalkSpeed
            && motion.animator && motion.animator.isActiveAndEnabled && !motion.animator.GetBool(Walk);
        bool authored = useSteps && motion.HasStride;
        var nav = motion ? motion.agent : null;
        bool restore = nav && nav.updateRotation;
        if (nav) nav.updateRotation = false;
        float signed=Vector3.SignedAngle(start*Vector3.forward,direction,Vector3.up);
        if(authored)
        {
            motion.turnAngle=signed;
            duration=(motion.stride.TurnEnd-motion.stride.TurnStart)/60f * Mathf.Lerp(.60f,1f,angle/180f);
        }
        try
        {
            if (useSteps)
            {
                motion.steppingInTurn = true;
                motion.turnStepPlaybackRate = Mathf.Clamp(.58f * degreesPerSecond / 85f, .58f, 1.4f);
                motion.animator.SetBool(Walk, true);
            }
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                float eased = Mathf.SmoothStep(0f, 1f, elapsed / duration);
                if(authored)
                {
                    float t=elapsed/duration;
                    var clip=motion.stride;
                    motion.turnFrame=Mathf.Lerp(clip.TurnStart,clip.TurnEnd,t);
                    float progress=Mathf.Clamp01(clip.Yaw(motion.turnFrame)/clip.Yaw(clip.TurnEnd));
                    actor.rotation=Quaternion.AngleAxis(signed*progress,Vector3.up)*start;
                    motion.phase=clip.ExitPhase(signed);
                }
                else actor.rotation = Quaternion.Slerp(start, target, eased);
                yield return null;
            }
            actor.rotation = target;
        }
        finally
        {
            if (nav) nav.updateRotation = restore;
            if (useSteps && motion && motion.animator)
            {
                motion.steppingInTurn = false;
                motion.animator.SetBool(Walk, false);
            }
        }
    }
    void Update()
    {
        if(!controlsWalkSpeed||!agent||!animator||!animator.isActiveAndEnabled)return;
        float speed=agent.enabled&&agent.isOnNavMesh?Vector3.ProjectOnPlane(agent.velocity,Vector3.up).magnitude:0;
        float target = steppingInTurn ? turnStepPlaybackRate : Mathf.Clamp(speed / ClipMetresPerSecond, .05f, 1.5f);
        rate=Mathf.Lerp(rate,target,1-Mathf.Exp(-Time.deltaTime/.12f));
        animator.SetFloat(walkSpeed,rate);
    }
}
