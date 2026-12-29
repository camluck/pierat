using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
using static UnityEngine.Mathf;
using static Regatta.Course;

namespace Regatta
{
    // Each view sees one shared mesh of playable islands and at most four
    // districts of skyline. Layout generation never consumes gameplay RNG.
    internal sealed class BroadsideWorld
    {
        readonly List<Vector3> vertices=new List<Vector3>(16000);
        readonly List<Vector3> normals=new List<Vector3>(16000);
        readonly List<int> indices=new List<int>(24000);
        readonly List<Color32> colors=new List<Color32>(16000);
        static readonly Vector3 up=Vector3.up;
        readonly Course course;
        readonly bool city;
        const int Laser=0x53FFF9, Pink=0xFF49C8, Gold=0xFFE387,
                  Obsidian=0x422E4B, Lava=0xFF4824, Saffron=0xFFAE32;
        BroadsideWorld(Course c){course=c;city=Theme==2;}

        internal static void Build(Course c,PhysicsMaterial bank){
            var painter=new BroadsideWorld(c);
            int n=0;
            foreach(var rock in rocks)if(rock.art!="passage")
                painter.Island(rock.p,rock.r,n++,bank);
            painter.Bake(painter.city?"Neon Narrows • the stacks":"Cinder Cove • vents",true);
            for(int j=0;j<4;j++){
                painter.Horizon(j);
                painter.Bake(painter.city?"Harbour lights":"Caldera",false);
            }
        }

        void Bake(string name,bool cast){
            var mesh=new Mesh{name=name};
            mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);mesh.UploadMeshData(true);
            course.Own(mesh);
            var g=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            g.transform.SetParent(course.root,false);
            g.GetComponent<MeshFilter>().sharedMesh=mesh;
            var mr=g.GetComponent<MeshRenderer>();
            mr.sharedMaterial=course.look.Solid;
            mr.shadowCastingMode=cast?ShadowCastingMode.On:ShadowCastingMode.Off;
            mr.receiveShadows=cast;
            mr.lightProbeUsage=LightProbeUsage.Off;
            mr.reflectionProbeUsage=ReflectionProbeUsage.Off;
            vertices.Clear();normals.Clear();indices.Clear();colors.Clear();
        }

