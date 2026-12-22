Shader "EnvironmentStudy/Background" {
Properties { [NoScaleOffset] _Tex ("Environment",Cube) = "grey" {} }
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
half4 _Tex_HDR;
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
half4 frag(v2f i):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);return half4(DecodeHDR(texCUBE(_Tex,i.ray),_Tex_HDR),1);}
ENDCG
}
}
}
