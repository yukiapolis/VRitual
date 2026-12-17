using System;
using UnityEngine;

public class State_1 : StepBase
{
    public NPCNavController NPC_Male, NPC_Woman;
    private Animator maleAni, womanAni;
    [Tooltip("新男性角色形象Animator（同步控制）")]
    public Animator maleAni2;
    [Tooltip("新女性角色形象Animator（同步控制）")]
    public Animator womanAni2;
    public Transform Male_InitTra, Woman_InitTra;
    [Header("玩家开始站位")]
    public Transform Male_PlayerStandTra;
    public Transform Female_PlayerStandTra;

    [Header("女性入场携带盆设置")]
    [Tooltip("女性NPC手中的盆（入场时激活）")]
    public GameObject Woman_Pen;
    [Tooltip("桌子上的盆（入场时禁用，放下后激活）")]
    public GameObject Table_Pen;
    [Tooltip("桌子位置（女性入场后先去放盆）")]
    public Transform TableTra;
    [Tooltip("是否启用女性入场携带盆流程")]
    public bool enableWomanCarryPen = true;

    [Header("转向玩家设置")]
    [Tooltip("NPC转向玩家的速度（度/秒）")]
    public float turnSpeed = 120f;
    [Tooltip("判定转向完成的角度阈值")]
    public float turnCompleteThreshold = 3f;

    private bool maleHostReady;
    private bool femaleHostReady;
    private bool playerReady;
    private bool hasAdvanced;
    private bool playerFinalPoseStarted;
    private bool initialPlacementDone;
    private bool isActiveStep;

    // 平滑转向状态
    private bool maleTurningToPlayer;
    private bool femaleTurningToPlayer;
    private Quaternion maleTargetRotation;
    private Quaternion femaleTargetRotation;
    private Transform playerView;

    private void SyncWomanBool(string param, bool value)
    {
        womanAni.SetBool(param, value);
        if (womanAni2 != null) womanAni2.SetBool(param, value);
    }

    private void SyncWomanTrigger(string param)
    {
        womanAni.SetTrigger(param);
        if (womanAni2 != null) womanAni2.SetTrigger(param);
    }

    private void SyncMaleBool(string param, bool value)
    {
        maleAni.SetBool(param, value);
        if (maleAni2 != null) maleAni2.SetBool(param, value);
    }

    private void SyncMaleTrigger(string param)
    {
        maleAni.SetTrigger(param);
        if (maleAni2 != null) maleAni2.SetTrigger(param);
    }

    private MaleSeatCubeController maleSeatCubeController;

    private void Awake()
    {
        maleAni = NPC_Male.GetComponent<Animator>();
        womanAni = NPC_Woman.GetComponent<Animator>();
        maleSeatCubeController = FindObjectOfType<MaleSeatCubeController>();
    }

    public override void OnStart()
    {
        isActiveStep = true;

        // 初始化盆的状态：女性入场前手中拿着盆
        if (enableWomanCarryPen)
        {
            if (Woman_Pen != null)
            {
                Woman_Pen.SetActive(true);
                Debug.Log($"【State_1-OnStart】Woman_Pen激活，当前状态={Woman_Pen.activeSelf}");
            }
            if (Table_Pen != null)
            {
                Table_Pen.SetActive(false);
                Debug.Log($"【State_1-OnStart】Table_Pen禁用，当前状态={Table_Pen.activeSelf}");
            }
        }

        base.OnStart();
    }

