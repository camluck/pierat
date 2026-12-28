Shader "Regatta/Suds"
{
    Properties { [HideInInspector] _Drift ("Elapsed seconds", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent-2" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Paint.cginc"
            float _Drift;

            struct Bubble
            {
                float4 vertex : POSITION;
                float2 corner : TEXCOORD0;
                float4 motion : TEXCOORD1;
            };
            struct Film
            {
                float4 pos : SV_POSITION;
                float2 p : TEXCOORD0;
                float3 state : TEXCOORD1;
            };

            Film vert(Bubble v)
            {
                Film o;
                float life=frac(v.motion.y+v.motion.z*_Drift);
                float phase=v.motion.w+1.25*_Drift;
                float3 centre=v.vertex.xyz;
                float2 radial=normalize(centre.xz);
                centre.xz-=radial*(life*1.9+.44*cos(.61*phase));
                centre.xz+=float2(radial.y,-radial.x)*(1.06*sin(phase*.84)+2.51*life*sin(v.motion.w));
                centre.y=2.5+life*22.+.65*sin(.68*phase);
                float radius=v.motion.x*(.68+.36*life+.16*smoothstep(.81,.96,life));
                float3 view=UnityObjectToViewPos(centre);
                float opacity=smoothstep(0.,.13,life)*(1.-smoothstep(.84,.98,life));
                // Clear a wide zone around each camera, even during jumps.
                opacity*=smoothstep(12.,28.,-view.z);
                float stretch=.029*sin(phase*1.4);
                view.xy+=v.corner*radius*float2(1.+stretch,1.-stretch);
                o.pos=mul(UNITY_MATRIX_P,float4(view,1.));
                o.p=v.corner;
                o.state=float3(opacity,phase,.5+.5*cos(.73*phase));
                return o;
            }

            half4 frag(Film i) : SV_Target
            {
                float2 p=i.p;
                float r=length(p);
                float aa=clamp(fwidth(r),.008,.24);
                float edge=1.-smoothstep(1.-aa,1.+aa,r);
                float ring=prStripe(r-.89,.043,aa+.038);
                float shoulder=smoothstep(.51,.99,r);
                float rainbow=dot(p,float2(3.24,-4.71))+2.1*i.state.z+4.*r;
                float3 hue=.76+.24*cos(rainbow+float3(0.,2.09,4.19));
                float3 colour=lerp(float3(.44,.88,.99),hue,shoulder);
                // The upper arc catches a broken reflection of the bathroom
                // window. The lower edge picks up a soft aquamarine bounce.
                float2 glass=float2(dot(p,float2(.77,.64)),dot(p,float2(-.64,.77)));
                float cap=prStripe(r-.739,.054,aa+.032)*smoothstep(.47,.65,glass.y);
                cap*=smoothstep(.04,.09,abs(glass.x-.116));
                float glint=1.-smoothstep(.071,.102+aa,length(glass-float2(-.46,.38)));
                float dotLight=1.-smoothstep(.018,.046+aa,length(glass-float2(-.59,.236)));
                float bounce=prStripe(r-.80,.021,aa+.04)*smoothstep(.61,.79,-glass.y);
                float highlight=saturate(cap+glint+dotLight+.63*bounce);
                colour=lerp(colour,float3(1.,1.,.975),highlight);
                float alpha=.038+.16*shoulder+.48*ring+.83*highlight;
                return half4(prLinear(colour),saturate(alpha)*edge*i.state.x);
            }
            ENDCG
        }
    }
    Fallback Off
}
