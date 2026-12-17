using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class State_5 : StepBase
{
    public NPCNavController NPC_Male, NPC_Woman;
    private Animator maleAni, womanAni;
    public Animator maleAni2, womanAni2;
    public Transform Woman_InitTra, Woman_Tra1, Woman_Tra2, TableTra;

    [Header("喂水后的新坐位")]
    public Transform Woman_AfterWaterTra;

    public GameObject Table_ShuiBei, Woman_ShuiBei, AnTouIK;
    public GrabItem ShuiBei_Grab;

    [Header("饭盒引用（用于确保放下）")]
    public GameObject Table_Wan, Woman_Wan;

    [Header("转向玩家设置")]
    public float turnSpeed = 120f;
    public float turnCompleteThreshold = 3f;

    private bool womanTurningToPlayer;
    private Quaternion womanTargetRotation;
    private Transform playerView;
    private bool isActiveStep;
    private bool isWaitingForGrab;
    private Action pendingGrabUngrabAction;

    /// <summary>
    /// 是否正在等待玩家交互（用于阻止StepController直接跳过）
    /// </summary>
    public bool IsWaitingForInteraction => isWaitingForGrab;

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
    /// 水杯回到桌子上（立即执行）
    /// </summary>
    private void PutCupOnTable()
    {
        if (Table_ShuiBei != null) Table_ShuiBei.SetActive(true);
        if (Woman_ShuiBei != null) Woman_ShuiBei.SetActive(false);
    }

    private void Awake()
    {
        maleAni = NPC_Male.GetComponent<Animator>();
        womanAni = NPC_Woman.GetComponent<Animator>();
        Table_ShuiBei.SetActive(true);
        Woman_ShuiBei.SetActive(false);
        AnTouIK.SetActive(false);
    }

    private void Update()
    {
        // 监听跳过键（X键），当正在等待Grab交互时，模拟Grab完成
        if (isWaitingForGrab && pendingGrabUngrabAction != null)
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.xKey.wasPressedThisFrame)
#else
            if (Input.GetKeyDown(KeyCode.X))
#endif
            {
                // 立即将水杯放到桌子上
                PutCupOnTable();
                // 模拟Grab完成，触发回调进入Case 2
                ShuiBei_Grab.SimulateUngrab();
                isWaitingForGrab = false;
                pendingGrabUngrabAction = null;
                return;
            }
        }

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

    private void OnWomanTurnComplete()
    {
        SyncWomanBool("SitDown", true);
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

    private void StartWomanTurnToPlayer()
    {
        ResolvePlayerView();
        if (playerView != null)
        {
            womanTargetRotation = CalculateRotationToPlayer(NPC_Woman.transform.position);
            womanTurningToPlayer = true;
        }
        else
        {
            SyncWomanBool("SitDown", true);
        }
    }

    private Transform GetWomanSitPosition()
    {
        return Woman_AfterWaterTra != null ? Woman_AfterWaterTra : Woman_InitTra;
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
                SyncWomanBool("SitDown", false);
                DelayedTrigger(1.5f, () => {
                    SyncWomanBool("Walk", true);
                    NPC_Woman.MoveToTarget(TableTra, () => {
                        SyncWomanBool("Walk", false);
                        // 放下饭盒
                        if (Table_Wan != null) Table_Wan.SetActive(true);
                        if (Woman_Wan != null) Woman_Wan.SetActive(false);
                        // 拿起水杯
                        Table_ShuiBei.SetActive(false);
                        Woman_ShuiBei.SetActive(true);

                        SyncWomanBool("Walk", true);
                        DelayedTrigger(0.3f, () => {
                            NPC_Woman.MoveToTarget(Woman_Tra1, () => {
                                SyncWomanBool("Walk", false);
                                Woman_ShuiBei.GetComponent<Animator>().SetBool("Eat", true);

                                DelayedTrigger(6f, () => {
                                    Woman_ShuiBei.GetComponent<Animator>().SetBool("Eat", false);
                                    DelayedTrigger(1f, () => {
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

                if (isWomanPlayer)
                {
                    SyncWomanBool("Walk", true);
                    NPC_Woman.MoveToTarget(Woman_Tra2, () => {
                        SyncWomanBool("Walk", false);

                        // 定义Grab完成后的回调
                        Action grabCompleteAction = () => {
                            isWaitingForGrab = false;
                            pendingGrabUngrabAction = null;
                            Woman_ShuiBei.GetComponent<Basin>().enabled = true;
                            SetStep(); // 进入Case 2：放水杯回位
                        };

                        isWaitingForGrab = true;
                        pendingGrabUngrabAction = grabCompleteAction;

                        ShuiBei_Grab.Open(() => {
                            Woman_ShuiBei.GetComponent<Basin>().enabled = false;
                        }, grabCompleteAction);
                    });
                }
                else
                {
                    SyncWomanBool("Walk", true);
                    NPC_Woman.MoveToTarget(Woman_Tra2, () => {
                        SyncWomanBool("Walk", false);
                        RegisterStepReminder(() => {
                            Woman_ShuiBei.GetComponent<Animator>().SetBool("Eat", true);
                            DelayedTrigger(6f, () => {
                                Woman_ShuiBei.GetComponent<Animator>().SetBool("Eat", false);
                                SetStep();
                            });
                        });
                    });
                }
                break;

            case 2:
                // 确保水杯在NPC手中正确位置（Grab结束后可能位置错乱）
                if (ShuiBei_Grab != null)
                {
                    // 获取水杯的正确父对象（Woman_ShuiBei）
                    Transform cupParent = Woman_ShuiBei != null ? Woman_ShuiBei.transform : null;
                    if (cupParent != null && ShuiBei_Grab.transform.parent != cupParent)
                    {
                        ShuiBei_Grab.transform.SetParent(cupParent);
                        ShuiBei_Grab.transform.localPosition = Vector3.zero;
                        ShuiBei_Grab.transform.localRotation = Quaternion.identity;
                    }
                }
                // 确保NPC手中的水杯是激活状态
                if (Woman_ShuiBei != null) Woman_ShuiBei.SetActive(true);
                if (Table_ShuiBei != null) Table_ShuiBei.SetActive(false);

                SyncWomanBool("Walk", true);
                NPC_Woman.MoveToTarget(TableTra, () => {
                    SyncWomanBool("Walk", false);

                    // 放下水杯：桌上的显示，NPC手中的隐藏
                    if (Table_ShuiBei != null) Table_ShuiBei.SetActive(true);
                    if (Woman_ShuiBei != null) Woman_ShuiBei.SetActive(false);
                    DelayedTrigger(0.5f, () => {
                        Transform womanSitPos = GetWomanSitPosition();
                        SyncWomanBool("Walk", true);
                        NPC_Woman.MoveToTarget(womanSitPos, () => {
                            SyncWomanBool("Walk", false);
                            StartWomanTurnToPlayer();

                            DelayedTrigger(2f, () => {
                                SetStep();
                            });
                        }, false);
                    });
                });
                break;

            case 3:
                AnTouIK.SetActive(true);
                SyncWomanTrigger("WanYao");
                DelayedTrigger(2f, () => {
                    SyncWomanTrigger("WanYao");
                    DelayedTrigger(2f, () => {
                        SyncWomanTrigger("WanYao");
                        DelayedTrigger(2f, () => {
                            AnTouIK.SetActive(false);
                            OnEnd();
                        });
                    });
                });
                break;
        }
    }
}