Shader "Regatta/Grandstand" {
Properties { _Seats("Seats",2D)="white"{} }
SubShader { Tags{"RenderType"="Opaque"} Cull Off Pass { CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#pragma multi_compile_fog
#include "UnityCG.cginc"
struct app{float4 vertex:POSITION;float4 color:COLOR;float4 uv:TEXCOORD0;};
struct v2f{float4 pos:SV_POSITION;float4 color:COLOR;float4 uv:TEXCOORD0;UNITY_FOG_COORDS(1)};
v2f vert(app v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.color=v.color;o.uv=v.uv;UNITY_TRANSFER_FOG(o,o.pos);return o;}
sampler2D _Seats;
float4 frag(v2f i):SV_Target{
 float3 col=i.color.rgb; float type=round(i.uv.z);
 if(type==2){float2 cell=i.uv.xy*float2(72,12);float2 grid=frac(cell);float dotSeat=step(.14,grid.x)*step(grid.x,.84)*step(.16,grid.y)*step(grid.y,.77);
 col*=.55+.62*dotSeat;col+=tex2D(_Seats,i.uv.xy*float2(5,2)).rgb*dotSeat*.17;}
 if(type==3||type==4){float lane=step(.45,frac(i.uv.x*9+i.uv.y*2));col=lerp(col,float3(.7,.92,1)*.7,lane*.37);col+=.12*step(.9,frac(i.uv.y*5));}
 if(type==5){float3 tint=float3(.08,.25,.41);col=lerp(tint,col,step(.1,frac(i.uv.x*12))*.45);}
 if(type==1||type==7)col*=1.3;else col*=.66;
 float4 result=float4(col,1); UNITY_APPLY_FOG(i.fogCoord,result);return result;
} ENDCG } } }
