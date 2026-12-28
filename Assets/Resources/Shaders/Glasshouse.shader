Shader "Regatta/Glasshouse" {
 SubShader{Tags{"Queue"="Transparent-50" "RenderType"="Transparent" "IgnoreProjector"="True"} Pass{
 Blend One OneMinusSrcAlpha Cull Off ZTest LEqual ZWrite Off
 CGPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 float4 _GlassHits[4],_GlassPilots[2];
 struct v2f{float4 pos:SV_POSITION;float3 local:TEXCOORD0;float2 uv:TEXCOORD1;};
 v2f vert(appdata_base v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.local=v.vertex.xyz;o.uv=v.texcoord.xy;return o;}
 half4 frag(v2f i):SV_Target{
   float u=i.uv.x,v=i.uv.y;
   float pane=abs(frac(u*.5)-.5);
   float aa=clamp(fwidth(u)*.5,.007,.1);
   float rib=(1-smoothstep(.006,.006+aa,pane))*.12;
   float rail=(1-smoothstep(.12,.12+max(.04,fwidth(v)),abs(v-4.6)))*.18;
   float hit=0;
   [unroll]for(int j=0;j<4;j++){float4 h=_GlassHits[j];float age=_Time.y-h.w;float radius=length(i.local-h.xyz);hit=max(hit,(1-smoothstep(.25,1.1,abs(radius-age*24)))*saturate(1-age*.8)*step(0,age));}
   float3 tone=i.local.z>0?float3(1,.26,.29):float3(.15,.83,1.);
   float opacity=saturate(rib+rail+hit*.85);
   return half4(tone*opacity,opacity);
 }
 ENDCG
 }}
}
