using UnityEngine;

public sealed class LobbyGuideBehavior : MonoBehaviour
{
    public Transform viewer;
    public AudioClip[] humClips;
    public float noticeDistance = 3.2f;
    public float greetDistance = 2.2f;

    public bool HasGreeted { get; private set; }
    public bool PlayerInGreetRange { get; private set; }

    private Animator animator;
    private SkinnedMeshRenderer faceMesh;
    private int idxMouthOoh = -1, idxMouthOpen = -1, idxEyeBlink = -1;
    private AudioSource voiceSource;
    private readonly float[] sampleBuffer = new float[256];
    private float smoothedMouth, nextBlinkTime, blinkTimer;
    public AudioClip attentionClick, approvalHum;
    public Transform Head => headBone;
    public bool ReadyToShow => phase == Phase.Watch;
    public bool Teaching => phase != Phase.Wait;
    public bool Social => social && social.Phase4;
    public bool Unobstructed => !Social || social.Visible;
    enum Phase { Wait, Notice, Look, Lead, Check, Aside, Watch }
    Phase phase;
    float elapsed, lookWeight, reach;
    Transform gaze, mirrorTarget;
    Vector3 touchPoint;
    bool walking, clicked;
    Vector3 walkDirection;
    LobbySocialPerception social;
    LobbySocialPose pose;
    Transform headBone;
    Quaternion initialRotation;
    Transform palm;
    RuntimeAnimatorController controller;
    bool hasWalk, hasYield, hasDemo, demonstrating;
    float attention, yieldTime;

    void ResetOverlay()
    {
        if (!hasDemo || !animator) return;
        animator.ResetTrigger("DemoTouch");
        int layer = animator.GetLayerIndex("DemoOverlay");
        if (layer >= 0) animator.Play("DemoOverlay.Empty", layer, 0);
    }

    void OnDisable()
    {
        pose?.Restore();
        if (social) social.HoldInvitations = false;
        bool canReset = animator && animator.isActiveAndEnabled && animator.isInitialized && animator.runtimeAnimatorController;
        if (demonstrating && canReset) ResetOverlay();
        demonstrating = false;
        if (canReset && hasYield) animator.SetBool("Yielding", false);
        if (canReset && hasWalk) animator.SetBool("Walking", false);
    }

    void Start()
    {
        social = GetComponent<LobbySocialPerception>();
        pose = new LobbySocialPose(transform);
        initialRotation = transform.rotation;
        mirrorTarget = new GameObject("GuideMirrorFocus").transform;
        mirrorTarget.SetParent(transform, false);
        animator = GetComponent<Animator>();
        if (animator && animator.isHuman)
        {
            headBone = animator.GetBoneTransform(HumanBodyBones.Head);
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (hand) palm = hand.Find("RightPalmContact");
            BindController();
        }
        // Locate bod.003 SkinnedMeshRenderer with Mouth_Ooh / Mouth_Open / Eye_Blink BlendShapes
        foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (!smr.sharedMesh) continue;
            int ooh = smr.sharedMesh.GetBlendShapeIndex("Mouth_Ooh");
            int open = smr.sharedMesh.GetBlendShapeIndex("Mouth_Open");
            if (ooh >= 0 || open >= 0)
            {
                faceMesh = smr;
                idxMouthOoh = ooh;
                idxMouthOpen = open;
                idxEyeBlink = smr.sharedMesh.GetBlendShapeIndex("Eye_Blink");
                break;
            }
        }

        voiceSource = CourtyardPolishAudio.VoiceAnchor(gameObject).AddComponent<AudioSource>();
        voiceSource.spatialBlend = 1.0f;
        voiceSource.minDistance = 0.8f;
        voiceSource.maxDistance = 8f;
        voiceSource.rolloffMode = AudioRolloffMode.Linear;
        voiceSource.volume = 0.52f;
        voiceSource.playOnAwake = false;

