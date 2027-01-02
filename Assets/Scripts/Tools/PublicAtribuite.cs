using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 全局属性管理器（挂载到场景中的GameObject上）
/// </summary>
public class PublicAtribuite : MonoBehaviour
{
    private static PublicAtribuite _instance;
    public static PublicAtribuite Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindObjectOfType<PublicAtribuite>();
                if (_instance == null)
                {
                    GameObject go = new GameObject("PublicAtribuite");
                    _instance = go.AddComponent<PublicAtribuite>();
                    Debug.Log("【PublicAtribuite】自动创建实例");
                }
            }
            return _instance;
        }
    }

    public string FilePath
    {
        get => Application.platform == RuntimePlatform.Android ? Application.persistentDataPath : Application.dataPath + "/";
    }

    [Header("测试设置")]
    [Tooltip("默认选择的性别（用于测试，在Inspector中可直接切换）")]
    public Gender CurrentGender = Gender.Male;

    [Header("玩家角色模型")]
    [Tooltip("男性玩家角色模型")]
    public GameObject PlayerMaleModel;
    [Tooltip("女性玩家角色模型")]
    public GameObject PlayerWomanModel;
    [Tooltip("男性玩家模型的Animator")]
    public Animator PlayerMaleAnimator;
    [Tooltip("女性玩家模型的Animator")]
    public Animator PlayerWomanAnimator;

    [Header("运行时切换（测试用）")]
    [Tooltip("是否启用运行时切换性别（按键盘G键切换）")]
    public bool enableRuntimeSwitch = true;
    [Tooltip("当前性别显示（只读）")]
    [SerializeField] private string currentGenderDisplay = "Male";

    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
        }
        else if (_instance != this)
        {
            Destroy(gameObject);
            Debug.LogWarning("【PublicAtribuite】重复实例已删除");
            return;
        }

        // Read the menu choice before any scene Start() executes.
        if (RitualSession.HasSelection)
        {
            CurrentGender = RitualSession.SelectedGender;
            enableRuntimeSwitch = false;
        }
        // These two legacy player tops include a leather wristband in the sleeve mesh.
        // Keep the original rig, weights, materials and host assets intact.
        HidePlayerWristwear(PlayerMaleModel, false);
        HidePlayerWristwear(PlayerWomanModel, true);
        BindFemaleGuestSkin();
        // 初始化玩家模型显示
        UpdatePlayerModelVisibility();
    }

    // The guest mesh is baked against albatrossWoman's original bind poses
    // and bone order. Keep the existing renderer, materials and XR hierarchy.
    void BindFemaleGuestSkin()
    {
        if (!PlayerWomanModel) return;
        foreach (var skin in PlayerWomanModel.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skin.name != "bod" || !skin.sharedMesh || skin.sharedMesh.name != "bod") continue;
            var mesh = Resources.Load<Mesh>("Interaction/FemaleGuestBody");
            if (mesh && mesh.bindposeCount == skin.bones.Length)
            {
                skin.sharedMesh = mesh;
                var props = new MaterialPropertyBlock();
                skin.GetPropertyBlock(props);
                props.SetFloat("_Glossiness", .25f);
                props.SetFloat("_Metallic", 0f);
                skin.SetPropertyBlock(props);
            }
        }
    }

    private static void HidePlayerWristwear(GameObject body, bool female)
    {
        if (!body) return;
        string top = female ? "clothePadme" : "clothePadme.001";
        foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (!skin.sharedMesh) continue;
            if (female && skin.name == "Object_67" && skin.sharedMesh.name == "Object_67")
                skin.enabled = false;
            if (skin.name != top || skin.sharedMesh.name != top) continue;
            var clean = Resources.Load<Mesh>(female ? "Interaction/FemalePlayerTop" : "Interaction/MalePlayerTop");
            if (clean && clean.vertexCount == skin.sharedMesh.vertexCount && clean.bindposeCount == skin.sharedMesh.bindposeCount)
                skin.sharedMesh = clean;
        }
    }

    /// <summary>
    /// 根据当前性别更新玩家模型显示
    /// </summary>
    public void UpdatePlayerModelVisibility()
    {
        if (PlayerMaleModel != null)
        {
            PlayerMaleModel.SetActive(CurrentGender == Gender.Male);
            Debug.Log($"【PublicAtribuite】男性模型激活: {CurrentGender == Gender.Male}");
        }
        else
        {
            Debug.LogWarning("【PublicAtribuite】PlayerMaleModel 未设置");
        }

        if (PlayerWomanModel != null)
        {
            PlayerWomanModel.SetActive(CurrentGender == Gender.Woman);
            Debug.Log($"【PublicAtribuite】女性模型激活: {CurrentGender == Gender.Woman}");
        }
        else
        {
            Debug.LogWarning("【PublicAtribuite】PlayerWomanModel 未设置");
        }

        // Some replacement controllers have no Stand parameter.
        if (CurrentGender == Gender.Woman && PlayerWomanAnimator != null)
        {
            foreach (var parameter in PlayerWomanAnimator.parameters)
            {
                if (parameter.name == "Stand" && parameter.type == AnimatorControllerParameterType.Bool)
                {
                    PlayerWomanAnimator.SetBool("Stand", false);
                    break;
                }
            }
        }

        Debug.Log($"【PublicAtribuite】玩家模型更新完成: {CurrentGender}");
    }

    /// <summary>
    /// 设置性别并更新模型显示
    /// </summary>
    public void SetGender(Gender gender)
    {
        CurrentGender = gender;
        UpdatePlayerModelVisibility();
    }

    /// <summary>
    /// 设置玩家站立状态（仅对女性玩家有效）
    /// </summary>
    public void SetPlayerStand(bool stand)
    {
        if (CurrentGender == Gender.Woman && PlayerWomanAnimator != null)
        {
            PlayerWomanAnimator.SetBool("Stand", stand);
            Debug.Log($"【PublicAtribuite】女性玩家站立状态: {stand}");
        }
    }

    /// <summary>
    /// 获取当前玩家模型的Animator
    /// </summary>
    public Animator GetCurrentPlayerAnimator()
    {
        if (CurrentGender == Gender.Male)
            return PlayerMaleAnimator;
        else
            return PlayerWomanAnimator;
    }

    private void Update()
    {
        // 更新显示
        currentGenderDisplay = CurrentGender == Gender.Male ? "Male" : "Woman";

        // 运行时按G键切换性别（测试用）
#if ENABLE_INPUT_SYSTEM
        if (enableRuntimeSwitch && Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame)
#else
        if (enableRuntimeSwitch && Input.GetKeyDown(KeyCode.G))
#endif
        {
            SetGender(CurrentGender == Gender.Male ? Gender.Woman : Gender.Male);
        }
    }
}

public enum Gender
{
    Male,//男性
    Woman//女性
}