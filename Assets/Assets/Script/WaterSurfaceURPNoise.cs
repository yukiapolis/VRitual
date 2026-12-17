using UnityEngine;

public class WaterSurfaceURPNoise : MonoBehaviour
{
    [Header("Material")]
    public Material waterMaterial;

    [Header("Shader Property Names")]
    public string waveHeightProp = "_wave_height";
    public string waveStrengthProp = "_wave_strength";
    public string waveDirectionProp = "_wave_direction";
    public string waveSpeedProp = "_wave_speed";

    [Header("Height Settings")]
    public float baseWaterLevelOffset = 0f;

    public float GetWaterHeight(Vector3 worldPos)
    {
        if (waterMaterial == null)
            return transform.position.y + baseWaterLevelOffset;

        float waveHeight = waterMaterial.GetFloat(waveHeightProp);
        float waveStrength = waterMaterial.GetFloat(waveStrengthProp);
        Vector4 dir4 = waterMaterial.GetVector(waveDirectionProp);
        float waveSpeed = waterMaterial.GetFloat(waveSpeedProp);

        Vector2 waveDirection = new Vector2(dir4.x, dir4.y);

        if (waveDirection.sqrMagnitude < 0.0001f)
            waveDirection = new Vector2(1f, 0f);
        else
            waveDirection.Normalize();

        waveStrength = Mathf.Max(0.0001f, waveStrength);

        // 跟 Shader 的 Position(Object) 保持一致
        Vector3 localPos = transform.InverseTransformPoint(worldPos);
        Vector2 localXZ = new Vector2(localPos.x, localPos.z);

        float t = Time.time;
        Vector2 noiseUV = localXZ * waveStrength + waveDirection * (t * waveSpeed);

        // 用 PerlinNoise 近似 Shader Graph Gradient Noise
        float noise = Mathf.PerlinNoise(noiseUV.x, noiseUV.y);

        // 如果你 shader 输出是 0~1 直接乘浪高，就用这个
        float yOffset = noise * waveHeight;

        // 如果你想让波围绕基准面上下起伏，而不是只往上顶，可改成：
        // float yOffset = (noise - 0.5f) * 2f * waveHeight;

        return transform.position.y + baseWaterLevelOffset + yOffset;
    }
}