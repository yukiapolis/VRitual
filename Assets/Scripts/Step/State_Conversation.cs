using System.Collections.Generic;
using UnityEngine;

public class State_Conversation : StepBase
{
    [Header("主持人")]
    public NPCNavController NPC_Male;
    public NPCNavController NPC_Woman;

    [Header("头部LookAt / IK")]
    public UniversalIKController MaleHeadIK;
    public UniversalIKController FemaleHeadIK;
    public bool enableContinuousHeadLookAt = true;
    public Vector3 headLookOffset = new Vector3(0f, 0.05f, 0f);

    [Header("身体转向速度")]
    [Tooltip("NPC转向玩家的速度（度/秒）")]
    public float bodyTurnSpeed = 90f;
    [Tooltip("判定转向完成的角度阈值")]
    public float turnCompleteThreshold = 2f;

    [Header("非当前主持人中立姿态")]
    public bool useNeutralPoseForInactiveHost = true;
    public bool inactiveHostSlightBow = true;
    [Range(0f, 25f)] public float inactiveHostDownAngle = 8f;
    [Range(0f, 20f)] public float inactiveHostTurnSpeed = 5f;
    public Transform MaleNeutralForward;
    public Transform FemaleNeutralForward;

    [Header("注视目标")]
    public List<Transform> MaleLookTargets = new List<Transform>();
    public List<Transform> FemaleLookTargets = new List<Transform>();

    [Header("玩家视角")]
    public Transform PlayerView;

    [Header("参数")]
    public float maxLookAngle = 12f;
    public float requiredLookDurationPerTarget = 3f;
    public bool resetProgressOnLookAway = true;
    public bool showDebugLog = true;
    public float debugLogInterval = 0.25f;

    [Header("视线提醒")]
    public AudioClip reminderClip;
    public float reminderCooldown = 1.5f;
    public bool useTipAudioSource = true;

    [Header("Scene 可视化")]
    public bool showGizmos = true;
    public float gizmoRayLength = 1.5f;
    public Color gizmoViewRayColor = Color.cyan;
    public Color gizmoTargetLineColor = Color.yellow;
    public Color gizmoActiveTargetColor = Color.green;
    public Color gizmoInactiveTargetColor = Color.gray;
    public Color gizmoAngleLimitColor = Color.red;
    public float gizmoTargetSphereRadius = 0.05f;

    private readonly List<Transform> activeTargets = new List<Transform>();
    private int currentTargetIndex;
    private float currentLookTimer;
    private bool isRunning;
    private float debugLogTimer;
    private float reminderTimer;
    private GameObject maleRuntimeLookTarget;
    private GameObject femaleRuntimeLookTarget;
    private Quaternion maleNeutralRotation;
    private Quaternion femaleNeutralRotation;
    private bool neutralRotationInitialized;

    // 平滑转向相关
    private bool isTurningTowardPlayer;
    private bool activeHostTurnComplete;
    private bool inactiveHostPoseComplete;
    private Quaternion activeHostTargetRotation;
    private Quaternion inactiveHostTargetRotation;
    private NPCNavController activeHost;
    private NPCNavController inactiveHost;

    public override void OnStart()
    {
        Debug.Log("【State_Conversation】OnStart开始");
        EnsureRuntimeLookTargets();
        currentTargetIndex = 0;
        currentLookTimer = 0f;
        debugLogTimer = 0f;
        reminderTimer = reminderCooldown;
        isRunning = false; // 先不开始注视检测，等转向完成

        // 初始化转向状态
        isTurningTowardPlayer = true;
        activeHostTurnComplete = true; // 先标记完成，在SetStep中重新初始化
        inactiveHostPoseComplete = true;

        base.OnStart();
    }

