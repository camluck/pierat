using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Regatta
{
    // The flying packet circles outside the wall. The envelope, rigging and
    // launch share one mesh, leaving only the screw and pennant to articulate.
    public sealed class Festival : MonoBehaviour
    {
        static readonly Color32
            scarlet = RGB(255,43,37), linen = RGB(255,249,209),
            ink = RGB(20,32,66), gold = RGB(255,172,18), lemon = RGB(255,226,89),
            teal = RGB(8,139,155), aqua = RGB(42,230,221), wood = RGB(149,66,30),
            cedar = RGB(212,103,36), rope = RGB(77,43,40);
        static readonly Color32[] flags = { scarlet, lemon, aqua, linen, scarlet, gold, teal };
        static Color32 RGB(byte r,byte g,byte b) => new Color32(r,g,b,255);
        static Vector3 P(float x,float y,float z=0) => new Vector3(x,y,z);

        readonly List<Mesh> meshes = new List<Mesh>(5);
        readonly List<GameObject> assemblies = new List<GameObject>(5);
        Transform packet, screw, streamer;
        float time;

        public void Initialize(Material solid)
        {
            if (packet || !solid) return;
            var m = new Model();
            Envelope(m);
            Gondola(m);
            packet = Mount(m,"The Flying Crust",transform,solid);
            Propeller(m);
            screw = Mount(m,"Brass screw",packet,solid);
            screw.localPosition=P(-9.1f,-13.35f);
            Pennant(m);
            streamer = Mount(m,"Swallowtail",packet,solid);
            streamer.localPosition=P(-21.35f,8.65f);
            Dress(m,transform.Find("light"),solid,true);
            Dress(m,transform.Find("port"),solid,false);
            Pose();
        }

        Transform Mount(Model model,string label,Transform parent,Material solid,bool cast=false)
        {
            var go = new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(parent,false);
            var mesh=model.Finish(label);
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var mr=go.GetComponent<MeshRenderer>();
            mr.sharedMaterial=solid;
            mr.lightProbeUsage=LightProbeUsage.Off;
            mr.reflectionProbeUsage=ReflectionProbeUsage.Off;
            mr.shadowCastingMode=cast?ShadowCastingMode.On:ShadowCastingMode.Off;
            mr.receiveShadows=cast;
            meshes.Add(mesh);
            assemblies.Add(go);
            return go.transform;
        }

        void Update()
        {
            if(!packet || Time.deltaTime<=0) return;
            time+=Time.deltaTime;
            Pose();
        }
        void Pose()
        {
            // Enter through the open bay left of the timer, then follow the
            // coast at a constant tangent speed, clear even of the upper roof.
            float bearing=-24.5f+time*1.15f;
            packet.localPosition=Course.Dir(bearing)*(Course.radius+22f)+Vector3.up*(22f+.85f*Sin(time*.58f));
            packet.localRotation=Quaternion.Euler(2.2f*Sin(time*.52f),bearing,1.6f*Sin(time*.86f));
            screw.localRotation=Quaternion.AngleAxis(-time*496f,Vector3.right);
            streamer.localRotation=Quaternion.Euler(0,11f*Sin(time*5.4f),5f*Sin(time*7.7f));
            streamer.localScale=P(.95f+.05f*Sin(9f*time),1,1+.34f*Sin(7f*time));
        }

        static void Envelope(Model m)
        {
            // Slightly fuller at the bow. Scalloped canvas gores wrap around
            // the keel, with stitched cuffs on the two load-bearing bands.
            const int sections=36, around=64;
            for(int i=0;i<sections;i++)
            {
                float a=PI*((float)i/sections-.5f), b=a+PI/sections;
                var color=i<3||i>=33?gold:(i/4)%2==0?scarlet:linen;
                if (i==10||i==25) color=ink;
                if (i==11||i==24) color=gold;
                for(int j=0;j<=around;j++)
                {
                    float phi=2*PI*j/around;
                    Vector3 outwards=P(0,Cos(phi),Sin(phi));
                    for(int end=0;end<2;end++)
                    {
                        float t=end==0?a:b;
                        float fullness=1+.125f*Sin(t);
                        float bulge=1-.011f*Cos(phi*16);
                        float radius=8.15f*Cos(t)*fullness*bulge;
                        float slope=8.15f*(Sin(t)*fullness-.125f*Cos(t)*Cos(t));
                        Vector3 normal=(outwards*(20*Cos(t))+P(slope,0)).normalized;
                        var swatch=j%4==0 ? Color32.Lerp(color,rope,.085f) : color;
                        m.Vertex(P(20*Sin(t),0)+outwards*radius,normal,swatch);
                    }
                    if(j>0)m.Join();
                }
            }
            m.Rod(P(19.3f,0),P(20.35f,0),1.42f,ink,16);
            m.Rod(P(20.32f,0),P(20.85f,0),1.05f,gold,16);
            m.Rod(P(-20.4f,0),P(-19.6f,0),1.27f,gold,16);
            for(int s=-1;s<=1;s+=2)
            {
                // A roundel of the ship's mascot on each flank.
                var axis=P(0,0,s);
                void Disc(float x,float y,float depth,float radius,Color32 tint)
                {
                    m.Rod(P(x,y)+axis*(depth-.64f),P(x,y)+axis*depth,radius,tint,24);
                }
                Disc(1,0,8.33f,5.17f,ink);
                Disc(1,0,8.47f,4.79f,gold);
                Disc(1,0,8.62f,4.13f,ink);
                Disc(-.65f,1.49f,8.78f,1.26f,linen);
                Disc(2.65f,1.49f,8.78f,1.26f,linen);
                Disc(1,-.58f,8.82f,2.15f,linen);
                Disc(1,-1.41f,8.96f,.76f,scarlet);
                Disc(.22f,-.24f,8.97f,.35f,ink);
                Disc(1.78f,-.24f,8.97f,.35f,ink);
            }
            // Four swept fins with a contrasting tip and brass leading edge.
            for(int k=0;k<4;k++)
            {
                var turn=Quaternion.AngleAxis(90*k,Vector3.right);
                Vector3 Tip(float x,float y,float z=0)=>turn*P(x,y,z);
                Vector3 a=Tip(-11,3.8f), b=Tip(-18.25f,8.3f), c=Tip(-22,8.3f), d=Tip(-19,.55f);
                Vector3 fold=Tip(-17.6f,4.8f,.52f);
                m.Face(a,b,fold,scarlet);
                m.Face(b,c,fold,linen);
                m.Face(c,d,fold,teal);
                m.Face(d,a,fold,scarlet);
                m.Rod(a,b,.21f,gold);
                m.Rod(b,c,.2f,ink);
                m.Rod(c,d,.18f,ink);
            }
            m.Rod(P(-21.35f,6.7f),P(-21.35f,9.04f),.16f,ink);
            m.Rod(P(-21.35f,8.74f),P(-21.35f,9.24f),.31f,gold);
        }

        static void Gondola(Model m)
        {
            // Curved wooden clinker-plank hull, a sky-blue cabin and a rail
            // around the deck. Both port and starboard sides carry brass lights.
            for(int sign=-1;sign<=1;sign+=2)
            {
                for(int x=-1;x<=1;x+=2)
                {
                    Vector3 top=P(11.24f*x,-4.45f,sign*3.36f);
                    Vector3 foot=P(5.32f*x,-12.2f,sign*2.03f);
                    m.Rod(top,foot,.17f,rope);
                    m.Rod(P(5*x,-6.74f,sign*3.4f),foot,.115f,ink);
                    m.Rod(foot,foot+Vector3.up*.8f,.24f,gold);
                }
                Vector3 Hull(float t,float h)
                {
                    float bow=t*t;
                    float beam=(1-.87f*bow)*(1.18f+.94f*h);
                    return P(t*(5.75f+1.74f*h),-16.1f+3.69f*h+bow*(1.66f-.80f*h),sign*beam);
                }
                for(int n=0;n<12;n++)
                {
                    float a=n/6f-1,b=(n+1)/6f-1;
                    for(int j=0;j<4;j++)
                    {
                        float low=j*.25f, high=low+.25f;
                        m.Quad(Hull(a,low),Hull(b,low),Hull(b,high),Hull(a,high),
                            j==0?ink:j==1?wood:j==2?cedar:scarlet);
                    }
                    m.Rod(Hull(a,1),Hull(b,1),.21f,gold);
                    if(sign>0)m.Quad(Hull(a,0),Hull(b,0),Vector3.Scale(Hull(b,0),P(1,1,-1)),Vector3.Scale(Hull(a,0),P(1,1,-1)),ink);
                }
                for(int j=-1;j<=1;j++)
                {
                    float x=2.6f*j;
                    m.Rod(P(x,-13.51f,sign*1.2f),P(x,-13.51f,sign*2.02f),.82f,gold,12);
                    m.Rod(P(x,-13.51f,sign*1.96f),P(x,-13.51f,sign*2.12f),.58f,ink,12);
                    m.Rod(P(x,-13.51f,sign*2.08f),P(x,-13.51f,sign*2.17f),.36f,aqua,10);
                }
            }
            m.Rod(P(-3.6f,-12.53f),P(3.6f,-12.53f),1.61f,teal,8);
            m.Rod(P(-4,-11.08f),P(4,-11.08f),.43f,linen,8);
            m.Rod(P(-9.55f,-13.35f),P(-4.6f,-13.35f),.56f,ink,10);
        }

        static void Propeller(Model m)
        {
            for(int j=0;j<3;j++)
            {
                var q=Quaternion.AngleAxis(j*120,Vector3.right);
                Vector3 V(float y,float z)=>q*P(.29f*z,y,z);
                m.Quad(V(.18f,-.21f),V(.29f,.28f),V(2.81f,1.13f),V(2.73f,-.14f),ink);
                m.Quad(V(2.73f,-.14f),V(2.81f,1.13f),V(3.54f,.91f),V(3.43f,.06f),gold);
            }
            m.Rod(P(-.67f,0),P(.36f,0),.7f,gold,12);
        }

        static void Pennant(Model m)
        {
            for(int j=0;j<12;j++)
            {
                float t=j/12f;
                Vector3 Cloth(float u,float v)=>P(-8.6f*u+(1-Abs(v))*Max(0,2.28f*(u*4-3)),
                    -1.62f+v*1.62f+.63f*Sin(u*6f)-.91f*u,.72f*Sin(u*9f));
                for(int k=-1;k<=1;k+=2)
                {
                    float b=t+1/12f;
                    m.Quad(Cloth(t,0),Cloth(b,0),Cloth(b,k),Cloth(t,k),j<2?gold:j==3?linen:scarlet);
                }
            }
        }

        void Dress(Model m,Transform island,Material solid,bool lighthouse)
        {
            if (!island) return;
            // Model-local anchors match the lantern gallery stanchions and
            // the two outside piles on the fishing pier in the art catalogue.
            for(int s=-1;s<=1;s+=2)
            {
                var pole=lighthouse?P(4.24f*s,7.32f,-2.41f):P(2.64f*s,6.53f,-4.98f);
                var start=lighthouse?P(1.628f*s,13.17f,-.94f):P(.55f,8.93f,1.77f);
                m.Rod(P(pole.x,lighthouse?.33f:1.74f,pole.z),pole+Vector3.up*.17f,.075f,wood);
                m.Rod(pole+Vector3.down*.17f,pole+Vector3.up*.09f,.096f,linen);
                m.Rod(pole+Vector3.up*.09f,pole+Vector3.up*.27f,.138f,gold);
                Garland(m,start,pole,lighthouse?.63f:.77f,7,s+2);
            }
            if(!lighthouse)Garland(m,P(-2.64f,6.53f,-4.98f),P(2.64f,6.53f,-4.98f),.72f,6,0);
            Mount(m,lighthouse?"Lantern bunting":"Market bunting",island,solid,true);
        }

        static void Garland(Model m,Vector3 from,Vector3 to,float dip,int count,int offset)
        {
            Vector3 Line(float t)=>Vector3.Lerp(from,to,t)+Vector3.down*(4*dip*t*(1-t));
            for(int j=0;j<count;j++)
            {
                var a=Line((float)j/count);
                var b=Line((float)(j+1)/count);
                m.Rod(a,b,.029f,rope,5);
                Vector3 flutter=P(.18f,-.91f,.26f+.13f*Sin(j*3.7f));
                var dir=(b-a).normalized;
                var tip=(a+b)*.5f+Vector3.ProjectOnPlane(flutter,dir).normalized*.98f;
                var tint=flags[(offset+j)%flags.Length];
                var fold=(a+b)*.5f+P(.055f,-.04f,-.072f);
                m.Face(Vector3.Lerp(a,b,.09f),fold,tip,tint);
                m.Face(fold,Vector3.Lerp(a,b,.91f),tip,tint);
            }
        }

        void OnDestroy()
        {
            foreach(var go in assemblies)if(go)Destroy(go);
            foreach(var m in meshes)if(m)Destroy(m);
        }

        // Generate vertex colours and normals once. No CPU mesh rewrites
        // during play, including on the moving rudder pennant.
        sealed class Model
        {
            readonly List<Vector3> points=new List<Vector3>(), normals=new List<Vector3>();
            readonly List<Color32> colors=new List<Color32>();
            readonly List<int> triangles=new List<int>();
            public void Vertex(Vector3 p,Vector3 n,Color32 color)
            {
                points.Add(p); normals.Add(n); colors.Add(color);
            }
            void Tri(int a,int b,int c)
            {
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
            }
            public void Join()
            {
                int n=points.Count-4;
                Tri(n,n+2,n+1);
                Tri(n+1,n+2,n+3);
            }
            public void Face(Vector3 a,Vector3 b,Vector3 c,Color32 color)
            {
                var n=Vector3.Cross(b-a,c-a).normalized;
                if(n.z>0)n=-n;
                int k=points.Count;
                Vertex(a,n,color);Vertex(b,n,color);Vertex(c,n,color);Tri(k,k+1,k+2);
            }
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 color)
            {
                Face(a,b,c,color);Face(a,c,d,color);
            }
            public void Rod(Vector3 a,Vector3 b,float radius,Color32 color,int sides=7)
            {
                int baseIndex=points.Count;
                var dir=(b-a).normalized;
                var u=Vector3.Cross(dir,Abs(dir.y)>.95f?Vector3.right:Vector3.up).normalized;
                var v=Vector3.Cross(dir,u);
                for(int j=0;j<=sides;j++)
                {
                    float arc=2*PI*j/sides;
                    var n=u*Cos(arc)+v*Sin(arc);
                    Vertex(a+n*radius,n,color);
                    Vertex(b+n*radius,n,color);
                    if(j>0)Join();
                }
                for(int end=0;end<2;end++)
                {
                    int k=points.Count;
                    int start=baseIndex+end;
                    for(int j=0;j<sides;j++)
                    {
                        Vertex(points[start+j*2],end==0?-dir:dir,color);
                        if(j<2)continue;
                        if(end==0)Tri(k,k+j,k+j-1);else Tri(k,k+j-1,k+j);
                    }
                }
            }
            public Mesh Finish(string label)
            {
                var mesh=new Mesh {name=label};
                mesh.SetVertices(points);mesh.SetColors(colors);mesh.SetNormals(normals);
                mesh.SetTriangles(triangles,0);mesh.UploadMeshData(true);
                points.Clear();colors.Clear();normals.Clear();triangles.Clear();
                return mesh;
            }
        }
    }
}
