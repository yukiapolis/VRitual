Shader "VRitual/LobbyPlanarMirror"
{
    Properties
    {
        // Preserved planar mirror properties
        _ReflectionTex ("Reflection Texture", 2D) = "white" {}
        _Tint ("Pearl Mirror Tint", Color) = (0.90, 0.94, 1.0, 1.0)
        _EdgeGlow ("Starlight Rim Sheen", Color) = (0.72, 0.80, 0.98, 1.0)
        _RimStrength ("Rim Strength", Range(0, 0.4)) = 0.14
        _Shimmer ("Subtle Water Shimmer", Range(0, 0.004)) = 0.0006

        // Phase 5 Shared Contract Properties (Parallel_Work.md)
        _RippleCenter ("Ripple Center UV (xy 0-1)", Vector) = (0.5, 0.5, 0, 0)
        _RippleStrength ("Ripple Strength", Range(0, 1)) = 0.0
        _RippleAge ("Ripple Age (Seconds)", Float) = 0.0
        _FrameGlow ("Frame Glow Sync", Range(0, 1)) = 0.0
        _PortalBlend ("Portal Blend", Range(0, 1)) = 0.0
        _PortalTex ("Ritual Courtyard Portal Texture", 2D) = "black" {}

        // Artist VFX Tuning (refined to 05_Mirror_Storyboard delicacy)
        _SurfaceAspect ("Mirror UV Aspect (W/H)", Float) = 0.814
        _RippleSpeed ("Ripple Wave Speed", Range(0.1, 1.5)) = 0.56
        _RippleDistortion ("Ripple Refraction Strength", Range(0.0, 0.08)) = 0.036
        _RippleColor ("Jade Water Caustic Color", Color) = (0.46, 0.90, 0.84, 1.0)
        _PortalRimColor ("Portal Liquid Rim Color", Color) = (0.78, 0.93, 1.0, 1.0)
        _PortalGoldColor ("Portal Warm Gold Edge", Color) = (1.0, 0.78, 0.36, 1.0)
        _ParallaxStrength ("Portal Depth Parallax", Range(0.0, 0.12)) = 0.032
        _PortalExposure ("Portal Brightness", Range(0.5, 1.6)) = 1.08
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _ReflectionTex;
            sampler2D _PortalTex;
            float4 _PortalTex_ST;

            fixed4 _Tint;
            fixed4 _EdgeGlow;
            float _RimStrength;
            float _Shimmer;

            float4 _RippleCenter;
            float _RippleStrength;
            float _RippleAge;
            float _FrameGlow;
            float _PortalBlend;

            float _SurfaceAspect;
            float _RippleSpeed;
            float _RippleDistortion;
            fixed4 _RippleColor;
            fixed4 _PortalRimColor;
            fixed4 _PortalGoldColor;
            float _ParallaxStrength;
            float _PortalExposure;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 screenPos : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                float3 worldPos : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float3 viewLocal : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                o.pos = UnityObjectToClipPos(v.vertex);
                o.screenPos = ComputeScreenPos(o.pos);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.uv = v.uv;

                float3 objCam = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1.0)).xyz;
                o.viewLocal = objCam - v.vertex.xyz;
                return o;
            }

            float FluidSwirl(float2 uv, float t)
            {
                float n1 = sin(uv.x * 11.5 + t * 0.95) * cos(uv.y * 9.5 - t * 0.78);
                float n2 = sin((uv.x * 1.4 - uv.y * 1.1) * 14.0 + t * 1.35) * 0.55;
                float n3 = cos((uv.x * 0.9 + uv.y * 1.6) * 21.0 - t * 1.75) * 0.25;
                return (n1 + n2 + n3) * 0.55;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float2 uv = i.uv;
                float2 reflUV = i.screenPos.xy / max(i.screenPos.w, 0.0001);
                float3 N = normalize(i.worldNormal);
                float3 V = normalize(_WorldSpaceCameraPos - i.worldPos);
                float ndv = saturate(abs(dot(N, V)));

                // ------------------------------------------------------------
                // 1. Delicate physical liquid-glass water ripples from _RippleCenter.xy
                //    (Refraction-led with razor-thin silver/jade crest glints — never opaque bullseye bands)
                // ------------------------------------------------------------
                float2 centerUV = _RippleCenter.xy;
                float2 aspect = float2(max(_SurfaceAspect, 0.2), 1.0);
                float2 delta = (uv - centerUV) * aspect;
                float dist = length(delta);
                float2 dir = delta / max(dist, 0.0005);

                float age = max(0.0, _RippleAge);
                float rStr = saturate(_RippleStrength);

                // Tight, realistic concentric water wave packet expanding cleanly from touch point
                float front1 = age * _RippleSpeed;
                float front2 = max(0.0, age - 0.20) * (_RippleSpeed * 0.78);
                float front3 = max(0.0, age - 0.42) * (_RippleSpeed * 0.58);

                float birth = smoothstep(0.0, 0.04, age);
                float env1 = exp(-pow((dist - front1) / 0.095, 2.0)) * birth * exp(-age * 0.55);
                float env2 = exp(-pow((dist - front2) / 0.075, 2.0)) * smoothstep(0.16, 0.30, age) * exp(-max(0.0, age - 0.16) * 0.68);
                float env3 = exp(-pow((dist - front3) / 0.060, 2.0)) * smoothstep(0.36, 0.52, age) * exp(-max(0.0, age - 0.36) * 0.80);

                float ph1 = (dist - front1) * 76.0 + sin(uv.x * 18.0 + uv.y * 14.0) * 0.45;
                float ph2 = (dist - front2) * 96.0 + cos(uv.y * 22.0 - uv.x * 16.0) * 0.35;
                float ph3 = (dist - front3) * 116.0;

                float waveSlope = (cos(ph1) * env1 + cos(ph2) * env2 * 0.58 + cos(ph3) * env3 * 0.32) * rStr;

                // Razor-thin glass-water crest glints (keeps reflection crystal clear between rings)
                float crest1 = pow(saturate(sin(ph1)), 6.5) * env1;
                float crest2 = pow(saturate(sin(ph2)), 7.0) * env2 * 0.60;
                float crest3 = pow(saturate(sin(ph3)), 7.5) * env3 * 0.35;
                float sharpCrest = saturate(crest1 + crest2 + crest3) * rStr;

                // Subtle dark trough shadow right beside each bright crest for real 3D liquid depth
                float trough = saturate(pow(saturate(-sin(ph1)), 3.2) * env1 * 0.50 + pow(saturate(-sin(ph2)), 3.2) * env2 * 0.28) * rStr;

                // Delicate fingertip touch-contact ring during first 0.35s
                float contactRing = exp(-pow((dist - 0.025 - age * 0.10) / 0.015, 2.0))
                                  * smoothstep(0.0, 0.03, age) * exp(-age * 3.0) * rStr;

                // Calm ambient moon-water shimmer (preserved from baseline)
                float baseWaveX = sin(uv.y * 28.0 + _Time.y * 1.4) * _Shimmer;
                float baseWaveY = cos(uv.x * 22.0 + _Time.y * 1.1) * _Shimmer * 0.6;

                float2 refractOffset = dir * (waveSlope * _RippleDistortion);
                float2 finalReflUV = saturate(reflUV + float2(baseWaveX, baseWaveY) + refractOffset);

                fixed3 reflCol = tex2D(_ReflectionTex, finalReflUV).rgb * _Tint.rgb;

                // Subtle 3D water shading: dark trough + refined luminous silver-jade crest + airy aqua tint
                reflCol *= (1.0 - trough * 0.22);
                float subtleAura = saturate(env1 * 0.38 + env2 * 0.22) * rStr;
                reflCol += _RippleColor.rgb * (subtleAura * 0.085 + sharpCrest * 0.26 + contactRing * 0.42);
                reflCol += fixed3(0.92, 0.98, 1.0) * (sharpCrest * 0.30 + contactRing * 0.38);

                // Soft pearlescent Fresnel edge sheen (preserved from baseline)
                float fresnel = pow(1.0 - ndv, 3.0) * _RimStrength;
                reflCol += _EdgeGlow.rgb * fresnel;

                // ------------------------------------------------------------
                // 2. Organic Reflection -> Ritual Courtyard Portal Transition
                // ------------------------------------------------------------
                float pBlend = saturate(_PortalBlend);
                float swirl = FluidSwirl(uv, _Time.y);

                float revealFront = lerp(-0.20, 0.88, pBlend);
                float portalMask = smoothstep(revealFront + 0.16, revealFront - 0.12, dist + swirl * 0.065);
                portalMask *= smoothstep(0.0, 0.02, pBlend);
                portalMask = lerp(portalMask, 1.0, smoothstep(0.95, 1.0, pBlend));

                // Physically recessed window parallax into the ritual courtyard preview
                float3 vLoc = normalize(i.viewLocal);
                float2 parallaxShift = -float2(vLoc.x, vLoc.z) * (_ParallaxStrength * pBlend);
                float2 portalUV = TRANSFORM_TEX(uv, _PortalTex) + parallaxShift + refractOffset * (1.0 - pBlend * 0.65);
                float openBreath = sin(uv.y * 16.0 + _Time.y * 1.8) * 0.0012 * pBlend * (1.0 - 0.4 * ndv);
                portalUV = saturate(portalUV + float2(openBreath, openBreath * 0.6));

                fixed3 portalCol = tex2D(_PortalTex, portalUV).rgb * _PortalExposure;

                // Subtle recessed depth vignette near frame border
                float2 ovalCoord = (uv - 0.5) * 2.0;
                float ovalR = length(ovalCoord);
                float depthVig = lerp(1.0, 0.84, smoothstep(0.70, 1.04, ovalR));
                portalCol *= depthVig;

                // Shimmering aqua-gold liquid dissolution edge while portal opens/closes
                float dissolveBand = 4.0 * portalMask * (1.0 - portalMask);
                float dissolveSpark = dissolveBand * (0.72 + 0.28 * sin(dist * 38.0 - _Time.y * 4.2 + swirl * 5.0));
                fixed3 dissolveGlow = lerp(_RippleColor.rgb, _PortalGoldColor.rgb, 0.35) * dissolveSpark * 0.55;

                fixed3 col = lerp(reflCol, portalCol, portalMask) + dissolveGlow;

                // ------------------------------------------------------------
                // 3. Crisp, Slender Luminous Silver-Aqua Liquid Portal Rim (Storyboard 05)
                // ------------------------------------------------------------
                float rimAngle = atan2(ovalCoord.y, ovalCoord.x);
                float wisp1 = 0.72 + 0.28 * sin(rimAngle * 8.0 + _Time.y * 2.0 + swirl * 3.5);
                float wisp2 = 0.70 + 0.30 * cos(rimAngle * 14.0 - _Time.y * 2.8 - swirl * 4.5);
                float rimActivity = smoothstep(0.18, 0.85, pBlend);

                // Tight slender energy contour hugging the perimeter — keeps courtyard portal crystal clear!
                float innerVeil = smoothstep(0.82, 0.99, ovalR) * wisp1 * rimActivity;
                float liquidEdge = smoothstep(0.90, 0.995, ovalR) * wisp2 * rimActivity;
                float rippleRimBoost = smoothstep(0.86, 1.0, ovalR) * rStr * exp(-age * 0.45) * 0.28;

                col += _PortalRimColor.rgb * (innerVeil * 0.22 + liquidEdge * 0.72);
                col += _RippleColor.rgb * rippleRimBoost;

                // Subtle warm golden inner rim kiss synchronized with carved frame glow
                float goldKiss = smoothstep(0.88, 1.0, ovalR) * saturate(_FrameGlow) * (0.75 + 0.25 * wisp1);
                col += _PortalGoldColor.rgb * goldKiss * 0.28;

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback "Unlit/Texture"
}
