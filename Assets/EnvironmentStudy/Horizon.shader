Shader "EnvironmentStudy/Background"
{
    Properties
    {
        [NoScaleOffset] _Tex ("Environment", Cube) = "grey" {}
        [NoScaleOffset] _Night ("Galaxy", Cube) = "black" {}
        [HideInInspector] _RitualTwilight ("Ritual twilight", Range(0,1)) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Background"
            "RenderType"="Background"
            "RenderPipeline"="UniversalPipeline"
            "IgnoreProjector"="True"
            "DisableBatching"="True"
        }
        Cull Front ZWrite Off ZTest LEqual

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/EntityLighting.hlsl"

            TEXTURECUBE(_Tex);
            SAMPLER(sampler_Tex);
            TEXTURECUBE(_Night);
            SAMPLER(sampler_Night);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tex_HDR;
                half4 _Night_HDR;
                float _RitualTwilight;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 ray : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                OUT.ray = IN.positionOS.xyz;
                OUT.positionCS = mul(UNITY_MATRIX_P, float4(mul((float3x3)UNITY_MATRIX_V, OUT.ray), 1.0));
                #if defined(UNITY_REVERSED_Z)
                    OUT.positionCS.z = 0.0;
                #else
                    OUT.positionCS.z = OUT.positionCS.w;
                #endif
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float3 ray = normalize(IN.ray);
                float3 dusk = DecodeHDREnvironment(SAMPLE_TEXTURECUBE(_Tex, sampler_Tex, ray), _Tex_HDR);
                float3 stars = DecodeHDREnvironment(SAMPLE_TEXTURECUBE(_Night, sampler_Night, ray), _Night_HDR);
                float t = saturate(_RitualTwilight);

                float horizon = exp2(-5.0 * abs(ray.y));
                float high = smoothstep(0.0, 0.65, ray.y);
                float fade = smoothstep(0.18, 0.99, t + high * 0.12);
                float luma = dot(dusk, float3(0.2126, 0.7152, 0.0722));
                float3 violet = luma * float3(0.74, 0.37, 0.98) + float3(0.035, 0.015, 0.055) * horizon;
                float3 afterglow = lerp(dusk, violet, smoothstep(0.04, 0.67, t));
                float3 blue = float3(0.014, 0.023, 0.064) + horizon * float3(0.048, 0.038, 0.080);
                float3 night = blue + stars * float3(0.33, 0.31, 0.40);
                return half4(lerp(afterglow, night, fade), 1.0);
            }
            ENDHLSL
        }
    }
}
