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
        static readonly Vector3 X=Vector3.right,Y=Vector3.up,Z=Vector3.forward,O=Vector3.zero;
        static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
        const float tau=PI*2;
        readonly List<Mesh> meshes=new List<Mesh>();
        readonly List<MeshRenderer> shell=new List<MeshRenderer>();
        readonly MaterialPropertyBlock tint=new MaterialPropertyBlock();
        readonly Material solid;
        readonly Color coat,shade;
        readonly int style,tool,kit,no;
        readonly Transform sprung,head,scarf;
        readonly Transform[] wheels=new Transform[4],skirts=new Transform[2];
        Transform arm,piston,flare;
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
            // Seven segment numbers stamped on the rear panel.
            public void Digits(int value,Vector3 pos,Vector3 side,Vector3 up,float unit){
                int[] mask={63,6,91,79,102,109,125,7,127,111};
                for(int i=0;i<2;i++){
                    int code=mask[(i==0?value/10:value)%10];
                    var mid=pos+side*(unit*(i==0?-.74f:.74f));
                    for(int j=0;j<7;j++)if((code&(1<<j))!=0){
                        bool horizontal=j==0||j==3||j==6;
                        float x=horizontal?0:j==1||j==2?.5f:-.5f;
                        float y=j==6?0:j==0?1:j==3?-1:j==1||j==5?.5f:-.5f;
                        var p=mid+(side*x+up*y)*unit;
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
        Transform Fit(Mesh m,string label,Transform parent,Vector3 p){
            var t=Mount(parent,label,p);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
            var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=solid;
            r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            shell.Add(r);return t;
        }
        public RivetBotArt(Transform root,Material solid,int pilot,int chassis,int weapon,int utility,Color paint,int number){
            this.solid=solid;style=chassis;tool=weapon;kit=utility;no=Abs(number)%100;
            coat=paint;shade=Color.Lerp(ink,coat,.53f);clock=pilot*1.147f;
            sprung=Mount(root,"Suspension",O);
            // Import only the articulated mouse. The matching bandana and
            // headgear retain their mount offsets and shared catalogue meshes.
            var rig=Shipwright.Outfit(sprung,solid,pilot&7,0,0);
            head=rig.transform.Find("Head");head.SetParent(sprung,false);
            scarf=head.Find("Scarf");
            rig.SetActive(false);Object.Destroy(rig);
            BuildFrame();
            BuildDrive(root);
            BuildTool();
            Pose(0,0,0,0,0,1,false,false);
        }
        void BuildFrame(){
            var b=new Press();
            float h=style==1?.68f:style==0?.61f:.49f;
            float w=style==1?1.86f:1.65f;
            b.Panel(P(0,.34f,0),P(w,.31f,2.43f),tyre,.16f);
            b.Panel(P(0,h,-.04f),P(w,.49f,2.54f),shade,.15f);
            b.Panel(P(0,h+.13f,-.02f),P(w+.05f,.28f,2.49f),coat,.15f,style==2?-.082f:0);
            b.Panel(P(0,.835f,-.075f),P(1.27f,.17f,1.52f),ink,.19f);
            b.Panel(P(0,.9f,-.12f),P(1.12f,.1f,1.36f),rail,.16f);
            b.Panel(P(0,.97f,-.16f),P(.96f,.093f,1.15f),tyre,.21f);
            // Driver seat, contrast overalls, safety harness and hand grips.
            b.Panel(P(0,1.12f,-.62f),P(.87f,.62f,.25f),ink,.12f,.2f);
            b.Ball(P(0,1.19f,-.17f),P(.35f,.42f,.33f),C(0x232d54),16);
            for(int s=-1;s<=1;s+=2){
                var shoulder=P(.256f*s,1.36f,-.14f);
                var elbow=P(.409f*s,1.19f,.06f);
                var fist=P(.282f*s,1.285f,.31f);
                b.Tube(shoulder,elbow,.119f,coat);
                b.Ball(shoulder,Vector3.one*.126f,coat);
                b.Ball(elbow,Vector3.one*.106f,ink);
                b.Tube(elbow,fist,.084f,tyre);
                b.Tube(Vector3.Lerp(elbow,fist,.54f),Vector3.Lerp(elbow,fist,.73f),.096f,honey);
                b.Tube(P(s*.165f,1.45f,0),P(s*.09f,1.04f,.165f),.047f,honey,6);
                b.Tube(P(.32f*s,.94f,.38f),fist+Y*.114f,.038f,ink);
                b.Ball(fist+Y*.108f,Vector3.one*.062f,red,8);
                b.Ball(fist,P(.12f,.099f,.105f),milk);
                b.Ball(fist-X*(s*.079f)+Y*.053f,Vector3.one*.052f,milk,8);
                for(int j=-1;j<=1;j++)b.Ball(fist+P(0,j*.043f,.071f),P(.084f,.03f,.047f),milk,8);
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
                Armor(s,h);
            }
            b.Tube(P(-.46f,1.53f,-.73f),P(.46f,1.53f,-.73f),.065f,rail);
            b.Tube(P(-.302f,1.53f,-.73f),P(.302f,1.53f,-.73f),.081f,ink);
            b.Panel(P(0,h,-1.33f),P(.642f,.421f,.1f),ink,.051f);
            b.Digits(no,P(0,h,-1.386f),-X,Y,.139f);
            b.Panel(P(0,h+.069f,1.234f),P(1.614f,.263f,.236f),rail,.066f);
            for(int j=-3;j<=3;j++)b.Panel(P(j*.191f,h+.069f,1.354f),P(.106f,.18f,.048f),ink,.013f,0,0,Quaternion.Euler(0,0,-17));
            Part(b,"Rat rod",sprung,O);
        }
        void Armor(int s,float h){
            var a=new Press();
            float x=style==0?.862f:style==1?1.115f:1.012f;
            float y=style==0?h+.11f:style==1?h+.246f:h+.209f;
            float w=style==0?.546f:.666f;
            float z=style==0?.946f:style==1?2.65f:2.927f;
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
                    a.Panel(P(0,.234f+(.32f+j*.19f)*slope,.32f+j*.19f),P(.56f,.032f,.104f),j==0?ink:milk,.008f,slope,0,Quaternion.Euler(0,16*s,0));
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
            }else{
                b.Tube(o-Y*.237f,o+Y*.373f,.124f,rail);
                for(int j=0;j<4;j++){
                    b.Disc(o+Y*(j*.117f-.094f),Y,.172f,.085f,C(0xd14cff));
                    b.Disc(o+Y*(j*.117f-.133f),Y,.195f,.041f,edge);
                }
                b.Ball(o+Y*.418f,Vector3.one*.178f,new Color(1.19f,.632f,1.5f));
            }
            if(s<0)return;
            var a=new Press();
            for(int k=-1;k<=1;k+=2){
                var at=P(.372f*k,.94f,-1.06f);
                if(kit==0){
                    a.Ring(at,-Z,.184f,.21f,.093f,.92f,ice);
                    a.Ring(at,-Z,.093f,.92f,0,1.44f,milk);
                }else if(kit==1)a.Ball(at+Y*.424f,P(.085f,.12f,.085f),ice);
                else a.Ball(at+Y*.42f,P(.23f,.23f,.23f),ice);
            }
            flare=Part(a,"Overdrive",sprung,O);
        }
        void BuildDrive(Transform root){
            float r=style==0?.462f:style==1?.403f:.333f;
            float width=style==0?.502f:style==1?.449f:.406f;
            float x=style==0?.925f:style==1?1.1f:.991f;
            float z=style==0?.842f:style==1?.97f:.864f;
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
                if(style==1)continue;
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
            if(style!=1)return;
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
            }else{
                b.Tube(P(0,.81f,.74f),P(0,.81f,1.425f),.273f,rail,16);
                b.Disc(P(0,.81f,1.314f),Z,.324f,.124f,honey,16);
                var glove=RegattaArt.Make("weapon0",sprung,solid);
                arm=glove.transform.Find("Right");arm.SetParent(sprung,false);
                glove.SetActive(false);Object.Destroy(glove);
                c.Tube(O,Z,.072f,alloy);
                Vector3 Coil(float t)=>P(Cos(t*7*tau)*.163f,Sin(t*7*tau)*.163f,t);
                for(int i=0;i<56;i++)c.Tube(Coil(i/56f),Coil((i+1)/56f),.036f,honey,5);
                piston=Part(c,"Spring",sprung,P(0,.81f,1.414f));
            }
            Part(b,"Hardpoint",sprung,O);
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
            rotation=Repeat(rotation+speed*Rad2Deg*dt/(style==0?.462f:style==1?.403f:.333f),360);
            for(int j=0;j<4;j++)wheels[j].localRotation=Quaternion.Euler(rotation,style!=1&&j<2?lean*19:0,0);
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
            else{
                float z=1.898f+1.817f*strike;
                arm.localPosition=P(0,.81f,z);arm.localRotation=Quaternion.Euler(0,-19,-32*strike);
                arm.localScale=Vector3.one*(1.192f+.17f*strike);
                piston.localScale=P(1,1,z-1.414f);
            }
            bool lit=boost>.055f&&!ko;
            if(flare.gameObject.activeSelf!=lit)flare.gameObject.SetActive(lit);
            if(lit&&kit==0){float stretch=boost*(.19f+.12f*Sin(t*36));flare.localScale=P(1,1,1+stretch);flare.localPosition=Z*1.33f*stretch;}
            float light=Max(hit*.99f,wreck);
            if(light!=flash||light>0){
                flash=light;
                tint.SetColor(Tint,Color.Lerp(Color.white,new Color(.31f,.29f,.39f),wreck)+new Color(2.3f,.91f,.63f,0)*hit);
                foreach(var r in shell)if(r)r.SetPropertyBlock(tint);
            }
        }
        public void Dispose(){
            foreach(var m in meshes)if(m)Object.Destroy(m);
            meshes.Clear();shell.Clear();
        }
    }
}
