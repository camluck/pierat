Shader "Regatta/TradeWinds"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Paint.cginc"
            float3 _TradeSun;

            struct Sky { float4 pos : SV_POSITION; float3 direction : TEXCOORD0; };
            Sky vert(appdata_base v)
            {
                Sky o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.direction=v.vertex.xyz;
                return o;
            }
            half4 frag(Sky i) : SV_Target
            {
                float3 ray=normalize(i.direction);
                float h=saturate(ray.y);
                float sun=saturate(dot(ray,_TradeSun));
                float3 blue=lerp(float3(.69,.953,1.),float3(.049,.591,.974),smoothstep(-.042,.40,h));
                blue=lerp(blue,float3(.12,.385,.869),smoothstep(.34,1.08,h));
                blue+=float3(.37,.22,.13)*pow(sun,13.);
                blue+=float3(.58,.46,.21)*smoothstep(.995,.998,sun);

                // Height projection and layered brush marks give the cloud
                // banks a pale blue belly, cream middle and sunlit cap.
                float2 p=ray.xz/(h+.081)*1.19+float2(.012,.005)*_Time.y;
                float mass=.61*prNoise(p)+.25*prNoise(prTurn(p)*2.14);
                float body=mass+.10*prNoise(p*5.43)+.04*prNoise(prTurn(p)*13.14);
                float stroke=prNoise(p*float2(11.,23.));
                float billow=body+(stroke-.5)*.028;
                float density=smoothstep(.524,.548,billow)*smoothstep(.017,.107,h);
                float3 puff=lerp(float3(.658,.823,.97),float3(.983,.99,.94),smoothstep(.525,.61,billow+.035*h));
                puff+=float3(.19,.13,.06)*prStripe(billow-.559,.009,.021)*(.46+.54*sun);
                puff+=(stroke-.5)*.029;
                blue=lerp(blue,puff,density);
                return half4(prLinear(saturate(blue)),1);
            }
            ENDCG
        }
    }
    Fallback "Skybox/Procedural"
}
