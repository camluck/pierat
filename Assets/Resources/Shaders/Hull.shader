Shader "Regatta/Hull"
{
    Properties { _Tint ("Paint tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        CGINCLUDE
        #include "UnityCG.cginc"
        // Only Broadside pilot meshes receive these vectors. Bend in the
        // boat frame so separate joints and the shadow stay registered.
        float4 _PRKeelPlane, _PRBend;
        void FlexKeel(inout float4 vertex, inout float3 normal)
        {
            if (_PRBend.w > 0.)
            {
                float4 p=mul(unity_ObjectToWorld,vertex);
                float along=dot(_PRKeelPlane,p);
                p.xyz+=_PRBend.xyz*(along*along-.55);
                float3 n=UnityObjectToWorldNormal(normal);
                n-=2.*along*dot(n,_PRBend.xyz)*_PRKeelPlane.xyz;
                normal=normalize(mul(n,(float3x3)unity_ObjectToWorld));
                vertex=mul(unity_WorldToObject,p);
            }
        }
        ENDCG
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Paint.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"
            half4 _Tint;
            float _ArenaTheme;

            struct InputData
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Surface
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                half3 pigment : TEXCOORD2;
                float2 grain : TEXCOORD3;
                SHADOW_COORDS(4)
                UNITY_FOG_COORDS(5)
                half enamel : TEXCOORD6;
            };

            Surface vert(InputData v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                FlexKeel(v.vertex,v.normal);
                Surface o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.normal=UnityObjectToWorldNormal(v.normal);
                o.pigment=prLinear(v.color.rgb)*_Tint.rgb;
                o.enamel=step(1.5,_ArenaTheme)*step(abs(v.color.a-.502),.0018);
                o.grain=float2(v.vertex.x+.42*v.vertex.z,v.vertex.y-.65*v.vertex.z);
                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }

            half4 frag(Surface i) : SV_Target
            {
                float3 n=normalize(i.normal);
                float3 delta=_WorldSpaceCameraPos-i.world;
                float3 v=normalize(delta);
                float3 l=normalize(_WorldSpaceLightPos0.xyz);
                float d=length(delta);
                float facing=saturate(dot(n,v));
                float nl=dot(n,l);
                float shadow=SHADOW_ATTENUATION(i);
                float2 brush=prTurn(i.grain*float2(1.1,3.6));
                float wash=prNoise(brush)-.5;
                float dry=prNoise(brush*float2(5.3,10.1))-.5;
                float pigment=(wash*.105+dry*.058)*(1.-smoothstep(22.,69.,d));
                float2 paper=prTurn(i.grain*float2(19.,36.));
                float tooth=sin(paper.x)*sin(paper.y);
                float stroke=1.-smoothstep(.35,1.45,length(fwidth(paper)));
                pigment+=tooth*stroke*.027;

                // Two clean value steps over softer modeling. The palette stays
                // warm in sunlight, indigo at the terminator and cyan under hulls.
                float lit=nl+pigment*.79;
                float open=smoothstep(-.11,.036,lit);
                float cap=smoothstep(.54,.64,lit);
                float diffuse=(.54*open+.18*cap+.28*saturate(lit))*shadow;
                float3 fill=float3(.275,.322,.527)+float3(.097,.105,.087)*n.y;
                float3 direct=float3(1.18,1.115,1.04)*lerp(float3(1,1,1),_LightColor0.rgb,.30);
                float3 paint=i.pigment*(1.+pigment)*lerp(fill,direct,diffuse);
                float low=1.-smoothstep(.15,4.6,i.world.y);
                float reflected=low*saturate(.39-.54*n.y);
                paint+=float3(.004,.057,.082)*reflected;
                paint+=float3(.006,.007,.024)*(1.-diffuse);
                float fres=1.-facing;
                float rim=smoothstep(.54,.94,fres);
                float3 keyEdge=lerp(float3(.022,.072,.096),float3(.32,.21,.083),smoothstep(-.27,.43,nl));
                paint+=rim*keyEdge*(.22+.78*shadow)*(.48+.52*saturate(n.y+.27));
                float glint=saturate(dot(n,normalize(v+l)));
                paint+=shadow*float3(.34,.25,.12)*(.19*smoothstep(.895,.936,glint)+.81*smoothstep(.974,.995,glint));
                // Broken surface light on low hulls and white ceramic.
                float2 causticUV=float2(i.world.x+.57*i.world.z,i.world.y+.38*i.world.z);
                float lace=prNoise(causticUV*1.6+_Time.y*float2(.27,-.66));
                float flare=prStripe(lace-.49,.008,.055)*(1.-smoothstep(.6,3.4,i.world.y));
                paint+=float3(.025,.074,.09)*flare*(1.-abs(n.y))*(1.-smoothstep(19.,45.,d));
                // Dark colored edge and wet seam, never a black silhouette.
                float edge=smoothstep(.79,.987,fres);
                paint*=lerp(float3(1,1,1),float3(.38,.45,.66),edge*(1.-.42*open));
                paint*=lerp(float3(.52,.75,.86),float3(1,1,1),smoothstep(-.05,.36,i.world.y));
                paint=lerp(paint,1.15*i.pigment+.015,i.enamel);
                half4 result=half4(paint,1);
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
            #pragma target 3.5
            #pragma vertex cast
            #pragma fragment depthFrag
            #pragma multi_compile_shadowcaster
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct OutputData { V2F_SHADOW_CASTER; };
            OutputData cast(appdata_base v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                FlexKeel(v.vertex,v.normal);
                OutputData o;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }
            float4 depthFrag(OutputData i):SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
