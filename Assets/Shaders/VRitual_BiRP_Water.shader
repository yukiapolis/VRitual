Shader "VRitual/BiRP Water"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.14, 0.36, 0.31, 0.78)
        _DeepColor ("Deep Color", Color) = (0.04, 0.16, 0.17, 0.92)
        _ReflectColor ("Sky Reflection Tint", Color) = (0.68, 0.78, 0.80, 1.0)
        _WaveScale ("Wave Scale", Float) = 3.2
        _WaveSpeed ("Wave Speed", Float) = 0.35
        _WaveStrength ("Wave Normal Strength", Range(0.0, 0.5)) = 0.12
        _Glossiness ("Smoothness", Range(0.0, 1.0)) = 0.88
        _FresnelPower ("Fresnel Power", Range(0.5, 8.0)) = 3.2
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        LOD 200
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        CGPROGRAM
        #pragma surface surf Standard alpha:fade fullforwardshadows
        #pragma target 3.0

        struct Input
        {
            float3 worldPos;
            float3 viewDir;
        };

        fixed4 _ShallowColor;
        fixed4 _DeepColor;
        fixed4 _ReflectColor;
        float _WaveScale;
        float _WaveSpeed;
        float _WaveStrength;
        half _Glossiness;
        float _FresnelPower;

        float waveHeight(float2 p, float t)
        {
            // Non-orthogonal frequencies to avoid checkerboard patterns
            float w = 0.0;
            w += sin(dot(p, float2(1.37, 0.63)) + t * 1.15) * 0.32;
            w += sin(dot(p, float2(-0.81, 1.62)) - t * 0.92) * 0.28;
            w += sin(dot(p, float2(2.13, -1.41)) + t * 1.48) * 0.22;
            w += cos(dot(p, float2(-1.95, -0.77)) - t * 1.73) * 0.18;
            return w;
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float2 uv = IN.worldPos.xz * _WaveScale;
            float t = _Time.y * _WaveSpeed;
            float eps = 0.08;

            float h0 = waveHeight(uv, t);
            float hx = waveHeight(uv + float2(eps, 0.0), t);
            float hz = waveHeight(uv + float2(0.0, eps), t);

            float3 rippleNormal = normalize(float3((h0 - hx) * _WaveStrength / eps, (h0 - hz) * _WaveStrength / eps, 1.0));
            o.Normal = rippleNormal;

            float ndotv = saturate(dot(normalize(IN.viewDir), rippleNormal));
            float fresnel = pow(1.0 - ndotv, _FresnelPower);

            float rippleTint = saturate(h0 * 0.35 + 0.5);
            fixed4 waterCol = lerp(_DeepColor, _ShallowColor, rippleTint);
            fixed3 finalRgb = lerp(waterCol.rgb, _ReflectColor.rgb, fresnel * 0.55);

            o.Albedo = finalRgb;
            o.Metallic = 0.05;
            o.Smoothness = _Glossiness;
            o.Alpha = saturate(lerp(waterCol.a, 0.96, fresnel * 0.6));
        }
        ENDCG
    }
    FallBack "Legacy Shaders/Transparent/Diffuse"
}
