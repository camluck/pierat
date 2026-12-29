using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
using static UnityEngine.Mathf;
using static Regatta.Course;
namespace Regatta
{
    // A common deck mesh and two coats of ring paint shared by every port.
    internal sealed partial class PortArt
    {
        static Color32 Paint(int c)=>new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
        static readonly Color32 Navy=Paint(0x102344),Ocean=Paint(0x14547B),Aqua=Paint(0x23FFE2),
            Milk=Paint(0xFFFEDE),Yellow=Paint(0xFFDF26),Orange=Paint(0xFF701B),Red=Paint(0xFB4037);
        readonly Transform[] rings=new Transform[4],suns=new Transform[4];
        readonly MeshFilter[] signs=new MeshFilter[4];
        readonly Mesh standard,rich,spent;
        readonly List<Vector3> verts=new List<Vector3>(), normals=new List<Vector3>();
        readonly List<Color32> inks=new List<Color32>();
        readonly List<int> triangles=new List<int>();
        readonly Course course;
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 col,Vector3 normal){
            int i=verts.Count;
            verts.Add(a);verts.Add(b);verts.Add(c);verts.Add(d);
            for(int k=0;k<4;k++){inks.Add(col);normals.Add(normal);}
            triangles.Add(i);triangles.Add(i+1);triangles.Add(i+2);
            triangles.Add(i+2);triangles.Add(i+3);triangles.Add(i);
        }
        Mesh Finish(string name){
            var mesh=new Mesh{name=name};
            mesh.SetVertices(verts);mesh.SetNormals(normals);mesh.SetColors(inks);
            mesh.SetTriangles(triangles,0);mesh.UploadMeshData(true);
            course.Own(mesh);
            verts.Clear();normals.Clear();inks.Clear();triangles.Clear();
            return mesh;
        }
        MeshFilter Put(Mesh mesh,Vector3 p,Quaternion q,bool cast=false){
            var go=new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
            var filter=go.GetComponent<MeshFilter>();filter.sharedMesh=mesh;
            go.transform.SetParent(course.root,false);
            go.transform.SetPositionAndRotation(p,q);
            var renderer=go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=course.look.Solid;
            renderer.shadowCastingMode=cast?ShadowCastingMode.On:ShadowCastingMode.Off;
            renderer.receiveShadows=cast;
            renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return filter;
        }
        Mesh Board(){
            Vector3 scale=SeaLanes.RampScale;
            float slope=2.165f/8.42f;
            Vector3 P(float x,float z,float lift=0)=>Vector3.Scale(V(x,z,-.365f+slope*(z+4.92f)+lift),scale);
            var up=new Vector3(0,1,-slope*scale.y/scale.z).normalized;
            void Stripe(float l,float r,float a,float b,Color32 ink,float y=.006f){
                Quad(P(l,a,y),P(l,b,y),P(r,b,y),P(r,a,y),ink,up);
            }
            // Laminate sits exactly on the solver wedge. Its reflective edge
            // and broad arrows distinguish the takeoff side from the back.
            for(int j=0;j<12;j++)Stripe(-5.49f,5.49f,-4.92f+j*.702f,-4.92f+(j+1)*.702f,j%2==0?Navy:Ocean,0);
            Stripe(-4.45f,4.45f,-4.95f,3.5f,Navy);
            Stripe(-5.49f,5.49f,3.07f,3.5f,Yellow,.018f);
            for(int s=-1;s<=1;s+=2){
                var outwards=Vector3.right*s;
                Stripe(4.66f*s,5.45f*s,-4.9f,3.49f,Orange);
                Stripe(4.18f*s,4.32f*s,-4.92f,3.04f,Milk,.018f);
                for(int j=0;j<6;j++)Stripe(4.68f*s,5.46f*s,-4.36f+j*1.25f,-3.72f+j*1.25f,Yellow,.015f);
                float edge=5.49f*s;
                Quad(P(edge,-4.92f),P(edge,3.5f),V(edge*scale.x,3.5f*scale.z,-1.3f),V(edge*scale.x,-4.92f*scale.z,-1.3f),Ocean,outwards);
                Quad(P(edge,-4.92f),P(edge,3.5f),P(edge,3.5f,-.35f),P(edge,-4.92f,-.35f),Orange,outwards);
                for(int j=0;j<3;j++){
                    float a=2.78f-j*1.91f;
                    Quad(P(0,a,.023f),P(s*3.66f,a-1.28f,.023f),P(s*3.66f,a-2.26f,.023f),P(0,a-.98f,.023f),j==0?Milk:j==1?Yellow:Orange,up);
                }
                for(int j=0;j<3;j++){
                    float a=-5.1f-j*3.05f;
                    Quad(V(0,a,.18f),V(s*3,a-1.21f,.18f),V(s*3,a-1.89f,.18f),V(0,a-.68f,.18f),j==0?Yellow:Aqua,Vector3.up);
                }
            }
            for(int i=0;i<16;i++){
                float x=-5.49f+i*.68625f;
                Quad(P(x,3.5f),P(x+.68625f,3.5f),P(x+.68625f,3.5f,-2.6f),P(x,3.5f,-2.6f),i%2==0?Navy:Red,Vector3.forward);
            }
            return Finish("Springboard • chevron");
        }

