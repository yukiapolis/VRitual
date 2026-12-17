using UnityEngine;

/// <summary>
/// 通用人形角色IK控制器（开关都带平滑过渡）
/// 挂载到带有Animator组件的Humanoid类型角色上使用
/// </summary>
[RequireComponent(typeof(Animator))]
public class UniversalIKController : MonoBehaviour
{
    [Header("IK全局设置")]
    public bool enableIK = true;
    [Tooltip("IK平滑过渡时长（秒）")]
    public float ikSmoothDuration = 0.25f;

    [Header("头部IK")]
    public bool enableHeadIK = false;
    public Transform headTarget;
    [Range(0, 1)] public float headWeight = 0.75f;
    [Range(0, 1)] public float lookAtBodyWeight = 0.1f;
    [Range(0, 1)] public float lookAtHeadWeight = 0.65f;
    [Range(0, 1)] public float lookAtEyesWeight = 0.2f;
    [Range(0, 1)] public float lookAtClampWeight = 0.5f;

    [Header("左手IK")]
    public bool enableLeftHandIK = false;
    public Transform leftHandTarget;
    [Range(0, 1)] public float leftHandPositionWeight = 1f;
    [Range(0, 1)] public float leftHandRotationWeight = 1f;

    [Header("右手IK")]
    public bool enableRightHandIK = false;
    public Transform rightHandTarget;
    [Range(0, 1)] public float rightHandPositionWeight = 1f;
    [Range(0, 1)] public float rightHandRotationWeight = 1f;

    [Header("左脚IK")]
    public bool enableLeftFootIK = false;
    public Transform leftFootTarget;
    [Range(0, 1)] public float leftFootPositionWeight = 1f;
    [Range(0, 1)] public float leftFootRotationWeight = 1f;

    [Header("右脚IK")]
    public bool enableRightFootIK = false;
    public Transform rightFootTarget;
    [Range(0, 1)] public float rightFootPositionWeight = 1f;
    [Range(0, 1)] public float rightFootRotationWeight = 1f;

    // 内部当前权重（用来做平滑）
    private float _currHeadWeight;
    private float _currLookAtBodyWeight;
    private float _currLookAtHeadWeight;
    private float _currLookAtEyesWeight;
    private float _currLookAtClampWeight;

    private float _currLeftHandPosWeight, _currLeftHandRotWeight;
    private float _currRightHandPosWeight, _currRightHandRotWeight;

    private float _currLeftFootPosWeight, _currLeftFootRotWeight;
    private float _currRightFootPosWeight, _currRightFootRotWeight;

    // 目标位置缓存（平滑移动）
    private Vector3 _leftHandIKPos, _rightHandIKPos;
    private Quaternion _leftHandIKRot, _rightHandIKRot;
    Transform rightHandPositionFrame;
    Vector3 rightHandFramePosition;

    private Vector3 _leftFootIKPos, _rightFootIKPos;
    private Quaternion _leftFootIKRot, _rightFootIKRot;

    private Animator _animator;
    private bool _leftHandIKWasEnabled;
    private bool _rightHandIKWasEnabled;
    private bool _headIKWasEnabled;
    private bool _leftFootIKWasEnabled;
    private bool _rightFootIKWasEnabled;

    // IK旋转偏移（用于手掌朝上等特殊姿态）
    private Quaternion _leftHandRotationOffset = Quaternion.identity;
    private Quaternion _rightHandRotationOffset = Quaternion.identity;

    private void Awake()
    {
        _animator = GetComponent<Animator>();
        if (_animator.avatar == null || !_animator.avatar.isHuman)
        {
            Debug.LogError("角色不是Humanoid，IK无法工作", this);
            enableIK = false;
        }

        // 保存默认平滑过渡时长
        defaultSmoothDuration = ikSmoothDuration;

        // 初始化IK位置为当前骨骼位置，避免首次启用时瞬移
        InitializeIKPositions();
    }