    protected override void SetStep()
    {
        base.SetStep();
        Debug.Log($"【State_Conversation】SetStep执行，StepIndex={StepIndex}");

        if (StepIndex != 0)
        {
            Debug.Log($"【State_Conversation】StepIndex={StepIndex}，不是0，跳过");
            return;
        }

        Debug.Log("【State_Conversation-Case0】开始交谈注视流程");

        // 初始化转向状态（在SetStep中初始化，因为OnStart时StepIndex=-1）
        isTurningTowardPlayer = true;
        activeHostTurnComplete = false;
        inactiveHostPoseComplete = false;

        // 根据玩家性别确定活跃/非活跃主持人
        bool isMalePlayer = PublicAtribuite.Instance != null && PublicAtribuite.Instance.CurrentGender == Gender.Male;
        activeHost = isMalePlayer ? NPC_Male : NPC_Woman;
        inactiveHost = isMalePlayer ? NPC_Woman : NPC_Male;
        Debug.Log($"【State_Conversation】活跃主持人={activeHost?.name ?? "null"}, 非活跃主持人={inactiveHost?.name ?? "null"}");

        ResolvePlayerView();
        ResolveActiveTargets();
        CacheNeutralRotations();

        // 计算目标旋转角度（朝向玩家）
        CalculateTargetRotations();

        Debug.Log($"【State_Conversation-Case0】玩家性别: {(isMalePlayer ? "男性" : "女性")}");
        Debug.Log($"【State_Conversation-Case0】PlayerView={PlayerView?.name ?? "null"}");
        Debug.Log($"【State_Conversation-Case0】注视目标数量={activeTargets.Count}");
        for (int i = 0; i < activeTargets.Count; i++)
        {
            Debug.Log($"【State_Conversation-Case0】目标[{i}]={activeTargets[i]?.name ?? "null"}");
        }

        if (activeTargets.Count == 0 || PlayerView == null)
        {
            Debug.LogWarning("【State_Conversation-Case0】缺少注视目标或玩家视角，直接进入下一步");
            isRunning = false;
            OnEnd();
            return;
        }

        Debug.Log($"【State_Conversation-Case0】开始平滑转向玩家，转向速度={bodyTurnSpeed}度/秒");
        Debug.Log($"【State_Conversation-Case0】当前主持人头部IK: 男性={MaleHeadIK?.name ?? "null"}, 女性={FemaleHeadIK?.name ?? "null"}");
        Debug.Log($"【State_Conversation-Case0】需要注视时长: {requiredLookDurationPerTarget}秒，最大角度: {maxLookAngle}°");
    }

    private void CalculateTargetRotations()
    {
        if (PlayerView == null)
        {
            ResolvePlayerView();
        }

        if (PlayerView == null)
        {
            Debug.LogWarning("【State_Conversation】PlayerView为null，无法计算目标旋转");
            return;
        }

        // 活跃主持人转向玩家
        activeHostTargetRotation = CalculateTargetRotation(activeHost);

        // 非活跃主持人保持中立姿态（使用缓存的中立旋转）
        inactiveHostTargetRotation = PublicAtribuite.Instance.CurrentGender == Gender.Male ? femaleNeutralRotation : maleNeutralRotation;
        if (inactiveHostSlightBow && useNeutralPoseForInactiveHost)
        {
            inactiveHostTargetRotation *= Quaternion.Euler(inactiveHostDownAngle, 0f, 0f);
        }

        Debug.Log($"【State_Conversation】活跃主持人目标旋转={activeHostTargetRotation.eulerAngles.y}°");
        Debug.Log($"【State_Conversation】非活跃主持人目标旋转（中立姿态）={inactiveHostTargetRotation.eulerAngles.y}°");
    }

    private Quaternion CalculateTargetRotation(NPCNavController host)
    {
        if (host == null || PlayerView == null)
        {
            return Quaternion.identity;
        }

        Vector3 lookDirection = PlayerView.position - host.transform.position;
        lookDirection.y = 0f;

        if (lookDirection.sqrMagnitude <= 0.0001f)
        {
            return host.transform.rotation;
        }

        return Quaternion.LookRotation(lookDirection.normalized, Vector3.up);
    }

    private void LateUpdate()
    {
        bool isMalePlayer = PublicAtribuite.Instance != null && PublicAtribuite.Instance.CurrentGender == Gender.Male;

        if (!enableContinuousHeadLookAt)
        {
            DisableHeadIK();
            return;
        }

        // 只有在转向完成后才启用头部IK追踪
        if (!isTurningTowardPlayer)
        {
            ResolvePlayerView();

            // 活跃主持人头部IK追踪玩家
            UniversalIKController activeIK = isMalePlayer ? MaleHeadIK : FemaleHeadIK;
            GameObject activeTarget = isMalePlayer ? maleRuntimeLookTarget : femaleRuntimeLookTarget;
            UpdateHostHeadLookAt(activeIK, activeTarget, true);

            // 非活跃主持人头部IK关闭（保持中立姿态）
            UniversalIKController inactiveIK = isMalePlayer ? FemaleHeadIK : MaleHeadIK;
            UpdateHostHeadLookAt(inactiveIK, null, false);
        }
    }

