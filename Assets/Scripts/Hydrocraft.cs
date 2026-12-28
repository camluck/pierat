using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Regatta
{
    // In local metres, +Z is the bow. Every livery shares one of three immutable
    // meshes. The material block carries driver numbers, paint and turbine speed.
    public static class Hydrocraft
    {
        public static readonly string[] Names={"RIFT","TALON","KRAKEN"};
        public static readonly string[] Stripes={"SPLIT","APEX","STEALTH"};
        static readonly Mesh[] molds=new Mesh[3];
        static Material finish;
        static MaterialPropertyBlock props;
        static readonly int paintID=Shader.PropertyToID("_BodyPaint");
        static readonly int lightID=Shader.PropertyToID("_Neon");
        static readonly int racingID=Shader.PropertyToID("_Racing");
        static readonly int driveID=Shader.PropertyToID("_Drive");
        static readonly int[] figures={63,6,91,79,102,109,125,7,127,111};

        public static GameObject Make(Transform parent,int model,Color paint,Color light,int number=1,int stripe=0)
        {
            int id=Clamp(model,0,2);
            if(!finish)
            {
                var shader=Resources.Load<Shader>("Shaders/Hydrocraft");
                if(!shader || !shader.isSupported)shader=Resources.Load<Shader>("Shaders/Hull");
                finish=new Material(shader){name="VHL • clearcoat",hideFlags=HideFlags.DontSave};
            }
            if(props==null)props=new MaterialPropertyBlock();
            if(!molds[id])
            {
                var builder=new Loft(id);
                builder.Construct();
                molds[id]=builder.Finish(Names[id]);
            }
            var go=new GameObject(Names[id],typeof(MeshFilter),typeof(MeshRenderer));
            if(parent){go.transform.SetParent(parent,false);go.layer=parent.gameObject.layer;}
            go.GetComponent<MeshFilter>().sharedMesh=molds[id];
            var mr=go.GetComponent<MeshRenderer>();
            mr.sharedMaterial=finish;
            mr.lightProbeUsage=LightProbeUsage.Off;
            mr.reflectionProbeUsage=ReflectionProbeUsage.Off;
            props.Clear();
            mr.SetPropertyBlock(null);
            Refinish(go,paint,light,number,stripe);
            return go;
        }

        public static void Refinish(GameObject rig,Color paint,Color light,int number=1,int stripe=0)
        {
            if(!rig)return;
            var mr=rig.GetComponent<MeshRenderer>();
            mr.GetPropertyBlock(props);
            props.SetVector(paintID,paint);
            props.SetVector(lightID,light);
            int n=Clamp(number,0,99);
            props.SetVector(racingID,new Vector4(figures[n/10],figures[n%10],Clamp(stripe,0,2),0));
            mr.SetPropertyBlock(props);
        }

        public static void Pose(GameObject rig,float time,float turn,float speed,bool boost)
        {
            if(!rig)return;
            var mr=rig.GetComponent<MeshRenderer>();
            mr.GetPropertyBlock(props);
            props.SetVector(driveID,new Vector4(time,Clamp(turn,-1,1),Clamp01(Abs(speed)/35),boost?1:0));
            mr.SetPropertyBlock(props);
        }

        // Stations describe the flare of the sheer and the rise of the keel.
        readonly struct S
        {
            public readonly float z,x,w,h,b;
            public S(float z,float x,float width,float height,float bottom)
            { this.z=z; this.x=x; w=width; h=height; b=bottom; }
            public S(float z,float width,float height,float bottom):this(z,0,width,height,bottom){}
            public Vector3 P(float u,float v)=>new Vector3(x+w*u,LerpUnclamped(b,h,v),z);
        }

        sealed class Loft
        {
            // RGB is also a neutral albedo for the reduced water reflection pass.
            enum Skin {Enamel,Paint,Carbon,Metal,Glass,Lamp,Jet,Blade,Number,Accent,WhiteLamp,Brake,Matte,Intake}
            static readonly Color32[] pigment={
                C(0xeef7ff),C(0xb4c1cf),C(0x18212f),C(0x8196ae),C(0x07131f),
                C(0x46edff),C(0x78edff),C(0x65859c),C(0xf9fcff),C(0x61ccff),
                C(0xeeffff),C(0xff2834),C(0x0b1118),C(0x030709)
            };
            static Color32 C(int n)=>new Color32((byte)(n>>16),(byte)(n>>8),(byte)n,255);
            readonly List<Vector3> points=new List<Vector3>(18000), normals=new List<Vector3>(18000);
            readonly List<Color32> colors=new List<Color32>(18000);
            readonly List<Vector2> labels=new List<Vector2>(18000);
            readonly List<int> faces=new List<int>(26000);
            readonly int model;
            static readonly Vector3 X=Vector3.right,Y=Vector3.up,Z=Vector3.forward;
            const Skin paint=Skin.Paint,ink=Skin.Matte,vent=Skin.Intake,carbon=Skin.Carbon,
                alloy=Skin.Metal,white=Skin.Enamel,led=Skin.Lamp,glass=Skin.Glass,accent=Skin.Accent;

            public Loft(int hull){model=hull;}
            public Mesh Finish(string name)
            {
                var m=new Mesh{name="VHL • "+name,hideFlags=HideFlags.DontSave,indexFormat=points.Count>65534?IndexFormat.UInt32:IndexFormat.UInt16};
                m.SetVertices(points); m.SetNormals(normals);m.SetColors(colors);
                m.SetUVs(0,labels); m.SetTriangles(faces,0,true);m.UploadMeshData(true);
                return m;
            }

            void Vertex(Vector3 p,Vector3 n,Skin material,float detail)
            {
                points.Add(p);normals.Add(n);colors.Add(pigment[(int)material]);
                labels.Add(new Vector2((int)material,detail));
            }
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 hint,Skin mat,float detail=0,
                      Vector3 na=default,Vector3 nb=default,Vector3 nc=default,Vector3 nd=default)
            {
                Vector3 n=Vector3.Cross(c-a,d-b).normalized;
                bool reversed=Vector3.Dot(n,hint)<0;
                if(reversed)n=-n;
                int i=points.Count;
                if(na.sqrMagnitude<.1f)na=nb=nc=nd=n;
                Vertex(a,na,mat,detail); Vertex(b,nb,mat,detail);
                Vertex(c,nc,mat,detail); Vertex(d,nd,mat,detail);
                faces.Add(i);faces.Add(i+(reversed?2:1));faces.Add(i+(reversed?1:2));
                if(c==d)return;
                faces.Add(i);faces.Add(i+(reversed?3:2));faces.Add(i+(reversed?2:3));
            }

            // Width fraction, depth fraction, finish on the next face.
            readonly struct Chine
            {
                public readonly float u,v;
                public readonly Skin skin;
                public Chine(float width,float level,Skin finish){u=width;v=level;skin=finish;}
                public Vector3 At(S s)=>s.P(u,v);
            }
            static readonly Chine[] profile={
                new Chine(-1,.49f,paint),new Chine(-.99f,.71f,paint),new Chine(-.955f,.765f,paint),
                new Chine(-.72f,.923f,paint),new Chine(-.66f,.946f,paint),new Chine(-.46f,.98f,paint),
                new Chine(0,1,paint),new Chine(.46f,.98f,paint),new Chine(.66f,.946f,paint),
                new Chine(.72f,.923f,paint),new Chine(.955f,.765f,paint),new Chine(.99f,.71f,paint),
                new Chine(1,.49f,carbon),new Chine(.99f,.445f,ink),new Chine(.986f,.405f,alloy),
                new Chine(.982f,.383f,carbon),new Chine(.915f,.255f,carbon),new Chine(.51f,.022f,ink),
                new Chine(.38f,0,carbon),new Chine(-.38f,0,ink),new Chine(-.51f,.022f,carbon),
                new Chine(-.915f,.255f,alloy),new Chine(-.982f,.383f,ink),new Chine(-.986f,.405f,carbon)
            };
            static readonly Chine[] keel={
                new Chine(-1,.42f,carbon),new Chine(-.97f,.61f,paint),new Chine(-.87f,.86f,paint),
                new Chine(-.81f,.91f,paint),new Chine(-.67f,.94f,paint),new Chine(-.42f,.98f,paint),
                new Chine(0,1,paint),new Chine(.42f,.98f,paint),new Chine(.67f,.94f,paint),
                new Chine(.81f,.91f,paint),new Chine(.87f,.86f,paint),new Chine(.97f,.61f,carbon),
                new Chine(1,.42f,carbon),new Chine(.9f,.32f,ink),new Chine(.85f,.29f,carbon),
                new Chine(.79f,.22f,carbon),new Chine(.38f,.04f,ink),new Chine(0,0,ink),
                new Chine(-.38f,.04f,carbon),new Chine(-.79f,.22f,carbon),
                new Chine(-.85f,.29f,ink),new Chine(-.9f,.32f,carbon)
            };

            void Hull(S[] path,Chine[] curve,Skin cap=carbon)
            {
                int m=curve.Length;
                for(int j=0;j<m;j++)
                {
                    int k=(j+1)%m;
                    var a=curve[j];var b=curve[k];
                    var outDir=new Vector3(a.v-b.v,b.u-a.u,0).normalized;
                    // Upper deck edges round subtly into the highlights.
                    Vector3 Normal(int index,Chine e)
                    {
                        var s=path[index];
                        var lateral=b.At(s)-a.At(s);
                        var axis=e.At(path[Min(index+1,path.Length-1)])-e.At(path[Max(0,index-1)]);
                        var n=Vector3.Cross(axis,lateral).normalized;
                        return Vector3.Dot(n,outDir)<0?-n:n;
                    }
                    for(int i=0;i<path.Length-1;i++)
                    {
                        Quad(a.At(path[i]),b.At(path[i]),b.At(path[i+1]),a.At(path[i+1]),outDir,a.skin,0,
                             Normal(i,a),Normal(i,b),Normal(i+1,b),Normal(i+1,a));
                    }
                    void Cap(S s,Vector3 direction,Skin finish)
                    {
                        var center=s.P(0,.5f);
                        Quad(a.At(s),b.At(s),center,center,direction,finish);
                    }
                    Cap(path[0],-Z,cap);
                    Cap(path[path.Length-1],Z,ink);
                }
            }

            // Mount a decal on the bilinear patch of a specific chine so even
            // oblique cockpit views see the ink following the underlying form.
            readonly struct Panel
            {
                readonly Vector3 a,b,c,d;
                public readonly Vector3 n;
                public Panel(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 hint)
                {
                    this.a=a;this.b=b;this.c=c;this.d=d;
                    n=Vector3.Cross(c-a,d-b).normalized;
                    if(Vector3.Dot(n,hint)<0)n=-n;
                }
                public Vector3 At(float u,float v,float offset=.004f)
                {
                    return Vector3.LerpUnclamped(Vector3.LerpUnclamped(a,b,u),
                                                Vector3.LerpUnclamped(d,c,u),v)+n*offset;
                }
                public Panel Area(float x0,float y0,float x1,float y1,float offset=.003f)
                    =>new Panel(At(x0,y0,offset),At(x1,y0,offset),At(x1,y1,offset),At(x0,y1,offset),n);
            }
            void Rect(Panel p,Skin m,float detail=0)
            {
                Quad(p.At(0,0),p.At(1,0),p.At(1,1),p.At(0,1),p.n,m,detail);
            }
            void Strip(Panel p,float x0,float y0,float x1,float y1,Skin m,float shift=0,float z=.005f)
            {
                Quad(p.At(x0,y0,z),p.At(x1,y0,z),p.At(x1+shift,y1,z),p.At(x0+shift,y1,z),p.n,m);
            }
            void Logo(Panel p,Skin color)
            {
                // VHL ligature. The directional lean points into the bow.
                Strip(p,.00f,0,.09f,1,color,-.015f);
                Strip(p,.015f,0,.119f,1,color,.205f);
                Strip(p,.345f,0,.426f,1,color,.08f);
                Strip(p,.537f,0,.618f,1,color,.08f);
                Strip(p,.425f,.411f,.579f,.595f,color,.014f);
                Strip(p,.684f,0,.765f,1,color,.08f);
                Strip(p,.754f,0,.97f,.194f,color,.016f);
            }

            void Digits(Panel p)
            {
                // Recessed seven-segment number plates. Hidden segments shrink
                // to zero area in the vertex stage, sharing the same hull mesh.
                for(int d=0;d<2;d++)
                {
                    var plate=p.Area(d*.486f,0,d*.486f+.417f,1);
                    void Segment(int i,float x0,float y0,float x1,float y1)
                    {
                        Vector3 P(float u,float v)=>plate.At(u+v*.2f,v,.004f);
                        Quad(P(x0,y0),P(x1,y0),P(x1,y1),P(x0,y1),p.n,Skin.Number,i+7*d);
                    }
                    Segment(0,.068f,.865f,.958f,1);
                    Segment(1,.78f,.53f,1,.97f);
                    Segment(2,.78f,.03f,1,.47f);
                    Segment(3,.042f,0,.932f,.135f);
                    Segment(4,0,.03f,.22f,.47f);
                    Segment(5,0,.53f,.22f,.97f);
                    Segment(6,.06f,.432f,.94f,.568f);
                }
            }
            void Vanes(Panel p,int count,float skew=0)
            {
                Rect(p,ink);
                var q=p.Area(.025f,.055f,.975f,.945f,.004f);
                Strip(q,0,0,1,1,vent);
                for(int i=0;i<count;i++)
                {
                    float k=(i+.05f)/count;
                    Strip(q,k,0,k+.58f/count,1,carbon,skew,.008f);
                    Strip(q,k,0,k+.115f/count,1,alloy,skew,.009f);
                }
            }

            public void Construct()
            {
                // Three different waterplanes share the same engine mounts.
                S[] spine;
                if(model==0)spine=new[]{
                    new S(-2.065f,.74f,.72f,-.082f),new S(-1.88f,.81f,.799f,-.112f),
                    new S(-1.04f,.828f,.845f,-.158f),new S(-.38f,.92f,.776f,-.205f),
                    new S( .31f,.83f,.72f,-.164f),new S( 1.16f,.692f,.627f,-.106f),
                    new S( 1.83f,.456f,.53f,.03f),new S( 2.27f,.253f,.46f,.162f),
                    new S( 2.475f,.135f,.418f,.25f),new S( 2.51f,.08f,.38f,.29f)
                };
                else if(model==1)spine=new[]{
                    new S(-2.035f,.735f,.696f,.002f),new S(-1.84f,.838f,.79f,-.017f),
                    new S(-1.42f,.921f,.81f,-.03f),new S(-.64f,.712f,.716f,.016f),
                    new S( .10f,.662f,.655f,.075f),new S(.64f,.54f,.597f,.112f),
                    new S( 1.07f,.395f,.484f,.184f),new S(1.36f,.232f,.424f,.249f),
                    new S( 1.40f,.175f,.38f,.295f)
                };
                else spine=new[]{
                    new S(-2.09f,.843f,.76f,-.103f),new S(-1.846f,1.04f,.84f,-.159f),
                    new S(-1.02f,.948f,.91f,-.18f),new S(-.46f,1.032f,.82f,-.214f),
                    new S( .47f,.97f,.77f,-.2f),new S( 1.14f,.794f,.697f,-.156f),
                    new S( 1.75f,.681f,.625f,-.051f),new S(2.07f,.57f,.529f,.118f),
                    new S(2.24f,.466f,.469f,.195f),new S(2.28f,.42f,.428f,.26f)
                };
                Hull(spine,keel);
                for(int s=-1;s<=1;s+=2)
                {
                    S[] pod;
                    if(model==0)pod=new[]{
                        new S(-2.105f,s*.978f,.142f,.641f,.055f),
                        new S(-2.003f,s*.956f,.244f,.720f,.011f),
                        new S(-1.623f,s*.911f,.352f,.789f,-.075f),
                        new S(-1.248f,s*.917f,.372f,.752f,-.102f),
                        new S(-.958f,s*.912f,.359f,.687f,-.134f),
                        new S(.262f,s*.848f,.283f,.561f,-.136f),
                        new S(.957f,s*.738f,.222f,.527f,-.053f),
                        new S(1.688f,s*.521f,.102f,.429f,.09f),
                        new S(1.91f,s*.397f,.041f,.412f,.153f)
                    };
                    else if(model==1)pod=new[]{
                        new S(-2.043f,s*.923f,.189f,.481f,.054f),
                        new S(-1.858f,s*.91f,.302f,.628f,-.114f),
                        new S(-1.401f,s*.938f,.318f,.669f,-.141f),
                        new S(-.951f,s*.968f,.270f,.629f,-.157f),
                        new S(-.63f,s*1.002f,.259f,.543f,-.174f),
                        new S(.695f,s*.952f,.381f,.615f,-.15f),
                        new S(1.585f,s*.879f,.308f,.555f,-.049f),
                        new S(2.161f,s*.738f,.217f,.47f,.162f),
                        new S(2.564f,s*.592f,.087f,.405f,.264f),
                        new S(2.6f,s*.581f,.069f,.366f,.291f)
                    };
                    else pod=new[]{
                        new S(-2.15f,s*1.01f,.207f,.675f,.003f),
                        new S(-2.073f,s*1.024f,.259f,.761f,-.065f),
                        new S(-1.704f,s*.972f,.372f,.832f,-.096f),
                        new S(-1.325f,s*.961f,.401f,.79f,-.106f),
                        new S(-.97f,s*.983f,.339f,.704f,-.134f),
                        new S(.401f,s*.973f,.313f,.646f,-.146f),
                        new S(1.16f,s*.882f,.381f,.712f,-.098f),
                        new S(1.74f,s*.796f,.31f,.630f,.043f),
                        new S(2.035f,s*.753f,.186f,.517f,.167f),
                        new S(2.084f,s*.729f,.148f,.445f,.246f)
                    };
                    Hull(pod,profile);
                    Outrigger(s,pod);
                    Turbine(s);
                    Rudder(s,pod);
                    if(model==1)
                    {
                        // Raised carbon links keep two full tunnels open.
                        Hull(new[]{new S(-1.14f,.955f,.5f,.251f),new S(-.945f,1.054f,.529f,.201f),
                             new S(-.682f,.955f,.44f,.28f)},bridge);
                        Hull(new[]{new S(.16f,.959f,.459f,.181f),new S(.551f,1.03f,.512f,.124f),
                             new S(.799f,.959f,.397f,.191f)},bridge);
                    }
                }
                Greenhouse();
                Transom();
                if(model!=1)Bow(spine);
                if(model==0)Spoiler();
                if(model==2)Plates();
            }
            static readonly Chine[] bridge={
                new Chine(-1,.02f,carbon),new Chine(-.89f,.94f,alloy),
                new Chine(-.78f,1,carbon),new Chine(.78f,1,alloy),new Chine(.89f,.94f,carbon),
                new Chine(1,.02f,ink),new Chine(0,0,ink)
            };
            void Outrigger(int s,S[] pod)
            {
                Panel Wall(int i,float u0,float v0,float u1,float v1)
                {
                    var a=pod[s<0?i:i+1];var b=pod[s<0?i+1:i];
                    return new Panel(a.P(u0*s,v0),b.P(u0*s,v0),b.P(u1*s,v1),a.P(u1*s,v1),X*s);
                }
                Panel Deck(int i,float u)
                {
                    var a=pod[i];var b=pod[i+1];
                    return new Panel(a.P(-u,.98f),a.P(u,.98f),b.P(u,.98f),b.P(-u,.98f),Y);
                }
                var belt=Wall(4,1,.49f,.99f,.71f);
                Strip(belt,.012f,.012f,.985f,.929f,carbon,0,.008f);
                if(s<0)Logo(belt.Area(.55f,.13f,.909f,.806f,.012f),white);
                else Logo(belt.Area(.09f,.13f,.449f,.806f,.012f),white);
                var bars=s<0?belt.Area(.04f,.106f,.41f,.799f,.012f):belt.Area(.60f,.106f,.97f,.799f,.012f);
                for(int j=0;j<3;j++)Strip(bars,.19f+j*.252f,.1f,.343f+j*.252f,.92f,
                     j==2?led:alloy,-.143f);
                for(int i=1;i<pod.Length-2;i++)
                {
                    var q=Wall(i,.955f,.765f,.72f,.923f);
                    Strip(q,0,.134f,1,.556f,carbon,0,.009f);
                    Strip(q,.007f,.211f,.99f,.417f,i==2?Skin.Brake:led,0,.013f);
                    var w=Wall(i,.986f,.405f,.99f,.445f);
                    Strip(w,0,0,1,1,i>=5?led:alloy,0,.004f);
                }
                Vanes(Deck(3,.44f).Area(.03f,.04f,.97f,.94f,.026f),6);
                var shoulder=Deck(4,.46f).Area(.03f,.046f,.97f,.976f,.028f);
                for(int j=0;j<3;j++)
                {
                    float z=.014f+.091f*j,lean=s*.137f;
                    Quad(shoulder.At(.022f,z+Max(0,-lean)),shoulder.At(.978f,z+Max(0,lean)),
                         shoulder.At(.978f,z+.051f+Max(0,lean)),shoulder.At(.022f,z+.051f+Max(0,-lean)),Y,j==2?white:carbon);
                }
                if(model!=0)
                {
                    var plate=Deck(5,.44f).Area(.05f,.11f,.95f,.825f,.025f);
                    Rect(plate,carbon);
                    var read=new Panel(plate.At(1,1,.008f),plate.At(0,1,.008f),plate.At(0,0,.008f),plate.At(1,0,.008f),Y);
                    Digits(read.Area(.095f,.28f,.905f,.77f));
                    Strip(read,.07f,.143f,.93f,.18f,led);
                    Strip(read,.08f,.86f,.94f,.886f,alloy);
                }
                var rear=pod[0];
                var lens=new Panel(rear.P(-.813f,.555f),rear.P(.813f,.555f),rear.P(.722f,.82f),rear.P(-.722f,.82f),-Z);
                Rect(lens,ink);
                for(int j=0;j<3;j++)
                    Strip(lens,.058f+j*.301f,.163f,.315f+j*.301f,.84f,Skin.Brake,.043f,.009f);
                var prow=Wall(pod.Length-3,1,.49f,.99f,.71f);
                Strip(prow,.013f,.029f,.991f,.96f,ink);
                Strip(prow,.088f,.23f,.964f,.84f,Skin.WhiteLamp,0,.009f);
                for(int i=1;i<=3;i++)
                {
                    // Three planing steps breaking spray at the outer chines.
                    var p=pod[i+2];
                    var rim=new Panel(p.P(s*.51f,.022f),p.P(s*.915f,.255f),p.P(s*.915f,.255f)+Z*.035f,p.P(s*.51f,.022f)+Z*.035f,-Y);
                    Rect(rim,alloy);
                }
            }

            void Bow(S[] path)
            {
                for(int i=5;i<path.Length-1;i++)
                {
                    var p=path[i];var q=path[i+1];
                    Panel Cover(float x0,float x1,float h)
                        =>new Panel(p.P(x0,h),p.P(x1,h),q.P(x1,h),q.P(x0,h),Y);
                    for(int side=-1;side<=1;side+=2)
                    {
                        var field=Cover(.02f*side,.42f*side,1);
                        Strip(field,.21f,0,.51f,1,accent);
                        Strip(field,.55f,0,.652f,1,carbon);
                        Strip(field,.726f,0,.769f,1,white);
                    }
                    if(i!=5)continue;
                    var plate=Cover(.31f,-.31f,1.016f);
                    plate=new Panel(plate.At(0,.888f),plate.At(1,.888f),plate.At(1,.20f),plate.At(0,.20f),Y);
                    Rect(plate,carbon);Digits(plate.Area(.08f,.189f,.92f,.77f,.006f));
                    Strip(plate,.099f,.083f,.912f,.135f,led,0,.008f);
                }
                S end=path[path.Length-1];
                var grille=new Panel(end.P(-.835f,.49f),end.P(.835f,.49f),end.P(.75f,.8f),end.P(-.75f,.8f),Z);
                Rect(grille,led);
            }


            void Greenhouse() {
                var canopy=new[]{
                    new S(-1.45f,.42f,1.02f,.73f),new S(-1.16f,.56f,1.37f,.74f),
                    new S(-.61f,.53f,1.49f,.77f),new S(.02f,.48f,1.42f,.74f),
                    new S(.58f,.31f,1.12f,.66f),new S(.93f,.18f,.78f,.65f)};
                var shape=new[]{new Chine(-1,0,carbon),new Chine(-.91f,.55f,glass),new Chine(-.61f,.92f,glass),
                    new Chine(0,1,glass),new Chine(.61f,.92f,glass),new Chine(.91f,.55f,glass),
                    new Chine(1,0,carbon),new Chine(0,0,carbon)};
                Hull(canopy,shape,ink);
                for(int i=1;i<5;i++){
                    var a=canopy[i-1];var b=canopy[i];
                    foreach(int s in new[]{-1,1}){
                        var p=new Panel(a.P(s*.91f,.55f),b.P(s*.91f,.55f),b.P(s*.61f,.92f),a.P(s*.61f,.92f),X*s);
                        Strip(p,.025f,0,.075f,1,alloy,.016f,.007f);
                    }
                }
            }
            void Turbine(int s) {
                Vector3 center=new Vector3(s*.99f,.39f,-2.13f);
                for(int i=0;i<24;i++){
                    float a=i*2*PI/24,b=(i+1)*2*PI/24;
                    Vector3 P(float angle,float r,float z)=>center+new Vector3(Cos(angle)*r,Sin(angle)*r,z);
                    Quad(P(a,.25f,0),P(b,.25f,0),P(b,.19f,-.14f),P(a,.19f,-.14f),-Z,alloy);
                    Quad(P(a,.19f,-.14f),P(b,.19f,-.14f),P(b,.16f,-.13f),P(a,.16f,-.13f),-Z,Skin.Jet);
                    Quad(P(a,.16f,-.13f),P(b,.16f,-.13f),P(b,.035f,-.125f),P(a,.035f,-.125f),-Z,i%2==0?Skin.Blade:ink);
                }
            }
            void Rudder(int s,S[] pod) {
                float x=s*.99f;
                Quad(new Vector3(x,-.08f,-1.64f),new Vector3(x,-.31f,-1.14f),new Vector3(x,-.37f,-2.31f),new Vector3(x,-.08f,-2.16f),X*s,carbon);
            }
            void Transom() {
                var p=new Panel(new Vector3(-.55f,.42f,-2.08f),new Vector3(.55f,.42f,-2.08f),new Vector3(.48f,.69f,-2.08f),new Vector3(-.48f,.69f,-2.08f),-Z);
                Vanes(p,9); Strip(p,.075f,.7f,.925f,.79f,Skin.Brake,0,.017f);
            }
            void Spoiler() {
                for(int s=-1;s<=1;s+=2) {
                    float x=s*.79f;
                    Quad(new Vector3(x,.68f,-1.47f),new Vector3(x,1.02f,-1.78f),new Vector3(x,.99f,-2.06f),new Vector3(x,.69f,-1.98f),X*s,alloy);
                }
                Quad(new Vector3(-1.18f,1.02f,-1.78f),new Vector3(1.18f,1.02f,-1.78f),new Vector3(1.28f,.99f,-2.13f),new Vector3(-1.28f,.99f,-2.13f),Y,carbon);
                Quad(new Vector3(-1.28f,.99f,-2.13f),new Vector3(1.28f,.99f,-2.13f),new Vector3(1.24f,.94f,-2.13f),new Vector3(-1.24f,.94f,-2.13f),-Z,led);
            }
            void Plates() {
                for(int side=-1;side<=1;side+=2) {
                    float x=.77f*side;
                    Quad(new Vector3(x,.78f,-.8f),new Vector3(x,1.24f,-1.32f),new Vector3(x,1.12f,-1.92f),new Vector3(x,.72f,-2.02f),X*side,carbon);
                    Quad(new Vector3(x,.99f,-1.07f),new Vector3(x,1.13f,-1.32f),new Vector3(x,1.07f,-1.77f),new Vector3(x,.94f,-1.88f),X*side,accent);
                }
            }
        }
    }
}