    private void InitializeIKPositions()
    {
        if (_animator == null) return;

        // 获取手部骨骼位置作为初始IK位置
        Transform leftHandBone = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
        Transform rightHandBone = _animator.GetBoneTransform(HumanBodyBones.RightHand);
        Transform leftFootBone = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        Transform rightFootBone = _animator.GetBoneTransform(HumanBodyBones.RightFoot);

        if (leftHandBone != null)
        {
            _leftHandIKPos = leftHandBone.position;
            _leftHandIKRot = leftHandBone.rotation;
        }
        if (rightHandBone != null)
        {
            _rightHandIKPos = rightHandBone.position;
            _rightHandIKRot = rightHandBone.rotation;
        }
        if (leftFootBone != null)
        {
            _leftFootIKPos = leftFootBone.position;
            _leftFootIKRot = leftFootBone.rotation;
        }
        if (rightFootBone != null)
        {
            _rightFootIKPos = rightFootBone.position;
            _rightFootIKRot = rightFootBone.rotation;
        }
    }

    public int PoseVersion {get;private set;}
    bool externalLeftRotation,externalRightRotation;
    public void SetExternalHandRotation(bool left,bool external)
    {
        if(left){externalLeftRotation=external;if(external)_currLeftHandRotWeight=0;}
        else{externalRightRotation=external;if(external)_currRightHandRotWeight=0;}
    }
    // Optional, interaction-owned bend hints. No influence without an active hand target.
    public Transform leftElbowHint, rightElbowHint;
    Vector3 leftElbowPosition, rightElbowPosition;
    float leftElbowWeight, rightElbowWeight;
    public void SetHandElbowHint(bool left,Transform target){if(left)leftElbowHint=target;else rightElbowHint=target;}
    internal void SetRightHandPositionFrame(Transform frame)
    {
        if (rightHandPositionFrame == frame) return;
        rightHandPositionFrame = frame;
        if (frame) rightHandFramePosition = frame.InverseTransformPoint(_rightHandIKPos);
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (!enableIK || _animator == null) return;
        PoseVersion++;
        float dt = Time.deltaTime;
        float smooth = ikSmoothDuration <= 0 ? 1000 : dt / ikSmoothDuration;

        //==================== 头部 ====================
        float headTargetW = enableHeadIK && headTarget ? headWeight : 0f;
        _currHeadWeight = Mathf.Lerp(_currHeadWeight, headTargetW, smooth);
        _currLookAtBodyWeight = Mathf.Lerp(_currLookAtBodyWeight, enableHeadIK && headTarget ? lookAtBodyWeight : 0f, smooth);
        _currLookAtHeadWeight = Mathf.Lerp(_currLookAtHeadWeight, enableHeadIK && headTarget ? lookAtHeadWeight : 0f, smooth);
        _currLookAtEyesWeight = Mathf.Lerp(_currLookAtEyesWeight, enableHeadIK && headTarget ? lookAtEyesWeight : 0f, smooth);
        _currLookAtClampWeight = Mathf.Lerp(_currLookAtClampWeight, enableHeadIK && headTarget ? lookAtClampWeight : 1f, smooth);

        if (_currHeadWeight > 0.001f && headTarget)
        {
            _animator.SetLookAtWeight(
                _currHeadWeight,
                _currLookAtBodyWeight,
                _currLookAtHeadWeight,
                _currLookAtEyesWeight,
                _currLookAtClampWeight);
            _animator.SetLookAtPosition(headTarget.position);
        }
        else
        {
            _animator.SetLookAtWeight(0f, 0f, 0f, 0f, 1f);
        }

        //==================== 左手 ====================
        UpdateLimbIK(
            AvatarIKGoal.LeftHand,
            enableLeftHandIK && leftHandTarget,
            leftHandTarget,
            leftHandPositionWeight,
            externalLeftRotation?0:leftHandRotationWeight,
            ref _currLeftHandPosWeight, ref _currLeftHandRotWeight,
            ref _leftHandIKPos, ref _leftHandIKRot,
            smooth,
            _leftHandRotationOffset
        );

        // A held prop can follow the host while the wrist eases in host-local space.
        if (rightHandPositionFrame)
            _rightHandIKPos = rightHandPositionFrame.TransformPoint(rightHandFramePosition);

        //==================== 右手 ====================
        UpdateLimbIK(
            AvatarIKGoal.RightHand,
            enableRightHandIK && rightHandTarget,
            rightHandTarget,
            rightHandPositionWeight,
            externalRightRotation?0:rightHandRotationWeight,
            ref _currRightHandPosWeight, ref _currRightHandRotWeight,
            ref _rightHandIKPos, ref _rightHandIKRot,
            smooth,
            _rightHandRotationOffset
        );
        if (rightHandPositionFrame)
            rightHandFramePosition = rightHandPositionFrame.InverseTransformPoint(_rightHandIKPos);

        UpdateElbowHint(AvatarIKHint.LeftElbow, enableLeftHandIK && leftHandTarget ? leftElbowHint : null,
            ref leftElbowPosition, ref leftElbowWeight, smooth);
        UpdateElbowHint(AvatarIKHint.RightElbow, enableRightHandIK && rightHandTarget ? rightElbowHint : null,
            ref rightElbowPosition, ref rightElbowWeight, smooth);

        //==================== 左脚 ====================
        UpdateLimbIK(
            AvatarIKGoal.LeftFoot,
            enableLeftFootIK && leftFootTarget,
            leftFootTarget,
            leftFootPositionWeight,
            leftFootRotationWeight,
            ref _currLeftFootPosWeight, ref _currLeftFootRotWeight,
            ref _leftFootIKPos, ref _leftFootIKRot,
            smooth,
            Quaternion.identity
        );

        //==================== 右脚 ====================
        UpdateLimbIK(
            AvatarIKGoal.RightFoot,
            enableRightFootIK && rightFootTarget,
            rightFootTarget,
            rightFootPositionWeight,
            rightFootRotationWeight,
            ref _currRightFootPosWeight, ref _currRightFootRotWeight,
            ref _rightFootIKPos, ref _rightFootIKRot,
            smooth,
            Quaternion.identity
        );
    }

