using UnityEngine;

// Tracked player wrists. Anatomical hand axes are converted independently for each avatar and side.
[DefaultExecutionOrder(50)]
public sealed class FemaleHandTrackingPreview : MonoBehaviour
{
    public UniversalIKController ik;
    public Transform leftController, rightController;
    public Vector3 leftPositionOffset, rightPositionOffset;
    public Vector3 leftRotationOffset, rightRotationOffset;
    public Transform LeftTarget { get; private set; }
    public Transform RightTarget { get; private set; }
    private Transform leftWrist, rightWrist,leftForearm,rightForearm;
    Quaternion leftGripToBone=Quaternion.identity,rightGripToBone=Quaternion.identity;
    bool axesReady;RitualHandContact contacts;int rotationFrame=-1,rotationVersion=-1;bool leftGripValid,rightGripValid;
    Quaternion appliedLeftRotation, appliedRightRotation;
    bool leftRotationActive, rightRotationActive;
    public bool AxesReady => axesReady;
    public Quaternion LeftGripToBone => leftGripToBone;
    public Quaternion RightGripToBone => rightGripToBone;
    // Returns a rotation from the canonical grip frame (+Z fingers, +Y back of hand)
    // to this model's wrist bone axes. Computed from anatomy, not an arbitrary startup controller pose.
    public static bool TryGripToBone(Animator animator,bool left,out Quaternion correction)
    {
        correction=Quaternion.identity;
        var wrist=animator.GetBoneTransform(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);
        var middle=animator.GetBoneTransform(left?HumanBodyBones.LeftMiddleProximal:HumanBodyBones.RightMiddleProximal);
        var index=animator.GetBoneTransform(left?HumanBodyBones.LeftIndexProximal:HumanBodyBones.RightIndexProximal);
        var little=animator.GetBoneTransform(left?HumanBodyBones.LeftLittleProximal:HumanBodyBones.RightLittleProximal);
        if(!wrist||!middle||!index||!little)return false;
        var forward=(middle.position-wrist.position).normalized;
        var dorsal=Vector3.Cross(index.position-little.position,forward)*(left?-1f:1f);
        if(forward.sqrMagnitude<.5f||dorsal.sqrMagnitude<.00000001f)return false;
        correction=Quaternion.Inverse(Quaternion.LookRotation(forward,dorsal.normalized))*wrist.rotation;
        return true;
    }
    public bool TracksLeftWrist => ik && ik.enableIK && ik.enableLeftHandIK && LeftTarget && ik.leftHandTarget == LeftTarget;
    public bool TracksRightWrist => ik && ik.enableIK && ik.enableRightHandIK && RightTarget && ik.rightHandTarget == RightTarget;
    private void LateUpdate() => ApplyWristRotations();
    public void ApplyWristRotations()
    {
        if(!axesReady||(rotationFrame==Time.frameCount&&rotationVersion==ik.PoseVersion))return;
        float dt = rotationFrame == Time.frameCount ? 0f : Time.deltaTime;
        rotationFrame = Time.frameCount;
        rotationVersion = ik.PoseVersion;
        if (leftGripValid && TracksLeftWrist && leftWrist && leftController && RitualXRInput.IsTracked(UnityEngine.XR.XRNode.LeftHand))
        {
            ApplyTrackedWrist(true, leftForearm, leftWrist, LeftTarget.rotation, dt, ref leftRotationActive, ref appliedLeftRotation);
        }
        else leftRotationActive = false;
        if (rightGripValid && TracksRightWrist && rightWrist && rightController && RitualXRInput.IsTracked(UnityEngine.XR.XRNode.RightHand))
        {
            ApplyTrackedWrist(false, rightForearm, rightWrist, RightTarget.rotation, dt, ref rightRotationActive, ref appliedRightRotation);
        }
        else rightRotationActive = false;
    }
    void ApplyTrackedWrist(bool left, Transform forearm, Transform wrist, Quaternion target, float dt,
        ref bool active, ref Quaternion applied)
    {
        if (!active) applied = wrist.rotation;
        active = true;
        // Smooth the visible wrist; the interaction still reads the tracked target immediately.
        applied = Quaternion.Slerp(applied, target, 1f - Mathf.Exp(-dt / .045f));
        RotateWrist(forearm, wrist, applied);
        if (contacts) contacts.Resolve(left, applied);
    }

