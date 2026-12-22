Shader "EnvironmentStudy/Sandstone" {
Properties {
_Color ("Sand shadow",Color)=(.34,.16,.075,1)
_Lit ("Sand ridge",Color)=(.54,.29,.12,1)
}
SubShader {
Tags {"RenderType"="Opaque"}
Pass{
CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#pragma multi_compile_fog
#pragma multi_compile_instancing
#include "UnityCG.cginc"
struct app {float4 vertex:POSITION;float3 normal:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID};
struct v2f {float4 pos:SV_POSITION;float f:TEXCOORD0;UNITY_FOG_COORDS(1) UNITY_VERTEX_OUTPUT_STEREO};
float4 _Color,_Lit;
v2f vert(app v){
UNITY_SETUP_INSTANCE_ID(v);
v2f o; UNITY_INITIALIZE_OUTPUT(v2f,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
o.pos=UnityObjectToClipPos(v.vertex);
o.f=saturate(dot(UnityObjectToWorldNormal(v.normal),normalize(float3(.45,.5,-.35)))*.7+.17);
UNITY_TRANSFER_FOG(o,o.pos);return o;
}
half4 frag(v2f i):SV_Target{half4 c=lerp(_Color,_Lit,i.f);UNITY_APPLY_FOG(i.fogCoord,c);return c;}
ENDCG
}
}
}
