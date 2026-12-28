Shader "Regatta/Hydrocraft" {
Properties { _BodyPaint("Paint",Color)=(.16,.34,.6,1) _Neon("Trim",Color)=(.2,.85,1,1) _Racing("Livery",Vector)=(63,6,0,0) _Drive("Drive",Vector)=(0,0,0,0) }
SubShader { Tags {"RenderType"="Opaque" "Queue"="Geometry"} Cull Off
Pass { CGPROGRAM
#pragma target 3.5
#pragma vertex vert
#pragma fragment frag
#pragma multi_compile_fog
#include "UnityCG.cginc"
float4 _BodyPaint,_Neon,_Racing,_Drive;
struct app {float4 vertex:POSITION;float3 normal:NORMAL;float4 color:COLOR;float2 uv:TEXCOORD0;};
struct v2f {float4 pos:SV_POSITION;float3 world:TEXCOORD0;float3 norm:TEXCOORD1;float3 local:TEXCOORD2;float2 skin:TEXCOORD3;float4 color:COLOR; UNITY_FOG_COORDS(4)};
v2f vert(app v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;o.norm=UnityObjectToWorldNormal(v.normal);o.local=v.vertex.xyz;o.skin=v.uv;o.color=v.color;UNITY_TRANSFER_FOG(o,o.pos);return o;}
float4 frag(v2f i):SV_Target {
 float3 n=normalize(i.norm),v=normalize(_WorldSpaceCameraPos-i.world),l=normalize(float3(-.39,.84,.37));
 float s=round(i.skin.x), e=0., rough=0.34;
 float3 base=i.color.rgb;
 if(s==1){base=_BodyPaint.rgb;float x=abs(i.local.x);float z=i.local.z;
 float stripe=_Racing.z<.5?1.-smoothstep(.09,.13,abs(x-.29)):_Racing.z<1.5?1.-smoothstep(.055,.09,abs(x-(.18+.18*abs(z)))):0.;
 base=lerp(base,_Neon.rgb,stripe*.82*step(.74,i.local.y));}
 if(s==2||s==12||s==13){float grain=.92+.08*sin((i.local.x+i.local.z)*210.)*sin((i.local.x-i.local.z)*210.);base*=grain;rough=.72;}
 if(s==3){base=float3(.37,.48,.62);rough=.22;}
 if(s==4){base=float3(.015,.032,.057);rough=.12;}
 if(s==5||s==6||s==9||s==10||s==11){base=s==11?float3(1,.025,.012):s==10?float3(.76,.93,1):_Neon.rgb;e=s==6?1.5+1.6*_Drive.w:1.28;}
 if(s==8){float detail=round(i.skin.y);float segment=fmod(detail,7.);float bits=detail<7?_Racing.x:_Racing.y;
 if(fmod(floor(bits/exp2(segment)),2.)<.5)discard; base=float3(.92,.98,1.);e=.4;}
 float ndl=saturate(dot(n,l));float facing=saturate(dot(n,v));float3 h=normalize(l+v);
 float spec=pow(saturate(dot(n,h)),lerp(96,16,rough));
 float fres=pow(1-facing,3);float sheen=smoothstep(.2,.9,reflect(-v,n).y);
 float3 col=base*(.46+.8*ndl)+float3(.44,.68,.88)*fres*.23+spec*lerp(.78,.16,rough)+float3(.23,.37,.55)*sheen*.22+base*e;
 float4 result=float4(col,1);UNITY_APPLY_FOG(i.fogCoord,result);return result;}
ENDCG }
UsePass "Regatta/Hull/SHADOWCASTER"
} Fallback "Diffuse" }