    static void RotateWrist(Transform forearm,Transform wrist,Quaternion desired)
    {
        // Roll about the solved forearm-to-wrist axis: wrist position and elbow stay fixed.
        // Most pronation/supination belongs to the forearm, not to an isolated wrist joint.
        if(forearm)
        {
            var axis=(wrist.position-forearm.position).normalized;
            var delta=desired*Quaternion.Inverse(wrist.rotation);
            var projected=Vector3.Project(new Vector3(delta.x,delta.y,delta.z),axis);
            var twist=new Quaternion(projected.x,projected.y,projected.z,delta.w);
            float length=Mathf.Sqrt(twist.x*twist.x+twist.y*twist.y+twist.z*twist.z+twist.w*twist.w);
            if(length>.0001f){twist=new Quaternion(twist.x/length,twist.y/length,twist.z/length,twist.w/length);forearm.rotation=Quaternion.Slerp(Quaternion.identity,twist,.8f)*forearm.rotation;}
        }
        wrist.rotation=desired;
    }
    private void Start()
    {
        if (!ik || !leftController || !rightController)
        { Debug.LogError("[FemaleHands] Tracking references missing.", this); enabled = false; return; }
        var animator = GetComponent<Animator>();
        contacts=GetComponent<RitualHandContact>();if(!contacts)contacts=gameObject.AddComponent<RitualHandContact>();contacts.Configure(animator,leftController);
        leftWrist = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        rightWrist = animator.GetBoneTransform(HumanBodyBones.RightHand);
        leftForearm=animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        rightForearm=animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
        axesReady=TryGripToBone(animator,true,out leftGripToBone)&TryGripToBone(animator,false,out rightGripToBone);
        if(!axesReady){Debug.LogError("[TrackedHands] Missing humanoid finger axes; wrist mapping cannot be calibrated.",this);enabled=false;return;}
        LeftTarget = new GameObject("LeftWristTarget_Preview").transform;
        RightTarget = new GameObject("RightWristTarget_Preview").transform;
        LeftTarget.SetParent(leftController.parent, false);
        RightTarget.SetParent(rightController.parent, false);
        ApplyTargets();
        ik.enableIK = true;
        ik.SetHandTarget(true, LeftTarget, true, 0);
        ik.SetHandTarget(false, RightTarget, true, 0);
    }
    private void Update()
    {
        ApplyTargets();
        RefreshHandOwnership();
        ik.SetExternalHandRotation(true,TracksLeftWrist&&leftGripValid);
        ik.SetExternalHandRotation(false,TracksRightWrist&&rightGripValid);
        if(contacts){if(!TracksLeftWrist||!leftGripValid)contacts.ResetHistory(true);if(!TracksRightWrist||!rightGripValid)contacts.ResetHistory(false);}
    }
    public void RefreshHandOwnership()
    {
        if (!isActiveAndEnabled || !ik || !ik.enableIK || !LeftTarget || !RightTarget) return;
        // Enabled foreign targets belong to the ritual. Its release returns that hand to tracking.
        if (!ik.enableLeftHandIK) ik.SetHandTarget(true, LeftTarget, true, 0);
        if (!ik.enableRightHandIK) ik.SetHandTarget(false, RightTarget, true, 0);
    }
    public void ApplyTargets()
    {
        if (!LeftTarget || !RightTarget) return;
        leftGripValid=ApplyGrip(true,LeftTarget,leftController,leftPositionOffset,leftRotationOffset,leftGripToBone);
        rightGripValid=ApplyGrip(false,RightTarget,rightController,rightPositionOffset,rightRotationOffset,rightGripToBone);
    }
    static bool ApplyGrip(bool left,Transform target,Transform controller,Vector3 offset,Vector3 euler,Quaternion correction)
    {
        Vector3 position;Quaternion rotation;
        if(!RitualXRInput.TryGripPose(left?UnityEngine.XR.XRNode.LeftHand:UnityEngine.XR.XRNode.RightHand,out position,out rotation))return false;
        var space=controller.parent;
        target.position=space.TransformPoint(position+rotation*offset);
        target.rotation=space.rotation*rotation*Quaternion.Euler(euler)*correction;
        return true;
    }
    private void OnDisable()
    {
        leftRotationActive = rightRotationActive = false;
        if (!ik) return;
        ik.SetExternalHandRotation(true,false);ik.SetExternalHandRotation(false,false);
        if (LeftTarget && ik.leftHandTarget == LeftTarget) ik.SetHandTarget(true, LeftTarget, false);
        if (RightTarget && ik.rightHandTarget == RightTarget) ik.SetHandTarget(false, RightTarget, false);
    }
    private void OnDestroy()
    {
        if (LeftTarget) Destroy(LeftTarget.gameObject);
        if (RightTarget) Destroy(RightTarget.gameObject);
    }
}
