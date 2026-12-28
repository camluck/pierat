using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Regatta
{
    /// <summary>One draw per view. All motion is relative to the match clock.</summary>
    public sealed class Seabreeze : MonoBehaviour
    {
        const int Flock=7;
        const float Tau=2*PI;
        static readonly int Clock=Shader.PropertyToID("_Drift");
        Material film;
        GameObject scenery;
        Mesh geometry;
        float start;
        Plumage gull;
        Vector3[] vertices, normals;
        readonly Quaternion[] joints=new Quaternion[5];
        readonly Vector3[] pivots=new Vector3[5];

        public void Initialize(Material solid,bool bath)
        {
            if (scenery) return;
            start=Time.time;
            if (bath)
            {
                Shader shader=Resources.Load<Shader>("Shaders/Suds");
                if (!shader || !shader.isSupported) return;
                film=new Material(shader) {name="Soap • interference",hideFlags=HideFlags.DontSave};
                geometry=BubbleGroups();
            }
            else
            {
                gull=new Plumage();
                int stride=gull.points.Count;
                vertices=new Vector3[stride*Flock]; normals=new Vector3[vertices.Length];
                var colors=new Color32[vertices.Length];
                var triangles=new int[gull.tris.Count*Flock];
                for (int i=0; i<Flock; i++)
                {
                    gull.paint.CopyTo(colors,i*stride);
                    for (int j=0; j<gull.tris.Count; j++)
                        triangles[i*gull.tris.Count+j]=gull.tris[j]+stride*i;
                }
                geometry=new Mesh {name="Gulls • seven in flight"};
                geometry.MarkDynamic();
                Fly(0);
                geometry.colors32=colors;
                geometry.triangles=triangles;
            }
            scenery=new GameObject(geometry.name,typeof(MeshFilter),typeof(MeshRenderer));
            scenery.transform.SetParent(transform,false);
            scenery.GetComponent<MeshFilter>().sharedMesh=geometry;
            var r=scenery.GetComponent<MeshRenderer>();
            r.sharedMaterial=bath?film:solid;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;
            r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            scenery.SetActive(isActiveAndEnabled);
        }

        // View-space quads are expanded independently for each player's lens.
        // Start positions sit a little inboard of the porcelain wall.
        static Mesh BubbleGroups()
        {
            const int count=12, size=5, n=count*size;
            var points=new Vector3[n*4];
            var corners=new Vector2[n*4];
            var drift=new List<Vector4>(n*4);
            var indices=new int[n*6];
            for (int i=0; i<n; i++)
            {
                int group=i/size, j=i%size, k=4*i, t=6*i;
                float a=(group+.5f)*Tau/count+.045f*Sin(group*3.19f);
                Vector3 axis=new Vector3(Sin(a),0,Cos(a));
                Vector3 tangent=new Vector3(axis.z,0,-axis.x);
                float side=(j%2==0?1:-1)*(1.3f+j*.77f);
                Vector3 centre=axis*(Course.radius-3.75f-.91f*Sin(i*4))+tangent*side;
                float radius=j==0?1.39f:j==1?.89f:.38f+.23f*Cos(3.8f*i);
                var info=new Vector4(radius,group*.618034f+j*.061f,.083f+.014f*Sin(group*1.38f),i*1.74f);
                for (int l=0; l<4; l++)
                {
                    points[k+l]=centre;
                    corners[k+l]=new Vector2(l<2?-1:1,(l==0 || l==3)?-1:1);
                    drift.Add(info);
                }
                indices[t]=k; indices[t+1]=k+1; indices[t+2]=k+2;
                indices[t+3]=k+2; indices[t+4]=k+3; indices[t+5]=k;
            }
            var mesh=new Mesh {name="Bath • rising suds",vertices=points,uv=corners,triangles=indices};
            mesh.SetUVs(1,drift);
            mesh.bounds=new Bounds(Vector3.up*14,new Vector3(Course.radius*2+12,36,Course.radius*2+12));
            mesh.UploadMeshData(true);
            return mesh;
        }

        // Two loose flights: a figure eight over the channels and a broader
        // orbit which banks in from the other direction. Stagger the turns
        // instead of parenting the trailing birds to the leader.
        static Vector3 Flight(int bird,float t)
        {
            bool outer=bird>=4;
            int member=outer?bird-4:bird, rank=(member+1)/2;
            float side=member==0?0:(member%2==0?1:-1);
            float u=outer?-.139f*t+1.96f:.118f*t+.44f;
            u-=rank*(outer?-.096f:.084f)+side*.022f;
            float x=outer?107*Cos(u):79*Sin(u);
            float z=outer?118*Sin(u):68*Sin(2*u);
            float vx=outer?107*Sin(u):79*Cos(u);
            float vz=outer?-118*Cos(u):136*Cos(2*u);
            var p=new Vector3(x,0,z)+new Vector3(vz,0,-vx).normalized*(side*rank*5.9f);
            p.y=(outer?20.4f:15.9f)+1.75f*Sin(3*u)+1.16f*Sin(.76f*t+bird*2.4f);
            // Give the lighthouse lantern and its pennant a wide berth.
            float d=(Course.rocks[0].p-p).sqrMagnitude-p.y*p.y;
            p.y+=14f*SmoothStep(1,0,InverseLerp(160,1550,d));
            return p;
        }

        void Fly(float t)
        {
            for (int i=0; i<Flock; i++)
            {
                Vector3 centre=Flight(i,t), a=centre-Flight(i,t-.4f), b=Flight(i,t+.4f)-centre;
                float turn=Vector3.SignedAngle(Course.Flat(a),Course.Flat(b),Vector3.up);
                float bank=Clamp(-turn*4.4f,-38,38);
                float stroke=t*(10.4f+.18f*i)+i*2.23f;
                float effort=SmoothStep(0,1,InverseLerp(.07f,.71f,Sin(1.41f*t+i*1.8f)));
                float lift=6+34*effort*Sin(stroke);
                float fold=-11+effort*(18*Sin(stroke-.91f)-8);
                float scale=.96f+.13f*Cos(i*4.21f);
                centre.y-=.074f*effort*Sin(stroke);
                joints[0]=Quaternion.LookRotation(a+b)*Quaternion.AngleAxis(bank,Vector3.forward);
                pivots[0]=centre;
                for (int s=-1; s<=1; s+=2)
                {
                    int j=s<0?1:3;
                    var root=new Vector3(.20f*s,.12f,0)*scale;
                    var wrist=new Vector3(1.43f*s,.26f,0)*scale;
                    joints[j]=joints[0]*Quaternion.AngleAxis(lift*s,Vector3.forward);
                    joints[j+1]=joints[j]*Quaternion.AngleAxis(fold*s,Vector3.forward);
                    pivots[j]=centre+joints[0]*root-joints[j]*root;
                    pivots[j+1]=pivots[j]+joints[j]*wrist-joints[j+1]*wrist;
                }
                int from=i*gull.points.Count;
                for (int k=0;k<gull.points.Count;k++)
                {
                    int j=gull.bone[k];
                    vertices[from+k]=pivots[j]+joints[j]*(gull.points[k]*scale);
                    normals[from+k]=joints[j]*gull.normals[k];
                }
            }
            geometry.vertices=vertices;
            geometry.normals=normals;
            geometry.RecalculateBounds();
        }

        // The bind pose faces +Z. Each wing has a rounded leading edge and
        // swept, tapering primaries. The outer wing trails the shoulder stroke.
        sealed class Plumage
        {
            const int Snow=0xFFFEF3, Slate=0x213459, Silver=0xB6CDE5;
            public readonly List<Vector3> points=new List<Vector3>(), normals=new List<Vector3>();
            public readonly List<Color32> paint=new List<Color32>();
            public readonly List<int> tris=new List<int>(), bone=new List<int>();

            void Vertex(Vector3 p,Vector3 n,int color,int joint)
            {
                points.Add(p); normals.Add(n); bone.Add(joint);
                paint.Add(new Color32((byte)(color>>16),(byte)(color>>8),(byte)color,255));
            }

            void Join(int n,bool reverse=false)
            {
                int k=points.Count-2*n;
                for (int i=0;i<n;i++)
                {
                    int a=k+i,b=k+(i+1)%n;
                    if (reverse) { int c=a; a=b; b=c; }
                    tris.Add(a); tris.Add(a+n); tris.Add(b);
                    tris.Add(b); tris.Add(a+n); tris.Add(b+n);
                }
            }

            void Plume(float x,float y,float z,float rx,float ry,float rz,int tone,float yaw=0,int n=8)
            {
                Quaternion q=Quaternion.Euler(0,yaw,0);
                for (int i=0;i<=4;i++)
                {
                    float u=PI*(i-2)*.25f;
                    float r=Max(.025f,Cos(u));
                    for (int j=0;j<n;j++)
                    {
                        float a=j*Tau/n, px=Sin(u), py=r*Sin(a), pz=r*Cos(a);
                        var p=new Vector3(rx*px,ry*py,rz*pz);
                        var v=new Vector3(px/rx,py/ry,pz/rz).normalized;
                        Vertex(new Vector3(x,y,z)+q*p,q*v,tone,0);
                    }
                    if (i>0) Join(n);
                }
            }

            public Plumage()
            {
                Plume(0,0,-.05f,.39f,.36f,1.12f,Snow,0,12);
                Plume(0,.22f,.67f,.39f,.39f,.5f,Snow,0,10);
                Plume(0,.16f,1.18f,.168f,.13f,.43f,0xFFBB16);
                Plume(0,.115f,1.48f,.128f,.095f,.15f,0xF27721,0,6);
                for (int s=-1;s<=1;s+=2)
                {
                    Plume(.335f*s,.292f,.85f,.071f,.084f,.076f,0x132040,0,6);
                    Plume(.178f*s,.08f,-1.14f,.26f,.071f,.63f,Snow,-s*16);
                    int joint=s<0?1:3;
                    void Wing(float x,float y,float z,float half,float depth,int tone)
                    {
                        for (int j=0;j<8;j++)
                        {
                            float a=Tau*j/8;
                            var p=new Vector3(s*x,y+depth*Sin(a),z+half*Cos(a));
                            var v=new Vector3(.07f*s,Sin(a),Cos(a)*depth/half).normalized;
                            Vertex(p,v,tone,x<=1.43f?joint:joint+1);
                        }
                        if (x>.17f) Join(8,s<0);
                    }
                    Wing(.16f,.10f,.01f,.59f,.16f,Snow);
                    Wing(.79f,.19f,-.04f,.63f,.14f,Silver);
                    Wing(1.43f,.26f,.03f,.57f,.12f,Silver);
                    Wing(1.79f,.29f,-.09f,.52f,.10f,Snow);
                    Wing(1.86f,.29f,-.13f,.51f,.096f,Slate);
                    Wing(2.32f,.25f,-.44f,.38f,.08f,Slate);
                    Wing(2.63f,.23f,-.70f,.23f,.054f,Slate);
                    Wing(2.69f,.23f,-.75f,.193f,.047f,Snow);
                    Wing(2.98f,.24f,-1.03f,.018f,.009f,Snow);
                }
            }
        }

        void LateUpdate()
        {
            if (!scenery || Time.deltaTime<=0) return;
            float t=Time.time-start;
            if (film) film.SetFloat(Clock,t);
            else if (gull!=null) Fly(t);
        }

        void OnEnable(){ if (scenery) scenery.SetActive(true); }
        void OnDisable(){ if (scenery) scenery.SetActive(false); }
        void OnDestroy()
        {
            if (scenery) Destroy(scenery);
            if (film) Destroy(film);
            if (geometry) Destroy(geometry);
        }
    }
}
