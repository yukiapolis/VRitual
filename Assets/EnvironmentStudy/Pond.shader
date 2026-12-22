Shader "EnvironmentStudy/Pond" {
Properties {
    _Color ("Deep Jade", Color) = (0.04, 0.14, 0.13, 0.72)
    _Rim ("Sunset Reflection Tint", Color) = (0.58, 0.48, 0.42, 0.92)
    _SunTint ("Amber Specular", Color) = (1.0, 0.68, 0.34, 1.0)
    _RippleTex ("Ripple input", 2D) = "black" {}
    _Scale ("Ripple scale", Float) = 1.65
    _SpecPower ("Spec Power", Float) = 48.0
    _SpecStrength ("Spec Strength", Float) = 0.55
    _ReflStrength ("Reflection Strength", Float) = 0.48
}
SubShader {
    Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
    Blend SrcAlpha OneMinusSrcAlpha
    ZWrite Off
    Pass {
        Tags { "LightMode"="ForwardBase" }
        CGPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_fog
        #pragma multi_compile_instancing
        #include "UnityCG.cginc"

        struct app {
            float4 vertex : POSITION;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct v2f {
            float4 pos : SV_POSITION;
            float3 world : TEXCOORD0;
            float2 uv : TEXCOORD2;
            UNITY_FOG_COORDS(1)
            UNITY_VERTEX_OUTPUT_STEREO
        };

        sampler2D _RippleTex;
        float4 _Color, _Rim, _SunTint;
        float _Scale, _SpecPower, _SpecStrength, _ReflStrength;

        v2f vert(app v) {
            UNITY_SETUP_INSTANCE_ID(v);
            v2f o;
            UNITY_INITIALIZE_OUTPUT(v2f, o);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.uv = v.uv;
            o.pos = UnityObjectToClipPos(v.vertex);
            o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
            UNITY_TRANSFER_FOG(o, o.pos);
            return o;
        }

        half4 frag(v2f i) : SV_Target {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            float2 p = i.world.xz * _Scale;
            float t = _Time.y * 0.48;

            // Multi-octave organic gentle ripples
            float w1 = sin(dot(p, float2(2.3, 3.8)) + t + sin(p.x * 2.4 - t * 0.7));
            float w2 = cos(dot(p, float2(4.2, -3.1)) - t * 1.15);
            float w3 = sin(dot(p, float2(-5.8, 2.2)) + t * 0.85);
            float w4 = cos(dot(p, float2(7.5, 6.1)) - t * 1.4);
            float h = w1 * 0.40 + w2 * 0.30 + w3 * 0.18 + w4 * 0.12;
            h += tex2D(_RippleTex, i.uv).r * 0.6;

            float nx = (cos(dot(p, float2(2.3, 3.8)) + t) * 0.40 - sin(dot(p, float2(4.2, -3.1)) - t * 1.15) * 0.30) * 0.085;
            float nz = (cos(dot(p, float2(-5.8, 2.2)) + t * 0.85) * 0.32 - sin(dot(p, float2(7.5, 6.1)) - t * 1.4) * 0.22) * 0.085;
            float3 n = normalize(float3(nx, 1.0, nz));

            float3 viewDir = normalize(UnityWorldSpaceViewDir(i.world));
            float ndotv = saturate(dot(viewDir, n));
            float fresnel = pow(1.0 - ndotv, 2.8);

            // Sample real scene Reflection Probe / Skybox for soft wall & sunset sky reflections
            float3 reflDir = reflect(-viewDir, n);
            half4 envSample = UNITY_SAMPLE_TEXCUBE(unity_SpecCube0, reflDir);
            half3 envColor = DecodeHDR(envSample, unity_SpecCube0_HDR);

            // Deep translucent jade body blending smoothly into soft dusk reflection at grazing angles
            half3 jadeBase = _Color.rgb * (0.90 + 0.14 * h);
            half3 reflBlend = lerp(jadeBase, envColor * _Rim.rgb * 1.15, saturate(0.14 + fresnel * _ReflStrength));

            // Scene-sun-aligned restrained warm amber specular ripples
            float3 sunDir = normalize(_WorldSpaceLightPos0.xyz);
            float3 halfVec = normalize(sunDir + viewDir);
            float spec = pow(saturate(dot(n, halfVec)), _SpecPower) * _SpecStrength;
            // Secondary soft broad sunset sheen
            float sheen = pow(saturate(dot(n, halfVec)), 10.0) * 0.12 * fresnel;

            half3 col = reflBlend + _SunTint.rgb * (spec + sheen);
            half alpha = saturate(lerp(_Color.a, _Rim.a, fresnel * 0.75));

            half4 outCol = half4(col, alpha);
            UNITY_APPLY_FOG(i.fogCoord, outCol);
            return outCol;
        }
        ENDCG
    }
}
}
