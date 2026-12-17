using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class GrabItem : XRGrabInteractable
{
    private Transform parentTra;
    private Vector3 localPosition;
    private Quaternion localQuaternion;
    private Collider _collider;
    private Action _grabAction, _ungrabAction;
    public bool IsAction = true;

    [Header("测试设置")]
    [Tooltip("是否启用键盘模拟Grab（测试用）")]
    public bool enableKeyboardSimulate = true;
    [Tooltip("模拟Grab的按键（默认H键）")]
    public KeyCode simulateKey = KeyCode.H;
    [Tooltip("当前是否处于Grab状态（只读）")]
    [SerializeField] private bool isSimulatedGrabbing = false;

    protected override void Awake()
    {
        base.Awake();
        parentTra = transform.parent;
        localPosition = transform.localPosition;
        localQuaternion = transform.localRotation;
        if (IsAction)
        {
            _collider = GetComponent<Collider>();
            _collider.isTrigger = true;
        }
    }

    private float _debugTimer = 0f;

    private void Update()
    {
        // 每秒输出一次调试信息，确认Update正在运行
        _debugTimer += Time.deltaTime;
        if (_debugTimer >= 1f)
        {
            _debugTimer = 0f;
            if (enableKeyboardSimulate)
            {
                Debug.Log($"【GrabItem】Update运行中，gameObject={gameObject.name}, active={gameObject.activeSelf}, enabled={enabled}, _grabAction={(_grabAction != null ? "已设置" : "null")}, isSimulatedGrabbing={isSimulatedGrabbing}");
            }
        }

        // 键盘模拟Grab操作（测试用）
        if (enableKeyboardSimulate && _grabAction != null)
        {
            bool keyPressed = false;

#if ENABLE_INPUT_SYSTEM
            // 使用新输入系统
            if (Keyboard.current != null)
            {
                keyPressed = Keyboard.current.hKey.wasPressedThisFrame;
            }
#else
            // 使用旧输入系统
            keyPressed = Input.GetKeyDown(simulateKey);
#endif

            if (keyPressed && !isSimulatedGrabbing)
            {
                isSimulatedGrabbing = true;
                Debug.Log($"【GrabItem】键盘模拟Grab开始");
                _grabAction?.Invoke();
            }
            else if (keyPressed && isSimulatedGrabbing)
            {
                isSimulatedGrabbing = false;
                Debug.Log($"【GrabItem】键盘模拟Grab结束");
                transform.localPosition = localPosition;
                transform.localRotation = localQuaternion;
                _ungrabAction?.Invoke();
            }
        }
    }

    public void Open(Action grabAction, Action ungrabAction)
    {
        if (IsAction)
        {
            _grabAction = grabAction;
            _ungrabAction = ungrabAction;
            _collider.isTrigger = false;
            isSimulatedGrabbing = false;
        }
    }

    /// <summary>
    /// 模拟Grab结束（用于跳过交互时重置位置并触发回调）
    /// </summary>
    public void SimulateUngrab()
    {
        // 重置父对象和位置
        if (parentTra != null && transform.parent != parentTra)
        {
            transform.SetParent(parentTra);
        }
        transform.localPosition = localPosition;
        transform.localRotation = localQuaternion;
        if (IsAction)
        {
            isSimulatedGrabbing = false;
            if (_collider != null) _collider.isTrigger = false;
            _ungrabAction?.Invoke();
        }
    }

    protected override void OnSelectEntered(SelectEnterEventArgs args)
    {
        base.OnSelectEntered(args);
        if (IsAction)
        {
            isSimulatedGrabbing = true;
            _grabAction?.Invoke();
        }
    }

    protected override void OnSelectExited(SelectExitEventArgs args)
    {
        base.OnSelectExited(args);
        // 重置父对象和位置
        if (parentTra != null && transform.parent != parentTra)
        {
            transform.SetParent(parentTra);
        }
        transform.localPosition = localPosition;
        transform.localRotation = localQuaternion;
        if (IsAction)
        {
            isSimulatedGrabbing = false;
            _collider.isTrigger = false;
            _ungrabAction?.Invoke();
        }
    }
}
