using System.Collections.Generic;
using UnityEngine;

public class State_6 : StepBase
{
    public NPCNavController NPC_Male, NPC_Woman;
    private Animator maleAni, womanAni;
    [Tooltip("新男性角色形象Animator（同步控制）")]
    public Animator maleAni2;
    [Tooltip("新女性角色形象Animator（同步控制）")]
    public Animator womanAni2;
    public Transform Male_InitTra, MaleTra1, Woman_InitTra, Woman_Tra1, Leave_Male,Leave_Woman, TableTra;
    public UniversalIKController MaleIK;
    [Tooltip("新男性角色IK组件（同步控制）")]
    public UniversalIKController MaleIK2;
    public Transform Head, LeftJB, RightJB;

    [Header("NPC抬手示意IK目标")]
    [Tooltip("NPC左手抬起目标位置（示意玩家站起来）")]
    public Transform LeftHandRaiseTarget;
    [Tooltip("NPC右手抬起目标位置（示意玩家站起来）")]
    public Transform RightHandRaiseTarget;
    [Tooltip("抬手时是否启用旋转权重（让手掌朝上需要启用）")]
    public bool raiseHandEnableRotation = true;
    [Tooltip("抬手时手掌朝上的额外旋转角度（度）")]
    public Vector3 raiseHandRotationOffset = new Vector3(0, 0, 90);

    [Header("玩家IK设置")]
    [Tooltip("玩家IK控制器（用于玩家手搭NPC肩膀等交互）")]
    public UniversalIKController PlayerIK;
    [Tooltip("玩家左手IK目标（搭在NPC肩膀上）")]
    public Transform PlayerLeftHandTarget;
    [Tooltip("玩家右手IK目标（搭在NPC肩膀上）")]
    public Transform PlayerRightHandTarget;
    [Tooltip("玩家IK是否启用旋转权重（关闭则手腕由动画自然控制，避免反转）")]
    public bool playerIKEnableRotation = false;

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

    /// <summary>
    /// 同步设置男性IK头部目标
    /// </summary>
    private void SyncMaleIKHeadTarget(Transform target, bool enable = true)
    {
        MaleIK.SetHeadTarget(target, enable);
        if (MaleIK2 != null) MaleIK2.SetHeadTarget(target, enable);
    }

    /// <summary>
    /// 同步设置男性IK手部目标（启用旋转权重）
    /// </summary>
    /// <param name="isRight">是否右手</param>
    private void SyncMaleIKHandTarget(bool isRight, Transform target, bool enable = true)
    {
        MaleIK.SetHandTarget(isRight, target, enable);
        if (MaleIK2 != null) MaleIK2.SetHandTarget(isRight, target, enable);
    }

    /// <summary>
    /// 同步设置男性IK手部目标，并应用旋转偏移（如手掌朝上）
    /// </summary>
    private void SyncMaleIKHandTargetWithRotationOffset(bool isRight, Transform target, bool enable, Vector3 rotationOffset)
    {
        MaleIK.SetHandTargetWithRotationOffset(isRight, target, enable, rotationOffset);
        if (MaleIK2 != null) MaleIK2.SetHandTargetWithRotationOffset(isRight, target, enable, rotationOffset);
    }

    /// <summary>
    /// 设置玩家IK手部目标（玩家手搭在NPC肩膀上）
    /// </summary>
    private void SetPlayerIKHandTargets(bool enable = true)
    {
        if (PlayerIK == null)
        {
            PlayerIK = PlayerController.Instance?.playerIK;
            Debug.Log($"【State_6】PlayerIK从PlayerController获取: {(PlayerIK != null ? PlayerIK.name : "null")}");
        }

        if (PlayerIK != null)
        {
            float rotWeight = playerIKEnableRotation ? 1f : 0f;
            PlayerIK.SetHandTarget(false, PlayerLeftHandTarget, enable, rotWeight); // 左手
            PlayerIK.SetHandTarget(true, PlayerRightHandTarget, enable, rotWeight);  // 右手
            Debug.Log($"【State_6】玩家IK设置: LeftHand={PlayerLeftHandTarget?.name ?? "null"}, RightHand={PlayerRightHandTarget?.name ?? "null"}, enable={enable}, rotationWeight={rotWeight}");
        }
        else
        {
            Debug.LogWarning("【State_6】PlayerIK为null，无法设置玩家IK");
        }
    }