    private void Update()
    {
        // 处理平滑转向
        if (isTurningTowardPlayer && StepIndex == 0)
        {
            Debug.Log($"【State_Conversation-Update】正在转向，isTurningTowardPlayer={isTurningTowardPlayer}, StepIndex={StepIndex}, activeHostTurnComplete={activeHostTurnComplete}, inactiveHostPoseComplete={inactiveHostPoseComplete}");
            UpdateSmoothTurn();
            return; // 转向期间不进行注视检测
        }

        if (!isRunning || StepIndex != 0 || PlayerView == null || currentTargetIndex >= activeTargets.Count)
        {
            return;
        }

        Transform currentLookTarget = activeTargets[currentTargetIndex];
        if (currentLookTarget == null)
        {
            AdvanceToNextTarget();
            return;
        }

        Vector3 toTarget = (currentLookTarget.position - PlayerView.position).normalized;
        float angle = Vector3.Angle(PlayerView.forward, toTarget);
        bool isLooking = angle <= maxLookAngle;

        debugLogTimer += Time.deltaTime;
        reminderTimer += Time.deltaTime;

        if (isLooking)
        {
            currentLookTimer += Time.deltaTime;

            if (showDebugLog && debugLogTimer >= debugLogInterval)
            {
                Debug.Log($"【State_Conversation】正在看 {currentLookTarget.name}，第 {currentTargetIndex + 1}/{activeTargets.Count} 个目标，累计 {currentLookTimer:F2} 秒，角度 {angle:F2}°");
                debugLogTimer = 0f;
            }

            if (currentLookTimer >= requiredLookDurationPerTarget)
            {
                Debug.Log($"【State_Conversation】目标 {currentLookTarget.name} 注视完成（累计{currentLookTimer:F2}秒 >= 要求{requiredLookDurationPerTarget}秒）");
                AdvanceToNextTarget();
            }
        }
        else
        {
            if (showDebugLog && debugLogTimer >= debugLogInterval)
            {
                Debug.Log($"【State_Conversation】视线移开 {currentLookTarget.name}，第 {currentTargetIndex + 1}/{activeTargets.Count} 个目标，角度 {angle:F2}° > {maxLookAngle}°，累计 {currentLookTimer:F2} 秒");
                debugLogTimer = 0f;
            }

            if (reminderTimer >= reminderCooldown)
            {
                reminderTimer = 0f;
                PlayReminder(currentLookTarget);
            }

            if (resetProgressOnLookAway)
            {
                currentLookTimer = 0f;
            }
            else
            {
                currentLookTimer = Mathf.Max(0f, currentLookTimer - Time.deltaTime);
            }
        }
    }

    private void UpdateSmoothTurn()
    {
        Debug.Log($"【State_Conversation-UpdateSmoothTurn】开始，activeHost={activeHost?.name ?? "null"}, inactiveHost={inactiveHost?.name ?? "null"}");
        Debug.Log($"【State_Conversation-UpdateSmoothTurn】activeHostTargetRotation.y={activeHostTargetRotation.eulerAngles.y}°, activeHostTurnComplete={activeHostTurnComplete}");
        Debug.Log($"【State_Conversation-UpdateSmoothTurn】inactiveHostPoseComplete={inactiveHostPoseComplete}, useNeutralPoseForInactiveHost={useNeutralPoseForInactiveHost}");

        if (PlayerView == null)
        {
            ResolvePlayerView();
            if (PlayerView == null)
            {
                Debug.LogWarning("【State_Conversation】PlayerView为null，跳过转向");
                CompleteTurn();
                return;
            }
        }

        float deltaTime = Time.deltaTime;
        float maxDeltaAngle = bodyTurnSpeed * deltaTime;

        // 平滑旋转活跃主持人（朝向玩家）
        if (!activeHostTurnComplete && activeHost != null)
        {
            float angleDifference = Quaternion.Angle(activeHost.transform.rotation, activeHostTargetRotation);
            Debug.Log($"【State_Conversation】活跃主持人当前角度={activeHost.transform.eulerAngles.y}°, 目标角度={activeHostTargetRotation.eulerAngles.y}°, 差值={angleDifference:F1}°");

            if (angleDifference <= turnCompleteThreshold)
            {
                activeHost.transform.rotation = activeHostTargetRotation;
                activeHostTurnComplete = true;
                Debug.Log($"【State_Conversation】★★★ 活跃主持人转向完成，最终角度={activeHost.transform.eulerAngles.y}° ★★★");
            }
            else
            {
                activeHost.transform.rotation = Quaternion.RotateTowards(
                    activeHost.transform.rotation,
                    activeHostTargetRotation,
                    maxDeltaAngle
                );
                Debug.Log($"【State_Conversation】活跃主持人正在转向，每帧转{maxDeltaAngle:F1}°，剩余{angleDifference:F1}°");
            }
        }
        else if (!activeHostTurnComplete && activeHost == null)
        {
            Debug.LogWarning("【State_Conversation】activeHost为null，无法转向，标记完成");
            activeHostTurnComplete = true;
        }

        // 非活跃主持人保持原位不动（不转向任何姿态）
        if (!inactiveHostPoseComplete)
        {
            // 直接标记完成，不改变非活跃主持人的旋转
            inactiveHostPoseComplete = true;
            Debug.Log($"【State_Conversation】非活跃主持人保持原位不动，不转向中立姿态");
        }

        debugLogTimer += deltaTime;

        // 检查是否都完成了
        if (activeHostTurnComplete && inactiveHostPoseComplete)
        {
            Debug.Log("【State_Conversation】★★★ 转向完成，开始注视检测 ★★★");
            CompleteTurn();
        }
    }

