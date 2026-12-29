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
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.0

        fixed4 _Color;
        half _Glossiness;
        half _Metallic;

        float _FrameGlow;
        sampler2D _VeinMask;
        sampler2D _VeinNormal;
        float _NormalStrength;

        fixed4 _GlowColor;
        fixed4 _GlowCoreColor;
        float _GlowIntensity;
        float _RimWarmth;

        float _UpAxisIsZ;
        float4 _ProjMin;
        float4 _ProjSize;

        struct Input
        {
            float3 localPos;
            float3 localNormal;
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.localPos = v.vertex.xyz;
            o.localNormal = v.normal;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float localX = IN.localPos.x;
            float localUp = lerp(IN.localPos.y, IN.localPos.z, step(0.5, _UpAxisIsZ));
            float2 projUV = float2(
                (localX - _ProjMin.x) / max(_ProjSize.x, 0.001),
                (localUp - _ProjMin.y) / max(_ProjSize.y, 0.001)
            );
            float2 clampedUV = saturate(projUV);

            float vein = tex2D(_VeinMask, clampedUV).r;

            // Natural jade slate grain + subtle recessed carved groove darkening when unlit
            float stoneVar = 0.94 + 0.06 * sin(localX * 19.0 + localUp * 11.0) * cos(localUp * 23.0 - localX * 7.0);
            float grooveAO = lerp(1.0, 0.80, vein * (1.0 - saturate(_FrameGlow)));

            o.Albedo = _Color.rgb * stoneVar * grooveAO;
            o.Metallic = _Metallic;
            o.Smoothness = lerp(_Glossiness, min(0.82, _Glossiness + 0.22), vein * saturate(_FrameGlow));
            o.Normal = UnpackScaleNormal(tex2D(_VeinNormal, clampedUV), _NormalStrength);

            // Progressive warm-gold illumination spreading smoothly from inner mirror edge outward across ALL slabs
            float glow = saturate(_FrameGlow);
            float2 ovalCoord = (clampedUV - 0.5) * 2.0;
            float ovalDist = length(ovalCoord);
            float radialNorm = saturate((ovalDist - 0.55) / 0.65);

            // Balanced radial bloom so left, right, top & bottom slabs all ignite warmly without over-blowing crown
            float spread = smoothstep(radialNorm * 0.65 - 0.15, radialNorm * 0.65 + 0.25, glow * 1.15);
            spread *= smoothstep(0.0, 0.03, glow);

            // Living warm temple-fire pulse
            float breath = 0.92 + 0.08 * sin(_Time.y * 2.2 + localUp * 3.5 - ovalDist * 2.2);

            // Crisp molten-gold inlay along carved lines while stone stays dark jade
            float veinCrisp = smoothstep(0.18, 0.88, vein);
            float3 veinCol = lerp(_GlowColor.rgb, _GlowCoreColor.rgb, pow(veinCrisp, 1.8) * 0.72 * glow);

            // Subtle warm golden inner-edge rim glow where slabs meet the mirror glass
            float innerWash = exp(-pow(max(0.0, ovalDist - 0.78) / 0.24, 2.0)) * _RimWarmth * glow * glow;
            float3 emission = (veinCol * veinCrisp * _GlowIntensity + _GlowColor.rgb * innerWash) * spread * breath;

            o.Emission = emission;
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Standard"
}
