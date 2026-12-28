Shader "Regatta/Plume"
{
    Properties { _Tint ("Spray tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Paint.cginc"
            half4 _Tint;
            struct Spray {float4 vertex:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR;};
            struct Varyings {float4 pos:SV_POSITION; float2 p:TEXCOORD0; half4 color:COLOR;};
            Varyings vert(Spray v)
            {
                Varyings o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.p=v.uv*2.-1.;
                o.color=half4(prLinear(v.color.rgb),v.color.a)*_Tint;
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                float rr=dot(i.p,i.p);
                float fade=1.-smoothstep(.12,.99,rr);
                float2 shift=i.p-float2(-.24,.27);
                float pearl=1.-smoothstep(.035,.17,dot(shift,shift));
                float3 c=i.color.rgb*(1.-.16*rr)+pearl*.18;
                return half4(c,i.color.a*fade);
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
