Shader "Regatta/Dock"
{
    Properties
    {
        _Aspect ("Dock width over height", Float) = 4.6
        _DockTime ("Seconds in port", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Paint.cginc"

            float _Aspect, _DockTime;
            struct Harbor { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Harbor vert(appdata_base v)
            {
                Harbor o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy;
                return o;
            }

            // All lengths measured in viewport heights so the end islands
            // frame the crew even when the lobby changes aspect ratio.
            float ink(float d,float aa) { return 1.-smoothstep(-aa,aa,d); }
            float box(float2 p,float x,float y) { return max(abs(p.x)-x,abs(p.y)-y); }

            float palm(float2 p,float sway)
            {
                float bend=.045*p.y+1.8*p.y*p.y;
                float stem=max(abs(p.x-bend)-(.009-.034*p.y),abs(p.y-.071)-.072);
                p-=float2(.042,.141);
                p.y+=p.x*sway;
                // Upper and lower pairs of crescent-shaped fronds.
                float x=abs(p.x+.1*p.y);
                float lower=abs(p.y-x*(.50-8.*x))-.015+abs(x-.049)*.31;
                float upper=abs(p.y-x*(1.50-12.*x))-.015+abs(x-.041)*.35;
                return min(stem,min(upper,lower));
            }

            float3 beacon(float3 c,float2 p,float aa)
            {
                float3 navy=float3(.12,.26,.42), red=float3(.97,.26,.20);
                float stem=max(abs(p.x)-.039+p.y*.112,abs(p.y-.073)-.073);
                float3 chalk=lerp(float3(.55,.74,.83),float3(1.,.99,.84),smoothstep(-.015,-.009,p.x));
                float band=ink(abs(p.y-.092)-.018,aa);
                c=lerp(c,lerp(chalk,red*(.68+.32*step(-.013,p.x)),band),ink(stem,aa));
                float ledge=box(p-float2(0,.143),.043,.007);
                float lamp=box(p-float2(0,.17),.025,.021);
                float roof=max(p.y-.217+.74*abs(p.x),.19-p.y);
                float door=box(p-float2(0,.019),.009,.019);
                c=lerp(c,navy,ink(min(door,min(ledge,lamp)),aa));
                c=lerp(c,red,ink(roof,aa));
                c=lerp(c,float3(1.,.91,.42),ink(box(p-float2(.003,.17),.016,.012),aa));
                c+=float3(.4,.23,.08)*ink(length(p-float2(.004,.17))-.012,.046);
                return c;
            }

            float3 skyline(float2 p,float sunX,float aa,float t)
            {
                float3 c=lerp(float3(.79,.976,1.),float3(.06,.6,.96),smoothstep(.003,.382,p.y));
                float2 delta=p-float2(sunX,.131);
                float d=length(delta);
                float glow=saturate(1.-d/.55);
                c+=glow*glow*float3(.79,.28,.03);
                c=lerp(c,float3(1.,.979,.712),ink(d-.093,aa));

                float2 q=float2(p.x*.86+t*.008,p.y*2.65);
                float fluff=prNoise(q*2.5)*.65+prNoise(q*5.7)*.25+prNoise(q*13.)*.10;
                float mass=fluff-.53-abs(p.y-.121)*1.46;
                float3 cloud=lerp(float3(.71,.91,1.),float3(1.,.996,.90),smoothstep(.052,.17,p.y));
                cloud+=float3(.12,.09,.03)*prStripe(mass-.016,.003,.012);
                c=lerp(c,cloud,.84*smoothstep(-.008,.005,mass));

                // Cool Atlantic haze and two bands of distant headlands.
                float coast=.073*prNoise(float2(p.x*2.78,4.))+.021*prNoise(float2(p.x*14.,1.))-.016;
                coast-=.045*glow;
                c=lerp(c,float3(.40,.76,.83),ink(p.y-coast,aa));
                c=lerp(c,float3(.19,.616,.721),ink(p.y-.042*prNoise(float2(p.x*7.6,8.))+.008+.03*glow,aa));

                bool west=p.x<_Aspect*.5;
                float x=min(p.x,_Aspect-p.x);
                if(x<.68)
                {
                    float h=.113-.19*x+.014*prNoise(float2(x*36.,1.));
                    h+=.023*prStripe(x-.22,.055,.075);
                    if(west)c=beacon(c,float2(x-.224,p.y-.085),aa);
                    float tree=west ? palm(float2(x-.034,p.y-.099),.05*sin(t*1.4)) :
                                      palm(float2(x-.127,p.y-.087),.065*sin(t*1.36));
                    float sapling=palm(float2(x-.341,p.y-.049)*1.57,.05*sin(t*1.5))*.637;
                    c=lerp(c,float3(.055,.355,.425),ink(min(tree,sapling),aa));
                    float3 slope=lerp(float3(.075,.406,.52),float3(.145,.636,.54),smoothstep(.006,.025,p.y-.52*h));
                    slope=lerp(slope,float3(.976,.82,.52),ink(p.y-.012-.012*prNoise(float2(6.*x,2.)),aa));
                    c=lerp(c,slope,ink(p.y-h,aa));
                }
                return c;
            }

            float3 tide(float2 p,float sunX,float t)
            {
                float depth=-p.y;
                float3 c=lerp(float3(.215,.818,.92),float3(.013,.681,.797),smoothstep(0.,.32,depth));
                c=lerp(c,float3(.026,.199,.391),smoothstep(.294,.67,depth));
                // Horizontal cuts in broad patches of blue and turquoise.
                // Keep contrast low in the band occupied by hulls and rings.
                float2 q=float2(p.x*3.4,depth*17.);
                float ripple=prNoise(q*float2(1.5,3.7)+float2(-.275*t,.37*t));
                float swell=prNoise(q+float2(.147*t,.226*t)+ripple*.35);
                float crest=prNoise(q*float2(3.6,6.2)+float2(.22*t,-.435*t)+swell*.53);
                c+=float3(.021,.104,.111)*(smoothstep(.54,.62,swell)-.47);
                c+=float3(.073,.116,.114)*(smoothstep(.51,.56,ripple)-.5);
                float light=1.-smoothstep(.026,.215+.8*depth,abs(p.x-sunX+.195*(ripple-.5)));
                float shade=saturate(1.-depth*1.62);
                c+=float3(.53,.24,.078)*light*shade*(.37+.8*smoothstep(.44,.62,crest));
                float sparkle=smoothstep(.793,.858,.77*crest+.23*ripple+.141*light);
                c=lerp(c,float3(1.,1.,.89),sparkle*(.16+.72*shade));
                c+=float3(.31,.185,.1)*prStripe(depth,.001,.004);
                return c;
            }

            half4 frag(Harbor i) : SV_Target
            {
                float2 p=float2(i.uv.x*_Aspect,i.uv.y-.64);
                float aa=max(.00075,fwidth(p.y)*.65);
                float sunX=_Aspect*.692;
                float3 rgb;
                if(p.y>0.)rgb=skyline(p,sunX,aa,_DockTime);
                else rgb=tide(p,sunX,_DockTime);
                return half4(prLinear(saturate(rgb)),1);
            }
            ENDCG
        }
    }
    Fallback Off
}
