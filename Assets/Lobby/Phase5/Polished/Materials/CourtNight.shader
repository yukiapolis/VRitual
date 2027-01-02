Shader "VRitual/Courtyard Night"
{
    Properties
    {
        _Tint ("Tint", Color) = (.5,.5,.5,.5)
        [Gamma] _Exposure ("Exposure", Range(0,8)) = 1
        _Rotation ("Rotation", Range(0,360)) = 0
        [NoScaleOffset] _Tex ("Galaxy", Cube) = "" {}
    }

    SubShader
    {
        Tags
        {
            "Queue"="Background"
            "RenderType"="Background"
            "PreviewType"="Skybox"
            "RenderPipeline"="UniversalPipeline"
        }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/EntityLighting.hlsl"

            TEXTURECUBE(_Tex);
            SAMPLER(sampler_Tex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tex_HDR;
                half4 _Tint;
                float _Exposure;
                float _Rotation;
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

                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                float s, c;
                sincos(radians(_Rotation), s, c);
                OUT.ray = IN.positionOS.xyz;
                OUT.ray.xz = mul(float2x2(c, s, -s, c), OUT.ray.xz);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float3 d = normalize(IN.ray);
                float3 sky = DecodeHDREnvironment(SAMPLE_TEXTURECUBE(_Tex, sampler_Tex, d), _Tex_HDR);
                #ifdef UNITY_COLORSPACE_GAMMA
                    float colorSpaceDouble = 2.0;
                #else
                    float colorSpaceDouble = 4.5947938;
                #endif
                float3 color = sky * _Tint.rgb * colorSpaceDouble * _Exposure;
                const float3 weights = float3(0.2126, 0.7152, 0.0722);
                float y = dot(color, weights);
                float cool = (color.g - color.r) / max(y, 0.00001);
                float mask = smoothstep(-0.19, 0.06, cool) * smoothstep(0.008, 0.048, y);
                float3 lavender = float3(1.13, 0.86, 1.56);
                color = lerp(color, lavender * (y / dot(lavender, weights)), mask);
                return half4(max(color, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
}
