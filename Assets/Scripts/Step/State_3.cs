using UnityEngine;

public class State3 : StepBase
{
    public NPCNavController NPC_Male, NPC_Woman;
    private Animator maleAni, womanAni;
    [Tooltip("新男性角色形象Animator（同步控制）")]
    public Animator maleAni2;
    [Tooltip("新女性角色形象Animator（同步控制）")]
    public Animator womanAni2;
    public Transform Woman_InitTra, Woman_Tra1, Woman_Tr2, TableTra;

    [Header("洗手后的新坐位")]
    [Tooltip("女性NPC洗手完成后坐下的新位置（如果为空则使用Woman_InitTra）")]
    public Transform Woman_AfterWashTra;

    public GameObject Woman_Pen, Table_Pen, XiShouIK,CaShouIK,AnTouIK;

    [Header("转向玩家设置")]
    [Tooltip("NPC转向玩家的速度（度/秒）")]
    public float turnSpeed = 120f;
    [Tooltip("判定转向完成的角度阈值")]
    public float turnCompleteThreshold = 3f;

    [Header("按头IK设置")]
    [Tooltip("按头时手部旋转权重（0-1，越小越自然弯曲）")]
    [Range(0f, 1f)] public float anTouHandRotationWeight = 0.3f;

    // 平滑转向状态
    private bool womanTurningToPlayer;
    private Quaternion womanTargetRotation;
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

    /// <summary>
    /// 获取洗手后女性NPC应坐的位置
    /// 如果配置了Woman_AfterWashTra则使用它，否则使用Woman_InitTra
    /// </summary>
    private Transform GetWomanSitPosition()
    {
        return Woman_AfterWashTra != null ? Woman_AfterWashTra : Woman_InitTra;
    }

    private void Awake()
    {
        maleAni = NPC_Male.GetComponent<Animator>();
        womanAni = NPC_Woman.GetComponent<Animator>();
        // 盆的状态由State_1入场流程控制，这里不初始化
        // Woman_Pen.SetActive(false);
        // Table_Pen.SetActive(true);
        XiShouIK.SetActive(false);
        CaShouIK.SetActive(false);
        AnTouIK.SetActive(false);
    }

