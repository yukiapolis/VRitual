Shader "VRitual/LobbyPhase5JadeFrame"
{
    Properties
    {
        // Preserved Jade Slate PBR Properties (matches Mirror_JadeSlate_Dark / Mid / Light)
        _Color ("Jade Slate Albedo", Color) = (0.27, 0.38, 0.34, 1.0)
        _Glossiness ("Smoothness", Range(0, 1)) = 0.42
        _Metallic ("Metallic", Range(0, 1)) = 0.05

        // Phase 5 Shared Contract Property (Parallel_Work.md)
        _FrameGlow ("Frame Glow (Warm Gold Veins)", Range(0, 1)) = 0.0

        // Carved Tribal Vein Maps (Object-space front-projected; zero UV stretch on FBX slabs)
        _VeinMask ("Carved Vein Mask (L)", 2D) = "black" {}
        _VeinNormal ("Carved Stone Normal", 2D) = "bump" {}
        _NormalStrength ("Carved Relief Strength", Range(0, 2)) = 0.50

        // Refined Warm Molten Gold Emission Palette (Storyboard 04-06)
        _GlowColor ("Warm Gold Glow", Color) = (0.98, 0.68, 0.20, 1.0)
        _GlowCoreColor ("Bright Gold Core", Color) = (1.0, 0.88, 0.54, 1.0)
        _GlowIntensity ("Gold Emission Intensity", Range(0, 5)) = 1.65
        _RimWarmth ("Inner Rim Gold Wash", Range(0, 1.5)) = 0.26

        // Object-Space Projection Calibration (Matches CeremonialMirror.fbx bounds)
        _UpAxisIsZ ("Local Up Axis Is Z (Blender FBX)", Range(0, 1)) = 1.0
        _ProjMin ("Local Bounds Min (X, Up)", Vector) = (-0.86, 0.08, 0, 0)
        _ProjSize ("Local Bounds Size (W, H)", Vector) = (1.72, 2.30, 1, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderType"="Opaque"
            "RenderPipeline"="UniversalPipeline"
            "Queue"="Geometry"
        }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_VeinMask);
            SAMPLER(sampler_VeinMask);
            TEXTURE2D(_VeinNormal);
            SAMPLER(sampler_VeinNormal);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Glossiness;
                half _Metallic;
                float _FrameGlow;
                float _NormalStrength;
                half4 _GlowColor;
                half4 _GlowCoreColor;
                float _GlowIntensity;
                float _RimWarmth;
                float _UpAxisIsZ;
                float4 _ProjMin;
                float4 _ProjSize;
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
                float3 localPos : TEXCOORD3;
                float fogCoord : TEXCOORD4;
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
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                real sign = IN.tangentOS.w * GetOddNegativeScale();
                OUT.tangentWS = float4(normInputs.tangentWS, sign);
                OUT.localPos = IN.positionOS.xyz;
                OUT.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float localX = IN.localPos.x;
                float localUp = lerp(IN.localPos.y, IN.localPos.z, step(0.5, _UpAxisIsZ));
                float2 projUV = float2(
                    (localX - _ProjMin.x) / max(_ProjSize.x, 0.001),
                    (localUp - _ProjMin.y) / max(_ProjSize.y, 0.001)
                );
                float2 clampedUV = saturate(projUV);

                float vein = SAMPLE_TEXTURE2D(_VeinMask, sampler_VeinMask, clampedUV).r;
                float stoneVar = 0.94 + 0.06 * sin(localX * 19.0 + localUp * 11.0) * cos(localUp * 23.0 - localX * 7.0);
                float grooveAO = lerp(1.0, 0.80, vein * (1.0 - saturate(_FrameGlow)));

                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_VeinNormal, sampler_VeinNormal, clampedUV), _NormalStrength);
                float3 bitangentWS = cross(IN.normalWS, IN.tangentWS.xyz) * IN.tangentWS.w;
                float3 normalWS = normalize(mul(normalTS, float3x3(IN.tangentWS.xyz, bitangentWS, IN.normalWS)));

                float glow = saturate(_FrameGlow);
                float2 ovalCoord = (clampedUV - 0.5) * 2.0;
                float ovalDist = length(ovalCoord);
                float radialNorm = saturate((ovalDist - 0.55) / 0.65);

                float spread = smoothstep(radialNorm * 0.65 - 0.15, radialNorm * 0.65 + 0.25, glow * 1.15);
                spread *= smoothstep(0.0, 0.03, glow);

                float breath = 0.92 + 0.08 * sin(_Time.y * 2.2 + localUp * 3.5 - ovalDist * 2.2);
                float veinCrisp = smoothstep(0.18, 0.88, vein);
                half3 veinCol = lerp(_GlowColor.rgb, _GlowCoreColor.rgb, pow(veinCrisp, 1.8) * 0.72 * glow);
                float innerWash = exp(-pow(max(0.0, ovalDist - 0.78) / 0.24, 2.0)) * _RimWarmth * glow * glow;
                half3 emission = (veinCol * veinCrisp * _GlowIntensity + _GlowColor.rgb * innerWash) * spread * breath;

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = _Color.rgb * stoneVar * grooveAO;
                surfaceData.metallic = _Metallic;
                surfaceData.smoothness = lerp(_Glossiness, min(0.82h, _Glossiness + 0.22h), vein * glow);
                surfaceData.normalTS = normalTS;
                surfaceData.occlusion = 1.0h;
                surfaceData.emission = emission;
                surfaceData.alpha = 1.0h;

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                inputData.fogCoord = IN.fogCoord;
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);

                half4 col = UniversalFragmentPBR(inputData, surfaceData);
                col.rgb = MixFog(col.rgb, IN.fogCoord);
                return col;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    OUT.positionCS.z = min(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    OUT.positionCS.z = max(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return OUT;
            }
            half4 ShadowFrag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }
            half4 DepthFrag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex DepthNormVert
            #pragma fragment DepthNormFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings DepthNormVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }
            half4 DepthNormFrag(Varyings IN) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(IN.normalWS), 0.0);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
