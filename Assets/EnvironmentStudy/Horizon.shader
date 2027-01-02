Shader "EnvironmentStudy/Background" {
Properties {
    [NoScaleOffset] _Tex ("Environment",Cube) = "grey" {}
    [NoScaleOffset] _Night ("Galaxy",Cube) = "black" {}
    [HideInInspector] _RitualTwilight ("Ritual twilight",Range(0,1)) = 0
}
SubShader {
Tags {"Queue"="Background" "RenderType"="Background" "IgnoreProjector"="True" "DisableBatching"="True"}
Cull Front ZWrite Off ZTest LEqual
Pass {
CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#pragma multi_compile_instancing
#include "UnityCG.cginc"
samplerCUBE _Tex;
half4 _Tex_HDR, _Night_HDR;
samplerCUBE _Night;
float _RitualTwilight;
struct app {float4 vertex:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID};
struct v2f {float4 pos:SV_POSITION; float3 ray:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO};
v2f vert(app v){
UNITY_SETUP_INSTANCE_ID(v);
v2f o; UNITY_INITIALIZE_OUTPUT(v2f,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
o.ray=v.vertex.xyz;
o.pos=mul(UNITY_MATRIX_P,float4(mul((float3x3)UNITY_MATRIX_V,o.ray),1));
#if defined(UNITY_REVERSED_Z)
o.pos.z=0;
#else
o.pos.z=o.pos.w;
#endif
return o;
}
half4 frag(v2f i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 ray = normalize(i.ray);
    float3 dusk = DecodeHDR(texCUBE(_Tex,ray),_Tex_HDR);
    float3 stars = DecodeHDR(texCUBE(_Night,ray),_Night_HDR);
    float t = saturate(_RitualTwilight);
    // Upper sky cools first. Keep a narrow band of residual horizon light.
    float horizon = exp2(-5.0*abs(ray.y));
    float high = smoothstep(0.0,0.65,ray.y);
    float fade = smoothstep(.18,.99,t + high*.12);
    float luma = dot(dusk,float3(.2126,.7152,.0722));
    float3 violet = luma*float3(.74,.37,.98) + float3(.035,.015,.055)*horizon;
    float3 afterglow = lerp(dusk,violet,smoothstep(.04,.67,t));
    float3 blue = float3(.014,.023,.064) + horizon*float3(.048,.038,.080);
    float3 night = blue + stars*float3(.33,.31,.40);
    return half4(lerp(afterglow,night,fade),1);
}
ENDCG
}
}
}
