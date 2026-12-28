Shader "Regatta/Lagoon" {
 Properties {
    _Bath ("Water profile", Float)=0
    _FieldSport ("Field markings",Float)=1
    _Goal ("Cargo Ring",Vector)=(0,0,0,0)
 }
 SubShader {
  Tags {"RenderType"="Opaque" "Queue"="Geometry+40"} Cull Off
  Pass {
   ZWrite On
   CGPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #include "UnityCG.cginc"
   float _Bath,_FieldSport;
   float4 _Goal,_Pilots[8],_Shoals[9],_Basin,_Jets[12];
   struct v2f{float4 pos:SV_POSITION;float3 world:TEXCOORD0;UNITY_FOG_COORDS(1)};
   v2f vert(appdata_base v){
     v2f o;
     float2 p=v.vertex.xz;
     v.vertex.y+=.032*sin(p.x*.63+p.y*.34+_Time.y*1.8)+.023*sin(p.x*.22-p.y*.72-_Time.y*2.3);
     o.pos=UnityObjectToClipPos(v.vertex);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;UNITY_TRANSFER_FOG(o,o.pos);return o;
   }
   float markLine(float dist,float width,float aa){return 1-smoothstep(width,width+aa,abs(dist));}
   half4 frag(v2f i):SV_Target{
     float2 p=i.world.xz;float t=_Time.y;float d=length(_WorldSpaceCameraPos-i.world);
     float2 px=fwidth(p);float aa=clamp(length(px)*.7,.025,.7);
     // Layer directional swells with small, irregular broken crest lines.
     // Analytic only: no reflection camera, shadow map, noise texture or ray march.
     float warp=sin(p.x*.19-p.y*.26+t*.53);
     float a=sin(p.x*.70+p.y*.32+t*1.42+warp*1.4);
     float b=sin(p.x*.29-p.y*.94-t*1.10+a*.40);
     float c=sin(1.76*p.x+.98*p.y+a*.72+b*.58+t*.92);
     float h=sin(p.x*2.42-p.y*3.48+t*2.4+warp*1.3+b*.65);
     float q=sin(p.x*4.3+p.y*1.44-t*1.6+c*.9);
     float nearFade=1-smoothstep(54.,145.,d);
     float swell=.44*a+.28*b+.12*c;
     float shimmer=.42*c+.35*h+.23*q;
     float foot=clamp(fwidth(shimmer),.012,.24);
     float glint=smoothstep(.66-foot,.87+foot,shimmer)*nearFade;
     float thinGlint=(1-smoothstep(.025,.045+foot,abs(shimmer-.60)))*smoothstep(.3,.85,a)*nearFade;
     float3 col=float3(.009,.031,.062)+swell*float3(.009,.027,.046);
     col+=float3(.018,.052,.085)*smoothstep(.15,.75,a*b+c*.3);
     col+=glint*float3(.10,.23,.32)+thinGlint*float3(.04,.12,.19);
     float3 view=normalize(_WorldSpaceCameraPos-i.world);
     float grazing=pow(1-saturate(view.y),3);
     // Broad reflected stadium light, modulated by fine surface interference.
     float3 lightBand=lerp(float3(.015,.105,.16),float3(.15,.033,.047),smoothstep(-40,40,p.y));
     col+=grazing*lightBand*(.34+.66*smoothstep(-.4,.66,shimmer));
     float r=length(p), end=abs(p.y);
     float3 cyan=float3(.15,.83,1.), coral=float3(1.,.26,.29), white=float3(.67,.78,.88);
     float3 team=p.y>0?coral:cyan;
     // A restrained arena map, legible at full speed.
     float outer=markLine(r-(_Basin.x-4.5),.21,aa);
     float sideline=markLine(r-(_Basin.x-9.0),.10,aa);
     col=lerp(col,team,saturate(outer*.92+sideline*.48));
     if(_FieldSport>.5){
       float mid=markLine(p.y,.13,aa)*(1-smoothstep(_Basin.x-10,_Basin.x-4,r));
       float circ=markLine(r-16.,.21,aa);
       float center=1-smoothstep(.72,1.05+aa,r);
       float box=0;
       float2 z=float2(p.x,abs(p.y)-123.);
       box=max(markLine(abs(z.x)-29.,.20,aa)*smoothstep(-30,-29,z.y)*(1-smoothstep(1,2,z.y)),markLine(z.y+29.,.20,aa)*(1-smoothstep(29,30,abs(z.x))));
       float endTint=smoothstep(94.,125.,end)*.13;
       col=lerp(col,team,endTint);
       col=lerp(col,white,saturate(mid*.50+circ*.82+center*.85));
       col=lerp(col,team,box*.76);
       float goalLine=markLine(z.y,.24,aa)*(1-smoothstep(24.5,25.5,abs(z.x)));
       col=lerp(col,team,goalLine);
     }
     if(_Goal.z>.01){float g=length(p-_Goal.xy)-_Goal.z;col=lerp(col,float3(1.,.7,.16),markLine(g,.25,aa));}
     // The same boost positions and activation as the physical course.
     float jet=0;float inner=0;
     [unroll]for(int j=0;j<12;j++){
       float4 q=_Jets[j];float2 qd=p-q.xy;float d2=dot(qd,qd);
       if(q.z>.01&&d2<q.z*q.z*1.7){
         float qr=sqrt(d2)/q.z;
         float ring=markLine(qr-1.,.045,aa/q.z);
         float pulse=markLine(qr-frac(t*.9)*.83,.03,aa/q.z);
         jet=max(jet,max(ring,pulse*.55));inner=max(inner,(1-smoothstep(.20,1.03,qr))*(.4+.6*saturate(q.w)));
       }
     }
     col=lerp(col,cyan,jet*.97);col+=inner*float3(.025,.14,.18);
     float wake=0;
     [unroll]for(int k=0;k<8;k++){
       float4 craft=_Pilots[k];float2 delta=p-craft.xy;
       if(dot(delta,delta)<240){
         float magnitude=max(1.,length(craft.zw));float2 fw=craft.zw/magnitude;
         float along=dot(delta,fw);float beam=abs(dot(delta,float2(fw.y,-fw.x)));
         float tail=smoothstep(.4,1.2,-along)*(1-smoothstep(3.,14.,-along));
         float wedge=markLine(beam-1.05-(-along)*.34,.10,aa+.11);
         wake=max(wake,wedge*tail*saturate(magnitude-1)*.9);
       }
     }
     col=lerp(col,float3(.78,.92,1.),wake);
     half4 outCol=half4(col,1); UNITY_APPLY_FOG(i.fogCoord,outCol);return outCol;
   }
   ENDCG
  }
 }
}