    private void CompleteTurn()
    {
        isTurningTowardPlayer = false;
        isRunning = true;
        debugLogTimer = 0f;
    }

    private void ResolvePlayerView()
    {
        if (PlayerView == null && PlayerController.Instance != null && PlayerController.Instance.controlledCamera != null)
        {
            PlayerView = PlayerController.Instance.controlledCamera;
            Debug.Log($"【State_Conversation】PlayerView自动设置为 {PlayerView?.name ?? "null"}");
        }
    }

    private void ResolveActiveTargets()
    {
        activeTargets.Clear();

        List<Transform> sourceTargets = PublicAtribuite.Instance.CurrentGender == Gender.Male ? MaleLookTargets : FemaleLookTargets;
        Debug.Log($"【State_Conversation】使用 {(PublicAtribuite.Instance.CurrentGender == Gender.Male ? "男性" : "女性")} 注视目标列表，数量={sourceTargets.Count}");
        for (int i = 0; i < sourceTargets.Count; i++)
        {
            if (sourceTargets[i] != null)
            {
                activeTargets.Add(sourceTargets[i]);
            }
        }
    }

    private void CacheNeutralRotations()
    {
        if (neutralRotationInitialized)
        {
            return;
        }

        maleNeutralRotation = ResolveNeutralRotation(NPC_Male, MaleNeutralForward);
        femaleNeutralRotation = ResolveNeutralRotation(NPC_Woman, FemaleNeutralForward);
        neutralRotationInitialized = true;
    }

    private Quaternion ResolveNeutralRotation(NPCNavController host, Transform neutralForward)
    {
        if (neutralForward != null)
        {
            return neutralForward.rotation;
        }

        if (host != null)
        {
            return host.transform.rotation;
        }

        return Quaternion.identity;
    }

    private void UpdateHostHeadLookAt(UniversalIKController ikController, GameObject runtimeTarget, bool shouldLookAtPlayer)
    {
        if (ikController == null)
        {
            return;
        }

        if (!shouldLookAtPlayer || runtimeTarget == null || PlayerView == null)
        {
            ikController.SetHeadTarget(null, false);
            return;
        }

        runtimeTarget.transform.position = PlayerView.position + headLookOffset;
        ikController.enableIK = true;
        ikController.SetHeadTarget(runtimeTarget.transform, true);
    }

    private void UpdateInactiveHostNeutralPose(bool isMalePlayer)
    {
        if (!useNeutralPoseForInactiveHost)
        {
            return;
        }

        NPCNavController inactiveHost = isMalePlayer ? NPC_Woman : NPC_Male;
        Quaternion targetRotation = isMalePlayer ? femaleNeutralRotation : maleNeutralRotation;
        ApplyNeutralPose(inactiveHost, targetRotation);
    }

    private void ApplyNeutralPose(NPCNavController host, Quaternion targetRotation)
    {
        if (host == null)
        {
            return;
        }

        Quaternion desiredRotation = targetRotation;
        if (inactiveHostSlightBow)
        {
            desiredRotation *= Quaternion.Euler(inactiveHostDownAngle, 0f, 0f);
        }

        host.transform.rotation = Quaternion.Slerp(host.transform.rotation, desiredRotation, Time.deltaTime * inactiveHostTurnSpeed);
    }

    private void AdvanceToNextTarget()
    {
        currentLookTimer = 0f;
        reminderTimer = reminderCooldown;
        currentTargetIndex++;

        if (currentTargetIndex >= activeTargets.Count)
        {
            isRunning = false;
            Debug.Log($"【State_Conversation】★★★ 所有 {activeTargets.Count} 个目标注视完成，进入下一步 ★★★");
            OnEnd();
            return;
        }

        Debug.Log($"【State_Conversation】进入下一个注视目标[{currentTargetIndex}]: {activeTargets[currentTargetIndex]?.name ?? "null"}");
    }

