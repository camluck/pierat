Shader "Regatta/Lagoon"
{
    Properties
    {
        _Bath ("Water lighting profile", Float) = 0
        _FieldSport ("Orb field marks", Float) = 0
        _Goal ("Delivery ring", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+40" }
        Cull Off
        CGINCLUDE
        #include "Paint.cginc"
        float _Bath, _FieldSport;
        float4x4 _WashView;
        float _WashAmount;
        sampler2D _WashMap;
        float4 _Goal, _Pilots[8], _Shoals[9], _Basin;
        // Shared by camera depth, shadow and color passes. Keep the peak
        // displacement under .08 so pickups and breaking spray stay visible.
        float swell(float2 p, float t)
        {
            float a=sin(dot(p,float2(.51,.32))+t*1.76);
            float b=sin(dot(p,float2(-.34,.82))+t*2.16);
            float c=sin(dot(p,float2(.95,-.61))-t*2.42);
            return (.036*a+.026*b+.015*c)*(1.-.22*_Bath);
        }
        ENDCG
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            ZWrite On
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma multi_compile_fog
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            float4 _Jets[12]; // world XZ, capture radius, remaining activation

            struct Surface
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                SHADOW_COORDS(1)
                UNITY_FOG_COORDS(2)
            };
            Surface vert(appdata_base v)
            {
                Surface o;
                v.vertex.y+=swell(v.vertex.xz,_Time.y);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.pos=UnityObjectToClipPos(v.vertex);
                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }

            // Signed bow arc, narrow twin diverging wake and contact stain.
            float3 disturbance(float2 p, float t, float churn)
            {
                float spray=0., reflected=0., contact=0.;
                [unroll]
                for(int i=0;i<8;i++)
                {
                    float4 boat=_Pilots[i];
                    float2 delta=p-boat.xy;
                    float dd=dot(delta,delta);
                    if(dd<154.)
                    {
                        float magnitude=max(1.,length(boat.zw));
                        float speed=magnitude-1.;
                        float2 forward=boat.zw/magnitude;
                        float along=dot(delta,forward);
                        float beam=abs(dot(delta,float2(forward.y,-forward.x)));
                        float hull=length(float2(beam,along*.61));
                        float s=saturate((-along-.15)/(2.5+8.1*speed));
                        float wake=beam-1.15-(-along)*.33+churn*(.21+s*.68);
                        float train=smoothstep(-.48,1.15,-along)*(1.-s);
                        float bow=prStripe(hull-1.37+.18*churn,.024,.16);
                        float edge=prStripe(wake,.054+.13*s,.21+.27*s)*train;
                        float crest=prStripe(wake-.43-.26*sin(t*5.+along*2.),.011,.12)*train;
                        float ripple=abs(frac(.79*hull-.86*t+.15*churn)-.5);
                        spray=max(spray,bow*(.30+.70*speed)+edge*speed*1.44+crest*.78*speed);
                        reflected=max(reflected,prStripe(ripple,.024,.10)*saturate(1.-hull*.30)*.74+edge*.71);
                        contact=max(contact,1.-smoothstep(.64,1.68,hull));
                    }
                }
                return float3(spray,reflected,contact);
            }

            // Only distance tests run outside the twelve boost pools. Polar
            // coordinates are evaluated once, on the displaced water surface.
            float3 jetWater(float3 base, float2 p, float2 twist, float t, float brush)
            {
                float pixel=length(fwidth(p));
                float best=1.e9;
                float4 jet=0.;
                [unroll] for(int j=0;j<12;j++)
                {
                    float4 candidate=_Jets[j];
                    float2 offset=p-candidate.xy;
                    float d2=dot(offset,offset);
                    bool nearer=d2<best && candidate.z>.01;
                    jet=nearer?candidate:jet;
                    best=nearer?d2:best;
                }
                float3 composite=base;
                [branch] if(jet.z>.01 && best<=2.56*jet.z*jet.z)
                {
                    float hit=saturate(jet.w);
                    float2 q=(p-jet.xy)/jet.z+twist*.037;
                    float r=length(q);
                    float angle=atan2(q.y,q.x+.00001)*.15915494;
                    float aa=clamp(pixel/jet.z,.003,.19);
                    float detail=1.-smoothstep(.038,.19,aa);
                    float grain=brush-.5;
                    float radial=r+.016*grain;
                    float phase=t*.79-hit*hit+dot(jet.xy,float2(.071,.053));

                    // A deep eye, translucent turquoise shelf and a darker groove
                    // below the lip keep the silhouette legible against whitecaps.
                    float pool=1.-smoothstep(.94-aa*.3,1.05+aa*.3,radial);
                    float3 bed=lerp(float3(.012,.108,.257),float3(.006,.68,.68),
                        smoothstep(.08,.84,radial));
                    bed+=float3(.014,.073,.103)*grain;
                    bed*=1.-.39*prStripe(radial-.925,.022,.078+aa*.42);
                    float3 c=lerp(base,bed,.92*pool);
                    const float3 jade=float3(.13,1.,.71);
                    const float3 cyan=float3(.06,.95,1.);
                    const float3 foam=float3(.92,1.,.98);

                    // Three tapered arms with a bright leading lip, dark trough
                    // and a shorter detached sliver of spray behind each crest.
                    float curl=3.*angle+1.52*r+.24*r*r-phase+.027*grain;
                    float arm=frac(curl+.5)-.5;
                    float taper=smoothstep(.065,.39,r)*(1.-smoothstep(.59,1.006,r));
                    float width=(.156+.061*hit)*taper;
                    float soft=clamp(aa*(.83+.19/max(.21,r)),.009,.20);
                    float ribbon=prStripe(arm,width,soft)*smoothstep(.0,.21,taper);
                    float lip=prStripe(arm+.52*width,width*.23,soft);
                    float linelet=prStripe(arm-.266,.026,.014+soft)*
                        smoothstep(.23,.50,r)*(1.-smoothstep(.63,.84,r));
                    float hollow=prStripe(arm+width+.067,.026,.096+soft);
                    c*=1.-.35*hollow*taper;
                    c=lerp(c,lerp(cyan,jade,saturate(.5-arm*2.7)),ribbon);
                    c=lerp(c,foam,saturate(lip*ribbon+.97*linelet*detail));

                    // The broken race markings rotate against the water. Keep a
                    // broad, quiet band when the camera foreshortens the fine cuts.
                    float edge=radial-1.;
                    float arc=frac(9.*angle+t*.61+hit+.97*edge);
                    float gap=smoothstep(.0,.10,arc)*(1.-smoothstep(.71,.81,arc));
                    float rim=prStripe(edge,.024,.024+aa*.54);
                    float flake=prStripe(edge-.094,.009,.018+aa*.36)*
                        smoothstep(.02,.23,arc)*(1.-smoothstep(.28,.47,arc))*detail;
                    c+=float3(.025,.28,.19)*prStripe(edge,.016,.16);
                    c=lerp(c,lerp(jade,foam,.72*gap),rim*lerp(.74,gap,detail));
                    c=lerp(c,foam,flake);

                    // A released boost sends one expanding wave out of the eye.
                    // An integral extra turn avoids a phase jump when retriggered.
                    float front=radial-(.16+1.27*(1.-hit*hit));
                    float blast=hit*prStripe(front,.034,.032+.45*aa);
                    c+=float3(.12,.46,.29)*hit*(prStripe(front,.03,.15)+pool*.54);
                    composite=lerp(c,foam,saturate(blast*1.48));
                }
                return composite;
            }

            half4 frag(Surface i) : SV_Target
            {
                float2 p=i.world.xz;
                float t=_Time.y;
                float3 delta=_WorldSpaceCameraPos-i.world;
                float dist=length(delta);
                float3 v=normalize(delta);
                float nearFade=1.-smoothstep(36.,.91*_Basin.x,dist);
                float horizon=1.-smoothstep(.07,.50,v.y);
                float shadow=SHADOW_ATTENUATION(i);

                // Opposing currents slide over each other underneath the
                // foam. A broad wash, broken patches and thin sunlit edges.
                float2 flow=float2(.25,-.17)*t;
                float2 twist=float2(prNoise(.44*p+flow),prNoise(.33*prTurn(p)-flow))-.5;
                float2 uv=p+twist*1.22;
                float large=prNoise(.102*uv+flow*.23);
                float a=prNoise(uv*float2(.29,.47)-flow*.61);
                float b=prNoise(prTurn(uv)*float2(.69,.56)+flow*1.49);
                float brush=prNoise(uv*float2(1.18,3.84)-flow*1.83);
                float field=a*.63+b*.31+brush*.06;
                float aa=clamp(fwidth(field)*.72,.009,.112);
                float patchMask=smoothstep(.528-aa,.54+aa,field);
                float crest=prStripe(field-.655,.008,.015+aa);
                float caustic=prStripe(abs(a-.47)-abs(b-.5)*.37,.004,.013+aa);

                float shore=100.;
                [unroll]for(int j=0;j<9;j++)
                {
                    float4 rock=_Shoals[j];
                    shore=min(shore,length(p-rock.xy)-rock.z);
                }
                if(_Bath>.5)shore=min(shore,_Basin.y-length(p));
                float shallow=1.-smoothstep(-.30,8.1,shore);
                float foamEdge=shore+twist.y*.85+a*.47+.23*sin(2.52*t+b*6.28);
                float lace=1.-smoothstep(.45,.77,foamEdge);
                lace+=prStripe(foamEdge-1.41,.030,.14)*smoothstep(.30,.58,b)*.91;
                lace+=prStripe(foamEdge-2.41,.015,.10)*smoothstep(.51,.76,brush)*.78;

                float3 deep=lerp(float3(.016,.14,.28),float3(.018,.23,.38),_Bath);
                float3 azure=lerp(float3(.034,.46,.59),float3(.085,.54,.67),_Bath);
                float3 c=lerp(deep,azure,saturate(.12+large*.64+.22*a+.14*patchMask));
                c=lerp(c,float3(.12,.63,.66),shallow*.58);
                c+=float3(.068,.074,.055)*patchMask*nearFade;
                c+=float3(.144,.101,.058)*crest*nearFade;
                c+=float3(.062,.047,.021)*caustic*nearFade;
                c+=float3(.049,.062,.044)*(brush-.5)*nearFade;
                // Preserve the close wake scale. At racing distance, smooth
                // the smallest ripples into wide shifting bands of cobalt.
                float beyond=smoothstep(48.,_Basin.x,dist);
                float ocean=prNoise(.037*uv+flow*.15);
                c=lerp(c,lerp(deep,azure,.31+.53*ocean),beyond*.64*(1.-shallow));
                c=lerp(c,float3(.34,.60,.72),.40*horizon*smoothstep(12.,_Basin.x,dist));
                c*=lerp(float3(.48,.66,.83),float3(1,1,1),shadow);
                // Project real scenery in each viewport. Fracture the image into
                // broad strokes so that the moving line of play remains readable.
                float4 projected=mul(_WashView,float4(p.x,0.,p.y,1.));
                float2 lookup=.5+.5*projected.xy/max(.001,projected.w);
                float2 wobble=float2(twist.x+.53*(brush-.5),twist.y+.22*(field-.5));
                float2 reflUV=lookup+wobble*float2(.051,.049);
                float4 reflected=tex2D(_WashMap,reflUV);
                #ifndef UNITY_COLORSPACE_GAMMA
                reflected.rgb=LinearToGammaSpace(reflected.rgb);
                #endif
                float fringe=min(min(lookup.x,1.-lookup.x),min(lookup.y,1.-lookup.y));
                float reflectivity=(.245+.27*horizon+.09*patchMask)*smoothstep(.0,.052,fringe);
                float3 gloss=lerp(reflected.rgb,float3(.06,.59,.76),.21);
                c=lerp(c,gloss,reflectivity*reflected.a*_WashAmount);
                float3 turbulence=disturbance(p,t,brush-.5);
                c*=lerp(float3(1,1,1),float3(.27,.50,.65),turbulence.z);
                c+=float3(.29,.265,.124)*turbulence.y;

                // Short brush-shaped sparkles, strongest under the key light.
                float shine=prNoise(p*float2(1.51,5.2)+twist*1.56+flow*1.51);
                float twinkle=smoothstep(.779,.88,shine)*(.56+.44*patchMask);
                float3 n=normalize(float3(.42*twist.x+.12*(brush-.5),1.,.58*twist.y));
                float lit=saturate(dot(n,normalize(v+_WorldSpaceLightPos0.xyz)));
                float sun=smoothstep(.93,.997,lit);
                c+=float3(.35,.39,.46)*nearFade*shadow*(twinkle+.19*sun);
                float white=saturate(lace+turbulence.x);
                c=lerp(c,lerp(float3(.55,.90,.97),float3(.99,1.,.99),shadow),white);

                // Painted safety buoys share their radius with the physical seam.
                float edgeDistance=length(p)-_Basin.x;
                float theta=atan2(p.x,p.y);
                float soften=clamp(fwidth(edgeDistance)*.64,.024,.46);
                float approach=1.-smoothstep(16.,64.,dist);
                float border=prStripe(edgeDistance+5.65,.095,soften);
                float along=abs(frac(theta*(128./6.2831853))-.5)*2.;
                float chevron=prStripe(edgeDistance+4.46-1.87*along,.36,soften);
                float collar=1.-smoothstep(4.2,5.64,abs(edgeDistance));
                float pulse=.5+.5*sin(5.2*t-1.55*edgeDistance);
                c=lerp(c,float3(.015,.20,.36),collar*(.65+.20*approach));
                c=lerp(c,lerp(float3(1.,.83,.24),float3(1.,.34,.09),approach*pulse),
                    saturate(chevron*(.58+.42*approach)+border*.86));
                float crestLine=edgeDistance+.81+.29*twist.y+.19*sin(theta*104.+t*3.);
                c=lerp(c,float3(.94,.99,1.),prStripe(crestLine,.18,.26+soften)*(.5+.48*brush));
                c=jetWater(c,p,twist,t,brush);
                if(_Goal.z>.01)
                {
                    float r=length(p-_Goal.xy);
                    float arc=r-_Goal.z-.10*sin(4.*t);
                    float ring=prStripe(arc,.122+.106*beyond,.114+min(.38,fwidth(arc)*.56));
                    float wave=frac(t*.67);
                    float pulse=prStripe(arc+1.59*(1.-wave),.007,.117)*sin(wave*3.14159);
                    float zone=1.-smoothstep(-2.,1.39,arc);
                    c=lerp(c,float3(.94,.64,.13),.18*zone);
                    c+=float3(.46,.29,.04)*exp2(-2.12*abs(arc));
                    c=lerp(c,float3(1.,1.,.81),saturate(ring+.55*pulse));
                }
                half4 result=half4(prLinear(saturate(c)),1);
                float2 pitchPos=i.world.xz;
                float inside=1.-smoothstep(138.,139.,length(pitchPos));
                float centerRing=1.-smoothstep(.32,.75,abs(length(pitchPos)-19.));
                float stripeMid=(1.-smoothstep(.25,.75,abs(pitchPos.y)))*step(21.,abs(pitchPos.x));
                float goalLine=(1.-smoothstep(.2,.65,abs(abs(pitchPos.y)-123.)))*step(abs(pitchPos.x),24.5);
                float lane=(1.-smoothstep(.23,.65,abs(abs(pitchPos.x)-34.)))*step(92.,abs(pitchPos.y))*step(abs(pitchPos.y),123.);
                float front=(1.-smoothstep(.23,.65,abs(abs(pitchPos.y)-92.)))*step(abs(pitchPos.x),34.);
                float3 fieldColor=pitchPos.y<0?float3(.27,.91,1.):float3(1.,.53,.20);
                result.rgb=lerp(result.rgb,fieldColor,saturate((goalLine+lane+front)*.88+(centerRing+stripeMid)*.64)*inside*_FieldSport);
                UNITY_APPLY_FOG(i.fogCoord,result);
                return result;
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma vertex cast
            #pragma fragment depthFrag
            #pragma target 3.5
            #pragma multi_compile_shadowcaster
            struct OutData { V2F_SHADOW_CASTER; };
            OutData cast(appdata_base v)
            {
                OutData o;
                v.vertex.y+=swell(v.vertex.xz,_Time.y);
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }
            float4 depthFrag(OutData i):SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
    Fallback "Unlit/Color"
}
