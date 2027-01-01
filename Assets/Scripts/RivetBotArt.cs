using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace Regatta
{
    // Painted sheet metal, little brass fasteners and rubber tread blocks.
    // The cockpit is built around the original PRM2 head and its scarf joint.
    // Only moving assemblies get a separate renderer. Nothing here is a collider.
    public sealed class RivetBotArt : System.IDisposable
    {
        static Color C(int c)=>new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
        static readonly Color ink=C(0x121526),tyre=C(0x222536),lug=C(0x343948),rail=C(0x414862),alloy=C(0x8996ab),
            edge=C(0xd7e7dc),milk=C(0xfff6d9),honey=C(0xffbb28),rust=C(0xb74b14),red=C(0xf03937),
            ice=new Color(.19f,1.36f,1.54f),hot=new Color(1.72f,1.32f,.55f),laser=new Color(1.6f,.14f,.06f);
        static readonly Color coral=new Color(1.58f,.171f,.442f),green=C(0x188f75),lime=new Color(.66f,1.52f,.29f);
        static readonly Vector3 X=Vector3.right,Y=Vector3.up,Z=Vector3.forward,O=Vector3.zero;
        static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
        const float tau=PI*2;
        readonly List<Mesh> meshes=new List<Mesh>();
        readonly List<MeshRenderer> shell=new List<MeshRenderer>();
        readonly MaterialPropertyBlock tint=new MaterialPropertyBlock();
        readonly Material solid;
        readonly Color coat,shade;
        readonly int style,tool,kit,no,core;
        bool tracked=>style==1||style==4;
        float wheelRadius=>style==0?.462f:tracked?.403f:style==3?.365f:.333f;
        readonly Transform sprung,head,scarf;
        readonly Transform[] wheels=new Transform[4],skirts=new Transform[2];
        Transform arm,piston,flare;
        Transform seated,runner,hips,bootsL,bootsR,handL,handR,tail,locator,cell,arrow,sweep;
        float gait;
        float clock,rotation,spin,lean,recoil,boost,stagger,prevStrike,prevSpeed,load,wreck,flash;
        static readonly int Tint=Shader.PropertyToID("_Tint");

        static Transform Mount(Transform parent,string title,Vector3 p){
            var t=new GameObject(title).transform;
            t.SetParent(parent,false);t.localPosition=p;return t;
        }
        // A trim part is authored in its own hinge frame. Flat-face normals
        // preserve the rolled edges even in the high, wide fight camera.
        sealed class Press
        {
            readonly List<Vector3> v=new List<Vector3>(),n=new List<Vector3>();
            readonly List<Color> c=new List<Color>();
            readonly List<int> f=new List<int>();
            public Mesh Finish(string label){
                var m=new Mesh{name=label,indexFormat=v.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
                m.SetVertices(v);m.SetNormals(n);m.SetColors(c);m.SetTriangles(f,0);m.UploadMeshData(true);
                return m;
            }
            public void Face(Vector3 a,Vector3 b,Vector3 d,Vector3 normal,Color color,Vector3? e=null){
                Vector3 dir=Vector3.Cross(b-a,d-a).normalized;
                int j=v.Count;
                bool flip=Vector3.Dot(dir,normal)<0;
                if(flip)dir=-dir;
                void Add(Vector3 p){v.Add(p);n.Add(dir);c.Add(color);}
                Add(a);Add(b);Add(d);
                f.Add(j);f.Add(j+(flip?2:1));f.Add(j+(flip?1:2));
                if(!e.HasValue)return;
                Add(e.Value);f.Add(j);f.Add(j+(flip?3:2));f.Add(j+(flip?2:3));
            }
            // Octagonal cross sections with independently swept front/rear
            // and chamfers on all three axes.
            public void Panel(Vector3 p,Vector3 size,Color color,float bevel=.04f,float slope=0,float rake=0,Quaternion? angle=null){
                Vector3 h=size*.5f;
                float t=Min(bevel,Min(h.y*.86f,Min(h.x,h.z)*.52f));
                var q=angle??Quaternion.identity;
                Vector3 Ring(int i,float y,float inset){
                    i&=7;
                    float k=bevel*(inset>0?.68f:1);
                    k=Min(k,Min(h.x,h.z)-inset);
                    float x=(i>=4?-1:1)*(h.x-inset-((i%4==0||i%4==3)?k:0));
                    float z=((i<2||i>5)?1:-1)*(h.z-inset-((i%4==1||i%4==2)?k:0));
                    return p+q*P(x*(1+rake*z/h.z),y+slope*z,z);
                }
                for(int i=0;i<8;i++){
                    var a=Ring(i,-h.y,t);var b=Ring(i+1,-h.y,t);
                    var l=Ring(i,-h.y+t,0);var r=Ring(i+1,-h.y+t,0);
                    var u=Ring(i,h.y-t,0);var w=Ring(i+1,h.y-t,0);
                    var e=Ring(i,h.y,t);var g=Ring(i+1,h.y,t);
                    var outwards=(l+u+r+w)*.25f-p;
                    Face(a,b,r,outwards-q*Y,color*.73f,l);Face(l,r,w,outwards,color,u);
                    Face(u,w,g,outwards+q*Y,color*1.12f,e);
                    Face(e,g,p+q*Y*h.y,q*Y,color);Face(a,b,p-q*Y*h.y,q*(-Y),color*.7f);
                }
            }
            public void Ring(Vector3 p,Vector3 axis,float a,float z,float b,float w,Color paint,int sides=12){
                Vector3 side=Vector3.Cross(axis,Abs(axis.y)<.8f?Y:X).normalized,up=Vector3.Cross(axis,side);
                Vector3 u=side;
                for(int i=1;i<=sides;i++){
                    float t=i*tau/sides;
                    var v=Cos(t)*side+Sin(t)*up;
                    var hint=(u+v)*(.5f*(w-z))+axis*(a-b);
                    if(b==0)Face(p+u*a+axis*z,p+v*a+axis*z,p+axis*w,hint,paint);
                    else Face(p+u*a+axis*z,p+v*a+axis*z,p+v*b+axis*w,hint,paint,p+u*b+axis*w);
                    u=v;
                }
            }
            public void Disc(Vector3 p,Vector3 d,float r,float h,Color paint,int steps=12){
                Ring(p,d,r,0,r,h,paint,steps);Ring(p,d,r,h,0,h,paint,steps);
            }
            public void Tube(Vector3 a,Vector3 b,float r,Color paint,int steps=8){
                var d=(b-a).normalized;Disc(a,d,r,(b-a).magnitude,paint,steps);Ring(a,-d,r,0,0,0,paint,steps);
            }
            public void Rivet(Vector3 p,Vector3 d,float r){
                Ring(p,d,r*1.28f,-.008f,r*1.22f,.005f,ink,8);
                Ring(p,d,r*1.22f,.005f,r,.008f,rail,8);
                Disc(p+d*.008f,d,r,.019f,edge,6);Disc(p+d*.027f,d,r*.43f,.003f,rail,6);
            }
            public void Ball(Vector3 p,Vector3 rad,Color paint,int count=12){
                int rings=count/2;
                Vector3 R(float x,float y)=>P(Sin(x)*Cos(y),Sin(y),Cos(x)*Cos(y));
                for(int j=0;j<rings;j++){
                    float a=PI*((float)j/rings-.5f),b=a+PI/rings;
                    for(int i=0;i<count;i++){
                        float u=i*tau/count,w=u+tau/count;int k=v.Count;
                        void Add(float x,float y){
                            var pt=R(x,y);v.Add(p+Vector3.Scale(pt,rad));n.Add(P(pt.x/rad.x,pt.y/rad.y,pt.z/rad.z).normalized);c.Add(paint);
                        }
                        Add(u,a);Add(w,a);Add(w,b);Add(u,b);
                        if(j!=0){f.Add(k);f.Add(k+1);f.Add(k+2);}
                        if(j!=rings-1){f.Add(k);f.Add(k+2);f.Add(k+3);}
                    }
                }
            }
            // Local stamp X faces left when the painted side points at the camera.
            public void Digits(int value,Vector3 pos,Vector3 side,Vector3 up,float unit){
                int[] mask={63,6,91,79,102,109,125,7,127,111};
                for(int i=0;i<2;i++){
                    int code=mask[(i==0?value/10:value)%10];
                    var mid=pos-side*(unit*(i==0?-.74f:.74f));
                    for(int j=0;j<7;j++)if((code&(1<<j))!=0){
                        bool horizontal=j==0||j==3||j==6;
                        float x=horizontal?0:j==1||j==2?.5f:-.5f;
                        float y=j==6?0:j==0?1:j==3?-1:j==1||j==5?.5f:-.5f;
                        var p=mid+(-side*x+up*y)*unit;
                        var h=side*(unit*(horizontal?.51f:.136f));var v=up*(unit*(horizontal?.136f:.48f));
                        Face(p-h-v,p+h-v,p+h+v,Vector3.Cross(side,up),milk,p-h+v);
                    }
                }
            }
        }
        Transform Part(Press part,string label,Transform parent,Vector3 p){
            var m=part.Finish(label);meshes.Add(m);
            return Fit(m,label,parent,p);
        }
        Transform Fit(Mesh m,string label,Transform parent,Vector3 p,bool scorch=true){
            var t=Mount(parent,label,p);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
            var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=solid;
            r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            if(scorch)shell.Add(r);
            return t;
        }
        public RivetBotArt(Transform root,Material solid,int pilot,int chassis,int weapon,int utility,Color paint,int number,int core=0){
            this.core=core;
            this.solid=solid;style=chassis;tool=weapon;kit=utility;no=Abs(number)%100;
            coat=paint;shade=Color.Lerp(ink,coat,.53f);clock=pilot*1.147f;
            sprung=Mount(root,"Suspension",O);
            // Import only the articulated mouse. The matching bandana and
            // headgear retain their mount offsets and shared catalogue meshes.
            var rig=Shipwright.Outfit(sprung,solid,pilot&7,0,0);
            head=rig.transform.Find("Head");head.SetParent(sprung,false);
            if(pilot==8)RivetPi.Dress(head,solid);
            scarf=head.Find("Scarf");
            rig.SetActive(false);Object.Destroy(rig);
            BuildFrame();
            BuildDrive(root);
            BuildTool();
            Pose(0,0,0,0,0,1,false,false);
        }
        void BuildFrame(){
            var b=new Press();
            float h=tracked?.68f:style==0?.61f:style==3?.55f:.49f;
            float w=tracked?1.86f:style==3?1.315f:1.65f;
            Bodywork(b,h);
            b.Panel(P(0,.34f,0),P(w,.31f,2.43f),tyre,.16f);
            b.Panel(P(0,h,-.04f),P(w,.49f,2.54f),shade,.15f);
            b.Panel(P(0,h+.13f,-.02f),P(w+.05f,.28f,2.49f),coat,.15f,style==2?-.082f:0);
            b.Panel(P(0,.835f,-.075f),P(1.27f,.17f,1.52f),ink,.19f);
            b.Panel(P(0,.9f,-.12f),P(1.12f,.1f,1.36f),rail,.16f);
            b.Panel(P(0,.97f,-.16f),P(.96f,.093f,1.15f),tyre,.21f);
            // Driver seat, contrast overalls, safety harness and hand grips.
            b.Panel(P(0,1.12f,-.62f),P(.87f,.62f,.25f),ink,.12f,.2f);
            var seat=new Press();
            seat.Ball(P(0,1.19f,-.17f),P(.35f,.42f,.33f),C(0x232d54),16);
            for(int s=-1;s<=1;s+=2){
                var shoulder=P(.256f*s,1.36f,-.14f);
                var elbow=P(.409f*s,1.19f,.06f);
                var fist=P(.282f*s,1.285f,.31f);
                seat.Tube(shoulder,elbow,.119f,coat);
                seat.Ball(shoulder,Vector3.one*.126f,coat);
                seat.Ball(elbow,Vector3.one*.106f,ink);
                seat.Tube(elbow,fist,.084f,tyre);
                seat.Tube(Vector3.Lerp(elbow,fist,.54f),Vector3.Lerp(elbow,fist,.73f),.096f,honey);
                seat.Tube(P(s*.165f,1.45f,0),P(s*.09f,1.04f,.165f),.047f,honey,6);
                b.Tube(P(.32f*s,.94f,.38f),fist+Y*.114f,.038f,ink);
                b.Ball(fist+Y*.108f,Vector3.one*.062f,red,8);
                seat.Ball(fist,P(.12f,.099f,.105f),milk);
                seat.Ball(fist-X*(s*.079f)+Y*.053f,Vector3.one*.052f,milk,8);
                for(int j=-1;j<=1;j++)seat.Ball(fist+P(0,j*.043f,.071f),P(.084f,.03f,.047f),milk,8);
                var basePoint=P(.615f*s,.76f,-.7f);
                var post=P(.54f*s,1.46f,-.73f);
                b.Tube(basePoint,post,.063f,rail);b.Tube(post,P(.57f*s,.8f,-1.16f),.051f,edge);
                b.Tube(post,P(.43f*s,1.53f,-.73f),.068f,rail);
                b.Tube(P(.612f*s,.72f,.57f),P(.611f*s,1.05f,.36f),.047f,edge);
                b.Tube(P(.611f*s,1.05f,.36f),P(.615f*s,1.02f,-.71f),.047f,edge);
                b.Tube(P(.611f*s,1.054f,.22f),P(.611f*s,1.044f,-.19f),.065f,ink);
                b.Panel(P(.448f*s,h+.18f,.938f),P(.375f,.165f,.631f),ink,.056f,-.18f);
                b.Panel(P(.448f*s,h+.19f,1.038f),P(.272f,.133f,.524f),hot,.03f,-.18f);
                b.Panel(P(.448f*s,h+.2f,1.125f),P(.18f,.075f,.4f),new Color(1.7f,1.65f,1.34f),.022f,-.18f);
                b.Panel(P(.44f*s,h,-1.302f),P(.21f,.141f,.118f),laser);
                b.Rivet(P(.59f*s,h+.049f,-1.314f),-Z,.042f);
                BuildBack(b,s);
                Core(b,s,h);
                Armor(s,h);
            }
            b.Tube(P(-.46f,1.53f,-.73f),P(.46f,1.53f,-.73f),.065f,rail);
            b.Tube(P(-.302f,1.53f,-.73f),P(.302f,1.53f,-.73f),.081f,ink);
            b.Panel(P(0,h,-1.33f),P(.642f,.421f,.1f),ink,.051f);
            b.Digits(no,P(0,h,-1.386f),-X,Y,.139f);
            b.Panel(P(0,h+.069f,1.234f),P(1.614f,.263f,.236f),rail,.066f);
            for(int j=-3;j<=3;j++)b.Panel(P(j*.191f,h+.069f,1.354f),P(.106f,.18f,.048f),ink,.013f,0,0,Quaternion.Euler(0,0,-17));
            seated=Part(seat,"Seated pilot",sprung,O);
            Part(b,"Rat rod",sprung,O);
        }
        // Open-wheel racer and twin plow share the existing cockpit and hardpoints.
        void Bodywork(Press b,float h){
            if(style==3){
                // Split front wing and a high, twin-plane spoiler, clear of the rear kit.
                b.Panel(P(0,.258f,1.214f),P(2.31f,.115f,.306f),ink,.046f,-.14f);
                b.Panel(P(0,.32f,1.258f),P(2.21f,.062f,.2f),coat,.026f,-.14f);
                for(int s=-1;s<=1;s+=2){
                    b.Panel(P(s*1.13f,.31f,1.214f),P(.067f,.285f,.368f),milk,.026f,-.21f);
                    b.Tube(P(s*.579f,.75f,-1.02f),P(s*.776f,1.447f,-1.5f),.052f,rail);
                    b.Tube(P(s*.6f,.632f,-1.31f),P(s*.776f,1.447f,-1.5f),.038f,edge);
                    b.Panel(P(s*1.104f,1.49f,-1.516f),P(.073f,.414f,.533f),coat,.028f,.17f);
                    b.Panel(P(s*1.145f,1.486f,-1.52f),P(.023f,.32f,.28f),ink,.009f);
                    b.Digits(no,P(s*1.16f,1.486f,-1.52f),-s*Z,Y,.087f);
                    b.Tube(P(.71f*s,.55f,.55f),P(s*1.06f,.36f,.86f),.052f,edge);
                }
                b.Panel(P(0,1.439f,-1.469f),P(2.166f,.097f,.374f),ink,.039f,.19f);
                b.Panel(P(0,1.563f,-1.627f),P(2.173f,.078f,.195f),coat,.035f,.25f);
                b.Panel(P(0,1.586f,-1.697f),P(2.148f,.025f,.04f),milk,.009f);
            }else if(style==4){
                // Low outboard plow teeth flank the interchangeable center tool.
                for(int s=-1;s<=1;s+=2){
                    var q=Quaternion.Euler(0,-s*17,0);
                    var o=tool==5?P(1.094f*s,.59f,1.085f):P(1.2f*s,.59f,1.233f);
                    b.Tube(P(.679f*s,.49f,.53f),o,.118f,ink);
                    b.Tube(P(.76f*s,.799f,.68f),o+Y*.19f,.069f,honey);
                    b.Panel(o,P(.841f,.737f,.25f),ink,.063f,.19f,0,q);
                    b.Panel(o+q*Z*.124f,P(.823f,.63f,.104f),coat,.038f,0,0,q);
                    b.Panel(o+P(0,-.317f,0)+q*Z*.147f,P(.872f,.18f,.263f),edge,.03f,-.39f,0,q);
                    b.Panel(o+Y*.345f,P(.878f,.106f,.292f),honey,.031f,0,0,q);
                    for(int i=-1;i<=1;i++){
                        b.Panel(o+q*P(i*.226f,.02f,.183f),P(.11f,.413f,.03f),ink,.009f,0,0,q*Quaternion.Euler(0,0,22*s));
                        b.Rivet(o+q*P(i*.256f,-.304f,.28f),q*Z,.035f);
                    }
                    b.Tube(P(.732f*s,h,-.873f),P(.732f*s,1.28f,-.95f),.096f,rail);
                    b.Disc(P(.732f*s,1.254f,-.95f),Y,.118f,.079f,ink);
                    b.Disc(P(.732f*s,1.333f,-.95f),Y,.089f,.106f,hot);
                }
            }
        }
        // Keep the passive hardware on the chassis even after the fenders shear off.
        void Core(Press b,int s,float h){
            if(core==0||core==3)return;
            float top=tracked?1.17f:style==0?.976f:style==3?.946f:1.008f;
            var p=P((style==3?.83f:1.018f)*s,top,0);
            b.Panel(P((style==3?.738f:.872f)*s,(top+h)*.5f,0),P(.443f,top-h,.417f),shade,.047f);
            if(core==1){
                b.Disc(p-Y*.045f,Y,.244f,.091f,ink,16);
                b.Ring(p,Y,.249f,.046f,.206f,.102f,honey,16);
                b.Disc(p+Y*.074f,Y,.182f,.055f,rail,16);
                b.Rivet(p+Y*.128f,Y,.072f);
                for(int j=0;j<8;j++){
                    var q=Quaternion.Euler(0,j*45,0);
                    b.Panel(p+q*P(0,.101f,.203f),P(.08f,.058f,.131f),honey,.012f,0,0,q);
                }
            }else if(core==2){
                for(int i=-1;i<=1;i++){
                    var at=p+P(-.05f*s,-.043f+.04f*i,.284f*i);
                    b.Panel(at,P(.617f,.105f,.307f),ink,.034f,-.22f);
                    b.Panel(at+Y*.056f,P(.625f,.086f,.311f),alloy,.035f,-.22f);
                    b.Panel(at+Y*.106f,P(.382f,.032f,.187f),rail,.015f,-.22f);
                    b.Rivet(at+P(s*.239f,.097f,0),Y,.033f);
                }
            }else{
                b.Panel(p,P(.498f,.136f,.645f),ink,.051f);
                b.Panel(p+Y*.071f,P(.461f,.075f,.596f),rail,.041f);
                b.Disc(p+P(0,.11f,-.176f),Y,.077f,.029f,honey);
                b.Disc(p+P(0,.14f,-.176f),Y,.037f,.008f,ink);
                b.Tube(p+P(0,.136f,-.117f),p+P(0,.136f,.178f),.032f,honey);
                b.Tube(p+P(-.096f,.136f,-.056f),p+P(.096f,.136f,-.056f),.023f,honey);
                for(int i=-1;i<=1;i+=2){
                    b.Tube(p+P(0,.136f,.182f),p+P(i*.143f,.136f,.08f),.032f,honey);
                    b.Face(p+P(i*.173f,.15f,.135f),p+P(i*.086f,.15f,.07f),p+P(i*.177f,.15f,.013f),Y,milk);
                }
            }
        }
        void Armor(int s,float h){
            var a=new Press();
            if(style==3){
                // Wing pods and a side radiator leave the wheels exposed.
                a.Panel(O,P(.545f,.422f,1.158f),ink,.081f,.124f,-.116f);
                a.Panel(P(0,.123f,0),P(.563f,.341f,1.162f),coat,.093f,.124f,-.116f);
                a.Panel(P(0,.301f,0),P(.412f,.036f,1.068f),shade,.017f,.124f,-.116f);
                a.Panel(P(.088f*s,.327f,0),P(.086f,.03f,1.015f),milk,.014f,.124f);
                a.Panel(P(.286f*s,.021f,-.084f),P(.068f,.23f,.706f),rail,.025f,.124f,0,Quaternion.Euler(0,5*s,0));
                for(int j=-2;j<=2;j++)a.Panel(P(.319f*s,.02f+.014f*j,-.084f+.117f*j),P(.045f,.19f,.051f),ink,.009f,0,0,Quaternion.Euler(-23,5*s,0));
                skirts[s<0?0:1]=Part(a,"Side pod",sprung,P(.869f*s,.596f,0));
                return;
            }
            float x=style==0?.862f:style==1?1.115f:style==4?1.163f:1.012f;
            float y=style==0?h+.11f:tracked?h+.246f:h+.209f;
            float w=style==0?.546f:style==4?.712f:.666f;
            float z=style==0?.946f:tracked?2.65f:2.927f;
            float slope=style==2?-.244f:0;
            float taper=style==2?.212f:0;
            a.Panel(O,P(w,.326f,z),ink,.089f,slope,taper);
            a.Panel(Y*.084f,P(w+.025f,.266f,z),coat,.091f,slope,taper);
            a.Panel(Y*.141f,P(w+.03f,.036f,z-.084f),shade,.025f,slope,taper);
            if(style==0){
                a.Panel(X*s*(w/2+.005f)+Y*.034f,P(.054f,.302f,.464f),ink,.018f);
                a.Digits(no,X*s*(w/2+.035f)+Y*.034f,Z*(-s),Y,.098f);
            }else{
                a.Panel(P(0,.224f-.328f*slope,-.328f),P(.445f,.035f,.528f),ink,.035f,slope);
                a.Digits(no,P(0,.253f-.328f*slope,-.328f),-X,Z+slope*Y,.128f);
                for(int j=0;j<3;j++)
                    a.Panel(P(0,.234f+(.32f+j*.19f)*slope,.32f+j*.19f),P(.56f,.032f,.104f),j==0?ink:style==4?honey:milk,.008f,slope,0,Quaternion.Euler(0,16*s,0));
                for(int j=0;j<4;j++){
                    float k=-.736f-j*.132f;
                    a.Panel(P(0,.23f+slope*k,k),P(.389f,.047f,.073f),ink,.022f,slope);
                }
            }
            for(int i=-1;i<=1;i+=2){
                float k=i*(z*.5f-.157f);
                for(int j=-1;j<=1;j+=2)a.Rivet(P(j*w*.26f,.214f+slope*k,k),Y,.035f);
            }
            a.Panel(P(0,slope*z*.48f+.05f,z*.5f),P(w*.67f,.13f,.067f),hot,.021f);
            a.Panel(P(0,-slope*z*.48f+.04f,-z*.5f),P(w*.58f,.12f,.052f),laser,.02f);
            skirts[s<0?0:1]=Part(a,"Breakaway fender",sprung,P(x*s,y,0));
        }
        void BuildBack(Press b,int s){
            var o=P(.372f*s,.94f,-1.06f);
            if(kit==0){
                b.Tube(o+Z*.2f,o-Z*.38f,.215f,ink,12);
                b.Tube(o+Z*.12f,o-Z*.268f,.232f,honey,12);
                b.Ring(o,-Z,.248f,.27f,.287f,.418f,rail);
                b.Ring(o,-Z,.287f,.418f,.235f,.446f,edge);
                b.Ring(o,-Z,.235f,.446f,.18f,.374f,rust);
                b.Disc(o-Z*.348f,-Z,.18f,.026f,hot);
            }else if(kit==1){
                b.Panel(o,P(.596f,.557f,.474f),rail,.087f);
                for(int j=-1;j<=1;j++)b.Panel(o+P(0,.144f*j,0),P(.626f,.074f,.493f),ice,.016f);
                b.Panel(o+Y*.278f,P(.514f,.077f,.408f),edge,.03f);
                b.Rivet(o+Y*.317f,Y,.082f);
            }else if(kit==2){
                b.Tube(o-Y*.237f,o+Y*.373f,.124f,rail);
                for(int j=0;j<4;j++){
                    b.Disc(o+Y*(j*.117f-.094f),Y,.172f,.085f,C(0xd14cff));
                    b.Disc(o+Y*(j*.117f-.133f),Y,.195f,.041f,edge);
                }
                b.Ball(o+Y*.418f,Vector3.one*.178f,new Color(1.19f,.632f,1.5f));
            }else if(kit==3){
                // Concentric driver cones with a bright compression coil.
                b.Panel(o,P(.576f,.603f,.443f),ink,.069f);
                b.Panel(o+Y*.25f,P(.605f,.11f,.391f),coat,.032f);
                b.Ring(o,-Z,.293f,.203f,.26f,.3f,alloy,16);
                b.Ring(o,-Z,.26f,.3f,.203f,.316f,coral,16);
                b.Ring(o,-Z,.203f,.316f,.104f,.237f,ink,16);
                b.Disc(o-Z*.23f,-Z,.111f,.063f,coral);
                for(int j=-1;j<=1;j++)b.Panel(o+P(.129f*j,.304f,0),P(.065f,.022f,.276f),ink,.009f);
            }else if(kit==4){
                // Three swept velocity stacks, alternating intake rings.
                b.Panel(o,P(.541f,.29f,.432f),ink,.058f);
                for(int j=-1;j<=1;j++){
                    var a0=o+X*(.161f*j);
                    var axis=P(0,.72f,-.69f).normalized;
                    float reach=.39f-.066f*Abs(j);
                    b.Disc(a0,axis,.071f,reach,edge);
                    b.Disc(a0+axis*(reach-.16f),axis,.081f,.097f,honey);
                    b.Disc(a0+axis*reach,axis,.079f,.04f,rail);
                    b.Disc(a0+axis*(reach+.04f),axis,.055f,.014f,laser);
                }
            }else{
                b.Panel(o,P(.58f,.498f,.478f),ink,.063f);
                b.Panel(o+Y*.02f,P(.588f,.44f,.514f),green,.053f);
                b.Panel(o+Y*.257f,P(.544f,.069f,.48f),edge,.023f);
                b.Panel(o+P(0,.291f,0),P(.332f,.019f,.076f),green,.008f);
                b.Panel(o+P(0,.296f,0),P(.076f,.018f,.313f),green,.008f);
                Plus(b,o-Z*.264f,.148f,milk);
            }
            if(s<0)return;
            var a=new Press();
            for(int k=-1;k<=1;k+=2){
                var at=P(.372f*k,.94f,-1.06f);
                if(kit==0){
                    a.Ring(at,-Z,.184f,.21f,.093f,.92f,ice);
                    a.Ring(at,-Z,.093f,.92f,0,1.44f,milk);
                }else if(kit==1)a.Ball(at+Y*.424f,P(.085f,.12f,.085f),ice);
                else if(kit==2)a.Ball(at+Y*.42f,P(.23f,.23f,.23f),ice);
                else if(kit==3){
                    for(int i=0;i<2;i++){
                        float z=.346f+i*.191f,r=.217f+i*.103f;
                        a.Ring(at,-Z,r,z,r+.038f,z+.026f,i==0?milk:coral,16);
                        a.Ring(at,-Z,r+.038f,z+.026f,r-.023f,z+.04f,coral,16);
                    }
                }else if(kit==4){
                    var axis=P(0,.72f,-.69f).normalized;
                    for(int j=-1;j<=1;j++){
                        var tip=at+X*(.161f*j)+axis*(.44f-.066f*Abs(j));
                        a.Ring(tip,axis,.063f,0,0,.338f,hot,8);
                    }
                }else{
                    Plus(a,at+Y*.521f-Z*.26f,.15f,lime);
                    Plus(a,at+P(.279f*k,.313f,-.269f),.082f,lime);
                }
            }
            flare=Part(a,"Live utility",sprung,O);
        }
        static void Plus(Press a,Vector3 p,float size,Color color){
            a.Panel(p,P(size*2,size*.66f,.038f),color,.011f);
            a.Panel(p-Z*.003f,P(size*.66f,size*2,.038f),color,.011f);
        }
        void BuildDrive(Transform root){
            float r=wheelRadius;
            float width=style==0?.502f:style==1?.449f:style==4?.507f:style==3?.429f:.406f;
            float x=style==0?.925f:style==1?1.1f:style==4?1.154f:style==3?1.049f:.991f;
            float z=style==0?.842f:tracked?.97f:style==3?.93f:.864f;
            var t=new Press();float w=width*.5f;
            t.Tube(-X*w,X*w,r*.88f,tyre,20);
            for(int s=-1;s<=1;s+=2){
                var d=s*X;
                t.Ring(O,d,r*.916f,0,r*.916f,w*.78f,tyre,20);
                t.Ring(O,d,r*.916f,w*.78f,r*.839f,w,tyre,20);
                t.Disc(d*w,d,r*.71f,.015f,ink,20);
                t.Ring(O,d,r*.65f,w+.016f,r*.56f,w+.042f,coat,20);
                t.Ring(O,d,r*.56f,w+.042f,r*.498f,w+.016f,shade,20);
                t.Disc(d*w,d,r*.32f,.066f,alloy,8);t.Disc(d*(w+.066f),d,r*.192f,.034f,ink,6);
                for(int i=0;i<6;i++){
                    var q=Quaternion.AngleAxis(60*i,X);
                    t.Panel(d*(w+.024f)+q*Y*(r*.41f),P(.044f,r*.346f,r*.146f),rail,.012f,0,0,q);
                    t.Disc(d*(w+.046f)+q*Y*(r*.422f),d,r*.054f,.015f,honey,6);
                }
                if(core==3){
                    t.Ring(O,d,r*.64f,w+.055f,r*.49f,w+.086f,ice,20);
                    t.Disc(d*(w+.087f),d,r*.21f,.039f,ice,8);
                    t.Rivet(d*(w+.129f),d,r*.106f);
                }
                if(style==3){
                    t.Ring(O,d,r*.836f,w+.002f,r*.763f,w+.012f,honey,20);
                    continue;
                }
                if(tracked)continue;
                for(int i=0;i<16;i++){
                    var q=Quaternion.AngleAxis(i*22.5f+s*3,X);
                    t.Panel(d*(w*.485f)+q*Y*r*.923f,P(w*1.03f,r*.152f,r*.221f),lug,.015f,0,0,q*Quaternion.Euler(0,s*16,0));
                }
            }
            Mesh wheel=t.Finish("Ratchet");meshes.Add(wheel);
            var track=new Press();
            for(int j=0;j<4;j++){
                int s=(j&1)==0?-1:1;
                wheels[j]=Fit(wheel,"Drive",root,P(x*s,r,z*(j<2?1:-1)));
            }
            if(!tracked)return;
            for(int s=-1;s<=1;s+=2){
                var o=P(x*s,r,0);
                track.Panel(o,P(width,r*1.68f,z*2),tyre);
                for(int k=-1;k<=1;k+=2){
                    for(int i=-6;i<=6;i++)
                        track.Panel(o+P(0,.37f*k,i*.147f),P(.544f,.066f,.113f),rail,.016f);
                    for(int j=-4;j<=4;j++){
                        var q=Quaternion.Euler(90*k+j*20,0,0);
                        track.Panel(o+Z*z*k+q*Y*.37f,P(.544f,.066f,.113f),lug,.018f,0,0,q);
                    }
                    var p=o+P(width*.5f*s,-.028f,.28f*k);
                    track.Disc(p,X*s,.245f,.018f,ink);
                    track.Disc(p+X*s*.018f,X*s,.177f,.032f,alloy);
                    track.Rivet(p+X*s*.05f,X*s,.076f);
                }
            }
            Part(track,"Crawler links",root,O);
        }
        void BuildTool(){
            var a=new Press();var b=new Press();var c=new Press();
            if(tool==0){
                b.Panel(P(0,.52f,1.49f),P(.636f,.226f,1.28f),rail,.083f);
                b.Disc(P(0,.625f,1.83f),Y,.24f,.13f,ink);
                a.Tube(-Y*.065f,Y*.065f,.791f,alloy,40);
                a.Ring(O,Y,.79f,.062f,.71f,.111f,edge,40);
                a.Disc(Y*.065f,Y,.712f,.046f,ink,40);a.Disc(Y*.114f,Y,.656f,.021f,honey,32);
                a.Disc(Y*.135f,Y,.443f,.03f,rail,20);
                a.Disc(Y*.165f,Y,.287f,.071f,coat,12);a.Rivet(Y*.236f,Y,.124f);
                for(int i=0;i<16;i++){
                    var q=Quaternion.Euler(0,22.5f*i,0);
                    var l=q*P(-.086f,0,.73f);var r=q*P(.202f,0,.727f);var e=q*P(.172f,0,1.05f);
                    var d=Y*.039f;
                    a.Face(l+d,r+d,e+d,Y,milk);a.Face(l-d,r-d,e-d,-Y,alloy);
                    a.Face(l+d,l-d,e-d,q*(-X),edge,e+d);a.Face(r+d,r-d,e-d,q*X,rail,e+d);
                    if(i%2==0)a.Panel(q*P(0,.146f,.548f),P(.17f,.025f,.223f),ink,.006f,0,0,q*Quaternion.Euler(0,23,0));
                    else a.Rivet(q*P(0,.165f,.346f),Y,.043f);
                }
                arm=Part(a,"Ripsaw",sprung,P(0,.72f,1.83f));
            }else if(tool==1){
                b.Panel(P(.61f,.862f,.82f),P(.446f,.542f,.464f),ink,.091f);
                b.Tube(P(.343f,1.009f,.833f),P(.92f,1.009f,.833f),.201f,alloy);
                b.Rivet(P(.921f,1.009f,.833f),X,.13f);
                a.Panel(Z*.96f,P(.216f,.26f,1.93f),rail,.051f);
                a.Panel(Z*.83f,P(.239f,.17f,1.327f),honey,.033f);
                for(int j=0;j<5;j++)a.Panel(Z*(.47f+j*.174f),P(.244f,.176f,.089f),ink,.014f,0,0,Quaternion.Euler(23,0,0));
                a.Panel(P(-.42f,0,1.94f),P(1.364f,.684f,.596f),rail,.123f);
                a.Panel(P(-.414f,0,1.94f),P(1.393f,.516f,.621f),coat,.116f);
                for(int s=-1;s<=1;s+=2){
                    a.Panel(P(-.425f,s*.354f,1.94f),P(1.53f,.172f,.692f),ink,.06f);
                    a.Panel(P(-.425f,s*.478f,1.94f),P(1.489f,.134f,.643f),edge,.046f);
                    a.Rivet(P(-.432f+s*.372f,0,2.255f),Z,.101f);
                }
                arm=Part(a,"Sledge",sprung,P(.61f,1.01f,.833f));
            }else if(tool==2){
                b.Tube(P(-.86f,.721f,1.16f),P(.86f,.721f,1.16f),.154f,rail);
                for(int s=-1;s<=1;s+=2){
                    b.Rivet(P(.863f*s,.721f,1.16f),X*s,.099f);
                    a.Panel(P(.461f*s,0,.662f),P(.729f,.15f,1.48f),coat,.061f,0,.232f);
                    a.Panel(P(.461f*s,.03f,1.401f),P(.901f,.104f,.287f),edge,.04f,-.21f);
                    a.Panel(P(.461f*s,.084f,.747f),P(.456f,.047f,1.04f),ink,.021f);
                    for(int j=0;j<4;j++)a.Panel(P(.461f*s,.111f,.345f+j*.24f),P(.414f,.024f,.129f),honey,.01f,0,0,Quaternion.Euler(0,-s*23,0));
                }
                a.Tube(P(-.731f,0,.128f),P(.731f,0,.128f),.093f,rail);
                arm=Part(a,"Twin shovel",sprung,P(0,.721f,1.16f));
            }else if(tool==3){
                b.Tube(P(0,.81f,.74f),P(0,.81f,1.425f),.273f,rail,16);
                b.Disc(P(0,.81f,1.314f),Z,.324f,.124f,honey,16);
                var glove=RegattaArt.Make("weapon0",sprung,solid);
                arm=glove.transform.Find("Right");arm.SetParent(sprung,false);
                glove.SetActive(false);Object.Destroy(glove);
                c.Tube(O,Z,.072f,alloy);
                Vector3 Coil(float t)=>P(Cos(t*7*tau)*.163f,Sin(t*7*tau)*.163f,t);
                for(int i=0;i<56;i++)c.Tube(Coil(i/56f),Coil((i+1)/56f),.036f,honey,5);
                piston=Part(c,"Spring",sprung,P(0,.81f,1.414f));
            }else if(tool==4)Auger(b);
            else if(tool==5)Rotor(b);
            else if(tool==6)Magnet(b);
            else Breaker(b);
            Part(b,"Hardpoint",sprung,O);
        }
        // A tapered helical flight uses two cutting edges on a solid center shaft.
        void Auger(Press b){
            var mount=P(0,.796f,1.196f);
            b.Tube(mount-Z*.267f,mount+Z*.243f,.313f,rail,16);
            b.Disc(mount+Z*.152f,Z,.369f,.104f,honey,16);
            b.Disc(mount+Z*.256f,Z,.289f,.035f,ink,16);
            for(int s=-1;s<=1;s+=2){
                b.Panel(mount+P(.401f*s,-.045f,.023f),P(.131f,.284f,.427f),ink,.046f);
                b.Rivet(mount+P(.401f*s,-.045f,.236f),Z,.05f);
            }
            var a=new Press();
            a.Tube(-Z*.942f,Z*.073f,.211f,alloy,16);
            a.Disc(O,Z,.394f,.167f,ink,16);
            a.Disc(Z*.055f,Z,.418f,.09f,coat,16);
            a.Ring(O,Z,.297f,.151f,.08f,1.434f,rail,20);
            a.Ring(O,Z,.11f,1.33f,0,1.65f,edge,12);
            for(int pass=0;pass<2;pass++){
                const int n=48;
                Vector3 Flight(int i,float span,float offset){
                    float u=i/(float)n,angle=pass*PI+u*tau*2.24f;
                    var normal=P(Cos(angle),Sin(angle),0);
                    return normal*((.307f+span*.186f)*(1-.795f*u))+Z*(.198f+1.222f*u+offset*(1-.46f*u));
                }
                for(int i=0;i<n;i++){
                    var l=Flight(i,1,0);var r=Flight(i+1,1,0);
                    var hint=(l+r)*.5f;hint.z=0;
                    a.Face(l,r,Flight(i+1,0,.122f),Z,pass==0?honey:edge,Flight(i,0,.122f));
                    a.Face(l,r,Flight(i+1,0,-.082f),-Z,pass==0?rust:alloy,Flight(i,0,-.082f));
                    a.Face(l,r,Flight(i+1,1,.031f),hint,milk,Flight(i,1,.031f));
                }
            }
            arm=Part(a,"Twin flute drill",sprung,mount+Z*.324f);
        }
        void Rotor(Press b){
            // Four side bearings support a continuous ring. Mount it below
            // the suspension so the cutting teeth stay parallel to the floor.
            float radius=style==0?1:style==2||style==4?1.19f:1.106f;
            for(int j=0;j<4;j++){
                var q=Quaternion.Euler(0,j*90f,0);
                b.Panel(q*P(0,.477f,1.302f*radius),P(.376f,.192f,1.087f*radius),rail,.047f,0,0,q);
                b.Panel(q*P(0,.58f,1.49f*radius),P(.219f,.081f,.526f),coat,.035f,0,0,q);
                b.Disc(q*P(0,.408f,1.72f*radius),Y,.173f,.252f,ink);
                b.Rivet(q*P(0,.66f,1.72f*radius),Y,.077f);
            }
            var a=new Press();
            a.Ring(O,Y,1.918f,-.096f,1.918f,.069f,rail,48);
            a.Ring(O,Y,1.918f,.069f,1.871f,.125f,edge,48);
            a.Ring(O,Y,1.871f,.125f,1.747f,.125f,ink,48);
            a.Ring(O,Y,1.747f,.125f,1.747f,-.096f,alloy,48);
            a.Ring(O,-Y,1.918f,.096f,1.747f,.096f,shade,48);
            for(int j=0;j<12;j++){
                var q=Quaternion.Euler(0,j*30,0);
                a.Panel(q*P(0,.137f,1.81f),P(.331f,.045f,.096f),j%3==0?milk:honey,.016f,0,0,q);
                if(j%3!=0)continue;
                a.Panel(q*P(0,0,1.977f),P(.565f,.374f,.462f),ink,.082f,0,0,q);
                a.Panel(q*P(0,.026f,2.005f),P(.601f,.362f,.361f),coat,.079f,0,0,q);
                a.Panel(q*P(.279f,.03f,2.046f),P(.166f,.421f,.427f),edge,.041f,0,0,q*Quaternion.Euler(0,-15,0));
                a.Rivet(q*P(-.064f,.206f,2.028f),Y,.095f);
                a.Ring(q*P(.015f,0,2.143f),q*Z,.144f,0,0,.31f,milk,8);
            }
            arm=Part(a,"Perimeter rotor",sprung.parent,Y*.503f);
            arm.localScale=P(radius,1,radius);
        }
        void Magnet(Press b){
            var o=P(0,.837f,1.178f);
            b.Tube(o-Z*.32f,o+Z*.58f,.187f,rail,12);
            b.Disc(o+Z*.148f,Z,.252f,.162f,honey);
            var a=new Press();var arc=new Press();
            // The U sits flat so the polarity reads from the arena camera.
            for(int i=0;i<12;i++){
                float angle=(i+.5f)*15;
                var q=Quaternion.Euler(0,angle,0);
                a.Panel(q*X*.576f,P(.33f,.39f,.248f),red,.046f,0,0,q);
            }
            for(int s=-1;s<=1;s+=2){
                var pole=X*(s*.576f);
                var color=s==-1?laser:ice;
                a.Panel(pole+Z*.368f,P(.332f,.391f,.907f),red,.04f);
                for(int j=0;j<4;j++)
                    a.Panel(pole+Z*(.051f+.116f*j),P(.412f,.463f,.079f),j%2==0?rail:honey,.03f);
                a.Panel(pole+Z*.697f,P(.389f,.42f,.191f),ink,.041f);
                a.Panel(pole+Z*.876f,P(.414f,.459f,.24f),milk,.041f);
                a.Panel(pole+Z*.997f,P(.357f,.378f,.063f),color,.017f);
                a.Panel(pole+P(0,.231f,.889f),P(.221f,.023f,.061f),ink,.009f);
                if(s<0)a.Panel(pole+P(0,.235f,.889f),P(.053f,.023f,.161f),ink,.009f);
                arc.Ball(pole+Z*1.03f,Vector3.one*.19f,color);
                var last=pole+Z*1.032f;
                for(int j=1;j<=5;j++){
                    var next=P(s*(5-j)*.113f,.046f*Sin(j*4),1.207f+.14f*Sin(j*5));
                    arc.Tube(last,next,.037f,color,6);last=next;
                }
            }
            arm=Part(a,"Twin poles",sprung,o+Z*.655f);
            piston=Part(arc,"Magnetic arc",arm,O);
        }
        void Breaker(Press b){
            b.Panel(P(0,.677f,1.26f),P(1.699f,.35f,.482f),rail,.08f);
            for(int s=-1;s<=1;s+=2){
                var o=P(s*.734f,.777f,1.294f);
                b.Disc(o-Y*.217f,Y,.241f,.446f,ink);
                b.Rivet(o+Y*.231f,Y,.115f);
                b.Tube(o-P(.117f*s,.076f,.661f),o,.123f,honey);
                var a=new Press();
                var q=Quaternion.Euler(0,s*14,0);
                a.Panel(P(s*.126f,0,.541f),P(.375f,.394f,1.157f),ink,.072f,0,0,q);
                a.Panel(P(s*.128f,.035f,.549f),P(.273f,.426f,1.085f),coat,.055f,0,0,q);
                a.Tube(P(s*.239f,.072f,.154f),P(s*.42f,.072f,.848f),.096f,honey);
                a.Tube(P(s*.42f,.072f,.848f),P(s*.43f,.072f,1.09f),.068f,edge);
                q=Quaternion.Euler(0,s*-33,0);
                a.Panel(P(s*.109f,0,1.274f),P(.442f,.507f,.974f),rail,.074f,0,-.24f,q);
                a.Panel(P(s*.114f,.249f,1.28f),P(.368f,.071f,.87f),honey,.03f,0,-.24f,q);
                for(int i=0;i<3;i++){
                    float z=.973f+.192f*i;
                    var t=P((.119f-.126f*i)*s,0,z);
                    a.Ring(t,-s*X,.155f,0,0,.245f,edge,6);
                    a.Panel(P((.261f-.103f*i)*s,.29f,z+.049f),P(.361f,.021f,.081f),ink,.008f,0,0,q);
                }
                a.Rivet(P(s*.24f,.309f,1.04f),Y,.062f);
                a.Ring(P(-.052f*s,0,1.529f),q*Z,.199f,0,0,.391f,milk,6);
                var jaw=Part(a,"Hydraulic pincer",sprung,o);
                if(s<0)arm=jaw;else piston=jaw;
            }
        }
        public void Pose(float dt,float speed,float steer,float strike,float hurt,float hp,bool active,bool ko){
            dt=Clamp(dt,0,.1f);clock+=dt;
            float k=1-Exp(-dt*13),v=Clamp01(Abs(speed)/16),t=clock;
            float hit=Clamp01(hurt);strike=Clamp01(strike);
            lean=Lerp(lean,Clamp(steer,-1,1),k);
            load=Lerp(load,Clamp((speed-prevSpeed)*.23f,-1,1),k);
            prevSpeed=speed;
            wreck=Lerp(wreck,ko?1:0,k*.51f);
            stagger=Lerp(stagger,hit,k);
            boost=Lerp(boost,active?1:0,k);
            recoil=Max(0,recoil-7*dt)+Max(0,strike-prevStrike);prevStrike=strike;
            rotation=Repeat(rotation+speed*Rad2Deg*dt/wheelRadius,360);
            for(int j=0;j<4;j++)wheels[j].localRotation=Quaternion.Euler(rotation,!tracked&&j<2?lean*19:0,0);
            float bob=.022f*Sin(t*4.8f)+.024f*Sin(t*35)*v;
            sprung.localPosition=P(0,bob*.66f-.068f*stagger-.098f*wreck,-.117f*recoil);
            sprung.localRotation=Quaternion.Euler(-load*7-4*recoil+6*stagger+5*wreck,0,lean*(2+v*4)+stagger*9*Sin(t*37)+wreck*8);
            float duck=Max(wreck,stagger*.7f);
            head.localPosition=P(.074f*lean,1.923f+bob-.121f*duck,-.141f+.065f*v-.085f*stagger);
            head.localRotation=Quaternion.Euler(3.3f*Sin(t*4)+6*v-21*stagger+24*wreck,lean*32+9*Sin(2.19f*t),-lean*12+Sin(t*3)*2.9f+stagger*14-wreck*19);
            head.localScale=P(.969f+duck*.063f,.969f-.098f*duck,.969f);
            if(scarf)scarf.localRotation=Quaternion.Euler(4+27*v+5*Sin(t*14),lean*14+8*Sin(t*6),11*Sin(t*11));
            bool low=hp<.57f,critical=hp<.28f;
            if(skirts[0].gameObject.activeSelf==low)skirts[0].gameObject.SetActive(!low);
            if(skirts[1].gameObject.activeSelf==critical)skirts[1].gameObject.SetActive(!critical);
            if(tool==0){
                spin=Repeat(spin+dt*(153+strike*1346+61*v)*(1-wreck),360);
                arm.localRotation=Quaternion.Euler(-6*strike,spin,0);
            }else if(tool==1){
                arm.localRotation=Quaternion.Euler(Lerp(-59,8,Max(wreck,strike)),0,0);
                arm.localScale=P(1,1,1+.28f*strike);
            }
            else if(tool==2)arm.localRotation=Quaternion.Euler(21-74*strike,0,0);
            else if(tool==3){
                float z=1.898f+1.817f*strike;
                arm.localPosition=P(0,.81f,z);arm.localRotation=Quaternion.Euler(0,-19,-32*strike);
                arm.localScale=Vector3.one*(1.192f+.17f*strike);
                piston.localScale=P(1,1,z-1.414f);
            }else if(tool==4){
                spin=Repeat(spin+dt*(182+1351*strike)*(1-wreck),360);
                arm.localRotation=Quaternion.Euler(0,0,-spin);
                arm.localPosition=P(0,.796f,1.52f+.775f*strike);
            }else if(tool==5){
                spin=Repeat(spin+dt*(68+695*strike+36*v)*(1-wreck),360);
                arm.localRotation=Quaternion.Euler(0,spin,0);
                arm.localPosition=Y*(.503f+.072f*strike);
            }else if(tool==6){
                arm.localPosition=P(0,.837f+.103f*strike,1.833f+.281f*strike);
                arm.localRotation=Quaternion.Euler(-strike*12,0,0);
                bool arc=strike>.21f&&!ko;
                if(piston.gameObject.activeSelf!=arc)piston.gameObject.SetActive(arc);
                if(arc)piston.localScale=P(1,1+.48f*Sin(73*t),1+.052f*Sin(127*t));
            }else{
                float open=Lerp(16,-13,SmoothStep(0,1,strike));
                arm.localRotation=Quaternion.Euler(0,-open,0);
                piston.localRotation=Quaternion.Euler(0,open,0);
            }
            bool lit=boost>.055f&&!ko;
            if(flare.gameObject.activeSelf!=lit)flare.gameObject.SetActive(lit);
            if(lit&&kit==0){float stretch=boost*(.19f+.12f*Sin(t*36));flare.localScale=P(1,1,1+stretch);flare.localPosition=Z*1.33f*stretch;}
            if(lit&&kit==3){
                float wave=Repeat(t*5,1);
                flare.localScale=P(1+.23f*wave,1+.21f*wave,1);
                flare.localPosition=P(0,-.94f*.21f*wave,-.328f*wave);
            }else if(lit&&kit==4)flare.localPosition=P(0,.032f,-.032f)*Sin(t*31);
            else if(lit&&kit==5)flare.localPosition=Y*(.055f+.16f*Repeat(t*2,1));
            float light=Max(hit*.99f,wreck);
            if(light!=flash||light>0){
                flash=light;
                tint.SetColor(Tint,Color.Lerp(Color.white,new Color(.31f,.29f,.39f),wreck)+new Color(2.3f,.91f,.63f,0)*hit);
                foreach(var r in shell)if(r)r.SetPropertyBlock(tint);
            }
        }
        // Build the on-foot rig only on ejection. The chassis flash darkens the
        // abandoned seat, never the pilot, their equipment or the live fuse.
        Transform CleanPart(Press part,string name,Transform parent,Vector3 at,bool decal=false){
            var mesh=part.Finish(name);meshes.Add(mesh);
            var t=Fit(mesh,name,parent,at,false);
            if(decal)t.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
            return t;
        }
        static Color Lit(Color c){c.a=128f/255;return c;}
        void ExposeCell(){
            var b=new Press();
            var glow=Lit(new Color(1.42f,.82f,.13f));
            float h=style==3?1.85f:1.40f;
            b.Panel(O,P(1.49f,.84f,.85f),ink,.132f);
            b.Panel(O,P(1.32f,.91f,.88f),glow,.105f);
            // Dark lightning stamp on the lid. Project it onto the back too
            // so the battery can be picked out when chasing towards camera.
            for(int i=0;i<2;i++){
                Vector3 top=i==0?Y:-Z,up=i==0?Z:Y;
                Vector3 Point(float x,float y)=>top*.469f+X*x+up*y;
                b.Face(Point(-.34f,-.067f),Point(.14f,.356f),Point(.02f,.071f),top,ink,Point(.31f,.071f));
                b.Face(Point(.31f,.071f),Point(-.14f,-.352f),Point(-.02f,-.067f),top,ink,Point(-.34f,-.067f));
            }
            for(int s=-1;s<=1;s+=2){
                b.Tube(P(.52f*s,-.27f,0),P(.47f*s,.78f-h,.37f),.098f,rail);
                b.Disc(P(.48f*s,.44f,0),Y,.124f,.09f,ink,8);
                b.Disc(P(.48f*s,.53f,0),Y,.088f,.036f,s==1?red:edge,8);
                b.Panel(P(.68f*s,0,0),P(.11f,.93f,.92f),rail,.055f);
            }
            cell=CleanPart(b,"Hot battery",sprung,P(0,h,-1.5f));
            var v=new Press();
            for(int s=-1;s<=1;s+=2){
                var q=Quaternion.Euler(0,0,s*32);
                v.Panel(P(s*.267f,.16f,0),P(.81f,.37f,.078f),ink,.025f,0,0,q);
                v.Panel(P(s*.267f,.16f,0),P(.677f,.202f,.103f),glow,.025f,0,0,q);
            }
            arrow=CleanPart(v,"Battery locator",cell,O,true);
        }
        void BuildRunner(){
            runner=Mount(sprung.parent,"Ejected mouse",O);
            var suit=new Press();
            suit.Ball(P(0,.25f,0),P(.39f,.433f,.332f),coat);
            suit.Ball(P(0,.04f,0),P(.363f,.216f,.307f),ink);
            suit.Panel(P(0,.18f,.236f),P(.47f,.36f,.17f),tyre,.054f);
            suit.Panel(P(0,.057f,.333f),P(.229f,.135f,.057f),honey);
            for(int s=-1;s<=1;s+=2)
                suit.Tube(P(.248f*s,.521f,.117f),P(.145f*s,.129f,.314f),.048f,honey);
            hips=CleanPart(suit,"Pit overalls",runner,Y*.56f);
            var boot=new Press();
            boot.Tube(O,-Y*.352f,.143f,rail);
            boot.Panel(P(0,-.404f,.082f),P(.335f,.272f,.543f),ink,.096f);
            boot.Panel(P(0,-.495f,.08f),P(.35f,.103f,.555f),coat,.046f);
            boot.Panel(P(0,-.379f,.249f),P(.326f,.173f,.208f),edge,.067f);
            bootsL=CleanPart(boot,"Left boot",hips,-X*.196f);
            bootsR=Fit(bootsL.GetComponent<MeshFilter>().sharedMesh,"Right boot",hips,X*.196f,false);
            var t=new Press();
            var pink=C(0xf18590);
            Vector3 tip=O;
            for(int j=1;j<=9;j++){
                float u=j/9f;
                var curl=P(.38f*Sin(u*4),u*(1.7f*u-1),-u*1.21f);
                t.Tube(tip,curl,.078f-.052f*u,pink,6);
                tip=curl;
            }
            tail=CleanPart(t,"Tail",hips,P(0,.038f,-.24f));
            for(int s=-1;s<=1;s+=2){
                var a=new Press();
                Vector3 elbow=P(.161f*s,-.203f,.151f),fist=P(.175f*s,-.11f,.4f);
                a.Tube(O,elbow,.146f,coat);
                a.Tube(elbow,fist,.108f,ink);
                a.Tube(Vector3.Lerp(elbow,fist,.49f),fist,.122f,honey);
                a.Ball(fist,P(.158f,.164f,.17f),milk,10);
                a.Ball(fist+P(-s*.1f,.075f,.057f),Vector3.one*.079f,milk,8);
                if(s==1){
                    // Open-ended steel wrench. The outer faces make the jaws
                    // readable even at the widest overhead combat angle.
                    a.Panel(fist+Z*.47f,P(.21f,.143f,1.46f),alloy,.04f);
                    a.Panel(fist+Z*.64f,P(.115f,.15f,.728f),rail,.035f);
                    a.Panel(fist-Z*.15f,P(.24f,.183f,.41f),ink);
                    a.Panel(fist-Z*.306f,P(.257f,.191f,.074f),honey);
                    a.Panel(fist+Z*1.132f,P(.784f,.228f,.391f),edge,.102f);
                    a.Rivet(fist+Y*.109f+Z*1.115f,Y,.105f);
                    for(int j=-1;j<=1;j+=2){
                        a.Panel(fist+P(j*.328f,0,1.345f),P(.214f,.235f,.51f),edge,.068f,0,-.127f);
                        a.Panel(fist+P(j*.328f,0,1.489f),P(.201f,.244f,.071f),honey,.027f);
                    }
                }
                var joint=CleanPart(a,s<0?"Glove":"Spanner",hips,P(.297f*s,.452f,0));
                if(s<0)handL=joint;else handR=joint;
            }
            var ring=new Press();
            ring.Ring(O,Y,1.05f,0,.826f,0,ink,36);
            ring.Ring(O,Y,1,.008f,.88f,.008f,Lit(coat),36);
            ring.Face(P(-.24f,.012f,.947f),P(.24f,.012f,.947f),P(0,.012f,1.265f),Y,Lit(milk));
            locator=CleanPart(ring,"Footing",runner,O,true);
            var arc=new Press();
            for(int i=0;i<12;i++){
                float a=i/12f,b=(i+1)/12f;
                Vector3 Tip(float u,float r)=>Quaternion.Euler(0,u*86,0)*Z*r;
                arc.Face(Tip(a,1.76f),Tip(b,1.76f),Tip(b,1.76f-.255f*b),Y,Lit(i<9?coat:milk),Tip(a,1.76f-.255f*a));
            }
            sweep=CleanPart(arc,"Spanner sweep",hips,O,true);
        }
        public void LastStand(bool ejected,bool hunter,Vector3 footWorld,float yaw,float speed,float strike,float roll,float airborne,float dt){
            if(hunter&&!cell)ExposeCell();
            if(cell&&cell.gameObject.activeSelf!=hunter)cell.gameObject.SetActive(hunter);
            if(hunter){
                arrow.localPosition=Y*(1.10f+.122f*Sin(clock*9));
                // Always face the broadcast camera, even as the bot spins.
                arrow.rotation=Quaternion.Euler(51,0,0);
                arrow.localScale=Vector3.one*(1+.094f*Sin(clock*9));
            }
            if(!ejected){
                if(runner&&runner.gameObject.activeSelf){
                    // Pose writes the seated local transform before this call.
                    head.SetParent(sprung,false);
                    seated.gameObject.SetActive(true);
                    runner.gameObject.SetActive(false);
                }
                return;
            }
            if(!runner)BuildRunner();
            if(head.parent!=hips){
                seated.gameObject.SetActive(false);
                runner.gameObject.SetActive(true);
                head.SetParent(hips,false);
            }
            float run=Clamp01(speed/8),flight=Clamp01(airborne/.8f);
            gait=Repeat(gait+Clamp(dt,0,.1f)*Min(24,speed*3.9f),tau);
            float step=Sin(gait)*run,hop=Abs(step),tuck=Sin(PI*roll);
            float swing=SmoothStep(0,1,InverseLerp(.18f,.72f,strike));
            float recovery=SmoothStep(0,1,InverseLerp(.72f,1,strike));
            float windup=SmoothStep(0,1,InverseLerp(0,.18f,strike));
            float yawArm=42*windup-106*swing+64*recovery;
            runner.SetPositionAndRotation(footWorld,Quaternion.Euler(0,yaw,0));
            locator.localPosition=Y*(.067f-airborne);
            // Roll around the body's centre, not the contact point.
            float spin=SmoothStep(0,360,roll);
            var q=Quaternion.Euler(spin,0,0);
            hips.localPosition=Y*(1.05f+.094f*hop+.02f*Sin(clock*7)-.12f*tuck)-q*Y*.48f;
            hips.localRotation=q*Quaternion.Euler(10*run-17*flight,yawArm*.24f,-step*5+14*flight);
            head.localPosition=P(0,1.064f+.038f*hop-.168f*tuck,.035f+.04f*run);
            head.localRotation=Quaternion.Euler(-15-8*run-14*flight+29*tuck,-yawArm*.18f,step*6);
            head.localScale=Vector3.one*1.055f;
            if(scarf)scarf.localRotation=Quaternion.Euler(12+32*run+7*Sin(clock*16),11*Sin(gait),4*Sin(clock*9));
            bootsL.localRotation=Quaternion.Euler(49*step-53*tuck+24*flight,-9,-18*flight);
            bootsR.localRotation=Quaternion.Euler(-49*step-49*tuck-53*flight,9,18*flight);
            tail.localRotation=Quaternion.Euler(14*run+44*tuck,24*Sin(gait)+16*Sin(clock*6),0);
            handL.localRotation=Quaternion.Euler(32-39*step+44*tuck,-20-42*flight-yawArm*.42f,-18);
            // At the midpoint of the swing, the jaws cross the centreline
            // at battery height, even if the runner is pitched into a sprint.
            float contact=Sin(PI*strike);
            handR.localRotation=Quaternion.Euler(Lerp(-25+7*step,-15-10*run,contact)-25*flight+25*tuck,
                Lerp(15+yawArm,86,tuck),4);
            bool slash=strike>.27f&&strike<.78f;
            if(sweep.gameObject.activeSelf!=slash)sweep.gameObject.SetActive(slash);
            if(slash){
                sweep.localRotation=Quaternion.Euler(0,yawArm+10,0);
                sweep.localPosition=Y*.352f;
                sweep.localScale=Vector3.one*(1+.15f*Sin(PI*strike));
            }
        }
        public void Dispose(){
            foreach(var m in meshes)if(m)Object.Destroy(m);
            meshes.Clear();shell.Clear();
        }
    }
}
