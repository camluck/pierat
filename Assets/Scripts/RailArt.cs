using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Regatta
{
    // Each lane is one continuous, capped extrusion in the local frame of the
    // same curve as the grind assist. No auxiliary collision shapes.
    public sealed class RailArt : MonoBehaviour
    {
        static readonly Color32
            midnight=Rgb(12,27,61), blue=Rgb(25,61,104), steel=Rgb(56,104,148),
            gold=Rgb(255,172,13), yellow=Rgb(255,224,44), mint=Rgb(70,255,190),
            sea=Rgb(0,181,157), ice=Rgb(201,255,248), chalk=Rgb(255,253,230);
        static Color32 Rgb(byte r,byte g,byte b)=>new Color32(r,g,b,255);
        static readonly Vector3 Up=Vector3.up;
        Transform[] lights;
        int[] lanes;
        readonly List<Mesh> meshes=new List<Mesh>(3);
        readonly List<GameObject> parts=new List<GameObject>(6);
        float clock;

        public void Initialize(Material solid)
        {
            if(meshes.Count!=0 || !solid)return;
            var model=new MeshBuilder();
            lanes=RailLines.Ids;
            lights=new Transform[lanes.Length*2];
            foreach(int side in lanes)
            {
                Spine(model,side);
                int spans=Course.Wide?(side<=4?7:4):10;
                for(int i=1;i<spans;i++)Pier(model,side,(float)i/spans);
                Entry(model,side,false);
                Entry(model,side,true);
                var track=model.Bake(Course.Wide?(side<=4?"Coast rail ":"Cutback rail ")+side:side<0?"East rail":"West rail");
                meshes.Add(track);
                Mount(track,solid,true);
            }
            // One shared moving highlight per approach. Its mirrored streaks
            // hug the shoulders, never intersecting the central riding line.
            for(int s=-1;s<=1;s+=2)
            {
                for(int j=0;j<2;j++)
                {
                    float z=j==0?.48f:-.75f;
                    var a=new Vector3(s*.584f,.195f,z-.43f);
                    var b=new Vector3(s*.584f,.195f,z+.43f);
                    model.Tube(a,b,j==0?.114f:.075f,j==0?ice:mint);
                }
            }
            var streak=model.Bake("Runner lights");
            meshes.Add(streak);
            for(int i=0;i<lights.Length;i++)lights[i]=Mount(streak,solid,false);
            Animate();
        }
        Transform Mount(Mesh mesh,Material solid,bool cast)
        {
            var g=new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
            parts.Add(g);
            g.transform.SetParent(transform,false);
            g.GetComponent<MeshFilter>().sharedMesh=mesh;
            var r=g.GetComponent<MeshRenderer>();
            r.sharedMaterial=solid;
            r.shadowCastingMode=cast?ShadowCastingMode.On:ShadowCastingMode.Off;
            r.receiveShadows=cast;
            r.lightProbeUsage=LightProbeUsage.Off;
            r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return g.transform;
        }
        void Update()
        {
            if(lights==null || !lights[0] || Time.deltaTime<=0)return;
            clock+=Time.deltaTime;
            Animate();
        }
        void Animate()
        {
            for(int i=0;i<lights.Length;i++)
            {
                int side=lanes[i/2];
                bool reverse=(i&1)!=0;
                float phase=Repeat(.18f+clock*.28f+.36f*(i/2),1f);
                float progress=.019f+.464f*phase;
                float t=reverse?1-progress:progress;
                var tr=lights[i];
                tr.localPosition=Course.Rail(t,side);
                tr.localRotation=Quaternion.LookRotation(Course.Tangent(t,side)*(reverse?-1:1),Up);
                tr.localScale=new Vector3(1,1,Max(.006f,SmoothStep(0,1,Min(phase,1-phase)*10)));
            }
        }

        // Local cross-section of the polished upper rail in metres. The top
        // runs just below the spring target and both faces carry a light strip.
        static readonly Vector2[] profile={
            new Vector2(-.31f,-.19f),new Vector2(-.54f,-.07f),new Vector2(-.59f,.10f),
            new Vector2(-.59f,.29f),new Vector2(-.54f,.43f),new Vector2(-.41f,.55f),
            new Vector2(-.24f,.61f),new Vector2(.24f,.61f),new Vector2(.41f,.55f),
            new Vector2(.54f,.43f),new Vector2(.59f,.29f),new Vector2(.59f,.10f),
            new Vector2(.54f,-.07f),new Vector2(.31f,-.19f)
        };
        static readonly Color32[] finish={blue,midnight,mint,sea,gold,mint,ice,mint,gold,sea,mint,midnight,blue,midnight};

        static void Spine(MeshBuilder m,int side)
        {
            int steps=Course.Wide?(side<=4?72:52):144;
            var current=new Vector3[profile.Length];
            var previous=new Vector3[profile.Length];
            Vector3 last=Vector3.zero, lastRight=Vector3.zero, lastUp=Up;
            for(int i=-1;i<=steps+1;i++)
            {
                float t=Clamp01(i/(float)steps);
                var forward=Course.Tangent(t,side);
                var right=Vector3.Cross(Up,forward).normalized;
                var up=Vector3.Cross(forward,right);
                var centre=Course.Rail(t,side);
                bool nose=i<0 || i>steps;
                if(nose)
                {
                    centre+=Course.Flat(forward).normalized*(i<0?-3.25f:3.25f);
                    centre.y=-.12f;
                }
                for(int k=0;k<profile.Length;k++)
                {
                    var p=profile[k];
                    current[k]=centre+right*(p.x*(nose?1.45f:1))+up*p.y;
                }
                if(i>=0)
                {
                    bool apron=i==0 || nose;
                    for(int k=0;k<profile.Length;k++)
                    {
                        int n=(k+1)%profile.Length;
                        Color32 color=finish[k];
                        if(apron && (k==4||k==8))color=yellow;
                        if(Course.Wide && side>4){
                            if(k==2||k==10||k==5||k==7)color=yellow;
                            if(k==3||k==9)color=gold;
                            if(k==6)color=chalk;
                        }
                        // Inset mint lenses share a raised shading normal so
                        // the approach remains bright on the shaded bank too.
                        if(k==2||k==10)
                            m.Quad(previous[k],current[k],current[n],previous[n],color,
                                (up*2.1f+right*(k==2?-1:1)).normalized);
                        else m.Quad(previous[k],current[k],current[n],previous[n],color);
                    }
                    // Twin lower tubes are independent of the top strip so
                    // the silhouette is legible even from beneath a jump.
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        var a=last+lastRight*(sign*.285f)-Up*.338f;
                        var b=centre+right*(sign*.285f)-Up*.338f;
                        m.JoinTube(a,b,lastRight,lastUp,right,up);
                    }
                }
                if(nose)for(int k=0;k<profile.Length;k++)
                    m.Tri(centre,current[k],current[(k+1)%profile.Length],gold);
                var swap=previous;previous=current;current=swap;
                last=centre; lastRight=right; lastUp=up;
            }
        }

        static void Pier(MeshBuilder m,int side,float t)
        {
            Vector3 rail=Course.Rail(t,side);
            Vector3 forward=Course.Flat(Course.Tangent(t,side)).normalized;
            Vector3 foot=Course.Flat(rail);
            void Ring(float top,float depth,float radius,Color32 tint)
            {
                var p=foot+Up*top;
                m.Tube(p-Up*depth,p,radius,tint,12);
            }
            float y=rail.y-.47f;
            Ring(.32f,.91f,.79f,midnight);
            Ring(.44f,.16f,.754f,gold);
            Ring(.61f,.18f,.62f,blue);
            Ring(y-.23f,y-.81f,.341f,blue);
            Ring(1.01f,.29f,.373f,yellow);
            Ring(y-.68f,.15f,.38f,gold);
            Ring(y-.37f,.33f,.435f,midnight);
            Ring(y-.22f,.165f,.52f,yellow);
            Ring(y,.24f,.60f,blue);
            for(int s=-1;s<=1;s+=2)
            {
                var top=rail+forward*(s*1.78f)-Up*.36f;
                m.Tube(rail-Up*1.8f,top,.164f,midnight);
                m.Tube(top-forward*.22f,top+forward*.22f,.228f,gold);
            }
        }

        static void Entry(MeshBuilder m,int side,bool reverse)
        {
            float t=reverse?1:0;
            var centre=Course.Flat(Course.Rail(t,side));
            var forward=Course.Flat(Course.Tangent(t,side)).normalized*(reverse?-1:1);
            var right=Vector3.Cross(Up,forward);
            Vector3 P(float x,float y,float z)=>centre+right*x+Up*y+forward*z;
            for(int s=-1;s<=1;s+=2)
            {
                // Diverging open gate. The negative space in its centre is
                // wider than the capture zone and remains clear for jumps.
                Vector3 Stem(float h)=>P(s*(2.84f+.185f*h),h,-1.26f+.25f*h);
                void Band(float a,float b,float r,Color32 tint)=>m.Tube(Stem(a),Stem(b),r,tint,10);
                Band(-.62f,.23f,.60f,midnight);
                Band(.23f,.36f,.57f,gold);
                Band(.36f,.69f,.45f,blue);
                Band(.69f,3.63f,.30f,midnight);
                Band(.87f,1.43f,.328f,yellow);
                Band(1.55f,1.73f,.324f,yellow);
                Band(3.43f,3.68f,.38f,gold);
                Band(3.68f,4.52f,.348f,Course.Wide&&side>4?yellow:mint);
                Band(4.52f,4.64f,.37f,midnight);
                m.Tube(Stem(1.98f)-forward*.295f,Stem(3.22f)-forward*.295f,.088f,ice);
                // Double arrows lie above the wave crests. An offset navy
                // backing keeps the shape visible against white spray.
                for(int j=0;j<2;j++)
                {
                    float z=-4.29f-j*1.96f;
                    void Chevron(float h,float width,float depth,Color32 color)
                    {
                        m.Quad(P(0,h,z+.06f),P(s*width,h,z-.93f),
                               P(s*width,h,z-.93f-depth),P(0,h,z+.06f-depth),color,Up);
                    }
                    Chevron(.12f,1.86f,.77f,midnight);
                    Chevron(.151f,1.68f,.55f,j==0?yellow:mint);
                }
                // Short parallel lane marks funnel toward the flared nose.
                m.Tube(P(s*2.29f,.17f,-7.51f),P(s*1.41f,.17f,-2.24f),.088f,chalk);
                m.Tube(P(s*1.41f,.17f,-2.24f),P(s*.86f,.17f,.87f),.11f,gold);
            }
        }

        void OnDestroy()
        {
            foreach(var part in parts)if(part)Destroy(part);
            foreach(var mesh in meshes)if(mesh)Destroy(mesh);
        }

        sealed class MeshBuilder
        {
            readonly List<Vector3> positions=new List<Vector3>(), normals=new List<Vector3>();
            readonly List<Color32> colors=new List<Color32>();
            readonly List<int> indices=new List<int>();
            void Vertex(Vector3 point,Vector3 n,Color32 color)
            {
                positions.Add(point);normals.Add(n);colors.Add(color);
            }
            void Face(int a,int b,int c){indices.Add(a);indices.Add(b);indices.Add(c);}
            public void Tri(Vector3 a,Vector3 b,Vector3 c,Color32 color)
            {
                int k=positions.Count;
                var n=Vector3.Cross(b-a,c-a).normalized;
                Vertex(a,n,color);Vertex(b,n,color);Vertex(c,n,color);
                Face(k,k+1,k+2);
            }
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 color,Vector3? normal=null)
            {
                int k=positions.Count;
                var n=normal??Vector3.Cross(b-a,d-a).normalized;
                Vertex(a,n,color);Vertex(b,n,color);Vertex(c,n,color);Vertex(d,n,color);
                Face(k,k+1,k+2);Face(k,k+2,k+3);
            }
            // Match both endpoint frames instead of terminating a straight
            // cylinder at every turn. Adjacent rims share identical positions.
            public void JoinTube(Vector3 a,Vector3 b,Vector3 ax,Vector3 ay,Vector3 bx,Vector3 by)
            {
                int first=positions.Count;
                for(int j=0;j<8;j++)
                {
                    float s=Sin(j*PI/4),c=Cos(j*PI/4);
                    Vector3 na=ax*c+ay*s,nb=bx*c+by*s;
                    Vertex(a+na*.213f,na,blue);
                    Vertex(b+nb*.213f,nb,blue);
                }
                Sides(first,8);
            }
            void Sides(int first,int sides)
            {
                for(int j=0;j<sides;j++)
                {
                    int k=first+2*j,n=first+2*((j+1)%sides);
                    Face(k,n,k+1);Face(k+1,n,n+1);
                }
            }
            public void Tube(Vector3 a,Vector3 b,float radius,Color32 tint,int sides=8)
            {
                int first=positions.Count;
                var axis=(b-a).normalized;
                var x=Vector3.Cross(axis,Abs(axis.y)>.98f?Vector3.right:Up).normalized;
                var y=Vector3.Cross(axis,x);
                for(int j=0;j<sides;j++)
                {
                    float angle=2*PI*j/sides;
                    var normal=x*Cos(angle)+y*Sin(angle);
                    Vertex(a+normal*radius,normal,tint);
                    Vertex(b+normal*radius,normal,tint);
                }
                Sides(first,sides);
                for(int end=0;end<2;end++)
                {
                    int k=positions.Count;
                    for(int j=0;j<sides;j++)
                    {
                        Vertex(positions[first+2*j+end],end==0?-axis:axis,tint);
                        if(j<2)continue;
                        if(end==0)Face(k,k+j,k+j-1);else Face(k,k+j-1,k+j);
                    }
                }
            }
            public Mesh Bake(string label)
            {
                var mesh=new Mesh{name=label};
                mesh.SetVertices(positions);mesh.SetNormals(normals);mesh.SetColors(colors);
                mesh.SetTriangles(indices,0);mesh.UploadMeshData(true);
                positions.Clear();normals.Clear();colors.Clear();indices.Clear();
                return mesh;
            }
        }
    }
}