        nextBlinkTime = Time.time + Random.Range(2.5f, 4.5f);
    }

    void BindController()
    {
        controller = animator.runtimeAnimatorController;
        hasDemo = hasYield = hasWalk = false;
        if (!controller) return;
        foreach (var parameter in animator.parameters)
        {
            if (parameter.type == AnimatorControllerParameterType.Bool)
            {
                hasWalk |= parameter.name == "Walking";
                hasYield |= parameter.name == "Yielding";
            }
            hasDemo |= parameter.name == "DemoTouch" && parameter.type == AnimatorControllerParameterType.Trigger;
        }
    }

    void Update()
    {
        if (animator && animator.runtimeAnimatorController != controller) BindController();
        pose.Restore();
        UpdateLipSyncAndBlink();
    }

    void Change(Phase next)
    {
        attention = yieldTime = 0;
        phase = next;
        elapsed = 0;
    }

    void WalkTo(Vector3 point, Phase next)
    {
        point.y = transform.position.y;
        if (Vector3.Distance(point, transform.position) < .04f) { Change(next); return; }
        var position = Vector3.MoveTowards(transform.position, point, Time.deltaTime * .72f);
        var separation = Vector3.ProjectOnPlane(position - viewer.position, Vector3.up).magnitude;
        if (separation < .6f && separation < Vector3.ProjectOnPlane(transform.position - viewer.position, Vector3.up).magnitude)
            return;
        walkDirection = (point - transform.position).normalized;
        if (Vector3.Angle(transform.forward, walkDirection) > 40) return;
        walking = true;
        transform.position = position;
    }

    public void Direct(LobbyPlanarMirror mirror, LobbyMirrorFlow flow, bool available, bool facing, bool nearby)
    {
        float dt = Time.deltaTime;
        if (!available && (phase == Phase.Notice || phase == Phase.Look)) Change(Phase.Wait);
        if (available) elapsed += dt;
        attention = available && facing ? attention + dt : 0;
        float distance = Vector3.ProjectOnPlane(viewer.position - transform.position, Vector3.up).magnitude;
        PlayerInGreetRange = available && distance <= greetDistance;
        gaze = null;
        walking = false;
        walkDirection = Vector3.zero;
        reach = 0;
        var side = mirror.Side;
        var front = mirror.Front;
        var edge = mirror.Center + side * (.5f * mirror.Width);
        touchPoint = mirror.DemoPoint;
        bool atMirror = nearby && flow.Stage != LobbyMirrorFlow.Step.Explore;
        bool demo = flow.Stage == LobbyMirrorFlow.Step.Demonstrate;
        if (demo && !demonstrating && hasDemo) animator.SetTrigger("DemoTouch");
        if (!demo && demonstrating && flow.Stage != LobbyMirrorFlow.Step.AwaitTouch) ResetOverlay();
        demonstrating = demo;
        if (distance > 4.5f && !atMirror) { clicked = false; Change(Phase.Wait); }
        if (available && (distance <= noticeDistance || (Teaching && distance <= 4.5f) || atMirror))
        {
            gaze = viewer;
            if (atMirror && phase < Phase.Aside) Change(Phase.Aside);
            switch (phase)
            {
                case Phase.Wait:
                    if (distance <= noticeDistance) Change(Phase.Notice);
                    break;
                case Phase.Notice:
                    if (!clicked && !facing && elapsed >= .7f)
                    {
                        clicked = true;
                        if (attentionClick) voiceSource.PlayOneShot(attentionClick);
                    }
                    if (elapsed >= .55f && attention >= .35f)
                    { HasGreeted = true; Change(Phase.Look); }
                    break;
                case Phase.Look:
                    gaze = mirrorTarget;
                    if (elapsed >= 1.15f) Change(Phase.Lead);
                    else if (elapsed >= .72f) gaze = viewer;
                    break;
                case Phase.Lead:
                    gaze = mirrorTarget;
                    if (distance > 3.6f) { gaze = viewer; break; }
                    WalkTo(edge + side * .06f + front * .65f, Phase.Check);
                    break;
                case Phase.Check:
                    if (elapsed >= .8f && distance < 2.8f) Change(Phase.Aside);
                    break;
                case Phase.Aside:
                    var destination = edge + front * .53f;
                    destination.y = transform.position.y;
                    if (!hasYield || Vector3.Distance(destination, transform.position) > .52f)
                    {
                        WalkTo(destination, Phase.Watch);
                        break;
                    }
                    var step = Vector3.MoveTowards(transform.position, destination, .36f * dt);
                    if (Vector3.ProjectOnPlane(step - viewer.position, Vector3.up).magnitude < .6f &&
                        Vector3.ProjectOnPlane(step - viewer.position, Vector3.up).magnitude < distance) break;
                    yieldTime += dt;
                    transform.position = step;
                    if (yieldTime >= 1.4f && Vector3.Distance(step, destination) < .02f) Change(Phase.Watch);
                    break;
                case Phase.Watch:
                    if (flow.Stage == LobbyMirrorFlow.Step.Demonstrate)
                    {
                        gaze = flow.Age < .32f ? viewer : mirrorTarget;
                        reach = Mathf.SmoothStep(0, 1, Mathf.Min((flow.Age - .45f) / .7f, (2.1f - flow.Age) / .7f));
                    }
                    else if (!facing || flow.Stage >= LobbyMirrorFlow.Step.Opening) gaze = mirrorTarget;
                    break;
            }
            if (flow.TouchHand != 0 && approvalHum && !voiceSource.isPlaying) voiceSource.PlayOneShot(approvalHum);
        }
        if (social) social.HoldInvitations = Teaching;
        if (hasWalk) animator.SetBool("Walking", walking);
        if (hasYield) animator.SetBool("Yielding", phase == Phase.Aside && yieldTime > 0 && available);
        var target = flow.Stage == LobbyMirrorFlow.Step.Demonstrate ? touchPoint : mirror.Center;
        var direction = Vector3.ProjectOnPlane((gaze == mirrorTarget ? target : viewer.position) - transform.position, Vector3.up);
        if (walkDirection.sqrMagnitude > .01f) direction = walkDirection;
        var rotation = gaze && direction.sqrMagnitude > .001f ? Quaternion.LookRotation(direction) : initialRotation;
        if ((phase != Phase.Notice && phase != Phase.Look) || elapsed > .32f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, rotation, 95 * dt);
        mirrorTarget.position = target;
        lookWeight = Mathf.MoveTowards(lookWeight, gaze ? 1 : 0, dt * 4);
    }

    void LateUpdate()
    {
        pose.Apply(gaze, lookWeight, gaze == mirrorTarget ? .5f : 0, 0,
                   indicate: touchPoint, reach: palm ? 0 : reach);
        if (palm) pose.PlacePalm(palm, touchPoint, reach);
    }

    private void UpdateLipSyncAndBlink()
    {
        if (!faceMesh) return;

        // Real-time RMS mouth movement while humming ("呜呜呜 / hmm-mmm")
        float targetMouth = 0f;
        if (voiceSource && voiceSource.isPlaying)
        {
            voiceSource.GetOutputData(sampleBuffer, 0);
            float sum = 0f;
            for (int i = 0; i < sampleBuffer.Length; i++)
                sum += sampleBuffer[i] * sampleBuffer[i];
            float rms = Mathf.Sqrt(sum / sampleBuffer.Length);
            targetMouth = Mathf.Clamp01(rms * 11.5f) * 100f;
        }
        smoothedMouth = Mathf.Lerp(smoothedMouth, targetMouth, 1f - Mathf.Exp(-Time.deltaTime * 18f));
        if (idxMouthOoh >= 0) faceMesh.SetBlendShapeWeight(idxMouthOoh, smoothedMouth * 0.85f);
        if (idxMouthOpen >= 0) faceMesh.SetBlendShapeWeight(idxMouthOpen, smoothedMouth * 0.55f);

        // Natural periodic blink
        if (idxEyeBlink >= 0)
        {
            if (Time.time >= nextBlinkTime)
            {
                blinkTimer = 0.16f;
                nextBlinkTime = Time.time + Random.Range(3.2f, 5.8f);
            }
            if (blinkTimer > 0f)
            {
                blinkTimer = Mathf.Max(0f, blinkTimer - Time.deltaTime);
                float blinkVal = Mathf.Sin((blinkTimer / 0.16f) * Mathf.PI) * 100f;
                faceMesh.SetBlendShapeWeight(idxEyeBlink, blinkVal);
            }
            else
            {
                faceMesh.SetBlendShapeWeight(idxEyeBlink, 0f);
            }
        }
    }
}
