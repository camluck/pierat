using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Regatta.Course;

namespace Regatta
{
    // The same world-space effects serve both split-screen cameras. The water
    // shader supplies the glow. Only the low rim and foam break the surface.
    internal sealed class PieRunArt
    {
        static Color32 Ink(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,128);
        static readonly Color32 Gold=Ink(0xffcf21),Orange=Ink(0xff7816),Milk=Ink(0xfff9ce),
            Aqua=Ink(0x59eae8),White=Ink(0xeeffff),Cherry=Ink(0xf42b50),Pink=Ink(0xff8996),Berry=Ink(0x992039);
        static readonly Vector3 Up=Vector3.up;
        readonly List<Vector3> points=new List<Vector3>(2048), normals=new List<Vector3>(2048);
        readonly List<Color32> colors=new List<Color32>(2048);
        readonly List<int> indices=new List<int>(3072);
        readonly Transform rim,spray,mouth;
        readonly Mesh surf;
        readonly Transform[] servings;
        readonly int[] score;
        readonly Vector3[] from;
        readonly float[] servedAt;
        public bool JustFed(int pilot,float now)=>now-servedAt[pilot]<.65f;
        Vector3 lastApproach=Vector3.forward;
        float lastBite=-1;
        float previousBite;

        public PieRunArt(RaceDirector g){
            var c=g.course;
            mouth=c.fish.Find("Mouth");
            rim=Make(c,"Pie Run • gilded rim",out var ring);
            // Ten gold segments with a narrow open seam. The visible outside
            // edge is the pickup radius, even as the inner arrows breathe.
            for(int i=0;i<100;i++){
                if(i%10==9)continue;
                var a=Dir(i*3.6f);
                var b=Dir((i+1)*3.6f);
                void Band(float r,float h,float end,float rise,Color32 ink) =>
                    Quad(a*r+Up*h,b*r+Up*h,b*end+Up*rise,a*end+Up*rise,ink);
                Band(range,0,range,.23f,Orange);
                Band(range,.23f,range-.12f,.29f,Milk);
                Band(range-.12f,.29f,range-.53f,.22f,i%10==0?Orange:Gold);
                Band(range-.53f,.22f,range-.62f,.02f,Orange);
            }
            Commit(ring);
            ring.UploadMeshData(true);
            spray=Make(c,"Pie Run • bow wave",out var foam);
            surf=foam;surf.MarkDynamic();
            int n=g.boats.Length;
            servings=new Transform[n];score=new int[n];from=new Vector3[n];servedAt=new float[n];
            // Reuse one pie per pilot, including simultaneous deliveries.
            for(int i=0;i<n;i++){
                var pie=c.Art("pie",Vector3.zero);
                pie.SetActive(false);
                servings[i]=pie.transform;
                servedAt[i]=-1;
            }
            Paint(g);
        }

        static Transform Make(Course c,string name,out Mesh mesh){
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(c.root,false);
            mesh=new Mesh{name=name};
            c.Own(mesh);
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var mr=go.GetComponent<MeshRenderer>();
            mr.sharedMaterial=c.look.Solid;
            mr.receiveShadows=false;
            mr.shadowCastingMode=ShadowCastingMode.Off;
            mr.lightProbeUsage=LightProbeUsage.Off;
            mr.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return go.transform;
        }
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 color){
            int n=points.Count;
            points.Add(a);points.Add(b);points.Add(c);points.Add(d);
            for(int i=0;i<4;i++){colors.Add(color);normals.Add(Up);}
            indices.Add(n);indices.Add(n+1);indices.Add(n+2);
            indices.Add(n);indices.Add(n+2);indices.Add(n+3);
        }
        void Commit(Mesh mesh){
            mesh.Clear();
            mesh.SetVertices(points);mesh.SetNormals(normals);mesh.SetColors(colors);
            mesh.SetTriangles(indices,0,true);
            points.Clear();normals.Clear();colors.Clear();indices.Clear();
        }

