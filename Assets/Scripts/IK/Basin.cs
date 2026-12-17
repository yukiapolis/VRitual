using UnityEngine;

public class Basin : MonoBehaviour
{
    [Tooltip("原角色IK控制器")]
    public UniversalIKController WomanIK;
    [Tooltip("新角色IK控制器（同步控制）")]
    public UniversalIKController WomanIK2;
    [Tooltip("左手抓握目标位置")]
    public Transform LeftTra;
    [Tooltip("右手抓握目标位置")]
    public Transform RightTra;

    [Header("IK平滑设置")]
    [Tooltip("拿东西时的IK平滑过渡时长（秒）")]
    public float grabSmoothDuration = 0.05f;
    [Tooltip("默认IK平滑过渡时长（秒）")]
    public float defaultSmoothDuration = 0.25f;

    private void OnEnable()
    {
        // 设置快速IK响应
        if (WomanIK != null) WomanIK.SetSmoothDuration(grabSmoothDuration);
        if (WomanIK2 != null) WomanIK2.SetSmoothDuration(grabSmoothDuration);

        // 原角色IK
        if (WomanIK != null)
        {
            if (LeftTra != null)
                WomanIK.SetHandTarget(true, LeftTra);
            if (RightTra != null)
                WomanIK.SetHandTarget(false, RightTra);
        }
        // 新角色IK（同步）
        if (WomanIK2 != null)
        {
            if (LeftTra != null)
                WomanIK2.SetHandTarget(true, LeftTra);
            if (RightTra != null)
                WomanIK2.SetHandTarget(false, RightTra);
        }
    }

    private void OnDisable()
    {
        // 原角色关闭IK
        if (WomanIK != null)
        {
            if (LeftTra != null)
                WomanIK.SetHandTarget(true, LeftTra, false);
            if (RightTra != null)
                WomanIK.SetHandTarget(false, RightTra, false);
            // 恢复默认平滑过渡
            WomanIK.RestoreSmoothDuration();
        }
        // 新角色关闭IK
        if (WomanIK2 != null)
        {
            if (LeftTra != null)
                WomanIK2.SetHandTarget(true, LeftTra, false);
            if (RightTra != null)
                WomanIK2.SetHandTarget(false, RightTra, false);
            // 恢复默认平滑过渡
            WomanIK2.RestoreSmoothDuration();
        }
    }
}
