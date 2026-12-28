Shader "Regatta/Flood" { SubShader{Tags{"Queue"="Transparent" "RenderType"="Transparent"} Cull Off ZWrite Off Blend SrcAlpha One
Pass{CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
struct app{float4 vertex:POSITION;float4 color:COLOR;float4 uv:TEXCOORD0;};
struct v2f{float4 pos:SV_POSITION;float4 uv:TEXCOORD0;};
v2f vert(app v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;return o;}
float4 frag(v2f i):SV_Target {float d=length((i.uv.xy-.5)*2);return float4(.6,.82,1,exp(-d*d*8)*.45);}
ENDCG}}}