    private void Update()
    {
        // 处理男性NPC平滑转向玩家
        if (maleTurningToPlayer && NPC_Male != null)
        {
            float angleDifference = Quaternion.Angle(NPC_Male.transform.rotation, maleTargetRotation);
            if (angleDifference <= turnCompleteThreshold)
            {
                NPC_Male.transform.rotation = maleTargetRotation;
                maleTurningToPlayer = false;
                Debug.Log($"【State_1】男性NPC转向玩家完成，角度={NPC_Male.transform.eulerAngles.y}°");
                OnMaleTurnComplete();
            }
            else
            {
                NPC_Male.transform.rotation = Quaternion.RotateTowards(
                    NPC_Male.transform.rotation,
                    maleTargetRotation,
                    turnSpeed * Time.deltaTime
                );
            }
        }

        // 处理女性NPC平滑转向玩家
        if (femaleTurningToPlayer && NPC_Woman != null)
        {
            float angleDifference = Quaternion.Angle(NPC_Woman.transform.rotation, femaleTargetRotation);
            if (angleDifference <= turnCompleteThreshold)
            {
                NPC_Woman.transform.rotation = femaleTargetRotation;
                femaleTurningToPlayer = false;
                Debug.Log($"【State_1】女性NPC转向玩家完成，角度={NPC_Woman.transform.eulerAngles.y}°");
                OnFemaleTurnComplete();
            }
            else
            {
                NPC_Woman.transform.rotation = Quaternion.RotateTowards(
                    NPC_Woman.transform.rotation,
                    femaleTargetRotation,
                    turnSpeed * Time.deltaTime
                );
            }
        }
    }

    private void OnMaleTurnComplete()
    {
        // 转向完成后播放坐下动画
        Debug.Log($"【State_1】男性NPC转向完成，播放Sit动画");
        SyncMaleBool("Sit", true);

        DelayedTrigger(0.6f, () => {
            if (!isActiveStep || hasAdvanced) return;
            maleHostReady = true;
            Debug.Log($"【State_1】男性NPC就绪，maleHostReady=true，femaleHostReady={femaleHostReady}，playerReady={playerReady}");

            bool isMalePlayer = PublicAtribuite.Instance.CurrentGender == Gender.Male;
            if (isMalePlayer && PlayerController.Instance != null)
            {
                Debug.Log("【State_1】男性玩家流程：触发坐姿动画");
                StartPlayerFinalPoseOnce(PlayerPoseController.PlayerPose.Sit, PlayerController.Instance.playerMaleSeatPoint, "ZX");
            }
            else
            {
                TryAdvanceToNextStep();
            }
        });
    }

    private void OnFemaleTurnComplete()
    {
        // 转向完成后播放坐下动画
        Debug.Log($"【State_1】女性NPC转向完成，播放SitDown动画");
        SyncWomanBool("SitDown", true);

        DelayedTrigger(0.8f, () => {
            if (!isActiveStep || hasAdvanced) return;
            femaleHostReady = true;
            Debug.Log($"【State_1】女性NPC就绪，femaleHostReady=true，maleHostReady={maleHostReady}，playerReady={playerReady}");

            bool isMalePlayer = PublicAtribuite.Instance.CurrentGender == Gender.Male;
            if (!isMalePlayer && PlayerController.Instance != null)
            {
                Debug.Log($"【State_1】女性玩家流程：准备触发蹲地动画，anchor={PlayerController.Instance.playerFemaleFloorPoint?.name ?? "null"}");

                if (PlayerController.Instance.playerAnimator != null)
                {
                    PlayerController.Instance.playerAnimator.SetBool("Sit", false);
                    PlayerController.Instance.playerAnimator.SetBool("DunXia", false);
                    Debug.Log("【State_1】已重置玩家Animator: Sit=false, DunXia=false");
                }
                else
                {
                    Debug.LogWarning("【State_1】PlayerController.Instance.playerAnimator为null");
                }

                StartPlayerFinalPoseOnce(PlayerPoseController.PlayerPose.Crouch, PlayerController.Instance.playerFemaleFloorPoint, "DX");
            }
            else
            {
                TryAdvanceToNextStep();
            }
        });
    }

    public override void OnEnd()
    {
        isActiveStep = false;
        base.OnEnd();
    }

