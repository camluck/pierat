Shader "Regatta/VelocitySky" {
 SubShader { Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"} Cull Off ZWrite Off Pass{
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct app{float4 vertex:POSITION;};struct v2f{float4 pos:SV_POSITION;float3 direction:TEXCOORD0;};
 v2f vert(app v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.direction=v.vertex.xyz;return o;}
 half4 frag(v2f i):SV_Target{float h=saturate(normalize(i.direction).y);float3 c=lerp(float3(.075,.113,.20),float3(.014,.025,.068),h);return half4(c,1);}
 ENDCG
 }}
}