        public PortArt(Course c){
            course=c;
            var board=Board();
            foreach(var r in SeaLanes.Ramps)Put(board,r.p,Yaw(r.yaw),true);
            standard=Hoop(Aqua,Ocean,Milk,false);rich=Hoop(Yellow,Orange,Milk,false);
            spent=Hoop(Ocean,Navy,Ocean,true);
            for(int k=0;k<16;k++){
                float a=k*PI/8;
                var outwards=new Vector3(Cos(a),Sin(a),0);
                var cross=new Vector3(-Sin(a),Cos(a),0);
                var p=outwards*9;
                Quad(p-cross*.14f,p+cross*.14f,p+outwards*(k%2==0?1.24f:.69f)+cross*.07f,p+outwards*(k%2==0?1.24f:.69f)-cross*.07f,Yellow,Vector3.up);
            }
            Mesh sun=Finish("Gold passage • sunburst");
            for(int i=0;i<4;i++){
                var centre=SeaLanes.Cuts[i];
                var yaw=Quaternion.LookRotation(SeaLanes.Along(centre));
                signs[i]=Put(standard,centre,yaw);
                rings[i]=signs[i].transform;
                suns[i]=Put(sun,centre,yaw).transform;
            }
        }
        Mesh Hoop(Color32 enamel,Color32 trim,Color32 lens,bool dim){
            for(int j=0;j<80;j++){
                Vector3 A(float x){
                    float phase=PI*x/80;
                    return new Vector3(Cos(phase),Sin(phase),0);
                }
                var a=A(j);var b=A(j+1);
                Vector3 F(Vector3 ray,float r,float z)=>ray*r+Vector3.forward*z;
                for(int s=-1;s<=1;s+=2){
                    void Band(float r,float z,float r2,float z2,Color32 ink){
                        Quad(F(a,r,z*s),F(b,r,z*s),F(b,r2,z2*s),F(a,r2,z2*s),ink,Vector3.up);
                    }
                    Band(8.74f,0,8.61f,.23f,Navy);
                    Band(8.61f,.23f,8.47f,.30f,j%8<2?Navy:trim);
                    Band(8.47f,.30f,8.13f,.30f,j%8==0?trim:enamel);
                    Band(8.13f,.30f,8.03f,.22f,lens);
                    Band(8.03f,.22f,7.94f,0,trim);
                }
            }
            if(!dim)for(int i=-1;i<=1;i+=2){
                for(int j=0;j<4;j++){
                    float z=i*(6+j*2.8f);
                    for(int s=-1;s<=1;s+=2){
                        var u=Vector3.up;
                        Quad(V(s*6,z,.155f),V(s*7,z+i,.155f),V(s*7,z+i*2,.155f),V(s*6,z+i,.155f),enamel,u);
                    }
                }
            }
            return Finish("Passage • illuminated rim");
        }
        public void Paint(RaceDirector g){
            for(int i=0;i<4;i++){
                bool on=g.rule==0&&g.FeaturedCut==i;
                bool cooling=g.humans==1&&!g.CutReady(g.Viewer,i);
                var mesh=g.rule==2&&g.portOwner[i]>=0?teamRings[g.portOwner[i]]:cooling?spent:on?rich:standard;
                if(signs[i].sharedMesh!=mesh)signs[i].sharedMesh=mesh;
                var flare=suns[i];
                bool glow=on&&!cooling;
                if(flare.gameObject.activeSelf!=glow)flare.gameObject.SetActive(glow);
                if(glow)flare.localRotation=rings[i].localRotation*Quaternion.AngleAxis(g.time*33,Vector3.forward);
            }
        }
    }
}