    protected override void SetStep()
    {
        base.SetStep();
        Debug.Log($"【State_1】SetStep执行，StepIndex={StepIndex}");
        switch (StepIndex)
        {
            case 0:
                Debug.Log("【State_1-Case0】开始入场坐姿流程");
                if (!isActiveStep)
                {
                    Debug.LogWarning("【State_1-Case0】isActiveStep=false，跳过");
                    return;
                }

                if (initialPlacementDone && (playerFinalPoseStarted || hasAdvanced))
                {
                    Debug.Log("【State_1-Case0】被重入，跳过重复的开场站位和坐姿流程。");
                    return;
                }

                bool isMalePlayer = PublicAtribuite.Instance.CurrentGender == Gender.Male;
                Debug.Log($"【State_1-Case0】玩家性别: {(isMalePlayer ? "男性" : "女性")}");
                Transform playerStandTra = isMalePlayer ? Male_PlayerStandTra : Female_PlayerStandTra;
                Debug.Log($"【State_1-Case0】玩家初始站位: {playerStandTra?.name ?? "null"}");

                if (!initialPlacementDone)
                {
                    Debug.Log("【State_1-Case0】首次执行，初始化状态");
                    maleHostReady = false;
                    femaleHostReady = false;
                    playerReady = false;
                    hasAdvanced = false;
                    playerFinalPoseStarted = false;

                    maleSeatCubeController?.Hide();

                    if (PlayerController.Instance != null && PlayerController.Instance.poseController != null)
                    {
                        // 根据性别设置初始姿态：男性站立，女性坐在地上（蹲坐）
                        if (isMalePlayer)
                        {
                            Debug.Log("【State_1-Case0】男性玩家站立");
                            PlayerController.Instance.poseController.ApplyPose(PlayerPoseController.PlayerPose.Stand);
                        }
                        else
                        {
                            Debug.Log("【State_1-Case0】女性玩家坐在地上（蹲坐）");
                            PlayerController.Instance.poseController.ApplyPose(PlayerPoseController.PlayerPose.Crouch);
                        }
                    }
                    else if (PlayerController.Instance == null)
                    {
                        Debug.LogWarning("【State_1-Case0】PlayerController.Instance为null，玩家标记为就绪");
                        playerReady = true;
                    }

                    initialPlacementDone = true;
                }

                //男性走到座位旁，到达后转向玩家再坐下
                Debug.Log("【State_1-Case0】男性NPC开始走到座位，Walk=true");
                SyncMaleBool("Walk", true);
                NPC_Male.MoveToTarget(Male_InitTra,()=> {
                    Debug.Log($"【State_1-Case0】男性NPC到达座位 {Male_InitTra?.name ?? "null"}，Walk=false，开始转向玩家");
                    SyncMaleBool("Walk", false);

                    // 开始转向玩家
                    ResolvePlayerView();
                    if (playerView != null)
                    {
                        maleTargetRotation = CalculateRotationToPlayer(NPC_Male.transform.position);
                        maleTurningToPlayer = true;
                        Debug.Log($"【State_1-Case0】男性NPC开始转向玩家，目标角度={maleTargetRotation.eulerAngles.y}°");
                    }
                    else
                    {
                        Debug.LogWarning("【State_1-Case0】playerView为null，直接坐下");
                        OnMaleTurnComplete();
                    }
                }, false);
                //女性入场流程：先去桌子放盆，再到座位坐下
                Debug.Log("【State_1-Case0】延迟0.5秒后女性NPC开始入场");
                DelayedTrigger(0.5f,()=> {
                    if (!isActiveStep || hasAdvanced) return;

                    if (enableWomanCarryPen && TableTra != null)
                    {
                        // 携带盆流程：先走到桌子放盆
                        Debug.Log("【State_1-Case0】女性NPC携带盆，先走到桌子放盆，Walk=true");
                        SyncWomanBool("Walk", true);
                        NPC_Woman.MoveToTarget(TableTra, () => {
                            if (!isActiveStep || hasAdvanced) return;
                            Debug.Log($"【State_1-Case0】女性NPC到达桌子 {TableTra?.name ?? "null"}，Walk=false，放下盆");
                            SyncWomanBool("Walk", false);

                            // 放下盆
                            if (Woman_Pen != null) Woman_Pen.SetActive(false);
                            if (Table_Pen != null) Table_Pen.SetActive(true);
                            Debug.Log("【State_1-Case0】Woman_Pen禁用，Table_Pen激活");

                            // 延迟后走到座位
                            DelayedTrigger(0.5f, () => {
                                if (!isActiveStep || hasAdvanced) return;
                                Debug.Log($"【State_1-Case0】女性NPC走到座位 {Woman_InitTra?.name ?? "null"}，Walk=true");
                                SyncWomanBool("Walk", true);
                                NPC_Woman.MoveToTarget(Woman_InitTra, () => {
                                    if (!isActiveStep || hasAdvanced) return;
                                    Debug.Log($"【State_1-Case0】女性NPC到达座位，Walk=false，开始转向玩家");
                                    SyncWomanBool("Walk", false);

                                    // 开始转向玩家
                                    ResolvePlayerView();
                                    if (playerView != null)
                                    {
                                        femaleTargetRotation = CalculateRotationToPlayer(NPC_Woman.transform.position);
                                        femaleTurningToPlayer = true;
                                        Debug.Log($"【State_1-Case0】女性NPC开始转向玩家，目标角度={femaleTargetRotation.eulerAngles.y}°");
                                    }
                                    else
                                    {
                                        Debug.LogWarning("【State_1-Case0】playerView为null，直接坐下");
                                        OnFemaleTurnComplete();
                                    }
                                }, false);
                            });
                        }, false);
                    }
                    else
                    {
                        // 不携带盆流程：直接走到座位
                        Debug.Log("【State_1-Case0】女性NPC不携带盆，直接走到座位，Walk=true");
                        SyncWomanBool("Walk", true);
                        NPC_Woman.MoveToTarget(Woman_InitTra, () => {
                            if (!isActiveStep || hasAdvanced) return;
                            Debug.Log($"【State_1-Case0】女性NPC到达座位 {Woman_InitTra?.name ?? "null"}，Walk=false，开始转向玩家");
                            SyncWomanBool("Walk", false);

                            // 开始转向玩家
                            ResolvePlayerView();
                            if (playerView != null)
                            {
                                femaleTargetRotation = CalculateRotationToPlayer(NPC_Woman.transform.position);
                                femaleTurningToPlayer = true;
                                Debug.Log($"【State_1-Case0】女性NPC开始转向玩家，目标角度={femaleTargetRotation.eulerAngles.y}°");
                            }
                            else
                            {
                                Debug.LogWarning("【State_1-Case0】playerView为null，直接坐下");
                                OnFemaleTurnComplete();
                            }
                        }, false);
                    }
                });
                break;
            case 1:
                Debug.Log("【State_1-Case1】步骤索引1（预留）");
                break;
            case 2:
                Debug.Log("【State_1-Case2】步骤索引2（预留）");
                break;
        }
    }