    private void PlayReminder(Transform currentLookTarget)
    {
        Debug.Log($"【State_Conversation】提醒：请把视线看回 {currentLookTarget?.name ?? "null"}");

        if (reminderClip == null || AudioManager.Instance == null)
        {
            return;
        }

        if (useTipAudioSource && AudioManager.Instance.Tip_AS != null)
        {
            AudioManager.Instance.Tip_AS.PlayOneShot(reminderClip);
            return;
        }

        AudioManager.Instance.ASPlayer(reminderClip);
    }

    private void OnDisable()
    {
        DisableHeadIK();
    }

    private void OnDestroy()
    {
        DisableHeadIK();

        if (Application.isPlaying)
        {
            DestroyRuntimeLookTarget(ref maleRuntimeLookTarget);
            DestroyRuntimeLookTarget(ref femaleRuntimeLookTarget);
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (!showGizmos)
        {
            return;
        }

        ResolvePlayerView();
        DrawPlayerViewGizmos();
        DrawTargetGizmos(MaleLookTargets);
        DrawTargetGizmos(FemaleLookTargets);
        DrawHeadLookGizmos(MaleHeadIK);
        DrawHeadLookGizmos(FemaleHeadIK);
    }

    private void DrawPlayerViewGizmos()
    {
        if (PlayerView == null)
        {
            return;
        }

        Gizmos.color = gizmoViewRayColor;
        Gizmos.DrawRay(PlayerView.position, PlayerView.forward * gizmoRayLength);

        Vector3 leftBoundary = Quaternion.AngleAxis(-maxLookAngle, Vector3.up) * PlayerView.forward;
        Vector3 rightBoundary = Quaternion.AngleAxis(maxLookAngle, Vector3.up) * PlayerView.forward;
        Gizmos.color = gizmoAngleLimitColor;
        Gizmos.DrawRay(PlayerView.position, leftBoundary.normalized * gizmoRayLength);
        Gizmos.DrawRay(PlayerView.position, rightBoundary.normalized * gizmoRayLength);
    }

    private void DrawTargetGizmos(List<Transform> targets)
    {
        if (targets == null)
        {
            return;
        }

        for (int i = 0; i < targets.Count; i++)
        {
            Transform target = targets[i];
            if (target == null)
            {
                continue;
            }

            bool isActive = i == currentTargetIndex;
            Gizmos.color = isActive ? gizmoActiveTargetColor : gizmoInactiveTargetColor;
            Gizmos.DrawSphere(target.position, gizmoTargetSphereRadius);

            if (PlayerView != null)
            {
                Gizmos.color = gizmoTargetLineColor;
                Gizmos.DrawLine(PlayerView.position, target.position);
            }
        }
    }

    private void DrawHeadLookGizmos(UniversalIKController ikController)
    {
        if (ikController == null || PlayerView == null)
        {
            return;
        }

        Animator animator = ikController.GetComponent<Animator>();
        if (animator == null || !animator.isHuman)
        {
            return;
        }

        Transform headBone = animator.GetBoneTransform(HumanBodyBones.Head);
        if (headBone == null)
        {
            return;
        }

        Gizmos.color = Color.magenta;
        Gizmos.DrawLine(headBone.position, PlayerView.position + headLookOffset);
    }

    private void EnsureRuntimeLookTargets()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        if (maleRuntimeLookTarget == null)
        {
            maleRuntimeLookTarget = new GameObject("MaleConversationLookTarget_Runtime");
            maleRuntimeLookTarget.hideFlags = HideFlags.HideInHierarchy;
        }

        if (femaleRuntimeLookTarget == null)
        {
            femaleRuntimeLookTarget = new GameObject("FemaleConversationLookTarget_Runtime");
            femaleRuntimeLookTarget.hideFlags = HideFlags.HideInHierarchy;
        }
    }

    private void DisableHeadIK()
    {
        if (MaleHeadIK != null)
        {
            MaleHeadIK.SetHeadTarget(null, false);
        }

        if (FemaleHeadIK != null)
        {
            FemaleHeadIK.SetHeadTarget(null, false);
        }
    }

    private void DestroyRuntimeLookTarget(ref GameObject target)
    {
        if (target == null)
        {
            return;
        }

        Destroy(target);
        target = null;
    }
}