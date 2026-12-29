using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Regatta.Course;

namespace Regatta
{
    public sealed partial class RaceDirector
    {
        public float blowIn { get; private set; }
        public const float BlowRadius=11, BlowWarning=2.25f, BlowPeriod=10;
        void BuildUndertow()
        {
            blowIn=6;
            match.AddComponent<Undertow>().Build(this);
        }

        // Wet contact is tested after Drive, so even a jump on the pulse tick
        // skips it. No teleport, input lock or damage, and no change to heading.
        void TickUndertow(float dt)
        {
            float before=blowIn;
            blowIn-=dt;
            if(blowIn>BlowWarning)return;
            if(before>BlowWarning)fx.Pop("swirl",Vector3.zero);
            if(before>.65f&&blowIn<=.65f)fx.Pop("danger",Vector3.zero);
            bool burst=blowIn<=0;
            if(burst){
                blowIn+=BlowPeriod;
                fx.Pop("slam",Vector3.zero);
                fx.Pop("move",Vector3.zero);
            }
            foreach(var b in boats)
            {
                if(b.dead>0||!b.wet||b.rail!=0)continue;
                var offset=Flat(b.p);
                float r=offset.magnitude;
                if(r>19)continue;
                if(!burst){
                    // Gentle at the outer edge. Even at maximum suction a
                    // throttle input can still overcome the drag and escape.
                    float pull=SmoothStep(6,22,1-blowIn/BlowWarning)*SmoothStep(1,0,(r-10)/9);
                    Vector3 inward=-offset/Max(1.9f,r);
                    Vector3 flow=inward+.32f*Vector3.Cross(Vector3.up,inward);
                    b.rb.AddForce(flow*pull,ForceMode.Acceleration);
                }else if(r<=BlowRadius){
                    float launch=Lerp(19.5f,15.5f,r/BlowRadius);
                    b.rb.AddForce(Vector3.up*(launch-Clamp(b.rb.linearVelocity.y,-5,6))+b.f*4,ForceMode.VelocityChange);
                    b.canDodge=true;
                    b.fuel=Min(100,b.fuel+35);
                    b.Say("Blowhole!",.65f);
                    fx.Pop("jump",b.p,b.id);
                }
            }
        }
    }

    // The pressure gauge, undertow foam, and spray share one unlit-by-probes
    // dynamic mesh. The apparent brass rim sits flush with the water.
    public sealed class Undertow : MonoBehaviour
    {
        const float Tau=PI*2;
        static readonly Vector3 Up=Vector3.up;
        static readonly Color32
            Ink=new Color32(26,32,69,255), Reef=new Color32(12,89,130,255),
            Pearl=new Color32(255,253,221,255), Teal=new Color32(15,199,190,255),
            Ice=new Color32(141,255,245,255), Brass=new Color32(252,164,49,255),
            Lemon=new Color32(255,230,70,255), Cherry=new Color32(255,55,47,255);
        // Capacity for the dial, arms, and larger of the two mutually exclusive effects.
        const int Quads=96*5+4*30*2+30*7*2;
        readonly Vector3[] points=new Vector3[Quads*4],normals=new Vector3[Quads*4];
        readonly Color32[] colors=new Color32[Quads*4];
        readonly int[] indices=new int[Quads*6];
        int count;
        RaceDirector game;
        Mesh mesh;
        public void Build(RaceDirector g)
        {
            game=g;
            var go=new GameObject("Blowhole • brass pressure dial",typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(transform,false);
            mesh=new Mesh{name=go.name};
            mesh.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=g.look.Solid;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            for(int i=0,k=0;i<points.Length;i+=4){
                indices[k++]=i;indices[k++]=i+1;indices[k++]=i+2;
                indices[k++]=i+2;indices[k++]=i+3;indices[k++]=i;
            }
            Draw();
        }

        void OnDestroy(){if(mesh)Destroy(mesh);}
        void LateUpdate(){if(mesh&&Time.deltaTime>0)Draw();}
        static Vector3 Ray(float a)=>new Vector3(Sin(a),0,Cos(a));
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 paint)
        {
            Vector3 n=Vector3.Cross(b-a,d-a).normalized;
            if(n.y<0)n=-n;
            points[count]=a;points[count+1]=b;points[count+2]=c;points[count+3]=d;
            for(int i=0;i<4;i++){colors[count]=paint;normals[count++]=n;}
        }

        // A bevel between two rings. Angles are clockwise from the starting ramp.
        void Arc(Vector3 a,Vector3 b,float r,float h,float s,float y,Color32 col)
        {
            Quad(a*r+Up*h,b*r+Up*h,b*s+Up*y,a*s+Up*y,col);
        }