    void UpdateElbowHint(AvatarIKHint hint, Transform target, ref Vector3 position, ref float weight, float smooth)
    {
        if (target) position = target.position;
        weight = Mathf.Lerp(weight, target ? 1f : 0f, smooth);
        if (weight > .001f) _animator.SetIKHintPosition(hint, position);
        _animator.SetIKHintPositionWeight(hint, weight);
    }

    private void UpdateLimbIK(
        AvatarIKGoal goal,
        bool isEnabled,
        Transform target,
        float targetPosW,
        float targetRotW,
        ref float currPosW, ref float currRotW,
        ref Vector3 ikPos, ref Quaternion ikRot,
        float smooth,
        Quaternion rotationOffset
    )
    {
        float wantPosW = isEnabled ? targetPosW : 0f;
        float wantRotW = isEnabled ? targetRotW : 0f;

        currPosW = Mathf.Lerp(currPosW, wantPosW, smooth);
        currRotW = Mathf.Lerp(currRotW, wantRotW, smooth);

        if (currPosW > 0.001f || currRotW > 0.001f)
        {
            if (isEnabled && target)
            {
                ikPos = Vector3.Lerp(ikPos, target.position, smooth);
                ikRot = Quaternion.Slerp(ikRot, target.rotation * rotationOffset, smooth);
            }

            // Hold the last solved target while its weight fades out on release.
            _animator.SetIKPosition(goal, ikPos);
            _animator.SetIKRotation(goal, ikRot);
        }

        _animator.SetIKPositionWeight(goal, currPosW);
        _animator.SetIKRotationWeight(goal, currRotW);
    }

    // ================== 外部调用 API ==================
    public void SetHandTarget(bool isLeft, Transform target, bool enable = true)
    {
        if (isLeft)
        {
            // 启用IK时，初始化位置到当前手部骨骼位置，确保平滑过渡
            if (enable && !enableLeftHandIK && _animator != null)
            {
                Transform handBone = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
                if (handBone != null)
                {
                    _leftHandIKPos = handBone.position;
                    _leftHandIKRot = handBone.rotation;
                }
            }
            enableLeftHandIK = enable;
            leftHandTarget = target;
        }
        else
        {
            // 启用IK时，初始化位置到当前手部骨骼位置，确保平滑过渡
            if (enable && !enableRightHandIK && _animator != null)
            {
                Transform handBone = _animator.GetBoneTransform(HumanBodyBones.RightHand);
                if (handBone != null)
                {
                    _rightHandIKPos = handBone.position;
                    _rightHandIKRot = handBone.rotation;
                }
            }
            enableRightHandIK = enable;
            rightHandTarget = target;
        }
    }