    public List<GameObject> HideList;
    public GameObject Woman_Pen;

    [Header("转向玩家设置")]
    [Tooltip("NPC转向玩家的速度（度/秒）")]
    public float turnSpeed = 120f;
    [Tooltip("判定转向完成的角度阈值")]
    public float turnCompleteThreshold = 3f;

    // 平滑转向状态
    private bool maleTurningToPlayer;
    private bool maleTurningToTarget;
    private bool womanTurningToPlayer;
    private Quaternion maleTargetRotation;
    private Quaternion womanTargetRotation;
    private Transform playerView;
    private bool isActiveStep;

    private void Awake()
    {
        maleAni = NPC_Male.GetComponent<Animator>();
        womanAni = NPC_Woman.GetComponent<Animator>();
    }

    private void Update()
    {
        // 处理男性NPC转向目标位置（准备走路）
        if (maleTurningToTarget && NPC_Male != null)
        {
            float angleDifference = Quaternion.Angle(NPC_Male.transform.rotation, maleTargetRotation);
            if (angleDifference <= turnCompleteThreshold)
            {
                NPC_Male.transform.rotation = maleTargetRotation;
                maleTurningToTarget = false;
                // 转向完成后开始走路
                SyncMaleBool("Walk", true);
                NPC_Male.MoveToTarget(Male_InitTra, () => {
                    SyncMaleBool("Walk", false);

                    // 开始转向玩家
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

        // 处理男性NPC平滑转向玩家（到达后）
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

        // 处理女性NPC平滑转向玩家（到达后）
        if (womanTurningToPlayer && NPC_Woman != null)
        {
            float angleDifference = Quaternion.Angle(NPC_Woman.transform.rotation, womanTargetRotation);
            if (angleDifference <= turnCompleteThreshold)
            {
                NPC_Woman.transform.rotation = womanTargetRotation;
                womanTurningToPlayer = false;
                OnWomanTurnComplete();
            }
            else
            {
                NPC_Woman.transform.rotation = Quaternion.RotateTowards(
                    NPC_Woman.transform.rotation,
                    womanTargetRotation,
                    turnSpeed * Time.deltaTime
                );
            }
        }
    }

    private void OnMaleTurnComplete()
    {
        SyncMaleBool("Sit", true);

        DelayedTrigger(3f, () => {
            SetStep();
        });
    }

    private void OnWomanTurnComplete()
    {
        SyncWomanBool("SitDown", true);

        DelayedTrigger(3f, () => {
            SetStep();
        });
    }

    private void ResolvePlayerView()
    {
        if (playerView == null && PlayerController.Instance != null && PlayerController.Instance.controlledCamera != null)
        {
            playerView = PlayerController.Instance.controlledCamera;
            Debug.Log($"【State_6】playerView设置为 {playerView?.name ?? "null"}");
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

    private Quaternion CalculateRotationToTarget(Vector3 npcPosition, Vector3 targetPosition)
    {
        Vector3 lookDirection = targetPosition - npcPosition;
        lookDirection.y = 0f;

        if (lookDirection.sqrMagnitude <= 0.0001f)
        {
            return Quaternion.identity;
        }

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
        Debug.Log($"【State_6】SetStep执行，StepIndex={StepIndex}");
        switch (StepIndex)
        {
            case 0:
                bool isWomanPlayer = PublicAtribuite.Instance.CurrentGender == Gender.Woman;
                Debug.Log($"【State_6-Case0】开始结束引导流程，玩家性别: {(isWomanPlayer ? "女性" : "男性")}");

                if (isWomanPlayer)
                {
                    Debug.Log("【State_6-Case0】女性玩家流程开始");
                    //女性站起
                    Debug.Log("【State_6-Case0】女性NPC站起，SitDown=false");
                    SyncWomanBool("SitDown", false);
                    DelayedTrigger(1.5f, () => {
                        Debug.Log($"【State_6-Case0】延迟1.5秒后，女性NPC走到玩家旁 {Woman_Tra1?.name ?? "null"}，Walk=true");
                        //女性走到玩家旁
                        SyncWomanBool("Walk", true);
                        NPC_Woman.MoveToTarget(Woman_Tra1, () => {
                            Debug.Log("【State_6-Case0】女性NPC到达，Walk=false，播放TaiShou引导动画");
                            SyncWomanBool("Walk", false);
                            //女性引导玩家起身
                            SyncWomanTrigger("TaiShou");
                            DelayedTrigger(1, () => {
                                Debug.Log("【State_6-Case0】玩家站立ZL");
                                PlayerController.Instance.MoveCameraToPosition("ZL", () => {
                                    DelayedTrigger(1, () => {
                                        Debug.Log("【State_6-Case0】女性NPC触脚动作，DunXia=true");
                                        //女性触脚动作
                                        SyncWomanBool("DunXia", true);
                                        DelayedTrigger(2, () => {
                                            Debug.Log("【State_6-Case0】女性NPC触脚结束，DunXia=false，玩家蹲下DX");
                                            SyncWomanBool("DunXia", false);
                                            //玩家蹲下
                                            PlayerController.Instance.MoveCameraToPosition("DX");
                                            Debug.Log("【State_6-Case0】进入Case1");
                                            SetStep();
                                        });
                                    });
                                });
                            });

                        });
                    });
                }
                else
                {
                    Debug.Log("【State_6-Case0】★★★ 男性玩家流程开始 ★★★");
                    //男性站起来走到玩家前面
                    Debug.Log("【State_6-Case0】男性NPC站起，Sit=false");
                    SyncMaleBool("Sit", false);
                    DelayedTrigger(1f, () => {
                        Debug.Log($"【State_6-Case0】延迟1秒后，男性NPC走到玩家前 {MaleTra1?.name ?? "null"}，Walk=true");
                        SyncMaleBool("Walk", true);
                        NPC_Male.MoveToTarget(MaleTra1, () => {
                            Debug.Log("【State_6-Case0】男性NPC到达，Walk=false，等待用户确认");
                            SyncMaleBool("Walk", false);
                            RegisterStepReminder(() => {
                                Debug.Log("【State_6-Case0】用户确认后，开始抬手示意IK动画");

                                Vector3 rotOffset = raiseHandRotationOffset;
                                bool useRotation = raiseHandEnableRotation;
                                //--------------第1次抬手示意（手掌朝上）------------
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
                                Debug.Log($"【State_6-Case0】第1次抬手: LeftHand={LeftHandRaiseTarget?.name ?? "null"}, RightHand={RightHandRaiseTarget?.name ?? "null"}, useRotation={useRotation}, rotationOffset={rotOffset}");
                                DelayedTrigger(1.5f, () => {
                                    //--------------第1次放下手------------
                                    SyncMaleIKHandTarget(true, RightHandRaiseTarget, false);
                                    SyncMaleIKHandTarget(false, LeftHandRaiseTarget, false);
                                    Debug.Log("【State_6-Case0】第1次放下手");
                                    DelayedTrigger(0.5f, () => {
                                        //--------------第2次抬手示意------------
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
                                        Debug.Log($"【State_6-Case0】第2次抬手, useRotation={useRotation}");
                                        DelayedTrigger(1.5f, () => {
                                            //--------------第2次放下手------------
                                            SyncMaleIKHandTarget(true, RightHandRaiseTarget, false);
                                            SyncMaleIKHandTarget(false, LeftHandRaiseTarget, false);
                                            Debug.Log("【State_6-Case0】第2次放下手，开始肩搭肩头对头IK动画");

                                            //--------------播放IK肩搭肩头对头动作------------
                                            SyncMaleIKHeadTarget(Head);
                                            SyncMaleIKHandTarget(true, RightJB);
                                            SyncMaleIKHandTarget(false, LeftJB);
                                            Debug.Log($"【State_6-Case0】IK目标设置: Head={Head?.name ?? "null"}, RightJB={RightJB?.name ?? "null"}, LeftJB={LeftJB?.name ?? "null"}");
                                            //--------------玩家手搭NPC肩膀IK------------
                                            SetPlayerIKHandTargets(true);
                                            DelayedTrigger(3, () =>
                                            {
                                                Debug.Log("【State_6-Case0】肩搭肩IK结束，开始抬手示意坐下");
                                                //------------关闭IK肩搭肩头对头动作------------
                                                SyncMaleIKHeadTarget(Head, false);
                                                SyncMaleIKHandTarget(true, RightJB, false);
                                                SyncMaleIKHandTarget(false, LeftJB, false);
                                                //------------关闭玩家IK------------
                                                SetPlayerIKHandTargets(false);

                                                //--------------抬手示意坐下------------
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
                                                Debug.Log("【State_6-Case0】抬手示意坐下");
                                                DelayedTrigger(1.5f, () => {
                                                    //--------------放下手------------
                                                    SyncMaleIKHandTarget(true, RightHandRaiseTarget, false);
                                                    SyncMaleIKHandTarget(false, LeftHandRaiseTarget, false);
                                                    Debug.Log("【State_6-Case0】放下手，玩家坐姿ZX，进入Case1");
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
                        // 女性：走到位置 → 到达 → 转向玩家 → 坐下
                        SyncWomanBool("Walk", true);
                        NPC_Woman.MoveToTarget(Woman_InitTra, () =>
                        {
                            SyncWomanBool("Walk", false);

                            // 开始转向玩家，转向完成后坐下
                            ResolvePlayerView();
                            if (playerView != null)
                            {
                                womanTargetRotation = CalculateRotationToPlayer(NPC_Woman.transform.position);
                                womanTurningToPlayer = true;
                            }
                            else
                            {
                                SyncWomanBool("SitDown", true);
                                DelayedTrigger(3f, () => {
                                    SetStep();
                                });
                            }
                        }, false);
                    }
                    else
                    {
                        // 男性：站起 → 转向目标 → 走路 → 到达 → 转向玩家 → 坐下
                        SyncMaleBool("Sit", false);

                        // 延迟后开始转向目标位置
                        DelayedTrigger(0.8f, () => {
                            // 计算转向目标位置的角度
                            maleTargetRotation = CalculateRotationToTarget(NPC_Male.transform.position, Male_InitTra.position);
                            maleTurningToTarget = true;
                        });
                    }
                });
                break;
            case 2:
                Debug.Log("【State_6-Case2】★★★ 开始离场动作 ★★★");
                //男性先站起来离开
                Debug.Log("【State_6-Case2】男性NPC站起，Sit=false");
                SyncMaleBool("Sit", false);
                DelayedTrigger(1f, () =>
                {
                    Debug.Log($"【State_6-Case2】男性NPC走到离场点 {Leave_Male?.name ?? "null"}，Walk=true");
                    SyncMaleBool("Walk", true);
                    NPC_Male.MoveToTarget(Leave_Male, () =>
                    {
                        Debug.Log("【State_6-Case2】男性NPC到达离场点，Walk=false");
                        SyncMaleBool("Walk", false);
                    });
                });
                //女性拿物品后离开
                Debug.Log("【State_6-Case2】女性NPC站起，SitDown=false");
                //女性站起
                SyncWomanBool("SitDown", false);
                DelayedTrigger(2f, () => {
                    Debug.Log($"【State_6-Case2】女性NPC走到桌子 {TableTra?.name ?? "null"}，Walk=true");
                    //---------女性走到桌子边端盆（播放端盆IK）------------
                    SyncWomanBool("Walk", true);
                    NPC_Woman.MoveToTarget(TableTra, () => {
                        Debug.Log("【State_6-Case2】女性NPC到达桌子，Walk=false，拿起盆");
                        SyncWomanBool("Walk", false);
                        //--------------拿起盆
                        Woman_Pen.SetActive(true);
                        Debug.Log($"【State_6-Case2】Woman_Pen激活，隐藏HideList中的{HideList?.Count ?? 0}个物体");
                        foreach (var go in HideList)
                        {
                            go.SetActive(false);
                        }
                        //女性端盆走到男性玩家旁边
                        Debug.Log($"【State_6-Case2】女性NPC端盆走到离场点 {Leave_Woman?.name ?? "null"}，Walk=true");
                        SyncWomanBool("Walk", true);
                        DelayedTrigger(0.3f, () => {
                            NPC_Woman.MoveToTarget(Leave_Woman, () => {
                                Debug.Log("【State_6-Case2】女性NPC到达离场点，Walk=false");
                                SyncWomanBool("Walk", false);
                                Debug.Log("【State_6-Case2】进入Case3");
                                SetStep();
                            });
                        });

                    });


                });
                break;
            case 3:
                Debug.Log("【State_6-Case3】★★★ 全部流程完成，加载Select场景 ★★★");
                SceneNotify.Instance.LoadScene("Select");
                break;
        }
    }
}