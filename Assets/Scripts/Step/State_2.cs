using UnityEngine;

public class State_2 : StepBase
{
    public NPCNavController NPC_Male, NPC_Woman;
    private Animator maleAni, womanAni;
    [Tooltip("新男性角色形象Animator（同步控制）")]
    public Animator maleAni2;
    [Tooltip("新女性角色形象Animator（同步控制）")]
    public Animator womanAni2;
    public Transform Male_InitTra,MaleTra1, Woman_InitTra, Woman_Tra1;

    [Header("女性支线男性NPC位置")]
    [Tooltip("女性支线中，男性NPC走到玩家身后的位置")]
    public Transform Male_BehindPlayerTra;
    [Tooltip("女性支线中，男性NPC的中转点（避免穿过玩家面前）")]
    public Transform Male_TransitTra;
    [Tooltip("女性支线中，玩家身后的椅子物体")]
    public GameObject BehindChair;
    [Tooltip("椅子移开后的位置（可选，如果不设置则用动画）")]
    public Transform ChairMovedTra;
    public UniversalIKController MaleIK;
    [Tooltip("新男性角色IK组件（同步控制）")]
    public UniversalIKController MaleIK2;
    [Tooltip("女性角色IK组件")]
    public UniversalIKController WomanIK;
    [Tooltip("新女性角色IK组件（同步控制）")]
    public UniversalIKController WomanIK2;
    public Transform Head, LeftJB, RightJB;

    [Header("NPC抬手示意IK目标")]
    [Tooltip("NPC左手抬起目标位置（示意玩家站起来）")]
    public Transform LeftHandRaiseTarget;
    [Tooltip("NPC右手抬起目标位置（示意玩家站起来）")]
    public Transform RightHandRaiseTarget;
    [Tooltip("抬手时是否启用旋转权重（让手掌朝上需要启用旋转）")]
    public bool raiseHandEnableRotation = true;
    [Tooltip("抬手时手掌朝上的额外旋转角度（度）")]
    public Vector3 raiseHandRotationOffset = new Vector3(0, 0, 90);

    [Header("女性NPC抬手示意IK目标")]
    [Tooltip("女性NPC左手抬起目标位置（示意玩家站起来）")]
    public Transform Woman_LeftHandRaiseTarget;
    [Tooltip("女性NPC右手抬起目标位置（示意玩家站起来）")]
    public Transform Woman_RightHandRaiseTarget;
    [Tooltip("女性抬手时是否启用旋转权重（让手掌朝上需要启用旋转）")]
    public bool womanRaiseHandEnableRotation = true;
    [Tooltip("女性抬手时手掌朝上的额外旋转角度（度）")]
    public Vector3 womanRaiseHandRotationOffset = new Vector3(0, 0, 90);

    [Header("玩家IK设置")]
    [Tooltip("玩家IK控制器（用于玩家手搭NPC肩膀等交互）")]
    public UniversalIKController PlayerIK;
    [Tooltip("玩家左手IK目标（搭在NPC肩膀上）")]
    public Transform PlayerLeftHandTarget;
    [Tooltip("玩家右手IK目标（搭在NPC肩膀上）")]
    public Transform PlayerRightHandTarget;
    [Tooltip("玩家IK是否启用旋转权重（关闭则手腕由动画自然控制，避免反转）")]
    public bool playerIKEnableRotation = false;

    [Header("转向玩家设置")]
    [Tooltip("NPC转向玩家的速度（度/秒）")]
    public float turnSpeed = 120f;
    [Tooltip("判定转向完成的角度阈值")]
    public float turnCompleteThreshold = 3f;

    [Header("移椅子设置")]
    [Tooltip("原始位置的椅子（玩家身后）")]
    public GameObject Chair_Original;
    [Tooltip("男性NPC手中的椅子模型")]
    public GameObject Chair_InHand;
    [Tooltip("椅子放置的目标位置Transform（NPC走到这里放下椅子）")]
    public Transform Chair_PlacedTra;
    [Tooltip("放置后的椅子物体（已在正确位置，初始隐藏）")]
    public GameObject Chair_Placed;
    [Tooltip("移椅子时左手IK目标（抓椅子位置）")]
    public Transform ChairLeftHandTarget;
    [Tooltip("移椅子时右手IK目标（抓椅子位置）")]
    public Transform ChairRightHandTarget;

