using UnityEngine;
using Step = LobbyStarSequence.Step;

[DisallowMultipleComponent, RequireComponent(typeof(LobbySocialPerception))]
public sealed class LobbyStargazerBehavior : MonoBehaviour
{
    public LobbyStarTarget[] targets = new LobbyStarTarget[0];
    public AudioSource voice;
    public AudioClip invite, delight; // Legacy clips retained for serialized scenes.
    public AudioClip attentionClick, approvalHum;
    [Range(5,35)] public float tolerance = 20;
    public bool flash = true;
    public readonly LobbyStarSequence Trial = new LobbyStarSequence();
    public LobbyStarTarget Current { get; private set; }
    public int SuccessCount { get; private set; }

    LobbySocialPerception actor;
    LobbySocialPose pose;
    LobbyStarTarget idle;
    int last = -1;
    float nextIdle, arm;
    Vector3 point;
    Transform upper, elbow, hand, index, tip;
    readonly Quaternion[] saved = new Quaternion[4], applied = new Quaternion[4];
    Transform[] bones;
    bool posed;

    void Awake()
    {
        actor = GetComponent<LobbySocialPerception>();
        pose = new LobbySocialPose(transform);
        var animator = GetComponent<Animator>();
        if (!animator || !animator.isHuman) return;
        leftArm = ReadArm(animator, true);
        rightArm = ReadArm(animator, false);
        UseArm(false);
    }

    Transform[] leftArm, rightArm;
    public bool PointingLeft { get; private set; }

    static Transform[] ReadArm(Animator animator, bool left)
    {
        Transform Bone(HumanBodyBones l, HumanBodyBones r) => animator.GetBoneTransform(left ? l : r);
        return new[] {
            Bone(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm),
            Bone(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm),
            Bone(HumanBodyBones.LeftHand, HumanBodyBones.RightHand),
            Bone(HumanBodyBones.LeftIndexProximal, HumanBodyBones.RightIndexProximal),
            Bone(HumanBodyBones.LeftIndexDistal, HumanBodyBones.RightIndexDistal)
        };
    }

    static bool Usable(Transform[] chain) => chain != null && chain[0] && chain[1] && chain[2];

    void UseArm(bool left)
    {
        Restore();
        PointingLeft = LobbyGuideFlow.UseLeftArm(left, Usable(leftArm), Usable(rightArm));
        bones = PointingLeft ? leftArm : rightArm;
        upper = bones[0]; elbow = bones[1]; hand = bones[2]; index = bones[3]; tip = bones[4];
    }

    bool Clear(LobbyStarTarget star, Transform rig, LayerMask mask)
    {
        return star && actor.Viewer && pose.Head &&
               star.Visible(pose.Head.position, transform, rig, mask) &&
               star.Visible(actor.Viewer.position, transform, rig, mask);
    }

    int Choose(Transform rig, LayerMask mask)
    {
        if (targets == null) return -1;
        for (int i = 1; i <= targets.Length; i++)
        {
            int k = (last + i) % targets.Length;
            if (!Clear(targets[k], rig, mask)) continue;
            var direction = targets[k].transform.position - pose.Head.position;
            // Avoid inviting the participant to turn completely away from the NPC.
            float separation = Vector3.Angle(actor.Viewer.forward, targets[k].transform.position - actor.Viewer.position);
            if (separation <= tolerance + 5 || separation > 125) continue;
            if (Vector3.Angle(transform.forward, Vector3.ProjectOnPlane(direction, Vector3.up)) <= 88)
                return k;
        }
        return -1;
    }

    internal bool CanInvite(Transform rig, LayerMask mask)
        => isActiveAndEnabled && actor.Phase4 && upper && elbow && hand && Choose(rig, mask) >= 0;

    void Cue(AudioClip clip)
    {
        if (voice && voice.isActiveAndEnabled && clip) voice.PlayOneShot(clip, .55f);
    }

