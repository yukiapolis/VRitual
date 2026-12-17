using UnityEngine;

public class State_4 : StepBase
{
    public NPCNavController NPC_Male, NPC_Woman;
    private Animator maleAni, womanAni;
    [Tooltip("新男性角色形象Animator（同步控制）")]
    public Animator maleAni2;
    [Tooltip("新女性角色形象Animator（同步控制）")]
    public Animator womanAni2;
    public Transform Woman_InitTra, Woman_Tra1, Woman_Tra2,TableTra;

    [Header("喂饭后的新坐位")]
    [Tooltip("女性NPC喂饭完成后坐下的新位置（如果为空则使用Woman_InitTra）")]
    public Transform Woman_AfterFeedTra;

    public GameObject Table_Wan, Woman_Wan, AnTouIK;
    public GrabItem FanHe_Grab;

    [Header("转向玩家设置")]
    [Tooltip("NPC转向玩家的速度（度/秒）")]
    public float turnSpeed = 120f;
    [Tooltip("判定转向完成的角度阈值")]
    public float turnCompleteThreshold = 3f;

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

    private void Awake()
    {
        maleAni = NPC_Male.GetComponent<Animator>();
        womanAni = NPC_Woman.GetComponent<Animator>();
        Table_Wan.SetActive(true);
        Woman_Wan.SetActive(false);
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
                Debug.Log($"【State_4】女性NPC转向玩家完成，角度={NPC_Woman.transform.eulerAngles.y}°");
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
        Debug.Log($"【State_4】女性NPC转向完成，播放SitDown动画");
        SyncWomanBool("SitDown", true);
    }

    private void ResolvePlayerView()
    {
        if (playerView == null && PlayerController.Instance != null && PlayerController.Instance.controlledCamera != null)
        {
            playerView = PlayerController.Instance.controlledCamera;
            Debug.Log($"【State_4】playerView设置为 {playerView?.name ?? "null"}");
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
            Debug.Log($"【State_4】女性NPC开始转向玩家，目标角度={womanTargetRotation.eulerAngles.y}°");
        }
        else
        {
            Debug.LogWarning("【State_4】playerView为null，直接坐下");
            SyncWomanBool("SitDown", true);
        }
    }

