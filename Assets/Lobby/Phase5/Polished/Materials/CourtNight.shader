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
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            samplerCUBE _Tex;
            half4 _Tex_HDR, _Tint;
            float _Exposure, _Rotation;
            struct V { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct F { float4 pos : SV_POSITION; float3 ray : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            F vert(V v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                F o;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                float s,c;
                sincos(radians(_Rotation),s,c);
                o.ray = v.vertex.xyz;
                o.ray.xz = mul(float2x2(c,s,-s,c),o.ray.xz);
                return o;
            }
            half4 frag(F i) : SV_Target
            {
                float3 d = normalize(i.ray);
                float3 sky = DecodeHDR(texCUBE(_Tex,d),_Tex_HDR);
                float3 color = sky * _Tint.rgb * unity_ColorSpaceDouble.rgb * _Exposure;
                // Shift only cool grey highlights towards lavender at constant luminance.
                const float3 weights = float3(.2126, .7152, .0722);
                float y = dot(color, weights);
                float cool = (color.g - color.r) / max(y, .00001);
                float mask = smoothstep(-.19, .06, cool) * smoothstep(.008, .048, y);
                float3 lavender = float3(1.13, .86, 1.56);
                color = lerp(color, lavender * (y / dot(lavender, weights)), mask);
                return half4(max(color,0.0),1);
            }
            ENDCG
        }
    }
}
