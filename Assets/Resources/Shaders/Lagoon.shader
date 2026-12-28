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
     float a=sin(p.x*.66+p.y*.22+t*1.45),b=sin(p.x*.28-p.y*.81-t*1.15),c=sin(1.5*p.x+.84*p.y+a*.7+t*.92);
     float ripple=a*.31+b*.22+c*.08;
     float nearFade=1-smoothstep(60.,146.,d);
     float gloss=pow(saturate(.5+.5*(a*.8+b*.2)),5)*(.3+.7*nearFade);
     float3 col=float3(.023,.055,.101)+ripple*float3(.038,.067,.11)+gloss*float3(.07,.115,.18);
     float3 view=normalize(_WorldSpaceCameraPos-i.world);
     float grazing=pow(1-saturate(view.y),3);
     col+=grazing*float3(.055,.071,.11);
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