    /// <summary>
    /// 获取喂饭后女性NPC应坐的位置
    /// 如果配置了Woman_AfterFeedTra则使用它，否则使用Woman_InitTra
    /// </summary>
    private Transform GetWomanSitPosition()
    {
        return Woman_AfterFeedTra != null ? Woman_AfterFeedTra : Woman_InitTra;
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
        Debug.Log($"【State_4】SetStep执行，StepIndex={StepIndex}");
        switch (StepIndex)
        {
            case 0:
                Debug.Log("【State_4-Case0】开始喂食物流程");
                //女性站起
                Debug.Log("【State_4-Case0】女性NPC站起，SitDown=false");
                SyncWomanBool("SitDown", false);
                DelayedTrigger(1.5f, () => {
                    Debug.Log($"【State_4-Case0】延迟1.5秒后，女性NPC走到桌子 {TableTra?.name ?? "null"}，Walk=true");
                    //---------拿碗和勺子（IK动画）------------

                    SyncWomanBool("Walk", true);
                    //女性走到男性旁边
                    NPC_Woman.MoveToTarget(TableTra, () => {
                        Debug.Log("【State_4-Case0】女性NPC到达桌子，Walk=false，拿碗");
                        SyncWomanBool("Walk", false);
                        //--------------拿取碗动画IK
                        Table_Wan.SetActive(false);
                        Woman_Wan.SetActive(true);
                        Debug.Log("【State_4-Case0】Table_Wan禁用，Woman_Wan激活");

                        //女性拿碗走到男性玩家旁边
                        Debug.Log($"【State_4-Case0】女性NPC拿碗走到玩家旁 {Woman_Tra1?.name ?? "null"}，Walk=true");
                        SyncWomanBool("Walk", true);
                        DelayedTrigger(0.3f, () => {
                            NPC_Woman.MoveToTarget(Woman_Tra1, () => {
                                Debug.Log("【State_4-Case0】女性NPC到达玩家旁，Walk=false，开始喂食动画Eat=true");
                                SyncWomanBool("Walk", false);
                                //--------------播放喂男性食物IK动画
                                Woman_Wan.GetComponent<Animator>().SetBool("Eat",true);

                                //等待喂食物
                                DelayedTrigger(9f, () => {
                                    Debug.Log("【State_4-Case0】喂食动画持续9秒结束，Eat=false");
                                    Woman_Wan.GetComponent<Animator>().SetBool("Eat", false);
                                    DelayedTrigger(1f, () => {
                                        Debug.Log("【State_4-Case0】进入Case1");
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
                Debug.Log($"【State_4-Case1】玩家性别: {(isWomanPlayer ? "女性" : "男性")}");

                if (isWomanPlayer)
                {
                    Debug.Log("【State_4-Case1】女性玩家流程：玩家自己拿碗吃");
                    Debug.Log($"【State_4-Case1】女性NPC走到玩家位置 {Woman_Tra2?.name ?? "null"}，Walk=true");
                    SyncWomanBool("Walk", true);
                    //女性走到男性旁边
                    NPC_Woman.MoveToTarget(Woman_Tra2, () => {
                        Debug.Log("【State_4-Case1】女性NPC到达，Walk=false，启动Grab交互");
                        SyncWomanBool("Walk", false);
                        //--------------女性玩家自己拿碗来吃
                        FanHe_Grab.Open(()=> {
                            Debug.Log("【State_4-Case1】Grab交互开始，Basin禁用");
                            Woman_Wan.GetComponent<Basin>().enabled = false;
                        },()=> {
                            Debug.Log("【State_4-Case1】Grab交互结束，Basin激活");
                            Woman_Wan.GetComponent<Basin>().enabled = true;
                            Debug.Log("【State_4-Case1】进入Case2");
                            SetStep();
                        });
                    });
                }
                else
                {
                    Debug.Log("【State_4-Case1】男性玩家流程：NPC继续喂食");
                    Debug.Log($"【State_4-Case1】女性NPC走到玩家位置 {Woman_Tra2?.name ?? "null"}，Walk=true");
                    SyncWomanBool("Walk", true);
                    //女性走到男性旁边
                    NPC_Woman.MoveToTarget(Woman_Tra2, () => {
                        Debug.Log("【State_4-Case1】女性NPC到达，Walk=false，等待用户确认");
                        SyncWomanBool("Walk", false);
                        RegisterStepReminder(() => {
                            Debug.Log("【State_4-Case1】用户确认后，开始喂食动画Eat=true");
                            //--------------播放喂食物IK动画
                            //--------------播放喂男性食物IK动画
                            Woman_Wan.GetComponent<Animator>().SetBool("Eat", true);

                            //等待喂食物
                            DelayedTrigger(9f, () =>
                            {
                                Debug.Log("【State_4-Case1】喂食动画持续9秒结束，Eat=false");
                                Woman_Wan.GetComponent<Animator>().SetBool("Eat", false);
                                Debug.Log("【State_4-Case1】进入Case2");
                                SetStep();
                            });
                        });

                    });
                }
                break;
            case 2:
                Debug.Log("【State_4-Case2】女性NPC放下碗并回位");
                Debug.Log($"【State_4-Case2】女性NPC走到桌子 {TableTra?.name ?? "null"}，Walk=true");
                //放下盆
                SyncWomanBool("Walk", true);
                NPC_Woman.MoveToTarget(TableTra, () => {
                    Debug.Log("【State_4-Case2】女性NPC到达桌子，Walk=false，放下碗");
                    SyncWomanBool("Walk", false);
                    //---------关闭女性拿碗IK动画------------

                    Table_Wan.SetActive(true);
                    Woman_Wan.SetActive(false);
                    Debug.Log("【State_4-Case2】Table_Wan激活，Woman_Wan禁用");
                    DelayedTrigger(0.5f, () => {
                        Transform womanSitPos = GetWomanSitPosition();
                        Debug.Log($"【State_4-Case2】女性NPC回到位置 {womanSitPos?.name ?? "null"}，Walk=true");
                        SyncWomanBool("Walk", true);
                        NPC_Woman.MoveToTarget(womanSitPos, () => {
                            Debug.Log("【State_4-Case2】女性NPC到达位置，Walk=false，开始转向玩家");
                            SyncWomanBool("Walk", false);

                            // 开始转向玩家，转向完成后坐下
                            StartWomanTurnToPlayer();

                            DelayedTrigger(2f, () => {
                                Debug.Log("【State_4-Case2】进入Case3");
                                SetStep();
                            });
                        }, false);
                    });

                });
                break;
            case 3:
                Debug.Log("【State_4-Case3】开始按头三下IK动画");
                //------------男性按女性头三下(---IK动画)----------
                AnTouIK.SetActive(true);
                Debug.Log("【State_4-Case3】AnTouIK激活，女性NPC弯腰WanYao触发");
                SyncWomanTrigger("WanYao");
                DelayedTrigger(2f, () => {
                    Debug.Log("【State_4-Case3】第1次弯腰完成，触发第2次WanYao");
                    SyncWomanTrigger("WanYao");
                    DelayedTrigger(2f, () => {
                        Debug.Log("【State_4-Case3】第2次弯腰完成，触发第3次WanYao");
                        SyncWomanTrigger("WanYao");

                        DelayedTrigger(2f, () => {
                            Debug.Log("【State_4-Case3】第3次弯腰完成，AnTouIK禁用");
                            AnTouIK.SetActive(false);
                            Debug.Log("【State_4-Case3】★★★ 第四步完成 ★★★");
                            OnEnd();
                        });
                    });
                });
                break;
        }
    }
}