    // 平滑转向状态
    private bool maleTurningToPlayer;
    private bool femaleTurningToPlayer;
    private bool maleTurningToTarget;
    private bool femaleTurningToTarget;
    private bool maleTurningAtTransit;  // 男性在中转点转向
    private bool maleShouldSitAfterTurn;  // 男性转向后是否需要坐下（男性玩家流程需要，女性玩家流程不需要）
    private bool maleReturningToSeat;  // 男性正在返回座位（女性玩家流程）
    private bool femaleSittingComplete;  // 女性已经坐下
    private bool maleSittingComplete;  // 男性已经坐下
    private Quaternion maleTargetRotation;
    private Quaternion femaleTargetRotation;
    private Quaternion maleTransitTargetRotation;  // 中转点转向目标
    private Transform playerView;
    private bool isActiveStep;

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

    private void SyncMaleIKHeadTarget(Transform target, bool enable = true)
    {
        MaleIK.SetHeadTarget(target, enable);
        if (MaleIK2 != null) MaleIK2.SetHeadTarget(target, enable);
    }

    private void SyncMaleIKHandTarget(bool isRight, Transform target, bool enable = true)
    {
        MaleIK.SetHandTarget(isRight, target, enable);
        if (MaleIK2 != null) MaleIK2.SetHandTarget(isRight, target, enable);
    }

    private void SyncMaleIKHandTargetWithRotationOffset(bool isRight, Transform target, bool enable, Vector3 rotationOffset)
    {
        MaleIK.SetHandTargetWithRotationOffset(isRight, target, enable, rotationOffset);
        if (MaleIK2 != null) MaleIK2.SetHandTargetWithRotationOffset(isRight, target, enable, rotationOffset);
    }

    private void SyncWomanIKHandTarget(bool isRight, Transform target, bool enable = true)
    {
        if (WomanIK != null) WomanIK.SetHandTarget(isRight, target, enable);
        if (WomanIK2 != null) WomanIK2.SetHandTarget(isRight, target, enable);
    }

    private void SyncWomanIKHandTargetWithRotationOffset(bool isRight, Transform target, bool enable, Vector3 rotationOffset)
    {
        if (WomanIK != null) WomanIK.SetHandTargetWithRotationOffset(isRight, target, enable, rotationOffset);
        if (WomanIK2 != null) WomanIK2.SetHandTargetWithRotationOffset(isRight, target, enable, rotationOffset);
    }

    private void SetPlayerIKHandTargets(bool enable = true)
    {
        if (PlayerIK == null)
        {
            PlayerIK = PlayerController.Instance?.playerIK;
        }

        if (PlayerIK != null)
        {
            float rotWeight = playerIKEnableRotation ? 1f : 0f;
            PlayerIK.SetHandTarget(false, PlayerLeftHandTarget, enable, rotWeight);
            PlayerIK.SetHandTarget(true, PlayerRightHandTarget, enable, rotWeight);
        }
    }

    private void Awake()
    {
        maleAni = NPC_Male.GetComponent<Animator>();
        womanAni = NPC_Woman.GetComponent<Animator>();
    }

