using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Regatta
{
    // Hardware for the PRM2 hydroplanes. The two pieces are rigid in their
    // own spaces. Only RegattaArt drives the pilot's existing Head joint.
    public static partial class Shipwright
    {
        static readonly Mesh[,] trim=new Mesh[8,3], insignia=new Mesh[8,2];
        static readonly Vector3 aft=Vector3.back, up=Vector3.up, right=Vector3.right;
        static readonly Color ink=Paint(0x171833), indigo=Paint(0x243260), teal=Paint(0x156482);
        static readonly Color brass=Paint(0xf49d2e), honey=Paint(0xffcf57), gold=Paint(0xffe684);
        static readonly Color shadow=Paint(0x6b3027), copper=Paint(0xbc551e), ivory=Paint(0xfff3d2);
        static readonly Color steel=Paint(0x6486a7), silver=Paint(0xbfe1e8);
        // Keep HDR values in the mesh's float COLOR stream. These little
        // lenses hold their color on the shaded side without extra lights.
        static readonly Color aqua=new Color(.18f,1.34f,1.5f), hot=new Color(1.4f,1.65f,1.69f);
        static Color Paint(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);

        // Shared by the dock and the simulation. All options live below the
        // visual rig. The physical shell, aim, inventory and springs stay put.
        public static GameObject Outfit(Transform parent,Material solid,int rat,int paint,int kit)
        {
            rat=Clamp(rat,0,7);paint=Clamp(paint,0,7);kit=Clamp(kit,0,2);
            var rig=RegattaArt.MakeBoat(parent,solid,rat,paint);
            Dress(rig,solid,rat,paint,kit,true);
            return rig;
        }

        public static void Dress(GameObject rig,Material solid,int id) =>
            Dress(rig,solid,id&7,id&7,0,false);

        static void Dress(GameObject rig,Material solid,int rat,int paint,int kit,bool custom)
        {
            if(!rig || !solid || rig.transform.Find("Shipyard")) return;
            if(!trim[paint,kit])
            {
                var shop=new Builder();
                shop.FitHull(RaceDirector.livery[paint],kit);
                trim[paint,kit]=shop.Finish("Hydroplane fittings "+paint+"/"+kit);
            }
            Install(rig.transform,trim[paint,kit],solid);
            Transform head=rig.transform.Find("Head");
            if(!head) return;
            int style=custom?1:0;
            if(!insignia[rat,style])
            {
                var shop=new Builder();
                shop.FitPilot(rat);
                if(custom)shop.Headgear(rat);
                insignia[rat,style]=shop.Finish("Pilot insignia "+rat);
            }
            Install(head,insignia[rat,style],solid);
        }

        static void Install(Transform parent,Mesh mesh,Material material)
        {
            var go=new GameObject("Shipyard");
            go.transform.SetParent(parent,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
        }

        sealed partial class Builder
        {
            readonly List<Vector3> pos=new List<Vector3>(), normals=new List<Vector3>();
            readonly List<Color> colors=new List<Color>();
            readonly List<int> triangles=new List<int>();
            const float tau=2*PI;
            static Vector3 Radial(float a) => new Vector3(Cos(a),Sin(a),0);
            public Mesh Finish(string name)
            {
                var m=new Mesh {name=name};
                m.SetVertices(pos);
                m.SetNormals(normals);
                m.SetColors(colors);
                m.SetTriangles(triangles,0,true);
                m.UploadMeshData(true);
                return m;
            }

            void Vertex(Vector3 p,Vector3 n,Color c)
            {
                pos.Add(p); normals.Add(n); colors.Add(c);
            }
            void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 hint,Color paint,Vector3? d=null)
            {
                Vector3 n=Vector3.Cross(b-a,c-a).normalized;
                bool flip=Vector3.Dot(n,hint)<0;
                if(flip)n=-n;
                int i=pos.Count;
                Vertex(a,n,paint); Vertex(b,n,paint); Vertex(c,n,paint);
                triangles.Add(i); triangles.Add(i+(flip?2:1)); triangles.Add(i+(flip?1:2));
                if(!d.HasValue)return;
                Vertex(d.Value,n,paint);
                triangles.Add(i); triangles.Add(i+(flip?3:2)); triangles.Add(i+(flip?2:3));
            }

            // A lathed step. Positive distances project aft towards the chase camera.
            void Rim(Vector3 o,float r0,float z0,float r1,float z1,Color color,int sides=24)
            {
                for(int i=0;i<sides;i++)
                {
                    var u=Radial(tau*i/sides);
                    var v=Radial(tau*(i+1)/sides);
                    var n=(u+v)*(.5f*(z1-z0))+aft*(r0-r1);
                    Vector3 a=o+u*r0+aft*z0,b=o+v*r0+aft*z0;
                    if(r1==0) Face(a,b,o+aft*z1,n,color);
                    else Face(a,b,o+v*r1+aft*z1,n,color,o+u*r1+aft*z1);
                }
            }
            void Bolt(Vector3 p,float r,Color light)
            {
                Rim(p,r,0,r*.74f,r*.55f,copper,6);
                Rim(p,r*.74f,r*.55f,0,r*.61f,light,6);
            }
            void Rod(Vector3 a,Vector3 b,float radius,Color finish,int steps=7,bool capped=false)
            {
                var axis=(b-a).normalized;
                var x=Vector3.Cross(axis,Abs(axis.y)<.8f?up:right).normalized;
                var y=Vector3.Cross(axis,x);
                Vector3 prev=x*radius;
                for(int i=1;i<=steps;i++)
                {
                    float theta=tau*i/steps;
                    var next=(x*Cos(theta)+y*Sin(theta))*radius;
                    Face(a+prev,b+prev,b+next,prev+next,finish,a+next);
                    if(capped)
                    {
                        Face(a,a+next,a+prev,-axis,finish);
                        Face(b,b+prev,b+next,axis,finish);
                    }
                    prev=next;
                }
            }

            public void FitHull(Color livery,int kit)
            {
                // The original hull is a flared 1:1.795 ellipse. The stripes
                // tuck below its existing brass nail heads and walnut rail.
                Belt(.222f,1.155f,.279f,1.181f,ink);
                Belt(.279f,1.181f,.332f,1.192f,ivory);
                Belt(.332f,1.192f,.355f,1.195f,copper);
                Belt(.625f,1.256f,.657f,1.257f,gold);
                for(int s=-1;s<=1;s+=2)
                {
                    Engine(s);
                    if(kit==1)Speedster(s,livery);
                    else if(kit==2)Corsair(s,livery);
                    else Fin(s,livery);
                    Cleat(s);
                    for(int j=0;j<2;j++)
                    {
                        float z=.33f+j*.215f;
                        // Pair of swept regatta flashes on the beam.
                        Vector3 Low(float x) => new Vector3(s*1.194f*Sqrt(1-Pow(x/2.14f,2)),.34f,x);
                        Vector3 High(float x) => new Vector3(s*1.248f*Sqrt(1-Pow(x/2.23f,2)),.546f,x);
                        Face(Low(z),High(z-.17f),High(z-.046f),right*s,j==0?indigo:ivory,Low(z+.126f));
                    }
                }
                Transom();
            }

            void Belt(float y0,float r0,float y1,float r1,Color paint)
            {
                Vector3 Edge(float angle,float r,float y) => new Vector3(r*Cos(angle),y,1.795f*r*Sin(angle));
                for(int i=0;i<72;i++)
                {
                    float a=tau*i/72,b=tau*(i+1)/72;
                    Face(Edge(a,r0,y0),Edge(b,r0,y0),Edge(b,r1,y1),Edge(a,1,0),paint,Edge(a,r1,y1));
                }
            }

            void Engine(int side)
            {
                // Same shaft centers as Juice. The trailing lip stops 3 cm
                // before the boost plume and the center is recessed inside it.
                var o=new Vector3(side*.502f,.447f,-2.133f);
                Rim(o,.314f,-.123f,.351f,-.071f,ink);
                Rim(o,.351f,-.071f,.351f,-.018f,brass);
                Rim(o,.351f,-.018f,.343f,.039f,indigo);
                Rim(o,.343f,.039f,.318f,.083f,steel);
                Rim(o,.318f,.083f,.298f,.106f,silver);
                Rim(o,.298f,.106f,.239f,.106f,honey);
                Rim(o,.239f,.106f,.213f,.079f,copper);
                Rim(o,.213f,.079f,.204f,.043f,ink);
                Rim(o,.204f,.043f,0,.043f,indigo);
                for(int i=0;i<8;i++)
                {
                    float angle=i*tau/8;
                    Bolt(o+Radial(angle)*.269f+aft*.106f,.022f,ivory);
                    // The two impellers have opposite pitch. Their bright
                    // leading edges read even when the craft is quite small.
                    Vector3 Blade(float offset,float radius,float depth) =>
                        o+Radial(angle+side*offset)*radius+aft*depth;
                    Face(Blade(0,.082f,.062f),Blade(.29f,.201f,.057f),Blade(.64f,.194f,.078f),
                        aft,teal,Blade(.53f,.09f,.086f));
                    Face(Blade(.64f,.194f,.078f),Blade(.69f,.193f,.076f),Blade(.62f,.089f,.085f),
                        aft,silver,Blade(.53f,.09f,.086f));
                }
                Rim(o,.12f,.053f,.105f,.088f,ink,16);
                Rim(o,.105f,.088f,.074f,.101f,aqua,16);
                Rim(o,.074f,.101f,0,.122f,hot,16);
            }

            void Transom()
            {
                // A cast octagonal stern plate with a raised ivory anchor.
                var p=new Vector3(0,.46f,-2.154f);
                Rim(p,.171f,-.084f,.174f,.099f,shadow,8);
                Rim(p,.174f,.099f,.154f,.122f,brass,8);
                Rim(p,.154f,.122f,.137f,.122f,gold,8);
                Rim(p,.137f,.122f,0,.122f,ink,8);
                var center=p+aft*.136f;
                Rod(center-up*.087f,center+up*.065f,.016f,ivory);
                Rod(center+up*.025f-right*.068f,center+up*.025f+right*.068f,.014f,ivory);
                Rim(center+up*.077f,.034f,0,.017f,.003f,ivory,10);
                for(int s=-1;s<=1;s+=2)
                {
                    Rod(center-up*.084f,center+right*(s*.077f)-up*.045f,.015f,ivory);
                    Face(center+right*(s*.096f)-up*.068f,center+right*(s*.085f)-up*.005f,
                        center+right*(s*.042f)-up*.034f,aft,ivory);
                }
            }

            void Fin(int s,Color paint)
            {
                // A tapered, swept fin with a broad transom face. Everything
                // above the deck stays aft of the two pastry tray sockets.
                Vector3 P(float h,float rear,float edge)
                {
                    float x=.787f+.315f*h+edge*(.117f-.046f*h)+(.044f*(1-rear));
                    return new Vector3(s*x,.408f+.571f*h,-1.265f-.62f*h-rear*(.691f-.463f*h));
                }
                void Section(float bottom,float top,Color enamel,Color rear)
                {
                    for(int side=-1;side<=1;side+=2)
                    {
                        Face(P(bottom,0,side),P(bottom,1,side),P(top,1,side),right*(s*side),enamel,P(top,0,side));
                    }
                    Face(P(bottom,1,-1),P(bottom,1,1),P(top,1,1),aft,rear,P(top,1,-1));
                    Face(P(bottom,0,-1),P(bottom,0,1),P(top,0,1),-aft,enamel,P(top,0,-1));
                }
                Section(0,.32f,shadow,ink);
                Section(.32f,.48f,brass,brass);
                Section(.48f,.64f,paint,indigo);
                Section(.64f,.735f,ivory,ivory);
                Section(.735f,.945f,paint,paint);
                Section(.945f,1,honey,brass);
                Face(P(1,0,-1),P(1,1,-1),P(1,1,1),up,gold,P(1,0,1));
                Face(P(0,0,-1),P(0,1,-1),P(0,1,1),-up,shadow,P(0,0,1));
                var lens=P(.825f,1,0);
                Rim(lens,.079f,-.042f,.079f,.008f,ink,12);
                Rim(lens,.079f,.008f,.059f,.026f,gold,12);
                Rim(lens,.059f,.026f,.038f,.045f,s<0?new Color(1.5f,.11f,.21f):new Color(.08f,1.45f,.89f),12);
                Rim(lens,.038f,.045f,0,.055f,s<0?new Color(1.55f,.64f,.41f):new Color(.48f,1.58f,1.14f),12);
                Bolt(P(.407f,1,0)+aft*.015f,.038f,silver);
            }

            void Cleat(int s)
            {
                // Low grab rail outside the cargo well, below the weapon arms.
                var a=new Vector3(1.031f*s,.785f,-.99f);
                var b=new Vector3(1.135f*s,.785f,-.42f);
                var axis=(b-a).normalized;
                Rod(a-up*.112f,a,.039f,copper);
                Rod(b-up*.112f,b,.039f,copper);
                Rod(a-axis*.079f,b+axis*.079f,.037f,ivory,8);
                Rod(a-axis*.092f,a+axis*.049f,.047f,honey,8,true);
                Rod(b-axis*.049f,b+axis*.092f,.047f,honey,8,true);
            }

            public void FitPilot(int id)
            {
                // Each exported pilot has a slightly different rest tilt.
                // Seat a small star pin against the back of the port ear.
                float depth=new float[]{.22f,.191f,.19f,.214f,.245f,.25f,.229f,.198f}[id];
                var pin=new Vector3(-.661f,.34f,-depth);
                Rim(pin,.126f,-.064f,.137f,.016f,shadow,16);
                Rim(pin,.137f,.016f,.121f,.035f,honey,16);
                Rim(pin,.121f,.035f,0,.035f,ink,16);
                for(int j=0;j<10;j++)
                {
                    Vector3 Tip(int n) => pin+aft*.042f+Radial(PI*.5f+tau*n/10)*(n%2==0?.111f:.054f);
                    Face(Tip(j),Tip(j+1),pin+aft*.073f,aft,j%2==0?ivory:brass);
                }
                // Short lock stitches, with both ends sunk into the headband.
                float twist=.038f*Sin(id);
                for(int s=-1;s<=1;s+=2)
                {
                    Vector3 Stitch(float t,float r) => new Vector3(r*Sin(t),.19f+twist,-r*Cos(t));
                    for(int j=0;j<4;j++)
                    {
                        float angle=s*(.325f+j*.152f);
                        float end=angle+.088f*s;
                        var a=Stitch(angle,.59f);
                        var b=Stitch(end,.59f);
                        Rod(a,b,.012f,ivory,5);
                        Rod(Stitch(angle,.562f),a,.012f,ivory,5);
                        Rod(b,Stitch(end,.562f),.012f,ivory,5);
                    }
                }
            }
        }
    }
}