    private void StartPlayerFinalPoseOnce(PlayerPoseController.PlayerPose pose, Transform poseAnchor, string cameraCommand)
    {
        if (!isActiveStep || playerFinalPoseStarted)
        {
            Debug.LogWarning($"【State_1】StartPlayerFinalPoseOnce跳过: isActiveStep={isActiveStep}, playerFinalPoseStarted={playerFinalPoseStarted}");
            return;
        }

        playerFinalPoseStarted = true;
        Debug.Log($"【State_1】StartPlayerFinalPoseOnce: pose={pose}, anchor={poseAnchor?.name ?? "null"}, anchorPos={poseAnchor?.position.ToString() ?? "null"}, cameraCommand={cameraCommand}");
        MovePlayerToFinalPose(pose, poseAnchor, cameraCommand, () => {
            if (!isActiveStep || hasAdvanced) return;
            playerReady = true;
            Debug.Log($"【State_1】玩家就绪，playerReady=true，maleHostReady={maleHostReady}，femaleHostReady={femaleHostReady}");
            TryAdvanceToNextStep();
        });
    }

    private void MovePlayerToFinalPose(PlayerPoseController.PlayerPose pose, Transform poseAnchor, string cameraCommand, Action onComplete)
    {
        Debug.Log($"【State_1】MovePlayerToFinalPose开始: pose={pose}, anchor={poseAnchor?.name ?? "null"}");
        if (PlayerController.Instance == null)
        {
            Debug.LogWarning("【State_1】PlayerController.Instance为null，直接完成");
            onComplete?.Invoke();
            return;
        }

        if (PlayerController.Instance.poseController != null)
        {
            Debug.Log($"【State_1】使用poseController移动玩家，当前位置={PlayerController.Instance.playerRigRoot?.position.ToString() ?? "null"}");
            PlayerController.Instance.poseController.MoveToPose(pose, poseAnchor, () => {
                Debug.Log($"【State_1】poseController移动完成，pose={pose}，新位置={PlayerController.Instance.playerRigRoot?.position.ToString() ?? "null"}");

                if (pose == PlayerPoseController.PlayerPose.Sit)
                {
                    Debug.Log("【State_1】坐姿：显示座位立方体");
                    maleSeatCubeController?.ShowForCurrentPlayer();
                }
                else
                {
                    Debug.Log("【State_1】蹲地：隐藏座位立方体");
                    maleSeatCubeController?.Hide();
                }

                float settleDelay = pose == PlayerPoseController.PlayerPose.Crouch ? 1.1f : 0.8f;
                Debug.Log($"【State_1】等待稳定{settleDelay}秒");
                DelayedTrigger(settleDelay, () => {
                    Debug.Log($"【State_1】稳定完成，pose={pose}");
                    onComplete?.Invoke();
                });
            });
            return;
        }

        Debug.Log("【State_1】poseController为null，使用相机移动");
        PlayerController.Instance.MoveCameraOnly(cameraCommand, () => {
            DelayedTrigger(0.8f, () => {
                onComplete?.Invoke();
            });
        });
    }

