Shader "Regatta/Flux" {Properties{_Color("Paint",Color)=(.6,.85,.95,1) _Orb("Ball",Float)=0}
SubShader{Tags{"RenderType"="Opaque"} Pass{CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#pragma multi_compile_fog
#include "UnityCG.cginc"
float4 _Color;float _Orb;
struct v2f{float4 pos:SV_POSITION;float3 n:TEXCOORD0;float3 w:TEXCOORD1;float3 l:TEXCOORD2;UNITY_FOG_COORDS(3)};
v2f vert(appdata_base v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.n=UnityObjectToWorldNormal(v.normal);o.w=mul(unity_ObjectToWorld,v.vertex).xyz;o.l=v.vertex.xyz;UNITY_TRANSFER_FOG(o,o.pos);return o;}
float4 frag(v2f i):SV_Target {float3 n=normalize(i.n),v=normalize(_WorldSpaceCameraPos-i.w);float3 l=normalize(float3(-.4,.84,.37));float3 base=_Color.rgb;
if(_Orb>.5){float3 p=normalize(i.l);float seam=1.-smoothstep(.025,.07,min(abs(p.x),min(abs(p.y),abs(p.z))));float accent=step(.72,max(abs(p.x),max(abs(p.y),abs(p.z))));base=lerp(float3(.84,.88,.91),float3(.018,.031,.052),seam);base=lerp(base,float3(.12,.74,.95),accent*.42);}
float3 c=base*(.42+.88*saturate(dot(n,l)))+pow(saturate(dot(n,normalize(l+v))),48)*.65+pow(1.-saturate(dot(n,v)),3)*float3(.12,.37,.56);
float4 r=float4(c,1);UNITY_APPLY_FOG(i.fogCoord,r);return r;}
ENDCG}}}
