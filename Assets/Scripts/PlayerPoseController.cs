using System;
using UnityEngine;
using DG.Tweening;

public class PlayerPoseController : MonoBehaviour
{
    public enum PlayerPose
    {
        Stand,
        Sit,
        Crouch
    }

    [Header("角色根节点")]
    [SerializeField] private Transform playerRoot;

    [Header("玩家动画")]
    [SerializeField] private Animator playerAnimator;
    [SerializeField] private Transform trackedHead;

    [Header("姿态点位")]
    [SerializeField] private Transform standAnchor;
    [SerializeField] private Transform sitAnchor;
    [SerializeField] private Transform crouchAnchor;

    [Header("移动参数")]
    [SerializeField] private float alignDuration = 0.5f;
    [SerializeField] private Ease alignEase = Ease.OutCubic;
    [SerializeField] private bool alignXZOnly = true;
    [SerializeField] private bool keepCurrentYWhenAligning = true;
    [SerializeField] private bool alignYawToAnchor = false;
    [SerializeField] private bool snapToAnchorInstantly = false;

    [Header("Animator参数名")]
    [SerializeField] private string walkBoolName = "Walk";
    [SerializeField] private string sitBoolName = "Sit";
    [SerializeField] private string crouchBoolName = "DunXia";
    [SerializeField] private string standTriggerName = "TaiShou";

    [Header("额外的Animator（同步控制，如女性玩家模型）")]
    [Tooltip("需要同步控制的额外Animator列表")]
    public Animator[] additionalAnimators;

    private XRSeatAlignmentDebugger alignmentDebugger;
    private Tween moveTween;
    private Tween rotateTween;
    private bool isAligning;
    private PlayerPose currentPose = PlayerPose.Stand;

    public bool IsAligning => isAligning;
    public PlayerPose CurrentPose => currentPose;

    private void Awake()
    {
        if (playerRoot == null)
        {
            playerRoot = transform;
        }

        if (playerAnimator == null)
        {
            playerAnimator = GetComponentInChildren<Animator>();
        }

        if (trackedHead == null && Camera.main != null)
        {
            trackedHead = Camera.main.transform;
        }

        alignmentDebugger = FindObjectOfType<XRSeatAlignmentDebugger>();
    }

    public void Configure(Transform root, Animator animator, Transform head, Transform stand, Transform sit, Transform crouch)
    {
        playerRoot = root != null ? root : transform;
        playerAnimator = animator != null ? animator : playerAnimator;
        trackedHead = head != null ? head : trackedHead;
        standAnchor = stand;
        sitAnchor = sit;
        crouchAnchor = crouch;

        if (trackedHead == null && Camera.main != null)
        {
            trackedHead = Camera.main.transform;
        }
    }

    public void MoveToPose(string command, Action onComplete = null)
    {
        switch (command.ToLower())
        {
            case "stand":
            case "zl":
                MoveToPose(PlayerPose.Stand, standAnchor, onComplete);
                break;
            case "sit":
            case "zx":
                MoveToPose(PlayerPose.Sit, sitAnchor, onComplete);
                break;
            case "crouch":
            case "dx":
                MoveToPose(PlayerPose.Crouch, crouchAnchor, onComplete);
                break;
            default:
                Debug.LogWarning($"未知玩家姿态命令: {command}");
                onComplete?.Invoke();
                break;
        }
    }

    public void MoveToPose(PlayerPose pose, Transform anchor = null, Action onComplete = null)
    {
        Transform targetAnchor = anchor != null ? anchor : GetAnchorForPose(pose);
        Debug.Log($"PlayerPoseController.MoveToPose: pose={pose}, targetAnchor={(targetAnchor != null ? targetAnchor.name : "null")}, targetAnchorPos={(targetAnchor != null ? targetAnchor.position.ToString() : "null")}");

        if (targetAnchor == null)
        {
            ApplyPose(pose);
            onComplete?.Invoke();
            return;
        }

        AlignToAnchor(targetAnchor, () =>
        {
            ApplyPose(pose);
            onComplete?.Invoke();
        });
    }

    public void AlignHeightToAnchor(Transform anchor)
    {
        // 完全禁用位置对齐，保持玩家原始位置
        // if (playerRoot == null || anchor == null)
        // {
        //     return;
        // }

        // Vector3 position = playerRoot.position;
        // position.y = anchor.position.y;
        // playerRoot.position = position;
    }

