Shader "EnvironmentStudy/Pond"
{
    Properties
    {
        _Color ("Deep Jade", Color) = (0.04, 0.14, 0.13, 0.72)
        _Rim ("Sunset Reflection Tint", Color) = (0.58, 0.48, 0.42, 0.92)
        _SunTint ("Amber Specular", Color) = (1.0, 0.68, 0.34, 1.0)
        _RippleTex ("Ripple input", 2D) = "black" {}
        _Scale ("Ripple scale", Float) = 1.65
        _SpecPower ("Spec Power", Float) = 48.0
        _SpecStrength ("Spec Strength", Float) = 0.55
        _ReflStrength ("Reflection Strength", Float) = 0.48
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "RenderType"="Transparent"
            "RenderPipeline"="UniversalPipeline"
            "IgnoreProjector"="True"
        }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_RippleTex);
            SAMPLER(sampler_RippleTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _Rim;
                half4 _SunTint;
                float _Scale;
                float _SpecPower;
                float _SpecStrength;
                float _ReflStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float fogCoord : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.uv = IN.uv;
                OUT.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float2 p = IN.positionWS.xz * _Scale;
                float t = _Time.y * 0.48;

                float w1 = sin(dot(p, float2(2.3, 3.8)) + t + sin(p.x * 2.4 - t * 0.7));
                float w2 = cos(dot(p, float2(4.2, -3.1)) - t * 1.15);
                float w3 = sin(dot(p, float2(-5.8, 2.2)) + t * 0.85);
                float w4 = cos(dot(p, float2(7.5, 6.1)) - t * 1.4);
                float h = w1 * 0.40 + w2 * 0.30 + w3 * 0.18 + w4 * 0.12;
                h += SAMPLE_TEXTURE2D(_RippleTex, sampler_RippleTex, IN.uv).r * 0.6;

                float nx = (cos(dot(p, float2(2.3, 3.8)) + t) * 0.40 - sin(dot(p, float2(4.2, -3.1)) - t * 1.15) * 0.30) * 0.085;
                float nz = (cos(dot(p, float2(-5.8, 2.2)) + t * 0.85) * 0.32 - sin(dot(p, float2(7.5, 6.1)) - t * 1.4) * 0.22) * 0.085;
                float3 n = normalize(float3(nx, 1.0, nz));

                float3 viewDir = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float ndotv = saturate(dot(viewDir, n));
                float fresnel = pow(1.0 - ndotv, 2.8);

                float3 reflDir = reflect(-viewDir, n);
                half3 envColor = GlossyEnvironmentReflection(reflDir, 0.15h, 1.0h);

                half3 jadeBase = _Color.rgb * (0.90 + 0.14 * h);
                half3 reflBlend = lerp(jadeBase, envColor * _Rim.rgb * 1.15, saturate(0.14 + fresnel * _ReflStrength));

                Light mainLight = GetMainLight();
                float3 sunDir = normalize(mainLight.direction);
                float3 halfVec = normalize(sunDir + viewDir);
                float spec = pow(saturate(dot(n, halfVec)), _SpecPower) * _SpecStrength;
                float sheen = pow(saturate(dot(n, halfVec)), 10.0) * 0.12 * fresnel;

                half3 col = reflBlend + _SunTint.rgb * (spec + sheen);
                half alpha = saturate(lerp(_Color.a, _Rim.a, fresnel * 0.75));
                col = MixFog(col, IN.fogCoord);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
