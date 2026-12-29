using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Regatta
{
    // Midnight in the machine shop. Powder-coated steel and oversized shop
    // hardware surround a fighting floor made out of riveted press plates.
    // Slate is neutral, tangerine and mint are corner lights, amber means danger.
    public sealed class RivetRing : System.IDisposable
    {
        static readonly Vector3 X=Vector3.right, Y=Vector3.up, Z=Vector3.forward;
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        static Color P(int rgb,float brightness=1,bool lit=false)
        {
            var c=(Color)new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            return new Color(c.r*brightness,c.g*brightness,c.b*brightness,lit?128f/255:1);
        }
        static Color Glow(int rgb,float power=1)=>P(rgb,power,true);
        static readonly Color ink=P(0x0b1020), iron=P(0x192339), coat=P(0x304059), nickel=P(0x7387a1), bolt=P(0x9aafbe);
        static readonly Color gold=P(0xf5a02b), ember=Glow(0xff4c15,1.3f), ivory=P(0xfbe4b7), hot=Glow(0xffb62a,1.35f);
        static readonly Color[] teams={Glow(0xff531c,1.32f),Glow(0x19f6c0,1.09f)};
        static readonly Color[] trims={P(0xcb4a27),P(0x128c92)};
        readonly Transform root;
        readonly Material paint;
        readonly List<Mesh> owned=new List<Mesh>();
        readonly List<Vector3> verts=new List<Vector3>(8192), normals=new List<Vector3>(8192);
        readonly List<Color> colors=new List<Color>(8192);
        readonly List<int> tris=new List<int>(12288);
        readonly Transform[] gates=new Transform[2], crowd=new Transform[3], pads=new Transform[2], flash=new Transform[2], meters=new Transform[12], wins=new Transform[6], victory=new Transform[2], furnaces=new Transform[2];
        readonly Vector3[] pistons={V(-5,0,4),V(5,0,-4)};
        readonly System.Random rng=new System.Random(6301);
        float Noise()=> (float)rng.NextDouble();
        // Local X runs along the face of a module. Local Z always points out.
        Vector3 o,rx,rz;
        void Frame(Vector3 origin,Vector3 along){o=origin;rx=along.normalized;rz=Vector3.Cross(rx,Y);}
        Vector3 World(Vector3 p)=>o+rx*p.x+Y*p.y+rz*p.z;
        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color,Vector3 normal)
        {
            int i=verts.Count;
            verts.Add(World(a));verts.Add(World(b));verts.Add(World(c));verts.Add(World(d));
            var n=rx*normal.x+Y*normal.y+rz*normal.z;
            for(int k=0;k<4;k++){normals.Add(n);colors.Add(color);}
            tris.Add(i);tris.Add(i+1);tris.Add(i+2);tris.Add(i);tris.Add(i+2);tris.Add(i+3);
        }
        void Flat(Vector3 p,Vector3 x,Vector3 y,Color c,Vector3 n)=>Face(p-x-y,p+x-y,p+x+y,p-x+y,c,n);
        void Box(Vector3 p,float w,float h,float d,Color c){
            Vector3 x=X*(w*.5f),y=Y*(h*.5f),z=Z*(d*.5f);
            Flat(p+y,z,x,c,Y);Flat(p-y,x,z,c,-Y);Flat(p-z,y,x,c,-Z);
            Flat(p+z,x,y,c,Z);Flat(p+x,y,z,c,X);Flat(p-x,z,y,c,-X);
        }
        void Mark(float x,float y,float z,float w,float d,Color c)=>Flat(V(x,y,z),Z*(d*.5f),X*(w*.5f),c,Y);
        void Label(float x,float y,float z,float w,float h,Color c)=>Flat(V(x,y,z),Y*(h*.5f),X*(w*.5f),c,-Z);
        void Dash(Vector3 a,Vector3 b,float wide,Color c, bool vertical=false)
        {
            var n=vertical?-Z:Y;
            Flat((a+b)*.5f,(b-a)*.5f,Vector3.Cross(n,b-a).normalized*(wide*.5f),c,n);
        }
        static Vector3 Radius(float t)=>V(Sin(t),0,Cos(t));
        void Arc(Vector3 p,float inner,float outer,Color c,int steps=48,float a=0,float end=PI*2,float depth=0){
            for(int j=0;j<steps;j++){
                var l=Radius(Lerp(a,end,(float)j/steps));var r=Radius(Lerp(a,end,(j+1f)/steps));
                var u=p+l*outer;var v=p+r*outer;
                Face(p+l*inner,u,v,p+r*inner,c,Y);
                if(depth>0)Face(u,v,v-Y*depth,u-Y*depth,c,(l+r).normalized);
            }
        }
        // Decal on a vertical cabinet or scoreboard.
        void Dial(Vector3 p,float r,Color c,int n=12){
            for(int j=0;j<n;j++){
                float a=2*PI*j/n,b=2*PI*(j+1)/n;
                Face(p,p+V(Sin(a),Cos(a),0)*r,p+V(Sin(b),Cos(b),0)*r,p,c,-Z);
            }
        }
        Transform Flush(string name,bool shadow=false){
            var mesh=new Mesh{name=name,indexFormat=verts.Count>=65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(verts);mesh.SetColors(colors);mesh.SetNormals(normals);
            mesh.SetTriangles(tris,0,true);mesh.UploadMeshData(true);owned.Add(mesh);
            verts.Clear();colors.Clear();normals.Clear();tris.Clear();
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(root,false);go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var m=go.GetComponent<MeshRenderer>();m.sharedMaterial=paint;
            m.lightProbeUsage=LightProbeUsage.Off;m.reflectionProbeUsage=ReflectionProbeUsage.Off;
            m.shadowCastingMode=shadow?ShadowCastingMode.On:ShadowCastingMode.Off;
            return go.transform;
        }
        public void Dispose(){foreach(var m in owned)if(m)Object.Destroy(m);owned.Clear();}
        public RivetRing(Transform root,Material solid){
            this.root=root;paint=solid;
            Frame(Vector3.zero,X);
            Floor();Emblem();Flush("Pressure plates and stencilled enamel");
            for(int i=0;i<2;i++)Ram(i);
            for(int i=0;i<2;i++)Pit(i);
            Perimeter();
            Workshop();
            Audience();
            Scoreboard();
            Tick(0,0,0,1,-1,0,0);
        }

        void Floor(){
            Mark(0,-5.2f,0,250,250,ink);
            Box(V(0,-.86f,0),24,1.68f,20,iron);
            Box(V(0,-.85f,0),32,1.67f,12,iron);
            for(int i=-4;i<4;i++)for(int j=-2;j<=2;j++){
                float x=4*i+2,z=4*j;
                float value=.94f+Noise()*.055f +.13f*(1-Abs(x)/14);
                Color metal=P(0x435572,value);
                if(Abs(x)==14&&Abs(j)==2){
                    int sx=x<0?-1:1,sz=j<0?-1:1;
                    var p=V(12*sx,0,6*sz);
                    Face(p,p+X*(4*sx),p+Z*(4*sz),p,metal,Y);
                    continue;
                }
                Mark(x,-.009f,z,3.98f,3.98f,nickel);
                Mark(x,0,z,3.93f,3.93f,metal);
                for(int a=-1;a<=1;a+=2)for(int b=-1;b<=1;b+=2){
                    var p=V(x+a*1.76f,.006f,z+b*1.76f);
                    Arc(p,0,.068f,coat,6);Arc(p+Y*.004f,0,.04f,nickel,6);
                }
            }
            // Worn paint scuffs and braking streaks. Reserve the middle for the die stamp.
            for(int j=0;j<112;j++){
                var p=V((Noise()-.5f)*29,.005f,(Noise()-.5f)*18);
                if(Abs(p.x)+Abs(p.z)>19||p.magnitude<4.5f)continue;
                var dir=Radius(Noise()*6.28f);
                Dash(p,p+dir*(Noise()*1.1f+.2f),.012f+.027f*Noise(),P(j%3==0?0x61748c:0x354762));
            }
            for(int t=0;t<2;t++){
                float side=t==0?-1:1;
                Frame(V(10*side,0,0),X*side);
                Color line=trims[t];
                for(int s=-1;s<=1;s+=2){
                    var p=V(-2,.031f,2.2f*s);
                    Dash(p,p+X*.88f,.105f,line);
                    Dash(p,p-Z*(s*.93f),.105f,line);
                    Dash(p+X*4,p+X*3.1f,.105f,line);
                    Dash(p+X*4,p+X*4-Z*(s*.93f),.105f,line);
                }
                for(int k=0;k<3;k++){
                    float at=-3.02f-.56f*k;
                    var tip=V(at,.03f,0);
                    Dash(tip,tip+V(.37f,0,.86f),.19f,line);
                    Dash(tip,tip+V(.37f,0,-.86f),.19f,line);
                }
                Mark(4.6f,.008f,0,1.32f,8.3f,iron);
                for(int j=-13;j<=13;j++){
                    float z=j*.293f;
                    Mark(4.6f,.014f,z,1.08f,.15f,ink);Mark(4.6f,.017f,z+.08f,1.08f,.029f,nickel);
                    if(j%5==0)Mark(4.24f,.021f,z,.29f,.07f,teams[t]);
                }
            }
            Frame(Vector3.zero,X);
        }

        void Emblem(){
            // Wrench-toothed cog around a two-tone mouse skull cut from the deck.
            Color shadow=P(0x2d3b55),stamp=P(0x657992),face=P(0x71859b);
            Vector3 p=Y*.027f;
            Arc(p,3.71f,3.78f,stamp,96);
            for(int i=0;i<48;i++){
                float a=PI*i/24;
                Arc(p,i%3==0?3.36f:3.52f,3.65f,stamp,2,a-.021f,a+.021f);
            }
            Arc(p,0,2.83f,shadow,72);
            for(int i=0;i<16;i++){
                float a=PI*i/8;
                Arc(p,2.77f,3.13f,shadow,3,a-.105f,a+.105f);
            }
            Arc(p+Y*.009f,2.47f,2.55f,stamp,64);
            for(int s=-1;s<=1;s+=2){
                var ear=V(1.25f*s,.047f,1);
                Arc(ear,0,.83f,face,28);Arc(ear+Y*.006f,0,.52f,shadow,24);
            }
            Face(V(-1.45f,.063f,.52f),V(1.45f,.063f,.52f),V(.47f,.063f,-1.29f),V(-.47f,.063f,-1.29f),face,Y);
            Arc(V(0,.062f,.22f),0,1.48f,face,32,-1.78f,1.78f);
            for(int k=-1;k<=1;k+=2){
                Face(V(.14f*k,.072f,-.16f),V(1.13f*k,.072f,.38f),V(.8f*k,.072f,-.24f),V(.29f*k,.072f,-.46f),shadow,Y);
                Mark(.208f*k,.063f,-1.47f,.35f,.46f,face);
                for(int n=0;n<2;n++)Dash(V(.8f*k,.074f,-.69f-.25f*n),V(1.98f*k,.074f,-.35f-.66f*n),.105f,face);
            }
            Arc(V(0,.075f,-.87f),0,.23f,shadow,6);
        }

        void Ram(int i){
            Frame(Vector3.zero,X);
            var p=pistons[i];
            Arc(p+Y*.033f,0,2.12f,ink,48);Arc(p+Y*.046f,1.99f,2.09f,gold,48);
            Arc(p+Y*.063f,1.75f,1.87f,coat,48);
            for(int k=0;k<20;k++){
                float a=k*.1f*PI;
                Arc(p+Y*.064f,1.88f,1.98f,nickel,2,a,a+.12f);
            }
            Flush("Piston collar "+i);
            // The piston travels as one batch, with a separately lit rim.
            Arc(Y*.108f,0,1.72f,iron,48,0,2*PI,1.55f);
            Arc(Y*.118f,0,1.61f,coat,48);
            Arc(Y*.13f,1.12f,1.21f,ink,48);
            for(int j=0;j<16;j++){
                float a=2*PI*j/16;
                Face(Y*.132f+Radius(a)*1.29f,Y*.132f+Radius(a+.16f)*1.56f,Y*.132f+Radius(a+.38f)*1.56f,Y*.132f+Radius(a+.21f)*1.29f,gold,Y);
            }
            for(int j=0;j<2;j++){
                float z=.65f-j*.56f;
                var t=V(0,.135f,z);
                Dash(t+V(-.71f,0,-.48f),t,.21f,ivory);Dash(t,t+V(.71f,0,-.48f),.21f,ivory);
            }
            for(int j=0;j<3;j++)Arc(Y*(-.22f-j*.45f),1.714f,1.73f,ember,48,0,2*PI,.12f);
            pads[i]=Flush("Hydraulic popper "+i,true);
            Arc(Y*.145f,.97f,1.08f,hot,36);
            Arc(Y*.15f,1.61f,1.74f,ember,48);
            flash[i]=Flush("Armed lamp "+i);flash[i].SetParent(pads[i],false);
            for(int j=0;j<6;j++){
                float a=j*PI/3;
                Arc(p+Y*.081f,2.13f,2.28f,j<4?hot:ember,8,a+.04f,a+1);
                meters[i*6+j]=Flush("Pressure "+i+"/"+j);
            }
        }

        void Pit(int i){
            float side=i==0?-1:1;
            Frame(Z*side*10,X*side);
            Mark(0,-2.04f,2.65f,6,5.3f,Glow(0xff4111));
            for(int k=0;k<7;k++){
                float z=.27f+k*.76f;
                Box(V(0,-2.05f,z),5.95f,.53f,.49f,Glow(k%2==0?0xffbf2d:0xff6716,1.16f));
            }
            furnaces[i]=Flush("Crucible "+i);
            Box(V(0,-1.72f,4.5f),6,.82f,1.45f,iron);
            for(int s=-1;s<=1;s+=2){
                Box(V(3.21f*s,-.99f,2.23f),.42f,2.36f,4.56f,iron);
                Box(V(3.17f*s,.18f,2.24f),.43f,.08f,4.5f,gold);
                Box(V(2.98f*s,-.53f,2.24f),.08f,.5f,4.4f,ember);
            }
            // The drop has no raised threshold. Its danger chevrons stop short of the lip.
            Mark(0,.028f,-.39f,6,.75f,ink);
            Mark(0,.046f,-.09f,5.96f,.13f,ember);
            for(int k=0;k<9;k++){
                float at=-2.89f+k*.64f;
                Face(V(at,.044f,-.72f),V(at+.34f,.044f,-.72f),V(at+.59f,.044f,-.2f),V(at+.25f,.044f,-.2f),gold,Y);
            }
            for(int k=0;k<3;k++){
                float at=-1.79f+k*1.79f;
                var t=V(at,.035f,-1.04f);
                Dash(t+V(-.52f,0,-.56f),t,.23f,trims[0]);Dash(t,t+V(.52f,0,-.56f),.23f,trims[0]);
            }
            Flush("Ring out "+i);
            Box(V(0,.46f,.27f),5.92f,1.12f,.54f,iron);
            Box(V(0,.96f,.25f),5.94f,.18f,.62f,gold);
            for(int k=-4;k<=4;k++){
                var p=V(k*.62f,.3f,-.025f);
                Dash(p-X*.16f,p+X*.16f+Y*.43f,.22f,hot,true);
            }
            gates[i]=Flush("Furnace gate "+i,true);
        }

        void Rail(Vector3 a,Vector3 b){
            Frame((a+b)*.5f,b-a);
            float length=(b-a).magnitude;
            float h=o.z< -5?.52f:o.z>5?1.55f:1.15f;
            int side=o.x<0?0:1;
            int posts=RoundToInt(length/2.8f);
            float interval=length/posts;
            Box(V(0,h*.44f-.25f,.6f),length+.26f,h+.65f,1.07f,ink);
            Box(V(0,h-.14f,.5f),length,.23f,.86f,trims[side]);
            Box(V(0,h-.016f,.28f),length,.086f,.19f,teams[side]);
            Mark(0,.026f,-.4f,length,.065f,nickel);
            for(int k=0;k<posts;k++){
                float x=(k+.5f)*interval-length*.5f;
                Box(V(x,h*.46f,.095f),interval-.19f,h*.63f,.34f,coat);
                Label(x,h*.42f,-.08f,interval-.4f,h*.43f,iron);
                Label(x,h*.42f,-.093f,interval-.59f,h*.052f,teams[side]);
                Box(V(x-interval*.5f,h*.49f,.31f),.27f,h+.24f,.85f,ink);
                Box(V(x-interval*.5f,h+.12f,.29f),.15f,.045f,.47f,nickel);
                for(int s=-1;s<=1;s+=2){
                    Dial(V(x+s*(interval*.5f-.26f),h*.42f,-.097f),.069f,bolt,6);
                    Mark(x+s*.23f,.034f,-.73f,.25f,.11f,trims[side]);
                }
                // Raked crash pillows and recessed maintenance strip.
                Mark(x,.024f,-.23f,interval-.12f,.24f,iron);
                for(int s=0;s<6;s++)
                    Mark(x+(.5f+s-3)*interval/6,.04f,-.215f,interval/12,.105f,ink);
            }
            if(o.z>5){
                Box(V(0,1.86f,.98f),length,.18f,.23f,nickel);
                for(int j=0;j<posts;j++){
                    float x=interval*(j+.5f-posts*.5f);
                    Box(V(x,1.54f,.95f),.15f,.68f,.21f,coat);
                }
            }
            Frame(Vector3.zero,X);
        }
        void Perimeter(){
            Rail(V(-16,0,6),V(-12,0,10));Rail(V(-12,0,10),V(-3,0,10));Rail(V(3,0,10),V(12,0,10));
            Rail(V(12,0,10),V(16,0,6));Rail(V(16,0,6),V(16,0,-6));Rail(V(16,0,-6),V(12,0,-10));
            Rail(V(12,0,-10),V(3,0,-10));Rail(V(-3,0,-10),V(-12,0,-10));Rail(V(-12,0,-10),V(-16,0,-6));
            Rail(V(-16,0,-6),V(-16,0,6));
            Flush("Hydraulic crash barriers",true);
        }

        void Workshop(){
            // Tool chests, giant wood screws and spool cable beyond the dividing rail.
            Frame(Vector3.zero,X);
            Box(V(0,-1,22),70,3,13,ink);
            Box(V(0,5,27),80,19,2,iron);
            for(int k=-3;k<=3;k++){
                float x=k*8;
                Box(V(x,5,24),.68f,15,1,coat);
                Box(V(x,8,23),7.91f,1.7f,1,ink);
                for(int l=0;l<9;l++)
                    Label(x-3.45f+l*.86f,8,22.43f,.67f,.91f,Glow(l%2==0?0xffde95:0xf9fcfc));
                for(int l=0;l<4;l++){
                    float y=1.3f+l*1.12f;
                    Box(V(x,y,20),6.9f,1.04f,2.2f,P(l%2==0?0x413040:0x643039));
                    Box(V(x,y+.25f,18.88f),3,.12f,.26f,nickel);
                }
            }
            for(int t=0;t<2;t++){
                float s=t==0?-1:1;
                Frame(V(16*s,0,0),-Z*s);
                Box(V(0,-.76f,6.14f),42,1,9,iron);
                Box(V(0,4,12.6f),68,15,1.7f,coat);
                for(int k=-2;k<=2;k++){
                    float x=k*5.43f;
                    Box(V(x,3,8),4.5f,7,3,ink);
                    for(int i=0;i<2;i++){
                        var p=V(x,1.77f+i*3.12f,6.46f);
                        Dial(p,1.43f,coat,24);Dial(p-Z*.04f,1.31f,iron,24);
                        Dial(p-Z*.08f,1.13f,ink,24);Dial(p-Z*.13f,.6f,trims[t]);
                    }
                    for(int i=-1;i<=1;i++)
                        Box(V(x+i*.78f,6.34f,6.28f),.55f,.2f,.48f,teams[t]);
                }
                for(int j=0;j<3;j++){
                    float z=2+j*1.2f;
                    Box(V(0,.18f+j*.42f,z),15,.75f,1.25f,ink);
                    Box(V(0,.25f+j*.42f,z-.61f),15,.085f,.09f,trims[t]);
                }
                Frame(Vector3.zero,X);
                for(int j=0;j<3;j++){
                    Box(V(s*10,.24f+j*.58f,12.2f+j*1.44f),13,1,1.6f,ink);
                    Box(V(s*10,.35f+j*.58f,11.4f+j*1.44f),13,.14f,.15f,trims[t]);
                }
                for(int j=0;j<3;j++){
                    var c=V(s*(17.63f+2.43f*j),0,13.4f+1.83f*j);
                    float height=4.8f+1.1f*j;
                    Arc(c+Y*height,0,.7f,coat,12,0,2*PI,height+1);
                    for(int rib=0;rib<9;rib++)Arc(c+Y*(height*.1f*rib),.64f,.84f,nickel,12,0,2*PI,.155f);
                    Arc(c+Y*(height+1),0,1.37f,nickel,6,0,2*PI,1.18f);
                    Arc(c+Y*(height+1.014f),0,.83f,iron,6);
                }
            }
            Flush("Tool cabinet grandstands");
        }
        void Audience(){
            // Fans on the bleachers are low-detail cutouts in three offset waves.
            Color[] pelts={P(0x586182),P(0xa67260),P(0x767199),P(0xdb9b71),P(0x56455b)};
            for(int wave=0;wave<3;wave++){
                for(int t=0;t<2;t++)for(int face=0;face<2;face++){
                    int s=t==0?-1:1;
                    if(face==0)Frame(V(10*s,0,12.1f),X);else Frame(V(16*s,0,0),-Z*s);
                    int count=face==0?10:11;
                    for(int j=0;j<3;j++)for(int k=0;k<count;k++){
                        if((k+j)%3!=wave)continue;
                        var p=V((k+.5f-count*.5f)*1.28f+.2f*Noise(),(face==0?1.24f:1.12f)+j*(face==0?.58f:.42f)+.21f*Noise(),face==0?j*1.44f:2+j*1.2f);
                        Color fur=pelts[rng.Next(pelts.Length)];
                        Dial(p-Y*.32f,.38f,trims[t],8);
                        for(int a=-1;a<=1;a+=2){
                            var ear=p+V(a*.3f,.24f,.01f);
                            Dial(ear,.22f,fur,8);Dial(ear-Z*.017f,.126f,P(0xde7c84),8);
                        }
                        Dial(p-Z*.045f,.359f,fur,10);
                        Dial(p-V(0,.123f,.067f),.182f,ivory,8);
                        Dial(p-V(0,.074f,.085f),.076f,ink,6);
                        for(int a=-1;a<=1;a+=2)Dial(p+V(.126f*a,.045f,-.094f),.055f,ink,6);
                        if(Noise()<.47f)Dash(p+V(.42f,-.22f,0),p+V(.53f,.58f,0),.063f,teams[t],true);
                    }
                }
                crowd[wave]=Flush("Cheering section "+wave);
            }
            Frame(Vector3.zero,X);
        }
        // Five-by-seven light cells on the overhead marquee.
        static readonly string[] type={
            "11110100011000111110101001001010001", // R
            "11111001000010000100001000010011111", // I
            "10001100011000110001100010101000100", // V
            "11111100001000011110100001000011111", // E
            "11111001000010000100001000010000100", // T
            "01110100011000111111100011000110001", // A
            "01111100001000001110000010000111110"  // S
        };
        void Scoreboard(){
            Frame(Vector3.zero,X);
            Box(V(0,2.48f,16),13.47f,4.87f,2.1f,coat);
            Box(V(0,2.48f,14.95f),13.18f,4.65f,.39f,ink);
            string text="RIVET RATS";
            for(int k=0;k<text.Length;k++){
                int id="RIVETAS".IndexOf(text[k]);
                if(id<0)continue;
                for(int j=0;j<35;j++)
                    if(type[id][j]=='1')Label((k-4.5f)*1.21f+(j%5-2)*.193f,3.21f+(3-j/5)*.26f,14.72f,.18f,.24f,k<5?Glow(0xfff2bc):hot);
            }
            for(int t=0;t<2;t++){
                float side=t==0?-1:1;
                Box(V(side*3.3f,4.61f,14.69f),6.47f,.1f,.17f,teams[t]);
                Box(V(side*6.68f,2.69f,14.83f),.46f,4.7f,.69f,iron);
                for(int j=0;j<3;j++)Label(side*(1.22f+j*1.84f),1.41f,14.68f,1.5f,.62f,coat);
            }
            Flush("RIVET RATS marquee");
            for(int t=0;t<2;t++){
                float side=t==0?-1:1;
                for(int j=0;j<3;j++){
                    Label(side*(1.22f+j*1.84f),1.41f,14.65f,1.48f,.58f,teams[t]);
                    wins[t*3+j]=Flush("Round win");
                }
                for(int k=-8;k<=8;k++){
                    Box(V(k*1.89f,2.76f,16.81f),1.62f,.46f,1.15f,teams[t]);
                    Label(k*.7f,2.01f,14.64f,.56f,.09f,teams[t]);
                }
                victory[t]=Flush("Victory circuit "+t);
            }
        }
        static void Lit(Transform t,bool state){if(t.gameObject.activeSelf!=state)t.gameObject.SetActive(state);}
        public void Tick(float time,float warning,float pulse,int round,int side,int leftWins,int rightWins,float matchClock=0){
            float rise=Clamp01(pulse);
            for(int t=0;t<2;t++){
                gates[t].localPosition=-Y*(2.1f*SmoothStep(0,1,InverseLerp(5.67f,6,matchClock)));
                pads[t].localPosition=pistons[t]+Y*(1.44f*rise);
                Lit(flash[t],rise>.01f||warning>.62f&&Sin(time*28)>0);
                for(int j=0;j<6;j++)Lit(meters[t*6+j],rise>.01f||warning>(j+.2f)/6);
                for(int j=0;j<3;j++)Lit(wins[t*3+j],j<(t==0?leftWins:rightWins));
                Lit(victory[t],side==t&&Sin(time*13)>-.44f);
                furnaces[t].localPosition=Y*(Sin(8*time+t)*.069f+.036f*Sin(21*time+t));
            }
            for(int j=0;j<3;j++)crowd[j].localPosition=Y*((side>=0?.36f:.088f)*Abs(Sin(time*(side>=0?9:4)+j*1.1f+round)));
        }
    }
}
