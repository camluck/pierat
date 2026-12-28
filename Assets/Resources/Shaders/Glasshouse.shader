Shader "Regatta/Glasshouse"
{
    SubShader
    {
        Tags { "Queue"="Transparent-50" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            Cull Off
            ZTest LEqual
            ZWrite Off

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Paint.cginc"

            float3 _TradeSun;
            float4 _GlassHits[4];   // contact position in the shell, start time
            float4 _GlassPilots[2]; // position on water, approach light, speed

            struct Interpolators
            {
                float4 pos : SV_POSITION;
                float3 local : TEXCOORD0;
                float3 ray : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float2 arc : TEXCOORD3;
            };
            Interpolators vert(appdata_base v)
            {
                Interpolators o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.local=v.vertex.xyz;
                o.ray=mul(unity_ObjectToWorld,v.vertex).xyz-_WorldSpaceCameraPos;
                o.normal=UnityObjectToWorldNormal(v.normal);
                o.arc=v.texcoord.xy;
                return o;
            }

            // Integrate a thin painted edge over the pixel footprint. The
            // distant panes keep their transparency at split-screen resolutions.
            float edgeCoverage(float offset, float radius, float aa)
            {
                return saturate((radius-abs(offset))/aa+.5)*min(1.,2.*radius/aa);
            }
            void coat(inout half4 surface, half3 pigment, half amount)
            {
                surface=lerp(surface,half4(prLinear(pigment),1.),saturate(amount));
            }
            half4 frag(Interpolators i) : SV_Target
            {
                float3 ray=normalize(i.ray);
                float3 n=normalize(i.normal);
                float grazing=1.-saturate(abs(dot(n,ray)));
                float sun=saturate(dot(ray,_TradeSun));
                float warmth=saturate(.54+.46*dot(n,_TradeSun));
                float u=i.arc.x, v=i.arc.y;
                float radial=length(i.local.xz);
                float span=max(1.,radial*.39269908);
                float crown=smoothstep(8.,20.,radial);
                float aa=clamp(max(fwidth(u)*span,fwidth(v)),.024,2.4);

                // Two families of continuously curved lead lines wind around
                // the vault. Cell indices wrap after 32 panes at the UV seam.
                float2 panes=2.*u+float2(1.,-1.)*(v/14.+.12*sin(v*.103));
                float2 gap=abs(frac(panes+.5)-.5);
                float2 feather=clamp(fwidth(panes),.002,.21);
                float net=max(edgeCoverage(gap.x,.007,feather.x),
                              edgeCoverage(gap.y,.007,feather.y))*crown;
                float bevel=max(edgeCoverage(gap.x-.013,.004,feather.x),
                                edgeCoverage(gap.y-.013,.004,feather.y))*crown;
                float pane=prHash(frac(floor(panes)/32.)*32.)*crown;

                // A high arch springs from each pair of piers. The ribs
                // continue over the roof to a circular brass skylight.
                float x=frac(u)-.5;
                float arch=(length(float2(x*2.,max(0.,v-5.3)/25.8))-1.)*26.;
                float rib=abs(frac(u+.5)-.5)*span;
                float collar=abs(radial-11.);
                float steel=max(edgeCoverage(arch,.56,aa),
                            max(edgeCoverage(rib,.38,aa)*smoothstep(10.,12.,radial),
                                edgeCoverage(collar,.66,aa)));
                float lip=max(edgeCoverage(arch-.29,.14,aa),
                          max(edgeCoverage(rib-.2,.083,aa)*smoothstep(10.,12.,radial),
                              edgeCoverage(collar-.36,.18,aa)));
                float gilding=max(edgeCoverage(arch+1.08,.12,aa)*smoothstep(4.,13.,v),
                                  edgeCoverage(collar-1.44,.12,aa));
                float gem=abs(x)*54.88+abs(v-31.1)*.84;
                float clasp=edgeCoverage(gem,1.81,aa);
                float inlay=edgeCoverage(gem,1.04,aa);

                // Brighten only a local section when a pilot approaches.
                float glow=0.;
                [unroll] for(int k=0;k<2;k++)
                {
                    float4 boat=_GlassPilots[k];
                    float d=length(i.local.xz-boat.xy);
                    glow=max(glow,boat.z*(1.-smoothstep(4.,32.,d))*(.74+.26*boat.w));
                }
                glow*=1.-smoothstep(1.,16.,v);

                // Impact ripples run along the lower wall, clear of the water.
                float pulse=0., echo=0., flash=0.;
                [unroll] for(int j=0;j<4;j++)
                {
                    float4 hit=_GlassHits[j];
                    float age=(_Time.y-hit.w)*.91;
                    [branch] if(age>=0. && age<1.)
                    {
                        float left=1.-age;
                        float d=length(i.local-hit.xyz);
                        float front=d-1.-23.*(1.-left*left);
                        pulse=max(pulse,left*edgeCoverage(front,.41,aa));
                        echo=max(echo,left*edgeCoverage(front+2.4,.16,aa));
                        flash=max(flash,left*prStripe(front,.6,5.)+
                            left*left*(1.-smoothstep(0.,10.,d)));
                    }
                }

                // Premultiplied glass with broad sun streaks and a pale edge
                // reflection. Leave clear sight lines through the center.
                float sheen=prStripe(frac(panes.x*.5+.39)-.5,.036,.065)*crown;
                float sky=smoothstep(2.,48.,v);
                float frost=.048+.033*pane+.054*sky+.11*grazing*grazing;
                float reflected=.023*sheen*(.6+pane)+.082*smoothstep(.89,1.,sun);
                half4 c=half4(0.,0.,0.,0.);
                coat(c,half3(.11,.82,.88),frost+.135*glow+.21*flash);
                coat(c,half3(.94,1.,.95),reflected);
                coat(c,half3(.04,.48,.57),net*.43);
                coat(c,half3(.81,1.,.97),bevel*.72);
                coat(c,lerp(half3(.025,.27,.36),half3(.04,.52,.57),warmth),steel*.89);
                coat(c,half3(.60,1.,.94),lip*.96);
                coat(c,lerp(half3(.96,.56,.18),half3(1.,.87,.48),warmth),max(gilding,clasp)*.96);
                coat(c,half3(.03,.66,.68),inlay*.95);

                float halo=prStripe(arch-.29,.08,1.05);
                c.rgb+=half3(.24,.93,.85)*(.062*halo+.27*net*(glow+flash));
                c.rgb+=half3(.02,.52,.66)*(.28*glow+.36*flash);
                c.rgb+=half3(.62,1.,.94)*pulse+half3(1.,.71,.22)*echo;
                c.rgb+=half3(1.,.88,.55)*(.23*clasp+.17*lip)*warmth;
                return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