    private void TryAdvanceToNextStep()
    {
        Debug.Log($"【State_1】TryAdvanceToNextStep检查: maleHostReady={maleHostReady}, femaleHostReady={femaleHostReady}, playerReady={playerReady}, hasAdvanced={hasAdvanced}");

        if (hasAdvanced)
        {
            Debug.LogWarning("【State_1】已进入下一步，跳过重复调用");
            return;
        }

        if (!maleHostReady || !femaleHostReady || !playerReady)
        {
            Debug.Log($"【State_1】条件未满足，等待: 男={maleHostReady}, 女={femaleHostReady}, 玩家={playerReady}");
            return;
        }

        hasAdvanced = true;
        Debug.Log("【State_1】★★★ 第一步完成，进入下一步 ★★★");
        StepController.Instance.NextStep();
    }

    private void ResolvePlayerView()
    {
        if (playerView == null && PlayerController.Instance != null && PlayerController.Instance.controlledCamera != null)
        {
            playerView = PlayerController.Instance.controlledCamera;
            Debug.Log($"【State_1】playerView设置为 {playerView?.name ?? "null"}");
        }
    }

    private Quaternion CalculateRotationToPlayer(Vector3 npcPosition)
    {
        if (playerView == null)
        {
            ResolvePlayerView();
            if (playerView == null)
            {
                return Quaternion.identity;
            }
        }

        Vector3 lookDirection = playerView.position - npcPosition;
        lookDirection.y = 0f;

        if (lookDirection.sqrMagnitude <= 0.0001f)
        {
            return Quaternion.identity;
        }

        return Quaternion.LookRotation(lookDirection.normalized, Vector3.up);
    }

}
