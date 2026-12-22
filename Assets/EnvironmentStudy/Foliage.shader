Shader "EnvironmentStudy/Leaves" {
Properties {
_MainTex ("Color and opacity",2D)="white"{}
_Color ("Base",Color)=(1,1,1,1)
_Tip ("Tips",Color)=(1,1,1,1)
_Cutoff ("Cutoff",Range(0,1))=0.5
}
SubShader {
Tags {"Queue"="AlphaTest" "RenderType"="TransparentCutout" "IgnoreProjector"="True"}
Cull Off
CGPROGRAM
#pragma surface surf Lambert alphatest:_Cutoff addshadow fullforwardshadows
#pragma target 3.0
sampler2D _MainTex;
fixed4 _Color,_Tip;
struct Input {float2 uv_MainTex; float facing:VFACE;};
void surf(Input IN,inout SurfaceOutput o){
fixed4 c=tex2D(_MainTex,IN.uv_MainTex);
fixed3 albedo=c.rgb*lerp(_Color.rgb,_Tip.rgb,saturate(IN.uv_MainTex.y));
o.Albedo=albedo;
o.Normal=half3(0,0,IN.facing>=0?1:-1);
o.Emission=albedo*.14;
o.Alpha=c.a;
}
ENDCG
}
Fallback "Transparent/Cutout/Diffuse"
}