    private void Update()
    {
        // 处理女性NPC平滑转向玩家（到达后）
        if (womanTurningToPlayer && NPC_Woman != null)
        {
            float angleDifference = Quaternion.Angle(NPC_Woman.transform.rotation, womanTargetRotation);
            if (angleDifference <= turnCompleteThreshold)
            {
                NPC_Woman.transform.rotation = womanTargetRotation;
                womanTurningToPlayer = false;
                Debug.Log($"【State_3】女性NPC转向玩家完成，角度={NPC_Woman.transform.eulerAngles.y}°");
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

    private void OnWomanTurnComplete()
    {
        // 转向完成后播放坐下动画
        Debug.Log($"【State_3】女性NPC转向完成，播放SitDown动画");
        SyncWomanBool("SitDown", true);
    }

    private void ResolvePlayerView()
    {
        if (playerView == null && PlayerController.Instance != null && PlayerController.Instance.controlledCamera != null)
        {
            playerView = PlayerController.Instance.controlledCamera;
            Debug.Log($"【State_3】playerView设置为 {playerView?.name ?? "null"}");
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

    private void StartWomanTurnToPlayer()
    {
        ResolvePlayerView();
        if (playerView != null)
        {
            womanTargetRotation = CalculateRotationToPlayer(NPC_Woman.transform.position);
            womanTurningToPlayer = true;
            Debug.Log($"【State_3】女性NPC开始转向玩家，目标角度={womanTargetRotation.eulerAngles.y}°");
        }
        else
        {
            Debug.LogWarning("【State_3】playerView为null，直接坐下");
            SyncWomanBool("SitDown", true);
        }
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
        Debug.Log($"【State_3】SetStep执行，StepIndex={StepIndex}");
        switch (StepIndex)
        {
            case 0:
                Debug.Log("【State_3-Case0】开始洗手擦手流程");
                //女性站起
                Debug.Log("【State_3-Case0】女性NPC站起，SitDown=false");
                SyncWomanBool("SitDown", false);
                DelayedTrigger(1.5f, () => {
                    Debug.Log($"【State_3-Case0】延迟1.5秒后，女性NPC走到桌子 {TableTra?.name ?? "null"}，Walk=true");
                    //---------女性走到桌子边端盆（播放端盆IK）------------
                    SyncWomanBool("Walk", true);
                    NPC_Woman.MoveToTarget(TableTra, () => {
                        Debug.Log("【State_3-Case0】女性NPC到达桌子，Walk=false，拿起盆");
                        SyncWomanBool("Walk", false);
                        //--------------拿起盆
                        Woman_Pen.SetActive(true);
                        Table_Pen.SetActive(false);
                        Debug.Log("【State_3-Case0】Woman_Pen激活，Table_Pen禁用");
                        //女性端盆走到男性玩家旁边
                        Debug.Log($"【State_3-Case0】女性NPC端盆走到玩家旁 {Woman_Tra1?.name ?? "null"}，Walk=true");
                        SyncWomanBool("Walk", true);
                        DelayedTrigger(0.3f,()=> {
                            NPC_Woman.MoveToTarget(Woman_Tra1, () => {
                                Debug.Log("【State_3-Case0】女性NPC到达玩家旁，Walk=false，启动洗手IK");
                                SyncWomanBool("Walk", false);
                                //--------------播放男性洗手擦手IK动画
                                XiShouIK.SetActive(true);
                                Debug.Log("【State_3-Case0】XiShouIK激活，洗手动画开始");

                                //等待洗手结束
                                DelayedTrigger(3f, () => {
                                    Debug.Log("【State_3-Case0】洗手动画结束，XiShouIK禁用，启动擦手IK");
                                    XiShouIK.SetActive(false);
                                    CaShouIK.SetActive(true);
                                    //擦手
                                    DelayedTrigger(3f, () => {
                                        Debug.Log("【State_3-Case0】擦手动画结束，CaShouIK禁用");
                                        CaShouIK.SetActive(false);
                                        Debug.Log("【State_3-Case0】进入Case1");
                                        SetStep();
                                    });
                                });
                            });
                        });

                    });


                });

                break;
            case 1:
                bool isWomanPlayer = PublicAtribuite.Instance.CurrentGender == Gender.Woman;
                Debug.Log($"【State_3-Case1】玩家性别: {(isWomanPlayer ? "女性" : "男性")}");

                if (isWomanPlayer)
                {
                    Debug.Log("【State_3-Case1】女性玩家流程：女性NPC放下盆并回位");
                    //放下盆
                    Debug.Log($"【State_3-Case1】女性NPC走到桌子 {TableTra?.name ?? "null"}，Walk=true");
                    SyncWomanBool("Walk", true);
                    NPC_Woman.MoveToTarget(TableTra, () => {
                        Debug.Log("【State_3-Case1】女性NPC到达桌子，放下盆，Walk=false");
                        SyncWomanBool("Walk", false);
                        //---------关闭女性端盆IK动画------------
                        Woman_Pen.SetActive(false);
                        Table_Pen.SetActive(true);
                        Debug.Log("【State_3-Case1】Woman_Pen禁用，Table_Pen激活");
                        DelayedTrigger(0.5f, () => {
                            Debug.Log($"【State_3-Case1】女性NPC回到原位 {Woman_InitTra?.name ?? "null"}，Walk=true");
                            //如果是女玩家，则回到洗手后的位置，到达后转向玩家再坐下
                            Transform womanSitPos = GetWomanSitPosition();
                            Debug.Log($"【State_3-Case1】女性NPC回到位置 {womanSitPos?.name ?? "null"}，Walk=true");
                            SyncWomanBool("Walk", true);
                            NPC_Woman.MoveToTarget(womanSitPos, () => {
                                Debug.Log("【State_3-Case1】女性NPC到达位置，Walk=false，开始转向玩家");
                                SyncWomanBool("Walk", false);

                                // 开始转向玩家，转向完成后坐下
                                StartWomanTurnToPlayer();

                                DelayedTrigger(2f, () => {
                                    Debug.Log("【State_3-Case1】进入Case2");
                                    SetStep();
                                });
                            }, false);
                        });

                    });

                }
                else
                {
                    Debug.Log("【State_3-Case1】男性玩家流程：女性NPC端盆到男玩家位置");
                    //如果是玩家，则端盆到男玩家位置
                    Debug.Log($"【State_3-Case1】女性NPC走到男玩家位置 {Woman_Tr2?.name ?? "null"}，Walk=true");
                    SyncWomanBool("Walk", true);
                    //女性走到男性玩家旁边
                    NPC_Woman.MoveToTarget(Woman_Tr2, () => {
                        Debug.Log("【State_3-Case1】女性NPC到达，Walk=false，等待用户确认洗手");
                        SyncWomanBool("Walk", false);
                        //----男玩家洗手（看是否要加触发）
                        RegisterStepReminder(() => {
                            Debug.Log("【State_3-Case1】用户确认后，等待3秒洗手完成");
                            DelayedTrigger(3f, () => {
                                //男玩家洗完手，女性回到原来位置
                                //放下盆
                                Debug.Log($"【State_3-Case1】女性NPC放下盆走到桌子 {TableTra?.name ?? "null"}，Walk=true");
                                SyncWomanBool("Walk", true);
                                NPC_Woman.MoveToTarget(TableTra, () => {
                                    Debug.Log("【State_3-Case1】女性NPC到达桌子，放下盆");
                                    SyncWomanBool("Walk", false);
                                    //---------关闭女性端盆IK动画------------
                                    Woman_Pen.SetActive(false);
                                    Table_Pen.SetActive(true);
                                    Debug.Log("【State_3-Case1】Woman_Pen禁用，Table_Pen激活");
                                    DelayedTrigger(0.5f, () => {
                                        Transform womanSitPos = GetWomanSitPosition();
                                        Debug.Log($"【State_3-Case1】女性NPC回到位置 {womanSitPos?.name ?? "null"}，Walk=true");
                                        SyncWomanBool("Walk", true);
                                        NPC_Woman.MoveToTarget(womanSitPos, () => {
                                            Debug.Log("【State_3-Case1】女性NPC到达位置，Walk=false，开始转向玩家");
                                            SyncWomanBool("Walk", false);

                                            // 开始转向玩家，转向完成后坐下
                                            StartWomanTurnToPlayer();

                                            DelayedTrigger(2f, () => {
                                                Debug.Log("【State_3-Case1】进入Case2");
                                                SetStep();
                                            });
                                        }, false);
                                    });

                                });
                            });
                        });

                    });
                }
                break;
            case 2:
                Debug.Log("【State_3-Case2】开始按头三下IK动画");
                //------------男性按女性头三下(---IK动画)----------
                // 设置手部旋转权重让手自然弯曲
                var anTouIKController = AnTouIK.GetComponent<UniversalIKController>();
                if (anTouIKController != null)
                {
                    anTouIKController.leftHandRotationWeight = anTouHandRotationWeight;
                    anTouIKController.rightHandRotationWeight = anTouHandRotationWeight;
                    Debug.Log($"【State_3-Case2】手部旋转权重设置为: {anTouHandRotationWeight}");
                }
                AnTouIK.SetActive(true);
                Debug.Log("【State_3-Case2】AnTouIK激活，女性NPC弯腰WanYao触发");
                SyncWomanTrigger("WanYao");
                DelayedTrigger(2f,()=> {
                    Debug.Log("【State_3-Case2】第1次弯腰完成，触发第2次WanYao");
                    SyncWomanTrigger("WanYao");
                    DelayedTrigger(2f, () => {
                        Debug.Log("【State_3-Case2】第2次弯腰完成，触发第3次WanYao");
                        SyncWomanTrigger("WanYao");

                        DelayedTrigger(2f, () => {
                            Debug.Log("【State_3-Case2】第3次弯腰完成，AnTouIK禁用");
                            AnTouIK.SetActive(false);
                            Debug.Log("【State_3-Case2】★★★ 第三步完成 ★★★");
                            OnEnd();
                        });
                    });
                });
                break;
        }
    }
}