        void Draw()
        {
            count=0;
            float t=game.time, remaining=game.blowIn, age=RaceDirector.BlowPeriod-remaining;
            float wind=Clamp01(1-remaining/RaceDirector.BlowWarning);
            float flash=.5f+.5f*Cos(remaining*13);
            Color32 lamp=wind>0?Color32.Lerp(Cherry,Lemon,flash):Ice;
            // Clock face. Twelve brass panels fill in sequence, then pulse
            // together from red to gold in the final two seconds.
            const float R=RaceDirector.BlowRadius;
            for(int i=0;i<96;i++)
            {
                Vector3 a=Ray(Tau*i/96),b=Ray(Tau*(i+1)/96);
                Arc(a,b,R-.64f,.05f,R-.49f,.20f,Ink);
                Arc(a,b,R-.49f,.20f,R+.35f,.20f,Ink);
                Arc(a,b,R+.35f,.20f,R+.5f,.03f,Brass);
                if(i%8!=0){
                    Color32 stripe=i/8<age*12/RaceDirector.BlowPeriod?(wind>0?lamp:Brass):Reef;
                    Arc(a,b,R-.39f,.22f,R+.17f,.22f,stripe);
                    Arc(a,b,R+.19f,.22f,R+.26f,.22f,Pearl);
                }
            }
            // Broken spirals leave the original moving surface visible between
            // the blades. The spin accelerates into the pressure release.
            float spin=-t*.68f-wind*wind*Tau;
            for(int arm=0;arm<4;arm++)
            {
                float angle=spin+arm*Tau/4;
                for(int i=0;i<30;i++){
                    float u=i/30f,v=(i+1)/30f;
                    Vector3 a=Ray(angle+2.72f*u),b=Ray(angle+2.72f*v);
                    float r=10.1f-9.6f*u,s=10.1f-9.6f*v;
                    float width=(.07f+.39f*Sin(PI*u))*(1+.6f*wind);
                    float h=.12f+.06f*Sin(i*.54f+arm-t*5);
                    Quad(a*r+Up*h,b*s+Up*h,b*(s+width)+Up*.18f,a*(r+width)+Up*.18f,
                        i%11<3?Teal:Ice);
                    Quad(a*(r-.3f)+Up*.11f,b*(s-.3f)+Up*.11f,b*s+Up*h,a*r+Up*h,Reef);
                }
            }
            // The suction catches an extra 8m of water outside the launch
            // radius. The arrows pulse inward across that precise distance.
            if(wind>0){
                for(int i=0;i<12;i++){
                    Vector3 ray=Ray(Tau*i/12), side=Vector3.Cross(Up,ray);
                    for(int j=0;j<2;j++){
                        float u=Repeat(wind*3+j*.5f,1);
                        float width=Sin(u*PI)*Min(1,wind*7);
                        Vector3 tip=ray*Lerp(18,11.55f,u)+Up*.20f;
                        for(int s=-1;s<=1;s+=2){
                            Vector3 wing=tip+(ray+side*s)*width;
                            Quad(tip,wing,wing+ray*.42f,tip+ray*.42f,j==0?lamp:Pearl);
                        }
                    }
                }
            }
            // Parabolic ribbons rising above the center, not a solid column
            // that would hide a rival behind it. A second wave peels outward.
            if(age<1.45f)
            {
                for(int i=0;i<30;i++){
                    Vector3 axis=Ray(i*Tau/30+t*.44f),side=Vector3.Cross(Up,axis);
                    float height=i%3==0?9.4f:i%3==1?5.4f:3;
                    float start=i%3==0?.58f:1.4f;
                    float reach=i%3==0?4.5f:i%3==1?10:15;
                    for(int j=0;j<7;j++){
                        float u=(age-.029f*j-.021f*(i%4))/(.8f+.035f*(i%11));
                        if(u<=0||u>=1)continue;
                        float f=4*u*(1-u);
                        Vector3 p=axis*(start+u*reach)+Up*(height*f);
                        Vector3 v=(axis*reach+Up*(4*height*(1-2*u))).normalized;
                        float w=(.11f+.16f*f)*(1-.10f*j);
                        Vector3 normal=Vector3.Cross(side,v);
                        Quad(p+v*w*2,p+side*w,p-v*w*3,p-side*w,j%2==0?Pearl:Ice);
                        Quad(p+v*w*2,p+normal*w,p-v*w*3,p-normal*w,j%2==0?Ice:Teal);
                    }
                }
            }
            mesh.Clear();
            mesh.SetVertices(points,0,count);
            mesh.SetNormals(normals,0,count);
            mesh.SetColors(colors,0,count);
            mesh.SetTriangles(indices,0,count/4*6,0,false);
            mesh.bounds=new Bounds(Up*5,new Vector3(42,13,42));
        }
    }
}
