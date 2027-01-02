Shader "VRitual/Seated Flax"
{
    Properties
    {
        _Color ("Flax", Color) = (.705,.643,.553,1)
        [Normal] _BumpMap ("Weave", 2D) = "bump" {}
        _BumpScale ("Weave depth", Range(0,1)) = .28
        _Rest ("Resting hands", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _BumpMap;
        fixed4 _Color;
        half _BumpScale;
        half4 _Rest;
        struct Input
        {
            float2 uv_BumpMap;
            float4 color : COLOR;
        };
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            // R/G are proximity to each hand in the fitted Blender pose.
            half shade = 1 - .67h * saturate(dot(IN.color.rg, _Rest.xy));
            o.Albedo = _Color.rgb * shade;
            o.Normal = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_BumpMap), _BumpScale);
            o.Smoothness = .14h;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