    public void ApplyPose(PlayerPose pose)
    {
        currentPose = pose;
        Debug.Log($"PlayerPoseController.ApplyPose: pose={pose}, animator={(playerAnimator != null ? playerAnimator.name : "null")}, controller={(playerAnimator != null && playerAnimator.runtimeAnimatorController != null ? playerAnimator.runtimeAnimatorController.name : "null")}, avatar={(playerAnimator != null && playerAnimator.avatar != null ? playerAnimator.avatar.name : "null")}");

        if (playerAnimator == null)
        {
            Debug.LogWarning("PlayerPoseController.ApplyPose: playerAnimator 为 null，无法设置动画参数。");
        }
        else
        {
            SetAnimatorBool(playerAnimator, walkBoolName, false);
            ApplyPoseToAnimator(playerAnimator, pose);
        }

        // 同步控制额外的Animator
        if (additionalAnimators != null)
        {
            foreach (var anim in additionalAnimators)
            {
                if (anim != null)
                {
                    SetAnimatorBool(anim, walkBoolName, false);
                    ApplyPoseToAnimator(anim, pose);
                }
            }
        }
    }

    private void ApplyPoseToAnimator(Animator anim, PlayerPose pose)
    {
        // This shared controller uses a Bool named TaiShou and a separate floor-seat Bool.
        // Clear stale floor-seat and invitation states before selecting a body pose.
        foreach(var parameter in anim.parameters)
        {
            if(parameter.type==AnimatorControllerParameterType.Bool&&parameter.name=="SitDown")anim.SetBool(parameter.name,false);
            if(parameter.name==standTriggerName){if(parameter.type==AnimatorControllerParameterType.Bool)anim.SetBool(parameter.name,false);else if(parameter.type==AnimatorControllerParameterType.Trigger)anim.ResetTrigger(parameter.name);}
        }
        switch (pose)
        {
            case PlayerPose.Stand:
                Debug.Log($"PlayerPoseController.ApplyPose -> Stand: {sitBoolName}=false, {crouchBoolName}=false, trigger={standTriggerName}");
                SetAnimatorBool(anim, sitBoolName, false);
                SetAnimatorBool(anim, crouchBoolName, false);
                // Standing is reached by clearing the seated pose, not by an arm-raise trigger.
                break;
            case PlayerPose.Sit:
                Debug.Log($"PlayerPoseController.ApplyPose -> Sit: {crouchBoolName}=false, {sitBoolName}=true");
                SetAnimatorBool(anim, crouchBoolName, false);
                SetAnimatorBool(anim, sitBoolName, true);
                break;
            case PlayerPose.Crouch:
                Debug.Log($"PlayerPoseController.ApplyPose -> Crouch: {sitBoolName}=false, {crouchBoolName}=true");
                SetAnimatorBool(anim, sitBoolName, false);
                SetAnimatorBool(anim, crouchBoolName, true);
                break;
        }
    }

    public void AlignToAnchor(Transform anchor, Action onComplete = null)
    {
        // 完全禁用位置对齐，保持玩家原始位置
        // 只执行动画姿态切换，不移动 XR Rig
        onComplete?.Invoke();
        return;

        // === 以下代码已禁用 ===
        // if (playerRoot == null || anchor == null)
        // {
        //     onComplete?.Invoke();
        //     return;
        // }

        // moveTween?.Kill();
        // rotateTween?.Kill();

        // alignmentDebugger ??= FindObjectOfType<XRSeatAlignmentDebugger>();
        // alignmentDebugger?.LogState("Before AlignToAnchor", playerRoot, anchor);

        // PlayerLocomotionLock locomotionLock = GetComponent<PlayerLocomotionLock>();
        // locomotionLock?.SuspendPositionLock(true);

        // isAligning = true;

        // Vector3 targetPosition = anchor.position;
        // if (trackedHead != null)
        // {
        //     Vector3 headOffsetWorld = trackedHead.position - playerRoot.position;
        //     targetPosition = anchor.position - headOffsetWorld;
        // }

        // if (alignXZOnly)
        // {
        //     targetPosition.x = targetPosition.x;
        //     targetPosition.z = targetPosition.z;
        //     targetPosition.y = keepCurrentYWhenAligning ? playerRoot.position.y : targetPosition.y;
        // }

        // bool shouldRotate = alignYawToAnchor;
        // Vector3 targetEuler = playerRoot.eulerAngles;
        // if (shouldRotate)
        // {
        //     targetEuler.y = anchor.eulerAngles.y;
        // }

        // if (snapToAnchorInstantly)
        // {
        //     playerRoot.position = targetPosition;
        //     if (shouldRotate)
        //     {
        //         playerRoot.eulerAngles = targetEuler;
        //     }

        //     locomotionLock?.SuspendPositionLock(false);
        //     alignmentDebugger?.LogState("After AlignToAnchor Snap", playerRoot, anchor);
        //     isAligning = false;
        //     onComplete?.Invoke();
        //     return;
        // }

        // moveTween = playerRoot.DOMove(targetPosition, alignDuration).SetEase(alignEase);

        // if (shouldRotate)
        // {
        //     rotateTween = playerRoot.DORotate(targetEuler, alignDuration, RotateMode.Fast).SetEase(alignEase).OnComplete(() =>
        //     {
        //         playerRoot.position = targetPosition;
        //         playerRoot.eulerAngles = targetEuler;
        //         locomotionLock?.SuspendPositionLock(false);
        //         alignmentDebugger?.LogState("After AlignToAnchor RotateTween", playerRoot, anchor);
        //         isAligning = false;
        //         onComplete?.Invoke();
        //     });
        // }
        // else
        // {
        //     moveTween.OnComplete(() =>
        //     {
        //         playerRoot.position = targetPosition;
        //         locomotionLock?.SuspendPositionLock(false);
        //         alignmentDebugger?.LogState("After AlignToAnchor MoveTween", playerRoot, anchor);
        //         isAligning = false;
        //         onComplete?.Invoke();
        //     });
        // }
    }