    private void Update()
    {
        // 男性NPC在中转点转向（停住后再转向，转向完成后继续移动）
        if (maleTurningAtTransit && NPC_Male != null)
        {
            float angleDifference = Quaternion.Angle(NPC_Male.transform.rotation, maleTransitTargetRotation);
            if (angleDifference <= turnCompleteThreshold)
            {
                NPC_Male.transform.rotation = maleTransitTargetRotation;
                maleTurningAtTransit = false;
                Debug.Log("【State_2】男性NPC在中转点转向完成，继续移动");
                SyncMaleBool("Walk", true);
                NPC_Male.MoveToTarget(Male_BehindPlayerTra, () => {
                    Debug.Log("【State_2】男性NPC到达玩家身后，Walk=false");
                    SyncMaleBool("Walk", false);
                    Debug.Log("【State_2】开始OnMaleArrivedBehindPlayer");
                    OnMaleArrivedBehindPlayer();
                });
            }
            else
            {
                NPC_Male.transform.rotation = Quaternion.RotateTowards(
                    NPC_Male.transform.rotation,
                    maleTransitTargetRotation,
                    turnSpeed * Time.deltaTime
                );
            }
        }

        if (maleTurningToTarget && NPC_Male != null)
        {
            float angleDifference = Quaternion.Angle(NPC_Male.transform.rotation, maleTargetRotation);
            if (angleDifference <= turnCompleteThreshold)
            {
                NPC_Male.transform.rotation = maleTargetRotation;
                maleTurningToTarget = false;
                maleShouldSitAfterTurn = true;  // 男性玩家流程需要坐下
                SyncMaleBool("Walk", true);
                NPC_Male.MoveToTarget(Male_InitTra, () => {
                    SyncMaleBool("Walk", false);
                    ResolvePlayerView();
                    if (playerView != null)
                    {
                        maleTargetRotation = CalculateRotationToPlayer(NPC_Male.transform.position);
                        maleTurningToPlayer = true;
                    }
                    else
                    {
                        OnMaleTurnComplete();
                    }
                }, false);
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

        if (maleTurningToPlayer && NPC_Male != null)
        {
            float angleDifference = Quaternion.Angle(NPC_Male.transform.rotation, maleTargetRotation);
            if (angleDifference <= turnCompleteThreshold)
            {
                NPC_Male.transform.rotation = maleTargetRotation;
                maleTurningToPlayer = false;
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

        if (femaleTurningToTarget && NPC_Woman != null)
        {
            float angleDifference = Quaternion.Angle(NPC_Woman.transform.rotation, femaleTargetRotation);
            if (angleDifference <= turnCompleteThreshold)
            {
                NPC_Woman.transform.rotation = femaleTargetRotation;
                femaleTurningToTarget = false;
                SyncWomanBool("Walk", true);
                NPC_Woman.MoveToTarget(Woman_InitTra, () =>
                {
                    SyncWomanBool("Walk", false);
                    ResolvePlayerView();
                    if (playerView != null)
                    {
                        femaleTargetRotation = CalculateRotationToPlayer(NPC_Woman.transform.position);
                        femaleTurningToPlayer = true;
                    }
                    else
                    {
                        OnFemaleTurnComplete();
                    }
                }, false);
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

        if (femaleTurningToPlayer && NPC_Woman != null)
        {
            float angleDifference = Quaternion.Angle(NPC_Woman.transform.rotation, femaleTargetRotation);
            if (angleDifference <= turnCompleteThreshold)
            {
                NPC_Woman.transform.rotation = femaleTargetRotation;
                femaleTurningToPlayer = false;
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
        if (maleShouldSitAfterTurn)
        {
            SyncMaleBool("Sit", true);
            DelayedTrigger(3f, () => {
                OnEnd();
            });
        }
        else
        {
            // 女性玩家流程：男性放下椅子后原地站立等待，不坐下
            Debug.Log("【State_2】男性NPC转向完成，原地站立等待");
        }
    }

    private void OnFemaleTurnComplete()
    {
        SyncWomanBool("SitDown", true);
        femaleSittingComplete = true;

        // 如果男性还在站立等待（女性玩家流程），让他回到座位坐下
        if (!maleShouldSitAfterTurn && !maleSittingComplete && !maleReturningToSeat)
        {
            Debug.Log("【State_2】女性坐下完成，男性开始回到座位");
            maleReturningToSeat = true;
            SyncMaleBool("Walk", true);
            NPC_Male.MoveToTarget(Male_InitTra, () => {
                SyncMaleBool("Walk", false);
                SyncMaleBool("Sit", true);
                maleSittingComplete = true;
                maleReturningToSeat = false;
                CheckBothSitComplete();
            });
        }
        else
        {
            CheckBothSitComplete();
        }
    }

    private void CheckBothSitComplete()
    {
        // 两人都坐下后结束步骤
        if (femaleSittingComplete && (maleSittingComplete || maleShouldSitAfterTurn))
        {
            DelayedTrigger(3f, () => {
                OnEnd();
            });
        }
    }

    /// <summary>
    /// 男性NPC到达玩家身后后的处理（拿起椅子，走到放置位置，放下椅子，转向玩家等待）
    /// </summary>
    private void OnMaleArrivedBehindPlayer()
    {
        Debug.Log("【State_2】开始移椅子流程");

        // 1. 拿起椅子：原位置隐藏，手中显示
        if (Chair_Original != null) Chair_Original.SetActive(false);
        if (Chair_InHand != null) Chair_InHand.SetActive(true);

        // 启用IK让手抓椅子
        if (ChairLeftHandTarget != null && ChairRightHandTarget != null)
        {
            MaleIK.SetHandTarget(false, ChairLeftHandTarget, true);
            MaleIK.SetHandTarget(true, ChairRightHandTarget, true);
            if (MaleIK2 != null)
            {
                MaleIK2.SetHandTarget(false, ChairLeftHandTarget, true);
                MaleIK2.SetHandTarget(true, ChairRightHandTarget, true);
            }
            Debug.Log("【State_2】启用椅子IK");
        }

        // 2. 走到椅子放置位置
        SyncMaleBool("Walk", true);
        if (Chair_PlacedTra != null)
        {
            NPC_Male.MoveToTarget(Chair_PlacedTra, () => {
                SyncMaleBool("Walk", false);

                // 3. 放下椅子：手中隐藏，放置位置椅子显示（已在正确位置，无需同步）
                if (Chair_InHand != null) Chair_InHand.SetActive(false);
                if (Chair_Placed != null) Chair_Placed.SetActive(true);
                else if (Chair_Original != null) Chair_Original.SetActive(true);

                // 关闭IK
                if (ChairLeftHandTarget != null && ChairRightHandTarget != null)
                {
                    MaleIK.SetHandTarget(false, ChairLeftHandTarget, false);
                    MaleIK.SetHandTarget(true, ChairRightHandTarget, false);
                    if (MaleIK2 != null)
                    {
                        MaleIK2.SetHandTarget(false, ChairLeftHandTarget, false);
                        MaleIK2.SetHandTarget(true, ChairRightHandTarget, false);
                    }
                    Debug.Log("【State_2】关闭椅子IK");
                }

                Debug.Log("【State_2】椅子已放下，男性NPC转向玩家等待");

                // 4. 转向玩家（女性玩家流程，男性不坐下）
                maleShouldSitAfterTurn = false;
                ResolvePlayerView();
                if (playerView != null)
                {
                    maleTargetRotation = CalculateRotationToPlayer(NPC_Male.transform.position);
                    maleTurningToPlayer = true;
                }

                // 5. 女性NPC开始走（同时男性在等待）
                DelayedTrigger(0.5f, () => {
                    SyncWomanBool("Walk", true);
                    NPC_Woman.MoveToTarget(Woman_Tra1, () => {
                        SyncWomanBool("Walk", false);
                        StartWomanRaiseHandSequence();
                    });
                });
            });
        }
        else
        {
            Debug.LogWarning("【State_2】Chair_PlacedTra 未配置，跳过移椅子，直接等待");
            // 没有放置位置，关闭IK并转向等待（女性玩家流程，男性不坐下）
            maleShouldSitAfterTurn = false;
            if (ChairLeftHandTarget != null && ChairRightHandTarget != null)
            {
                MaleIK.SetHandTarget(false, ChairLeftHandTarget, false);
                MaleIK.SetHandTarget(true, ChairRightHandTarget, false);
                if (MaleIK2 != null)
                {
                    MaleIK2.SetHandTarget(false, ChairLeftHandTarget, false);
                    MaleIK2.SetHandTarget(true, ChairRightHandTarget, false);
                }
            }

            ResolvePlayerView();
            if (playerView != null)
            {
                maleTargetRotation = CalculateRotationToPlayer(NPC_Male.transform.position);
                maleTurningToPlayer = true;
            }

            DelayedTrigger(0.5f, () => {
                SyncWomanBool("Walk", true);
                NPC_Woman.MoveToTarget(Woman_Tra1, () => {
                    SyncWomanBool("Walk", false);
                    StartWomanRaiseHandSequence();
                });
            });
        }
    }

    /// <summary>
    /// 女性NPC三次抬手示意序列
    /// </summary>
    private void StartWomanRaiseHandSequence()
    {
        Vector3 rotOffset = womanRaiseHandRotationOffset;
        bool useRotation = womanRaiseHandEnableRotation;

        // 第1次抬手
        if (useRotation)
        {
            SyncWomanIKHandTargetWithRotationOffset(true, Woman_RightHandRaiseTarget, true, rotOffset);
            SyncWomanIKHandTargetWithRotationOffset(false, Woman_LeftHandRaiseTarget, true, rotOffset);
        }
        else
        {
            SyncWomanIKHandTarget(true, Woman_RightHandRaiseTarget);
            SyncWomanIKHandTarget(false, Woman_LeftHandRaiseTarget);
        }
        DelayedTrigger(1.5f, () => {
            SyncWomanIKHandTarget(true, Woman_RightHandRaiseTarget, false);
            SyncWomanIKHandTarget(false, Woman_LeftHandRaiseTarget, false);
            DelayedTrigger(0.5f, () => {
                // 第2次抬手
                if (useRotation)
                {
                    SyncWomanIKHandTargetWithRotationOffset(true, Woman_RightHandRaiseTarget, true, rotOffset);
                    SyncWomanIKHandTargetWithRotationOffset(false, Woman_LeftHandRaiseTarget, true, rotOffset);
                }
                else
                {
                    SyncWomanIKHandTarget(true, Woman_RightHandRaiseTarget);
                    SyncWomanIKHandTarget(false, Woman_LeftHandRaiseTarget);
                }
                DelayedTrigger(1.5f, () => {
                    SyncWomanIKHandTarget(true, Woman_RightHandRaiseTarget, false);
                    SyncWomanIKHandTarget(false, Woman_LeftHandRaiseTarget, false);
                    DelayedTrigger(0.5f, () => {
                        // 第3次抬手
                        if (useRotation)
                        {
                            SyncWomanIKHandTargetWithRotationOffset(true, Woman_RightHandRaiseTarget, true, rotOffset);
                            SyncWomanIKHandTargetWithRotationOffset(false, Woman_LeftHandRaiseTarget, true, rotOffset);
                        }
                        else
                        {
                            SyncWomanIKHandTarget(true, Woman_RightHandRaiseTarget);
                            SyncWomanIKHandTarget(false, Woman_LeftHandRaiseTarget);
                        }
                        DelayedTrigger(1.5f, () => {
                            SyncWomanIKHandTarget(true, Woman_RightHandRaiseTarget, false);
                            SyncWomanIKHandTarget(false, Woman_LeftHandRaiseTarget, false);

                            // 第3次抬手结束，玩家站起来（之后保持站立）
                            Debug.Log("【State_2】女性玩家站起来");
                            if (PlayerController.Instance != null && PlayerController.Instance.poseController != null)
                            {
                                PlayerController.Instance.poseController.ApplyPose(PlayerPoseController.PlayerPose.Stand);
                            }

                            DelayedTrigger(1, () => {
                                // 只移动相机位置，不切换姿态
                                PlayerController.Instance.MoveCameraToPosition("ZL", () => {
                                    DelayedTrigger(1, () => {
                                        SyncWomanBool("DunXia", true);
                                        DelayedTrigger(2, () => {
                                            SyncWomanBool("DunXia", false);
                                            // 女NPC摸脚完成，玩家保持站立，进入下一步（不调用DX，避免被强制蹲下）
                                            Debug.Log("【State_2】女性玩家保持站立，进入下一步");
                                            SetStep();
                                        });
                                    });
                                }, true);  // 传入skipPose=true跳过姿态切换
                            });
                        });
                    });
                });
            });
        });
    }

    private void ResolvePlayerView()
    {
        if (playerView == null && PlayerController.Instance != null && PlayerController.Instance.controlledCamera != null)
        {
            playerView = PlayerController.Instance.controlledCamera;
        }
    }

    private Quaternion CalculateRotationToPlayer(Vector3 npcPosition)
    {
        if (playerView == null)
        {
            ResolvePlayerView();
            if (playerView == null) return Quaternion.identity;
        }

        Vector3 lookDirection = playerView.position - npcPosition;
        lookDirection.y = 0f;

        if (lookDirection.sqrMagnitude <= 0.0001f) return Quaternion.identity;

        return Quaternion.LookRotation(lookDirection.normalized, Vector3.up);
    }

    private Quaternion CalculateRotationToTarget(Vector3 npcPosition, Vector3 targetPosition)
    {
        Vector3 lookDirection = targetPosition - npcPosition;
        lookDirection.y = 0f;

        if (lookDirection.sqrMagnitude <= 0.0001f) return Quaternion.identity;

        return Quaternion.LookRotation(lookDirection.normalized, Vector3.up);
    }

    public override void OnStart()
    {
        isActiveStep = true;
        base.OnStart();
    }

    public override void OnEnd()
    {
        isActiveStep = false;
        base.OnEnd();
    }

    protected override void SetStep()
    {
        base.SetStep();
        switch (StepIndex)
        {
            case 0:
                bool isWomanPlayer = PublicAtribuite.Instance.CurrentGender == Gender.Woman;

                if (isWomanPlayer)
                {
                    // 女性玩家流程
                    Debug.Log("【State_2】女性玩家流程开始");
                    // 确保女性玩家一开始是坐下的
                    PublicAtribuite.Instance.SetPlayerStand(false);
                    SyncWomanBool("SitDown", false);

                    // 检查是否配置了男性NPC的目标位置
                    if (Male_BehindPlayerTra == null)
                    {
                        Debug.LogWarning("【State_2】Male_BehindPlayerTra 未配置，跳过男性移动，直接执行女性流程");
                        // 直接进入女性流程
                        DelayedTrigger(1.5f, () => {
                            Debug.Log("【State_2】女性NPC开始走到玩家面前");
                            SyncWomanBool("Walk", true);
                            NPC_Woman.MoveToTarget(Woman_Tra1, () => {
                                Debug.Log("【State_2】女性NPC到达玩家面前");
                                SyncWomanBool("Walk", false);
                                StartWomanRaiseHandSequence();
                            });
                        });
                    }
                    else
                    {
                        Debug.Log($"【State_2】男性NPC开始移动，目标: {Male_BehindPlayerTra.name}");
                        SyncMaleBool("Sit", false);
                        DelayedTrigger(1f, () => {
                            if (Male_TransitTra != null)
                            {
                                Debug.Log($"【State_2】男性NPC先走到中转点: {Male_TransitTra.name}");
                                SyncMaleBool("Walk", true);
                                NPC_Male.MoveToTarget(Male_TransitTra, () => {
                                    Debug.Log($"【State_2】男性NPC到达中转点，停下转向");
                                    // 先停下
                                    SyncMaleBool("Walk", false);
                                    // 计算朝向最终目标的方向
                                    maleTransitTargetRotation = CalculateRotationToTarget(
                                        NPC_Male.transform.position,
                                        Male_BehindPlayerTra.position
                                    );
                                    // 启动转向（转向完成后在Update中继续移动）
                                    maleTurningAtTransit = true;
                                }, false);  // matchRotation=false，让转向由我们手动控制
                            }
                            else
                            {
                                Debug.Log($"【State_2】男性NPC直接走到: {Male_BehindPlayerTra.name}");
                                SyncMaleBool("Walk", true);
                                NPC_Male.MoveToTarget(Male_BehindPlayerTra, () => {
                                    Debug.Log("【State_2】男性NPC到达玩家身后");
                                    SyncMaleBool("Walk", false);
                                    OnMaleArrivedBehindPlayer();
                                });
                            }
                        });
                    }
                }
                else
                {
                    // 男性玩家流程
                    SyncMaleBool("Sit", false);
                    DelayedTrigger(1f, () => {
                        SyncMaleBool("Walk", true);
                        NPC_Male.MoveToTarget(MaleTra1, () => {
                            SyncMaleBool("Walk", false);
                            RegisterStepReminder(() => {
                                Vector3 rotOffset = raiseHandRotationOffset;
                                bool useRotation = raiseHandEnableRotation;

                                // 第1次抬手
                                if (useRotation)
                                {
                                    SyncMaleIKHandTargetWithRotationOffset(true, RightHandRaiseTarget, true, rotOffset);
                                    SyncMaleIKHandTargetWithRotationOffset(false, LeftHandRaiseTarget, true, rotOffset);
                                }
                                else
                                {
                                    SyncMaleIKHandTarget(true, RightHandRaiseTarget);
                                    SyncMaleIKHandTarget(false, LeftHandRaiseTarget);
                                }
                                DelayedTrigger(1.5f, () => {
                                    SyncMaleIKHandTarget(true, RightHandRaiseTarget, false);
                                    SyncMaleIKHandTarget(false, LeftHandRaiseTarget, false);
                                    DelayedTrigger(0.5f, () => {
                                        // 第2次抬手
                                        if (useRotation)
                                        {
                                            SyncMaleIKHandTargetWithRotationOffset(true, RightHandRaiseTarget, true, rotOffset);
                                            SyncMaleIKHandTargetWithRotationOffset(false, LeftHandRaiseTarget, true, rotOffset);
                                        }
                                        else
                                        {
                                            SyncMaleIKHandTarget(true, RightHandRaiseTarget);
                                            SyncMaleIKHandTarget(false, LeftHandRaiseTarget);
                                        }
                                        DelayedTrigger(1.5f, () => {
                                            SyncMaleIKHandTarget(true, RightHandRaiseTarget, false);
                                            SyncMaleIKHandTarget(false, LeftHandRaiseTarget, false);

                                            // 肩搭肩IK
                                            SyncMaleIKHeadTarget(Head);
                                            SyncMaleIKHandTarget(true, RightJB);
                                            SyncMaleIKHandTarget(false, LeftJB);
                                            SetPlayerIKHandTargets(true);
                                            DelayedTrigger(3, () =>
                                            {
                                                SyncMaleIKHeadTarget(Head, false);
                                                SyncMaleIKHandTarget(true, RightJB, false);
                                                SyncMaleIKHandTarget(false, LeftJB, false);
                                                SetPlayerIKHandTargets(false);

                                                // 第3次抬手（示意坐下）
                                                if (useRotation)
                                                {
                                                    SyncMaleIKHandTargetWithRotationOffset(true, RightHandRaiseTarget, true, rotOffset);
                                                    SyncMaleIKHandTargetWithRotationOffset(false, LeftHandRaiseTarget, true, rotOffset);
                                                }
                                                else
                                                {
                                                    SyncMaleIKHandTarget(true, RightHandRaiseTarget);
                                                    SyncMaleIKHandTarget(false, LeftHandRaiseTarget);
                                                }
                                                DelayedTrigger(1.5f, () => {
                                                    SyncMaleIKHandTarget(true, RightHandRaiseTarget, false);
                                                    SyncMaleIKHandTarget(false, LeftHandRaiseTarget, false);
                                                    PlayerController.Instance.MoveCameraToPosition("ZX");
                                                    SetStep();
                                                });
                                            });
                                        });
                                    });
                                });
                            });
                        });
                    });
                }
                break;

            case 1:
                DelayedTrigger(2, () => {
                    bool isWoman = PublicAtribuite.Instance.CurrentGender == Gender.Woman;

                    if (isWoman)
                    {
                        SyncWomanBool("SitDown", false);
                        DelayedTrigger(0.8f, () => {
                            femaleTargetRotation = CalculateRotationToTarget(NPC_Woman.transform.position, Woman_InitTra.position);
                            femaleTurningToTarget = true;
                        });
                    }
                    else
                    {
                        SyncMaleBool("Sit", false);
                        DelayedTrigger(0.8f, () => {
                            maleTargetRotation = CalculateRotationToTarget(NPC_Male.transform.position, Male_InitTra.position);
                            maleTurningToTarget = true;
                        });
                    }
                });
                break;

            case 2:
                break;
        }
    }
}