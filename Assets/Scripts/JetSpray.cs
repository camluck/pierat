using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Regatta
{
    // The water shader owns the surface. These are just the drops breaking
    // free above it, batched in world space for both split-screen views.
    public sealed class JetSpray : MonoBehaviour
    {
        const float Tau=2*PI;
        const int Spouts=4, Beads=7, Burst=24;
        static readonly Color32 Teal=new Color32(21,217,210,255);
        static readonly Color32 Aqua=new Color32(106,248,255,255);
        static readonly Color32 Pearl=new Color32(241,255,251,255);

        Vector4[] jets;
        GameObject spray;
        Mesh mesh;
        Vector3[] vertices,normals;
        Color32[] colors;
        int[] triangles;
        int count;
        float epoch;

        public void Initialize(Material solid, Material foam, Vector4[] jets)
        {
            if (mesh || jets==null || jets.Length==0) return;
            this.jets=jets;
            epoch=Time.time;
            int capacity=jets.Length*(Spouts*(Beads+1)+Burst);
            vertices=new Vector3[capacity*6];
            normals=new Vector3[vertices.Length];
            colors=new Color32[vertices.Length];
            triangles=new int[capacity*24];
            int k=0;
            for (int i=0;i<capacity;i++)
            {
                int at=i*6;
                for (int j=0;j<4;j++)
                {
                    int a=at+j, b=at+((j+1)&3);
                    triangles[k++]=at+4; triangles[k++]=a; triangles[k++]=b;
                    triangles[k++]=at+5; triangles[k++]=b; triangles[k++]=a;
                }
            }
            mesh=new Mesh {name="Breakers • fountain drops"};
            mesh.MarkDynamic();
            spray=new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
            spray.transform.SetParent(transform,false);
            spray.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=spray.GetComponent<MeshRenderer>();
            // The hull material lights the droplets from every angle and
            // avoids transparent sorting between opposite sides of a swirl.
            renderer.sharedMaterial=solid;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            Draw(0);
            spray.SetActive(isActiveAndEnabled);
        }

        void Vertex(Vector3 p,Vector3 n,float extent,Color32 color)
        {
            vertices[count]=p+n*extent;
            normals[count]=n;
            colors[count++]=color;
        }

        void Drop(Vector3 p, Vector3 velocity, float r, float stretch, Color32 color)
        {
            Vector3 axis=velocity.normalized;
            Vector3 side=Vector3.Cross(Vector3.up,axis).normalized;
            Vector3 high=Vector3.Cross(axis,side);
            Vertex(p,side,r,color);
            Vertex(p,high,r,Pearl);
            Vertex(p,-side,r,color);
            Vertex(p,-high,r,Teal);
            Vertex(p,axis,r*stretch,axis.y>0?Pearl:color);
            Vertex(p,-axis,r*stretch*1.36f,axis.y<0?Pearl:color);
        }

        void Draw(float time)
        {
            count=0;
            for (int i=0;i<jets.Length;i++)
            {
                Vector4 jet=jets[i];
                if (jet.z<=0) continue;
                Vector3 centre=new Vector3(jet.x,.14f,jet.y);
                float seed=i*2.39996f;
                for (int s=0;s<Spouts;s++)
                {
                    float phase=seed+s*Tau/Spouts;
                    float angle=phase+time*.57f;
                    Vector3 radial=new Vector3(Sin(angle),0,Cos(angle));
                    Vector3 tangent=new Vector3(radial.z,0,-radial.x);
                    float height=1.85f+.39f*Sin(phase*3+time*1.82f);
                    Vector3 start=centre+radial*(jet.z*.93f);
                    Vector3 reach=tangent*(jet.z*.61f)-radial*(jet.z*.21f);
                    // Each bead travels a complete parabola around the rim.
                    // Leave the middle entirely open for a clear approach.
                    float offset=Repeat(time*8.35f+phase*1.68f,1);
                    for (int j=0;j<Beads;j++)
                    {
                        float u=(j+offset)/Beads;
                        float lift=4*u*(1-u);
                        Vector3 p=start+reach*u+Vector3.up*(height*lift);
                        Vector3 v=reach+Vector3.up*(4*height*(1-2*u));
                        float radius=(.084f+.062f*lift)*(1-.27f*u);
                        Drop(p,v,radius,1.17f+Abs(1-2*u)*.89f,j%3==0?Aqua:Pearl);
                    }
                    Drop(start+Vector3.up*.025f,tangent,.167f,1.73f,Aqua);
                }

                // Activation is the authoritative countdown from one to zero.
                // Stagger the ejecta, letting each splash land before it clears.
                if (jet.w<=0) continue;
                for (int j=0;j<Burst;j++)
                {
                    float u=(1-jet.w-.046f*(j%4))/(.83f-.047f*(j%3));
                    if (u<=0 || u>=1) continue;
                    float a=seed+j*(Tau/Burst);
                    Vector3 outward=new Vector3(Sin(a),0,Cos(a));
                    Vector3 across=new Vector3(outward.z,0,-outward.x);
                    Vector3 push=outward*(3.1f+1.24f*Cos(2.7f*j))+across*1.81f;
                    float h=4.34f+1.27f*Sin(j*2.44f);
                    Vector3 p=centre+outward*(jet.z*.92f)+push*u+Vector3.up*(4*h*u*(1-u));
                    Vector3 v=push+Vector3.up*(4*h*(1-2*u));
                    float radius=(.164f+.044f*Cos(j*3.1f))*(1-u*u);
                    Drop(p,v,radius,1.37f+Abs(1-2*u),j%2==0?Pearl:Aqua);
                }
            }
            mesh.Clear();
            if (count==0) return;
            mesh.SetVertices(vertices,0,count);
            mesh.SetNormals(normals,0,count);
            mesh.SetColors(colors,0,count);
            mesh.SetTriangles(triangles,0,count*4,0,false);
            float width=2*Course.radius+32;
            mesh.bounds=new Bounds(Vector3.up*3,new Vector3(width,16,width));
        }

        void LateUpdate(){ if (mesh && Time.deltaTime>0) Draw(Time.time-epoch); }
        void OnEnable(){ if (spray) spray.SetActive(true); }
        void OnDisable(){ if (spray) spray.SetActive(false); }
        void OnDestroy()
        {
            if (spray) Destroy(spray);
            if (mesh) Destroy(mesh);
        }
    }
}