        // Alpha 128 marks luminous enamel for the opaque Hull pass.
        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int rgb,bool light=false){
            int i=vertices.Count;
            var normal=Vector3.Cross(b-a,c-a).normalized;
            Color32 ink=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,(byte)(light?128:255));
            vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
            for(int k=0;k<4;k++){normals.Add(normal);colors.Add(ink);}
            indices.Add(i);indices.Add(i+1);indices.Add(i+2);
            if(c!=d){indices.Add(i+2);indices.Add(i+3);indices.Add(i);}
        }
        void Ring(Vector3 p,float y0,float y1,float r0,float r1,int ink,int n=8,
                  bool light=false,bool cap=false,float angle=0){
            for(int k=0;k<n;k++){
                var u=Dir(angle+k*360f/n);var v=Dir(angle+(k+1)*360f/n);
                var a=p+up*y0;var b=p+up*y1;
                Face(a+u*r0,a+v*r0,b+v*r1,b+u*r1,ink,light);
                if(cap)Face(b,b+u*r1,b+v*r1,b+v*r1,ink,light);
            }
        }
        void Island(Vector3 p,float r,int id,PhysicsMaterial bank){
            float h=city?(id%2==0?23:16):11;
            int neon=id<2?Pink:Laser;
            int shell=city?0x313470:Obsidian;
            // One convex hull follows the waterline and stepped foundation.
            const int N=16;
            var points=new List<Vector3>();
            var faces=new List<int>();
            void Tier(float y,float radius,int color,bool light=false){
                int first=points.Count;
                for(int k=0;k<N;k++){
                    int a=first+k,b=first+(k+1)%N;
                    points.Add(p+up*y+Dir(k*360f/N)*radius);
                    if(first!=0){
                        faces.Add(a-N);faces.Add(b-N);faces.Add(b);
                        faces.Add(b);faces.Add(a);faces.Add(a-N);
                    }
                }
                if(first>0){
                    var last=points[first-1];
                    Ring(p,last.y,y,Dist(last,p),radius,color,N,light,y==h);
                }
            }
            Tier(-4,r,shell);Tier(1.25f,r,shell);
            Tier(1.7f,r,city?neon:Lava,true);
            Tier(3.2f,r-.4f,city?0x233963:0x984445);
            Tier(4.1f,r-1.3f,city?0x5D68AC:0xCC583B);
            Tier(4.4f,r-1.4f,city?Laser:Saffron,true);
            Tier(h,r-(city?2:4),shell);
            var colliderMesh=new Mesh{name="Island • contact"};
            colliderMesh.SetVertices(points);colliderMesh.SetTriangles(faces,0);
            course.Own(colliderMesh);
            var block=new GameObject("Island");
            block.layer=terrain;block.transform.SetParent(course.root,false);
            var col=block.AddComponent<MeshCollider>();
            col.convex=true;col.sharedMesh=colliderMesh;col.sharedMaterial=bank;

            if(city){
                // Curved wraparound advertising panels with twin-speed arrows.
                float radius=r-1.2f;
                for(int k=0;k<16;k++){
                    Vector3 a=Dir(k*22.5f)*radius,b=Dir((k+1)*22.5f)*radius;
                    Vector3 P(float u,float y)=>p+Vector3.LerpUnclamped(a,b,u)+up*y;
                    Face(P(.09f,6),P(.09f,8),P(.78f,10),P(.78f,8),neon,true);
                    Face(P(.09f,10),P(.09f,12),P(.78f,10),P(.78f,8),neon,true);
                }
                Ring(p,h-2,h-1,r-1.7f,r-1.7f,neon,N,true);
                Ring(p,h-.3f,h+.3f,r-1.55f,r-1.55f,Laser,N,true);
                Tower(p,h,r*.66f,12+id*2,neon,id);
            }else{
                // The staggered basalt organ pipes leave a glowing crater.
                Ring(p,h,h+.2f,r-4,r-4,Saffron,16,true,true);
                for(int k=0;k<9;k++){
                    var q=p+Dir(k*40)*(r-6);
                    float top=h+4+3*Sin(k*4.1f+id);
                    Ring(q,4,top,2.8f,2.42f,k%2==0?0x654056:0x513752,6);
                    Ring(q,top,top+.48f,2.42f,2.07f,0xD45335,6,false,true);
                }
                for(int k=0;k<12;k++){
                    var q=p+Dir(k*137)*(2.6f+1.6f*Sin(k));
                    float top=h+6+k*1.11f;
                    Ring(q,top,top+.89f,.56f,.08f,k%2==0?Gold:Lava,4,true);
                }
            }
        }
        void Tower(Vector3 p,float y,float r,float h,int hue,int id){
            int body=id%2==0?0x241D57:0x343879;
            int n=id%3==0?8:4;
            float a=id*19;
            float top=y+h;
            Ring(p,y,top,r,r,body,n,false,true,a);
            int rows=Clamp((int)(h/4),3,16);
            for(int k=1;k<rows;k++){
                float t=y+k*h/rows;
                if((k+id)%4==0)continue;
                Ring(p,t,t+h/rows*.24f,r+.06f,r+.06f,k%3==0?hue:0x508BD0,n,true,false,a);
            }
            Ring(p,top-1.1f,top,r+.09f,r+.09f,hue,n,true,false,a);
            Ring(p,top,top+h*.15f,r*.72f,r*.72f,body,n,false,true,a);
            if((id&1)==0){
                Ring(p,top+h*.15f,top+h*.43f,.49f,.23f,hue,4,true);
                Ring(p,top+h*.42f,top+h*.46f,1.1f,.1f,Gold,4,true);
            }
        }
        void Horizon(int sector){
            for(int k=0;k<48;k++){
                int id=48*sector+k;
                float a=id*360f/192;
                var v=Dir(a);
                var w=Dir(a+360f/192);
                // A gap in the northern skyline frames the low sun from
                // the launch grid. Never hide the bearing under a tower.
                float notch=SmoothStep(.22f,1f,InverseLerp(7,19,Abs(DeltaAngle(a,23))));
                // An unbroken bank sits just behind the collision bumper.
                void Rim(float low,float high,int ink,bool light=false){
                    var l=v*(radius+.6f);var r=w*(radius+.6f);
                    Face(l+up*low,l+up*high,r+up*high,r+up*low,ink,light);
                }
                Rim(-2,2.45f,city?0x272957:Obsidian);
                Rim(2.45f,2.85f,city?(id%8<4?Pink:Laser):Saffron,true);
                if(city){
                    if(id%2==0){
                        var tower=v*(240+23*Sin(id*2.76f));
                        float height=19+13*Sin(id*3.77f);
                        Tower(tower,-2,7.6f,Max(7,height*notch),id%4==0?Laser:Pink,id/2);
                    }
                    if(id%3==0){
                        var tower=v*(323+24*Sin(id*8.56f));
                        float height=45+25*Sin(id*.35f)+19*Sin(id*4.7f);
                        Tower(tower,-2,21,Max(9,height*notch),id%2==0?0x7684FF:0xF25FA1,id/3);
                    }
                }else{
                    float h=9.4f+4.3f*Sin(id*.5f)+3.6f*Cos(id*2.3f);
                    var foot=v*(218+3*Cos(id*.79f));
                    Ring(foot,-2,h,7,6,Obsidian,6);
                    Ring(foot,h,h+1,6,5,0xA34B4C,6,false,true);
                    if(id%8==0){
                        var peak=v*(331+36*Sin(id));
                        float top=Max(12,(52+23*Cos(id*.28f)+11*Sin(id*2.2f))*notch);
                        Ring(peak,-5,top,91,23,0x64344D,9);
                        Ring(peak,top,top+3,23,21,Lava,9,true,true);
                        for(int n=0;n<9;n+=2){
                            var l=Dir(n*40);var r=Dir((n+1)*40);
                            var middle=peak+(l+r)*39+up*(top*.25f);
                            Face(peak+l*23.1f+up*top,middle,peak+r*23.1f+up*top,
                                 peak+r*23.1f+up*top,0xFF6129,true);
                        }
                    }
                }
            }
        }
    }
}