    /// <summary>
    /// 设置手部IK目标，同时控制旋转权重（避免手腕反转）
    /// </summary>
    public void SetHandTarget(bool isLeft, Transform target, bool enable, float rotationWeight)
    {
        if (isLeft)
        {
            // 启用IK时，初始化位置到当前手部骨骼位置，确保平滑过渡
            if (enable && !enableLeftHandIK && _animator != null)
            {
                Transform handBone = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
                if (handBone != null)
                {
                    _leftHandIKPos = handBone.position;
                    _leftHandIKRot = handBone.rotation;
                }
            }
            enableLeftHandIK = enable;
            leftHandTarget = target;
            leftHandRotationWeight = rotationWeight;
        }
        else
        {
            // 启用IK时，初始化位置到当前手部骨骼位置，确保平滑过渡
            if (enable && !enableRightHandIK && _animator != null)
            {
                Transform handBone = _animator.GetBoneTransform(HumanBodyBones.RightHand);
                if (handBone != null)
                {
                    _rightHandIKPos = handBone.position;
                    _rightHandIKRot = handBone.rotation;
                }
            }
            enableRightHandIK = enable;
            rightHandTarget = target;
            rightHandRotationWeight = rotationWeight;
        }
    }

    public void SetHeadTarget(Transform target, bool enable = true)
    {
        enableHeadIK = enable;
        headTarget = target;
    }

    /// <summary>
    /// 设置手部IK目标，并应用旋转偏移（如手掌朝上）
    /// </summary>
    /// <param name="isLeft">是否左手</param>
    /// <param name="target">IK目标Transform</param>
    /// <param name="enable">是否启用</param>
    /// <param name="rotationOffset">额外的旋转偏移（欧拉角度）</param>
    public void SetHandTargetWithRotationOffset(bool isLeft, Transform target, bool enable, Vector3 rotationOffset)
    {
        if (isLeft)
        {
            // 启用IK时，初始化位置到当前手部骨骼位置，确保平滑过渡
            if (enable && !enableLeftHandIK && _animator != null)
            {
                Transform handBone = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
                if (handBone != null)
                {
                    _leftHandIKPos = handBone.position;
                    _leftHandIKRot = handBone.rotation;
                }
            }
            enableLeftHandIK = enable;
            leftHandTarget = target;
            leftHandRotationWeight = enable ? 1f : 0f;
            _leftHandRotationOffset = enable ? Quaternion.Euler(rotationOffset) : Quaternion.identity;
        }
        else
        {
            // 启用IK时，初始化位置到当前手部骨骼位置，确保平滑过渡
            if (enable && !enableRightHandIK && _animator != null)
            {
                Transform handBone = _animator.GetBoneTransform(HumanBodyBones.RightHand);
                if (handBone != null)
                {
                    _rightHandIKPos = handBone.position;
                    _rightHandIKRot = handBone.rotation;
                }
            }
            enableRightHandIK = enable;
            rightHandTarget = target;
            rightHandRotationWeight = enable ? 1f : 0f;
            _rightHandRotationOffset = enable ? Quaternion.Euler(rotationOffset) : Quaternion.identity;
        }
    }

    public void SetFootTarget(bool isLeft, Transform target, bool enable = true)
    {
        if (isLeft)
        {
            enableLeftFootIK = enable;
            leftFootTarget = target;
        }
        else
        {
            enableRightFootIK = enable;
            rightFootTarget = target;
        }
    }

    public void DisableAllIK()
    {
        enableHeadIK = false;
        enableLeftHandIK = false;
        enableRightHandIK = false;
        enableLeftFootIK = false;
        enableRightFootIK = false;
    }

    /// <summary>
    /// 临时设置IK平滑过渡时长（用于拿东西等需要快速响应的场景）
    /// </summary>
    public void SetSmoothDuration(float duration)
    {
        ikSmoothDuration = duration;
    }

    /// <summary>
    /// 恢复默认IK平滑过渡时长
    /// </summary>
    public void RestoreSmoothDuration()
    {
        ikSmoothDuration = defaultSmoothDuration;
    }

    // 保存默认平滑过渡时长
    private float defaultSmoothDuration = 0.25f;
}