    internal void Drive(float dt, Transform rig, LayerMask mask)
    {
        var e = actor.Encounter;
        if (!isActiveAndEnabled) { e.Reset(); return; }
        if (!Trial.Active)
        {
            int k = Choose(rig, mask);
            if (k < 0) { e.Reset(); return; }
            Current = targets[last = k];
            var direction = (Current.transform.position - pose.Head.position).normalized;
            UseArm(LobbyGuideFlow.LeftTarget(Vector3.Dot(transform.right, direction)));
            Trial.Start();

        }
        if (!Clear(Current, rig, mask))
        {
            e.Reset();
            Cancel();
            return;
        }
        point = Current.transform.position;
        var viewer = actor.Viewer;
        float angle = Vector3.Angle(viewer.forward, point - viewer.position);
        float toActor = Vector3.Angle(viewer.forward, pose.Head.position - viewer.position);
        bool success = Trial.Advance(dt, true, angle <= tolerance, angle > 100 && toActor > 100);
        e.TickOwner(LobbyResponse.None, false, actor.Distance, false, 20, 4);
        if (Trial.Stage == Step.Point && Trial.Elapsed == 0 && Trial.Held <= 0 && !actor.Mutual)
            Cue(attentionClick);
        if (success)
        {
            e.Respond(LobbyResponse.SharedStar);
            SuccessCount++;
            Cue(approvalHum);
            if (flash && Current.feedback) Current.feedback.Pulse();
        }
        if (!Trial.Active)
        {
            if (Trial.Stage == Step.Finished) e.Finish();
            else e.Reset();
            Cancel();
        }
    }

    void Cancel()
    {
        if (voice && Current) voice.Stop();
        Trial.Cancel();
        Current = null;
        nextIdle = 0;
    }

    void Update()
    {
        Restore();
        if (Trial.Active && !actor.Encounter.Engaged) Cancel();
        if (!actor.Phase4 || Trial.Active || Time.time < nextIdle) return;
        nextIdle = Time.time + Random.Range(6f,12f);
        if (targets == null || targets.Length == 0) return;
        int start = Random.Range(0,targets.Length);
        for (int i = 0; i < targets.Length; i++)
        {
            var t = targets[(start+i)%targets.Length];
            if (t && t.isActiveAndEnabled && t != idle &&
                Vector3.Angle(transform.forward, t.transform.position-transform.position) < 90)
            { idle = t; break; }
        }
    }

    void LateUpdate()
    {
        if (!actor.Phase4) return;
        var e = actor.Encounter;
        bool glance = !actor.IsOccupied && ((e.State == LobbySocialState.Notice && e.Elapsed < .6f) ||
                      (e.State == LobbySocialState.Attend && (actor.Mutual || e.Elapsed < .6f)));
        Transform look = Trial.LookingBack || glance ? actor.Viewer :
                         Current ? Current.transform : idle ? idle.transform : null;
        bool headOnly = Trial.LookingBack || (Trial.Stage == Step.Raise && Trial.Elapsed < .45f);
        pose.Apply(look, look ? 1 : 0, headOnly ? 0 : .65f, 0, speed: 110, pitchLimit: 40);
        arm = Mathf.MoveTowards(arm, Trial.Arm, Time.deltaTime * 1.65f);
        if (arm <= 0 || !upper || !elbow || !hand) return;
        float blend = Mathf.SmoothStep(0, 1, arm);
        Aim(0, elbow, blend);
        Aim(1, hand, blend);
        if (index) Aim(2, index, blend);

        posed = true;
    }

    void Aim(int i, Transform end, float blend)
    {
        var bone = bones[i];
        saved[i] = bone.localRotation;
        var aim = Quaternion.FromToRotation(end.position - bone.position, point - bone.position);
        bone.rotation = Quaternion.Slerp(Quaternion.identity, aim, blend) * bone.rotation;
        applied[i] = bone.localRotation;
    }

    void Restore()
    {
        if (posed)
            for (int i = 3; i >= 0; --i)
                if ((i < 3 || tip) && bones[i] && bones[i].localRotation == applied[i]) bones[i].localRotation = saved[i];
        posed = false;
        pose?.Restore();
    }

    void OnDisable()
    {
        Restore();
        if (actor && Trial.Active) actor.Encounter.Reset();
        Cancel();
        arm = 0;
    }
}
