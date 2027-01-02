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
        Tags
        {
            "Queue"="Transparent"
            "RenderType"="Transparent"
            "RenderPipeline"="UniversalPipeline"
            "IgnoreProjector"="True"
        }
        LOD 200
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _ReflectColor;
                float _WaveScale;
                float _WaveSpeed;
                float _WaveStrength;
                half _Glossiness;
                float _FresnelPower;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;
                float fogCoord : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float waveHeight(float2 p, float t)
            {
                float w = 0.0;
                w += sin(dot(p, float2(1.37, 0.63)) + t * 1.15) * 0.32;
                w += sin(dot(p, float2(-0.81, 1.62)) - t * 0.92) * 0.28;
                w += sin(dot(p, float2(2.13, -1.41)) + t * 1.48) * 0.22;
                w += cos(dot(p, float2(-1.95, -0.77)) - t * 1.73) * 0.18;
                return w;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                real sign = IN.tangentOS.w * GetOddNegativeScale();
                OUT.tangentWS = float4(normInputs.tangentWS, sign);
                OUT.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float2 uv = IN.positionWS.xz * _WaveScale;
                float t = _Time.y * _WaveSpeed;
                float eps = 0.08;

                float h0 = waveHeight(uv, t);
                float hx = waveHeight(uv + float2(eps, 0.0), t);
                float hz = waveHeight(uv + float2(0.0, eps), t);

                float3 rippleTS = normalize(float3((h0 - hx) * _WaveStrength / eps, (h0 - hz) * _WaveStrength / eps, 1.0));
                float3 bitangentWS = cross(IN.normalWS, IN.tangentWS.xyz) * IN.tangentWS.w;
                float3 normalWS = normalize(mul(rippleTS, float3x3(IN.tangentWS.xyz, bitangentWS, IN.normalWS)));

                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float ndotv = saturate(dot(viewDirWS, normalWS));
                float fresnel = pow(1.0 - ndotv, _FresnelPower);

                float rippleTint = saturate(h0 * 0.35 + 0.5);
                half4 waterCol = lerp(_DeepColor, _ShallowColor, rippleTint);
                half3 finalRgb = lerp(waterCol.rgb, _ReflectColor.rgb, fresnel * 0.55);
                half alpha = saturate(lerp(waterCol.a, 0.96h, fresnel * 0.6));

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = finalRgb;
                surfaceData.metallic = 0.05h;
                surfaceData.smoothness = _Glossiness;
                surfaceData.normalTS = rippleTS;
                surfaceData.occlusion = 1.0h;
                surfaceData.alpha = alpha;

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                inputData.fogCoord = IN.fogCoord;
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);

                half4 col = UniversalFragmentPBR(inputData, surfaceData);
                col.rgb = MixFog(col.rgb, IN.fogCoord);
                col.a = alpha;
                return col;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