        // Water thrown off by the shoulders travels outward and astern.
        void Wake(Vector3 forward,float width,float t){
            var side=Vector3.Cross(Up,forward);
            for(int s=-1;s<=1;s+=2){
                var outboard=s*side;
                Vector3 Crest(float u) => outboard*(width*(.51f+.54f*Sqrt(u))+2.6f*u*u)
                    +forward*(2.9f-14.2f*u)+Up*(.14f+.055f*Sin(23*u-t*6));
                for(int i=0;i<18;i++){
                    float u=Repeat(t*.72f+i/18f,1);
                    var a=Crest(u);
                    var b=Crest(u+.05f);
                    var w=outboard*((.4f+.13f*Cos(i*3))*Sin(PI*u));
                    Quad(a-w,b-w,b+w,a+w,i%3==0?Aqua:White);
                    var arc=Up*(4*u*(1-u)*(.63f+.41f*Cos(4*i)));
                    var drop=a+arc+outboard*(.36f+.23f*Sin(1.7f*i));
                    var r=.06f+.08f*(1-u);
                    Quad(drop-Up*r,drop-outboard*r-forward*r,drop+Up*r*2,drop+outboard*r+forward*r,White);
                }
            }
        }

        // A faceted cherry heart pops above the crown at the end of the toss.
        static readonly Vector2[] Half={
            new Vector2(0,.48f),new Vector2(.31f,.79f),new Vector2(.68f,.79f),
            new Vector2(.96f,.52f),new Vector2(.96f,.13f),new Vector2(.74f,-.23f),new Vector2(0,-.96f)
        };
        void Heart(Vector3 center,float age){
            float u=Clamp01((age-.22f)/.6f);
            if(u<=0||u>=1)return;
            float size=1.1f*Min(1,u*6)*Min(1,(1-u)*4)*(1+.2f*Sin(u*PI*2));
            var face=Yaw(28*Sin(PI*2*u))*lastApproach;
            var side=Vector3.Cross(Up,face);
            center+=Up*(2*u);
            for(int s=-1;s<=1;s+=2){
                Vector3 Edge(Vector2 v) => center+size*(side*s*v.x+Up*v.y);
                for(int j=1;j<Half.Length;j++){
                    var a=Edge(Half[j-1]);var b=Edge(Half[j]);
                    var d=face*(size*.17f);
                    Quad(a-d,b-d,b+d,a+d,Berry);
                    var peak=center+face*.42f*size;
                    Quad(a+d,b+d,peak,peak,j==2?Milk:j<=3?Pink:Cherry);
                    peak=center-face*.42f*size;
                    Quad(b-d,a-d,peak,peak,j==2?Milk:j<=3?Pink:Cherry);
                }
            }
        }

        public void Paint(RaceDirector g){
            var center=g.goal;
            var fish=g.course.fish;
            float t=g.time;
            rim.SetPositionAndRotation(center,Yaw(17*t));
            spray.position=center;
            float distance=range-1.17f-.51f*Repeat(t*1.38f,1);
            for(int i=0;i<10;i++){
                var ray=Dir(14.4f+i*36+17*t);
                var tip=ray*distance+Up*.18f;
                var wing=Vector3.Cross(Up,ray)*.63f;
                for(int s=-1;s<=1;s+=2){
                    var corner=tip+s*wing+ray*.42f;
                    Quad(tip,corner,corner+ray*.3f,tip+ray*.3f,g.bite>.1f?Milk:Gold);
                }
            }
            var forward=Flat(g.fishVelocity).normalized;
            Wake(forward.sqrMagnitude>.5f?forward:fish.forward,3.35f*fish.localScale.x,t);
            if(g.bite>previousBite)lastBite=t;
            previousBite=g.bite;
            for(int i=0;i<servings.Length;i++){
                var b=g.boats[i];
                var pie=servings[i];
                if(b.score>score[i]){
                    servedAt[i]=lastBite=t;
                    from[i]=b.p+Up*1.2f-b.f;
                    var approach=Flat(from[i]-center);
                    if(approach.sqrMagnitude>.01f)lastApproach=approach.normalized;
                }
                score[i]=b.score;
                float u=Clamp01((t-servedAt[i])/.32f);
                if(pie.gameObject.activeSelf!=(u<1))pie.gameObject.SetActive(u<1);
                if(u>=1)continue;
                var end=mouth.position;
                end.y=Max(.12f,end.y);
                var pos=Vector3.Lerp(from[i],end,u)+Up*(4*u*(1-u)*3.5f);
                pie.SetPositionAndRotation(pos,Quaternion.Euler(25,540*u,15-55*u));
                pie.localScale=Vector3.one*(.73f+.48f*Sin(PI*u))*Min(1,(1-u)*4);
            }
            Heart(Up*Max(2,fish.position.y+6.4f*fish.localScale.y),t-lastBite);
            Commit(surf);
        }
    }
}