    private Transform GetAnchorForPose(PlayerPose pose)
    {
        switch (pose)
        {
            case PlayerPose.Sit:
                return sitAnchor;
            case PlayerPose.Crouch:
                return crouchAnchor;
            default:
                return standAnchor;
        }
    }

    private void SetAnimatorBool(string paramName, bool value)
    {
        SetAnimatorBool(playerAnimator, paramName, value);
    }

    private void SetAnimatorBool(Animator anim, string paramName, bool value)
    {
        if (anim == null || string.IsNullOrWhiteSpace(paramName))
        {
            Debug.LogWarning($"PlayerPoseController.SetAnimatorBool: animator或参数名无效。animator={(anim != null ? anim.name : "null")}, param={paramName}");
            return;
        }

        foreach (var param in anim.parameters)
        {
            if (param.type == AnimatorControllerParameterType.Bool && param.name == paramName)
            {
                AnimatorStateInfo beforeState = anim.GetCurrentAnimatorStateInfo(0);
                bool wasInTransition = anim.IsInTransition(0);
                Debug.Log($"PlayerPoseController.SetAnimatorBool BEFORE: animator={anim.name}, param={paramName}, value={value}, stateHash={beforeState.fullPathHash}, normalizedTime={beforeState.normalizedTime}, inTransition={wasInTransition}");
                anim.SetBool(paramName, value);
                AnimatorStateInfo afterState = anim.GetCurrentAnimatorStateInfo(0);
                bool isInTransition = anim.IsInTransition(0);
                Debug.Log($"PlayerPoseController.SetAnimatorBool AFTER: animator={anim.name}, param={paramName}, value={value}, stateHash={afterState.fullPathHash}, normalizedTime={afterState.normalizedTime}, inTransition={isInTransition}");
                return;
            }
        }

        Debug.LogWarning($"PlayerPoseController.SetAnimatorBool: Animator {anim.name} 中未找到 Bool 参数 {paramName}。现有参数: {string.Join(", ", Array.ConvertAll(anim.parameters, p => p.name + ":" + p.type))}");
    }

    private void SetAnimatorTrigger(string paramName)
    {
        SetAnimatorTrigger(playerAnimator, paramName);
    }

    private void SetAnimatorTrigger(Animator anim, string paramName)
    {
        if (anim == null || string.IsNullOrWhiteSpace(paramName))
        {
            Debug.LogWarning($"PlayerPoseController.SetAnimatorTrigger: animator或参数名无效。animator={(anim != null ? anim.name : "null")}, param={paramName}");
            return;
        }

        foreach (var param in anim.parameters)
        {
            if (param.type == AnimatorControllerParameterType.Trigger && param.name == paramName)
            {
                AnimatorStateInfo beforeState = anim.GetCurrentAnimatorStateInfo(0);
                bool wasInTransition = anim.IsInTransition(0);
                Debug.Log($"PlayerPoseController.SetAnimatorTrigger BEFORE: animator={anim.name}, param={paramName}, stateHash={beforeState.fullPathHash}, normalizedTime={beforeState.normalizedTime}, inTransition={wasInTransition}");
                anim.SetTrigger(paramName);
                AnimatorStateInfo afterState = anim.GetCurrentAnimatorStateInfo(0);
                bool isInTransition = anim.IsInTransition(0);
                Debug.Log($"PlayerPoseController.SetAnimatorTrigger AFTER: animator={anim.name}, param={paramName}, stateHash={afterState.fullPathHash}, normalizedTime={afterState.normalizedTime}, inTransition={isInTransition}");
                return;
            }
        }

        Debug.LogWarning($"PlayerPoseController.SetAnimatorTrigger: Animator {anim.name} 中未找到 Trigger 参数 {paramName}");
    }
}
