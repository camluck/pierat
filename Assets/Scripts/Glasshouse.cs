using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace Regatta
{
    // An optical shell only. The Course breakwater owns all contact geometry.
    public sealed class Glasshouse : MonoBehaviour
    {
        const int Sides=256, Echoes=4;
        const float Hip=29f;
        static readonly int Ripples = Shader.PropertyToID("_GlassHits");
        static readonly int Pilots = Shader.PropertyToID("_GlassPilots");
        readonly Vector4[] echoes = new Vector4[Echoes];
        readonly Vector4[] lights = new Vector4[2];
        int nextEcho;
        Skiff[] boats;
        GameObject shell;
        Mesh mesh;
        Material glass, grandstand, glow;
        Mesh bowl, lamps;
        Texture2D atlas;

        public void Initialize()
        {
            if (bowl) return;
            // Every section shares the same draw and the same mipmapped atlas.
            var builder = new Promenade();
            builder.Generate();
            atlas = Promenade.Atlas();
            grandstand = new Material(Resources.Load<Shader>("Shaders/Grandstand"));
            grandstand.SetTexture("_Seats",atlas);
            glow = new Material(Resources.Load<Shader>("Shaders/Flood")) { name="Lens scatter" };
            bowl = builder.stadium.Finish("VELOCITY • Meridian arena",transform,grandstand);
            lamps = builder.halo.Finish("Flood • bloom",transform,glow);
            var shader=Resources.Load<Shader>("Shaders/Glasshouse");
            if (!shader || !shader.isSupported)
            {
                Debug.LogWarning("Sideline shader is unavailable. The physical breakwater is unchanged.");
                return;
            }
            glass=new Material(shader) { name="Glass • impact", hideFlags=HideFlags.DontSave };
            for(int i=0;i<Echoes;i++)echoes[i]=new Vector4(0,0,0,-100);
            glass.SetVectorArray(Ripples,echoes);
            glass.SetVectorArray(Pilots,lights);
            mesh=BuildVault();
            shell=new GameObject("Perimeter shield",typeof(MeshFilter),typeof(MeshRenderer));
            shell.transform.SetParent(transform,false);
            shell.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=shell.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=glass;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            shell.SetActive(isActiveAndEnabled);
        }

        // Run after RaceDirector has created this round's boats. Only local
        // players light the wall, so bot traffic cannot flood the glass.
        void LateUpdate()
        {
            if (!glass) return;
            if (boats==null) boats=transform.root.GetComponentsInChildren<Skiff>(true);
            int count=0;
            foreach(var b in boats)
            {
                if (!b || b.bot!=null || b.dead>0) continue;
                Vector3 p=b.transform.position;
                float depth=Course.radius-Mathf.Sqrt(p.x*p.x+p.z*p.z);
                float lit=Mathf.SmoothStep(0,1,Mathf.InverseLerp(27,2,depth));
                lights[count++]=new Vector4(p.x,p.z,lit,Mathf.Clamp01(b.speed/35f));
                if(count==lights.Length)break;
            }
            for(;count<lights.Length;count++)lights[count]=Vector4.zero;
            glass.SetVectorArray(Pilots,lights);
        }

        public void Hit(Vector3 where)
        {
            if(!glass) return;
            Vector3 local=transform.InverseTransformPoint(where);
            Vector2 radial=new Vector2(local.x,local.z);
            if(radial.sqrMagnitude<.0001f)return;
            radial=radial.normalized*Course.radius;
            float time=Time.timeSinceLevelLoad;
            var hit=new Vector4(radial.x,Mathf.Clamp(local.y,1.35f,Hip),radial.y,time);
            // Multiple hull contacts in a single physics step form one wave.
            for(int i=0;i<Echoes;i++){
                Vector4 d=hit-echoes[i];
                if(d.w>=0 && d.w<.13f && d.x*d.x+d.z*d.z<18f)return;
            }
            echoes[nextEcho]=hit;
            nextEcho=(nextEcho+1)%Echoes;
            glass.SetVectorArray(Ripples,echoes);
        }

        static Mesh BuildVault()
        {
            const int stride=Sides+1;
            var vertex=new Vector3[stride*2];
            var uv=new Vector2[stride*2];
            var index=new int[Sides*6];
            for(int i=0;i<stride;i++){
                Vector3 radial=Course.Dir(i%Sides*(360f/Sides))*Course.radius;
                vertex[i]=radial;
                vertex[i+stride]=radial+Vector3.up*Hip;
                uv[i]=new Vector2(i,0);uv[i+stride]=new Vector2(i,Hip);
                if(i==Sides)break;
                int k=i*6;
                index[k]=i;index[k+1]=i+stride;index[k+2]=i+1;
                index[k+3]=i+1;index[k+4]=i+stride;index[k+5]=i+1+stride;
            }
            var result=new Mesh{name="Perimeter • impact",vertices=vertex,uv=uv,triangles=index};
            result.RecalculateBounds();result.UploadMeshData(true);return result;
        }

        void OnEnable(){ if(shell)shell.SetActive(true); }
        void OnDisable(){ if(shell)shell.SetActive(false); }
        void OnDestroy()
        {
            if(shell)Destroy(shell);
            if(mesh)Destroy(mesh);
            if(glass)Destroy(glass);
            if(bowl)Destroy(bowl);
            if(lamps)Destroy(lamps);
            if(grandstand)Destroy(grandstand);
            if(glow)Destroy(glow);
            if(atlas)Destroy(atlas);
        }
    }
    // Coordinates are in units of the 256 welded sectors used by the wall.
    // Radius offsets measured from the bumper leave the playable surface open.
    sealed class Promenade
    {
        public class Batch {
            readonly List<Vector3> vs=new List<Vector3>(4096);
            readonly List<Vector3> ns=new List<Vector3>(4096);
            readonly List<Color32> cs=new List<Color32>(4096);
            readonly List<Vector4> uv=new List<Vector4>(4096);
            readonly List<int> ix=new List<int>(6144);
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 baseColor,Color32 high,float type=0,float key=0,float l=0,float r=1){
                int n=vs.Count;
                vs.Add(a);vs.Add(b);vs.Add(c);vs.Add(d);
                var normal=Vector3.Cross(b-a,d-a).normalized;
                ns.Add(normal);ns.Add(normal);ns.Add(normal);ns.Add(normal);
                cs.Add(baseColor);cs.Add(high);cs.Add(high);cs.Add(baseColor);
                uv.Add(new Vector4(l,0,type,key));uv.Add(new Vector4(l,1,type,key));
                uv.Add(new Vector4(r,1,type,key));uv.Add(new Vector4(r,0,type,key));
                ix.Add(n);ix.Add(n+1);ix.Add(n+2);ix.Add(n);ix.Add(n+2);ix.Add(n+3);
            }
            public Mesh Finish(string title, Transform parent,Material material){
                Mesh m=new Mesh { name=title,indexFormat=vs.Count>65534?IndexFormat.UInt32:IndexFormat.UInt16 };
                m.SetVertices(vs);m.SetNormals(ns);m.SetColors(cs);m.SetUVs(0,uv);m.SetTriangles(ix,0);
                m.RecalculateBounds();m.UploadMeshData(true);
                var g=new GameObject(title,typeof(MeshFilter),typeof(MeshRenderer));
                g.transform.SetParent(parent,false);
                g.GetComponent<MeshFilter>().sharedMesh=m;
                var mr=g.GetComponent<MeshRenderer>();
                mr.sharedMaterial=material;mr.shadowCastingMode=ShadowCastingMode.Off;mr.receiveShadows=false;
                mr.reflectionProbeUsage=ReflectionProbeUsage.Off;mr.lightProbeUsage=LightProbeUsage.Off;
                return m;
            }
        }

        public readonly Batch stadium=new Batch(),halo=new Batch();
        static Color32 C(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        static readonly Color32 navy=C(0x091529),deep=C(0x030c18),blue=C(0x243e5d),slate=C(0x445c78),
            pearl=C(0xe3f6ff),alloy=C(0x85adc5),ice=C(0x36d9ff),flame=C(0xff5859),white=C(0xf8ffff);
        const float rad=2*PI/256;
        static Vector3 Dir(float s)=>new Vector3(Sin(rad*s),0,Cos(rad*s));
        static Vector3 P(float s,float radius,float y)=>Dir(s)*(Course.radius+radius)+Vector3.up*y;
        static Vector3 Along(float s)=>new Vector3(Cos(rad*s),0,-Sin(rad*s));
        static Color32 Team(float s)=>Cos(rad*s)>0?flame:ice;
        static float End(float s)=>Abs(Cos(rad*s));
        static Color32 Lit(Color32 a,float k)=>new Color32((byte)Clamp(a.r*k,0,255),(byte)Clamp(a.g*k,0,255),(byte)Clamp(a.b*k,0,255),255);
        void Strip(float a,float b,float r,float h,float q,float y,Color32 lo,Color32 hi,float type=0,float k=0,float u0=0,float u1=1){
            stadium.Quad(P(a,r,h),P(a,q,y),P(b,q,y),P(b,r,h),lo,hi,type,k,u0,u1);
        }
        // A folded beam with two faces. The strong leading edge survives distance.
        void Span(Vector3 a,Vector3 b,Vector3 w,Vector3 t,Color32 color){
            var light=Lit(color,1.19f);
            stadium.Quad(a-w,a+w,b+w,b-w,Lit(color,.69f),color);
            stadium.Quad(a+w,a+w+t,b+w+t,b+w,color,light);
            stadium.Quad(a-w+t,a-w,b-w,b-w+t,Lit(color,.53f),color);
        }
        public void Generate(){
            Color32 carbon=C(0x131b2a),titanium=C(0x303949),pearl2=C(0xaab2bf),dim2=C(0x222b40);
            for(int i=0;i<256;i++){
                float j=i+1;
                var team=Team(i+.5f);
                Strip(i,j,.03f,-.8f,.03f,.66f,deep,carbon);
                Strip(i,j,.04f,.68f,.11f,.89f,team,team,1);
                Strip(i,j,.11f,.89f,1.25f,1.12f,carbon,titanium);
                Strip(i,j,1.25f,1.12f,1.25f,4.5f,dim2,carbon);
                Strip(i,j,1.25f,4.5f,1.30f,4.74f,team,team,1);
                Strip(i,j,1.30f,4.74f,3.8f,4.84f,carbon,titanium);
                Strip(i,j,3.8f,4.84f,6.5f,7f,dim2,carbon);
                Strip(i,j,6.5f,7f,12f,12.5f,carbon,titanium,2,i/8,(i%8)/8f,((i%8)+1)/8f);
                Strip(i,j,12f,12.5f,12.7f,13.3f,pearl2,dim2);
                Strip(i,j,12.7f,13.3f,14f,13.65f,team,team,1);
                Strip(i,j,14f,13.65f,20f,18.8f,carbon,titanium,2,i/8,(i%8)/8f,((i%8)+1)/8f);
                Strip(i,j,20f,18.8f,20.3f,19.05f,pearl2,pearl2,1);
                Strip(i,j,20.3f,19.05f,21f,23.3f,carbon,dim2);
                Strip(i,j,21f,23.3f,7f,26.4f,deep,carbon);
                Strip(i,j,7f,26.4f,7.1f,26.72f,pearl2,pearl2,1);
                if(i%4==0){
                    Strip(i,i+.30f,1.19f,1.22f,1.19f,4.4f,deep,deep);
                    Strip(i,i+.27f,6.1f,7.1f,6.1f,13.2f,pearl2,dim2);
                    Strip(i,i+.27f,13.9f,14f,13.9f,19.6f,pearl2,dim2);
                }
            }
            // A sequence of illuminated structural ribs gives clear motion parallax
            // without busy roof lattice or any additional contact geometry.
            for(int bay=0;bay<32;bay++){
                float a=8*bay+.7f, b=a+1.4f;
                var team=Team(a);
                Strip(a,b,3.78f,4.85f,22f,24.2f,carbon,pearl2);
                Strip(a,b,22f,24.2f,7f,26.3f,carbon,pearl2);
                Strip(a,b,6.9f,26.05f,6.7f,26.2f,team,team,1);
            }
            for(int goal=0;goal<2;goal++){
                float s=goal*128;var team=Team(s);
                // Continuous illuminated end-zone grandstand board.
                for(int j=-13;j<13;j++){
                    Strip(s+j,s+j+1,3.5f,6f,3.5f,11.4f,carbon,carbon);
                    Strip(s+j,s+j+1,3.45f,6f,3.45f,6.5f,team,team,1);
                    Strip(s+j,s+j+1,3.45f,10.9f,3.45f,11.4f,team,team,1);
                }
            }
        }
        void Deck(float s){
            Strip(s,s+8,10,-1,10,3.5f,navy,blue);
            Strip(s,s+8,10,3.5f,11,4.23f,slate,alloy);
            Strip(s,s+8,11,4.23f,13,4.33f,ice,pearl);
            Strip(s,s+8,13,4.33f,24,4.28f,slate,blue);
            Strip(s,s+8,24,4.28f,24,-1,blue,navy);
        }
        void Suites(float s){
            Deck(s);
            Strip(s,s+8,14,4.2f,14,10.5f,blue,navy,5);
            Strip(s,s+8,11.5f,10.5f,23,10.5f,alloy,blue);
            Strip(s,s+8,11.5f,10.5f,11.5f,11.2f,pearl,white);
            Strip(s,s+8,11.5f,11.2f,11.5f,11.54f,Team(s),pearl,1);
            Strip(s,s+8,11.5f,11.54f,25,11.54f,slate,blue);
            for(int i=0;i<5;i++){
                float q=s+2*i;
                Span(P(q,13.2f,4),P(q,13.2f,10.5f),Along(q)*.13f,Dir(q)*.23f,alloy);
            }
        }
        static float Peak(float s)=>Pow(Abs(Sin(s*rad)),2);
        static float Roof(float s)=>26.25f+Peak(s)*9.75f;
        static float Leading(float s)=>6.4f-13.6f*Peak(s);
        static Vector3 Arch(float s,float u){
            float v=Sin(u*PI);
            return P(s,Lerp(Leading(s),48,u),Roof(s)-3.5f*u+3.18f*v);
        }
        void Stands(float start){
            for(int i=0;i<4;i++){
                float a=start+2*i,b=a+2;
                float q=(i+.5f)/4,k=(int)(start/8);
                float u=i*.25f,v=u+.25f;
                var team=Team(start+4);
                float sun=Clamp01(.5f+.42f*Sin((a-18)*rad));
                Strip(a,b,4,-1,4,4.5f,deep,blue);
                Strip(a,b,4,4.5f,17,11.86f,slate,alloy,2,k,u,v);
                Strip(a,b,17,11.86f,17,12.58f,slate,navy);
                Strip(a,b,17,12.58f,17,15.76f,slate,blue,5,k,u,v);
                Strip(a,b,14.5f,15.76f,19,15.76f,blue,navy);
                Strip(a,b,14.5f,15.76f,14.5f,17.62f,deep,blue,4,k,u,v);
                Strip(a,b,14.5f,17.62f,14.5f,17.94f,team,white,1);
                Strip(a,b,14.5f,17.94f,18,18.05f,slate,blue);
                Strip(a,b,18,18.05f,31,25.3f,slate,alloy,2,k+9,u,v);
                Strip(a,b,31,25.26f,31,26.12f,blue,alloy);
                Strip(a,b,31,26.12f,34,26.12f,alloy,slate);
                Strip(a,b,34,26.12f,34,-1,slate,deep);
                Vector3 p=Arch(a,0),z=Arch(b,0),up=Vector3.up;
                var warm=Color32.Lerp(pearl,C(0xffcf96),sun*.53f);
                stadium.Quad(p-.47f*up,p+.65f*up,z+.65f*up,z-.47f*up,slate,warm);
                stadium.Quad(p-.84f*up,p-.47f*up,z-.47f*up,z-.84f*up,team,white,1);
                stadium.Quad(p-1.4f*up,p-.84f*up,z-.84f*up,z-1.4f*up,navy,blue);
                // Curved fabric tension panels recede into exposed ribs.
                for(int j=0;j<8;j++){
                    float f=j/8f,h=(j+1)/8f;
                    float bright=.8f+.18f*sun;
                    Color32 x=Color32.Lerp(j%2==0?alloy:C(0x87aeca),blue,Sqrt(f));
                    Color32 y=Color32.Lerp(alloy,blue,Sqrt(h));
                    stadium.Quad(Arch(a,f),Arch(a,h),Arch(b,h),Arch(b,f),Lit(x,bright),Lit(y,bright),6);
                }
                // Split perimeter supports behind both decks.
                Span(P(a,32,25.3f),Arch(a-1,.73f),Along(a)*.27f,Dir(a)*.72f,slate);
                Span(P(a,32,25.3f),Arch(a+1,.73f),Along(a)*.27f,Dir(a)*.72f,alloy);
            }
        }
        void Truss(float s){
            var up=Vector3.up;
            for(int j=0;j<6;j++){
                Vector3 a=Arch(s,j/6f),b=Arch(s,(j+1)/6f);
                Span(a-up*.8f,b-up*.8f,up*.47f,Along(s)*.56f,slate);
                if((int)s%4==0){
                    var offset=Along(s)*.23f-up*1.4f;
                    Span(a+offset,b+offset,Along(s)*.35f,up*.14f,pearl);
                }
            }
            if((int)s%4!=0|| ((int)s%128)==112)return;
            // Recessed ribbons of LEDs under the lip.
            Vector3 p=Arch(s+.28f,0),q=Arch(s+3.72f,0);
            stadium.Quad(p-up*2.25f,p-up*1.4f,q-up*1.4f,q-up*2.25f,blue,pearl,7,14);
        }
        void Tower(float s){
            Vector3 up=Vector3.up,right=Along(s),dir=Dir(s);
            bool end=End(s)>.82f;
            Vector3 top=P(s,end?21:11,end?34:46);
            Vector3 basePoint=P(s,end?21:24,end?3:24);
            Vector3 joint=top-up*6;
            Span(basePoint,joint,right*.58f,dir*.83f,alloy);
            Span(basePoint-right*4,joint,right*.36f,dir*.55f,slate);
            Span(basePoint+right*4,joint,right*.36f,dir*.55f,slate);
            Span(joint,top-right*6,right*.32f,dir*.49f,slate);
            Span(joint,top+right*6,right*.32f,dir*.49f,slate);
            var vertical=up-dir*.38f;
            void Face(Vector3 center,float w,float h,Color32 col,float type,float count){
                stadium.Quad(center-w*right-vertical*h,center-w*right+vertical*h,
                  center+w*right+vertical*h,center+w*right-vertical*h,col,col,type,count);
            }
            Face(top,8.9f,3.34f,blue,0,0);
            Face(top-.1f*dir,8.73f,3.12f,pearl,0,0);
            Face(top-.21f*dir,8.47f,2.91f,white,7,11);
            var mid=top-dir*1.69f-up*.45f;
            halo.Quad(mid-right*19-up*12,mid-right*19+up*12,
                mid+right*19+up*12,mid+right*19-up*12,pearl,white);
        }

        void Coast(){
            for(int i=0;i<256;i+=4){
                var tint=Color32.Lerp(navy,deep,(i%16)/16f);
                Strip(i,i+4,34,-.9f,66,-1.1f,tint,blue);
                Strip(i,i+4,65,-1.1f,65,2.7f,deep,slate);
            }
        }
        public static Texture2D Atlas(){
            var tex=new Texture2D(64,64,TextureFormat.RGBA32,true);
            var pix=new Color32[4096];
            for(int y=0;y<64;y++)for(int x=0;x<64;x++){
                int hash=(x*31+y*79+x*y*13)&255;
                pix[y*64+x]=new Color32((byte)(80+hash/4),(byte)(115+hash/4),(byte)(145+hash/4),255);
            }
            tex.SetPixels32(pix);tex.Apply(true,true);tex.wrapMode=TextureWrapMode.Repeat;return tex;
        }
    }
}
