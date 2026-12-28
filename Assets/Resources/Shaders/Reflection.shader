Shader "Regatta/Reflection"
{
 SubShader
 {
  Tags {"RenderType"="Opaque"}
  Pass
  {
   ZWrite On Cull Off
   CGPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Paint.cginc"
   struct Vertex {float4 pos:POSITION; float3 normal:NORMAL; float4 col:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Varying {float4 pos:SV_POSITION; half3 ink:TEXCOORD0; float y:TEXCOORD1;};
   Varying vert(Vertex v){
       UNITY_SETUP_INSTANCE_ID(v);
       Varying o;
       o.pos=UnityObjectToClipPos(v.pos);
       o.y=mul(unity_ObjectToWorld,v.pos).y;
       o.ink=prLinear(v.col.rgb)*(.78+.28*saturate(dot(UnityObjectToWorldNormal(v.normal),float3(-.51,.8,-.32))));
       return o;
   }
   half4 frag(Varying i):SV_Target{
       clip(i.y-.035);
       return half4(i.ink,1);
   }
   ENDCG
  }
 }
}
