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
            float _ArenaTheme;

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
                if(_ArenaTheme>1.5){
                    // A single painted sun or moon is the north mark. Its
                    // reflection points down the same bearing on the water.
                    bool neon=_ArenaTheme<2.5;
                    float3 low=neon?float3(.98,.26,.68):float3(1.,.80,.4);
                    float3 mid=neon?float3(.25,.18,.59):float3(.975,.32,.30);
                    float3 high=neon?float3(.045,.035,.21):float3(.28,.13,.44);
                    blue=lerp(low,mid,smoothstep(-.023,.28,h));
                    blue=lerp(blue,high,smoothstep(.23,.68,h));
                    float3 wisp=neon?float3(.39,.28,.83):float3(.71,.24,.36);
                    blue=lerp(blue,wisp+(stroke-.5)*.09,density*.54);
                    float d=distance(ray,normalize(float3(.285,.091,1.)));
                    float halo=1.-smoothstep(.03,.19,d);
                    blue+=halo*halo*(neon?float3(.48,.14,.44):float3(.75,.51,.26));
                    float bands=neon?lerp(.32,1.,smoothstep(.12,.19,frac(h*95.))+
                        (1.-smoothstep(.12,.19,frac(h*95.)))*smoothstep(.083,.095,h)):1.;
                    float3 disc=neon?lerp(float3(1.,.46,.70),float3(1.,.96,.77),smoothstep(.025,.12,h))
                                    :float3(1.,.96,.70);
                    blue=lerp(blue,disc,(1.-smoothstep(.051,.053,d))*bands);
                }
                return half4(prLinear(saturate(blue)),1);
            }
            ENDCG
        }
    }
    Fallback "Skybox/Procedural"
}
