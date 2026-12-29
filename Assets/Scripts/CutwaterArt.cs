using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Regatta
{
    // Four navigable sea caves. X points out from the arena, Z follows the
    // current. Render and contact surfaces use the same local cross sections.
    internal static class CutwaterArt
    {
        internal static void Build(Course c, bool bath, PhysicsMaterial bank, List<Mesh> solids)
        {
            int index=0;
            foreach(var centre in SeaLanes.Cuts)
            {
                Vector3 right=centre.normalized, forward=Vector3.Cross(right,Vector3.up);
                var island=new GameObject("Sea arch "+(index+1),typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider));
                island.layer=Course.terrain;
                island.transform.SetParent(c.root,false);
                island.transform.SetPositionAndRotation(centre,Quaternion.LookRotation(forward));
                var model=new Mason(index++,bath);
                var art=model.Make(island.name);
                solids.Add(art);
                island.GetComponent<MeshFilter>().sharedMesh=art;
                var renderer=island.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=c.look.Solid;
                renderer.lightProbeUsage=LightProbeUsage.Off;
                renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                var collision=model.Contact(island.name+" hull");
                solids.Add(collision);
                var col=island.GetComponent<MeshCollider>();
                col.sharedMaterial=bank;
                col.sharedMesh=collision;
            }
        }

        sealed class Mason
        {
            const int Ink=0x142744, Brass=0xFFAD1A, Gold=0xFFE568, White=0xFFFCE4;
            const int Bark=0x8B4529, Rope=0xECA155;
            static readonly Vector3 X=Vector3.right, Y=Vector3.up, Z=Vector3.forward;
            readonly List<Vector3> point=new List<Vector3>(8704), normal=new List<Vector3>(8704);
            readonly List<Color32> color=new List<Color32>(8704);
            readonly List<int> tris=new List<int>(13056);
            readonly int id,accent,trim;
            readonly bool soap;
            int contactPoints,contactIndices;
            internal Mason(int index,bool bath){
                id=index;soap=bath;
                accent=(id&1)==0?0xFF5132:0x12DBBB;
                trim=(id&1)==0?0xBC3427:0x087D95;
            }
            static Vector3 P(float x,float y,float z=0)=>new Vector3(x,y,z);
            static Color32 Paint(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            void Face(Vector3 a,Vector3 b,Vector3 c,int rgb,Vector3? d=null,Vector3? n=null){
                int i=point.Count;
                Vector3 norm=n??Vector3.Cross(b-a,c-a).normalized;
                Color32 paint=Paint(rgb);
                void V(Vector3 v){point.Add(v);normal.Add(norm);color.Add(paint);}
                V(a);V(b);V(c);
                tris.Add(i);tris.Add(i+1);tris.Add(i+2);
                if(d.HasValue){
                    V(d.Value);tris.Add(i);tris.Add(i+2);tris.Add(i+3);
                }
            }
            // Sweep a stripe, tapered mast or carved spar between arbitrary pivots.
            void Rod(Vector3 a,Vector3 b,float r,int ink,float end=-1,int count=8){
                if(end<0)end=r;
                Vector3 axis=(b-a).normalized;
                Vector3 u=Vector3.Cross(Abs(axis.y)>.9f?Z:Y,axis).normalized;
                Vector3 v=Vector3.Cross(axis,u);
                Vector3 Ray(int i)=>u*Cos(i*2*PI/count)+v*Sin(i*2*PI/count);
                for(int i=0;i<count;i++){
                    var e=Ray(i);var f=Ray(i+1);
                    Face(a+e*r,a+f*r,b+f*end,ink,b+e*end);
                    Face(a,a+f*r,a+e*r,ink);
                    Face(b,b+e*end,b+f*end,ink);
                }
            }
            internal Mesh Make(string name){
                Stack(-1);Stack(1);Arch();
                // A single nonconvex static shell leaves the entire tunnel open.
                // Palm fronds, spray, flags and navigational marks are decorative.
                contactPoints=point.Count;contactIndices=tris.Count;
                for(int side=-1;side<=1;side+=2){
                    Shore(side);
                    if(Course.Theme==0){
                        Palm(P(side*21,13,side*2),side,side>0?7.5f:6.2f);
                        Palm(P(side*24,12.8f,-side*1.4f),side,4.4f);
                    }
                    Flag(P(side*15.7f,13.6f,-side*3.7f),side);
                    Signals(side);
                }
                // Turn the sign slightly off the sailing axis. It still reads
                // from both entrances and has a silhouette from midfield too.
                int start=point.Count;
                Crest();
                var turn=Quaternion.AngleAxis(31,Y);
                for(int i=start;i<point.Count;i++){
                    point[i]=turn*point[i];normal[i]=turn*normal[i];
                }
                var m=new Mesh{name=name};
                m.SetVertices(point);m.SetNormals(normal);m.SetColors(color);
                m.SetTriangles(tris,0,true);m.UploadMeshData(true);
                return m;
            }
            internal Mesh Contact(string name){
                var m=new Mesh{name=name};
                m.SetVertices(point,0,contactPoints);
                m.SetTriangles(tris,0,contactIndices,0,true);
                return m;
            }

            // Convex waterline with a sheer foot. Vary the bedding planes and
            // stone silhouettes above the splash line without narrowing the cut.
            void Stack(int side){
                const int N=16;
                var basePoint=X*(20*side);
                var previous=new Vector3[N];var ring=new Vector3[N];
                int layer=0;
                void Row(float h,float r,int tint,float rough){
                    if(Course.Theme==2){
                        rough=0;
                        tint=layer==2||layer==11?0x63FFFF:layer==4?0xFF55C2:
                            layer%2==0?0x393873:0x21315C;
                    }
                    if(Course.Theme==3)tint=layer==2||layer==11?0xFF692D:
                            layer==4?0xFFAD32:layer%2==0?0x5D324E:0x834141;
                    for(int j=0;j<N;j++){
                        float a=j*2*PI/N;
                        float wave=Sin(3*a+id+side)+.67f*Cos(5*a+layer);
                        float outward=r+rough*wave;
                        ring[j]=basePoint+P(Sin(a)*outward,h+rough*.71f*wave,Cos(a)*outward);
                    }
                    for(int j=0;j<N;j++){
                        int k=(j+1)%N;
                        if(layer==0)Face(basePoint+Y*h,ring[k],ring[j],tint);
                        else Face(previous[j],previous[k],ring[k],tint,ring[j]);
                    }
                    var swap=previous;previous=ring;ring=swap;layer++;
                }
                Row(-3,10.9f,Ink,0);
                Row(1.08f,10.9f,soap?0x298BAC:0x564359,0);
                Row(1.62f,10.67f,soap?0x87DAF4:0x916055,.12f);
                Row(3.7f,10.1f,soap?0xB5E9FA:0xC27755,.37f);
                Row(4,9.4f,soap?0xFAFFFF:0xF1AB67,.32f);
                Row(4.5f,9.65f,soap?trim:0x874353,.33f);
                Row(7.2f,9.85f,soap?accent:0xBB6451,.49f);
                Row(8.15f,9.2f,soap?White:0xE99864,.57f);
                Row(9.16f,8.46f,soap?0x8DD3F3:0xAC544B,.45f);
                Row(12.4f,7.36f,soap?0xC4F6FF:0xD88157,.7f);
                Row(12.92f,7.63f,soap?0x39B5C8:0x497F47,.38f);
                Row(13.55f,7.38f,soap?0xE6FBFF:0x79BD37,.25f);
                int top=Course.Theme==2?0x425092:Course.Theme==3?0x803935:soap?White:0xB0D93B;
                Row(14,6,top,0);
                for(int j=0;j<N;j++)Face(basePoint+Y*14,previous[j],previous[(j+1)%N],top);
            }
            void Arch(){
                // The ceiling rises from 10.9 at the haunches to 13.8 at the
                // keystone. Ends are capped where the ledges meet the stacks.
                var last=new Vector3[8];
                var section=new Vector3[8];
                int[] palette=soap?new[]{0x5195C7,0x87D7F3,0xCCEFFE,0xFFFFFF,0xF4FFFF,0xFFFFFF,0xCCEFFE,0x87D7F3}
                    :new[]{0x6D4255,0x99534E,0xD1784B,0xF8B967,0xC5D745,0xF8B967,0xD1784B,0x99534E};
                if(Course.Theme==2)palette=new[]{0x292963,0x64EFFF,0x363D78,0xEF54BE,0x362061,0xEF54BE,0x363D78,0x64EFFF};
                if(Course.Theme==3)palette=new[]{0x543548,0xC85432,0x733B4E,0xFF9036,0x903D3F,0xFF9036,0x733B4E,0xC85432};
                for(int i=-6;i<=6;i++){
                    float x=i*2.5f,y=13.8f-.032f*x*x,h=18.4f-.018f*x*x;
                    float d=5.7f+.54f*Sin(i*1.89f+id)+.13f*Abs(x);
                    section[0]=P(x,y,-d+1.8f);
                    section[1]=P(x,y,d-1.8f);
                    section[2]=P(x,y+1.4f,d);
                    section[3]=P(x,h-.75f,d-.6f);
                    section[4]=P(x,h,d-1.46f);
                    section[5]=P(x,h,-d+1.46f);
                    section[6]=P(x,h-.75f,-d+.6f);
                    section[7]=P(x,y+1.4f,-d);
                    if(i>-6)for(int j=0;j<8;j++){
                        int k=(j+1)%8;
                        Face(last[j],section[j],section[k],palette[j],last[k]);
                    }
                    if(Abs(i)==6)for(int j=1;j<7;j++){
                        if(i>0)Face(section[0],section[j+1],section[j],palette[2]);
                        else Face(section[0],section[j],section[j+1],palette[2]);
                    }
                    var swap=last;last=section;section=swap;
                }
            }

            void Shore(int side){
                var pivot=X*(20*side);
                for(int j=0;j<36;j++){
                    float a=j*10,b=a+9.5f,edge=11.25f+.36f*Cos(j*1.84f);
                    Vector3 Spume(float angle,float r)=>pivot+Course.Dir(angle)*r+Y*.107f;
                    Face(Spume(a,10.65f),Spume(b,10.65f),Spume(b,edge),0xBDFFFF,Spume(a,edge+.18f),Y);
                    if(j%3!=0){
                        Face(Spume(a+2,edge+.24f),Spume(b,edge+.25f),Spume(a+3,edge+.55f),White,null,Y);
                    }
                }
            }
            void Palm(Vector3 basePoint,int side,float h){
                Vector3 Trunk(float t)=>basePoint+P(side*h*(t*.66f-t*t*.31f),h*t,h*Sin(t*2)*.17f);
                for(int i=0;i<6;i++)
                    Rod(Trunk(i/6f),Trunk((i+1)/6f),h*(.066f-i*.005f),i%2==0?Bark:Rope,h*(.056f-i*.005f),6);
                Vector3 top=Trunk(1);
                for(int i=0;i<9;i++){
                    var f=Course.Dir(i*138+side*35);var across=Vector3.Cross(Y,f);
                    float tilt=i%2==0?.24f:.48f;
                    Vector3 Leaf(float t,float s)=>top+h*(f*(t*.75f)+Y*(tilt*Sin(t*2.1f)-t*t*.52f)
                        +(across*s*.137f-Y*Abs(s)*.067f)*Sin(t*PI));
                    for(int k=-1;k<=1;k+=2){
                        int paint=k<0?0x158B69:i%2==0?0x6ECB3C:0xA9DB49;
                        var n=(Y-across*k*.5f+f*.36f).normalized;
                        Face(top,Leaf(.3f,0),Leaf(.3f,k),paint,null,n);
                        Face(Leaf(.3f,k),Leaf(.3f,0),Leaf(.72f,0),paint,Leaf(.72f,k),n);
                        Face(Leaf(.72f,k),Leaf(.72f,0),Leaf(1,0),paint,null,n);
                    }
                }
            }
            void Flag(Vector3 p,int side){
                Rod(p,p+Y*7,.16f,Ink);
                Rod(p+Y*6.86f,p+Y*7.24f,.26f,Gold);
                Vector3 Cloth(float u,float v)=>p+P(side*(u*5-1.35f*Max(0,4*u-3)*(1-Abs(v))),
                    5.25f+1.4f*v+.24f*Sin(u*PI*1.6f)-.35f*u,.49f*Sin(u*9));
                for(int i=0;i<8;i++){
                    for(int s=-1;s<=1;s+=2){
                        float a=i/8f,b=(i+1)/8f;
                        Face(Cloth(a,s),Cloth(a,0),Cloth(b,0),i==1?Gold:i==2?White:accent,Cloth(b,s),Z);
                    }
                }
            }
            void Signals(int entrance){
                // Opposed arrows inset in lacquered sign boards. Both sides
                // point into navigable water, independent of travel direction.
                for(int s=-1;s<=1;s+=2){
                    Vector3 f=P(-s*.68f,0,entrance*.73f),r=P(s*.73f,0,entrance*.68f);
                    Vector3 o=X*(s*20)+f*11.14f+Y*5.74f;
                    Vector3 L(float x,float y,float z)=>o+r*x+Y*y+f*z;
                    void Panel(float e,float h,float z,int tint){
                        Face(L(-e,-h,z),L(-e,h,z),L(e,h,z),tint,L(e,-h,z),f);
                    }
                    for(int j=-1;j<=1;j+=2){
                        Rod(L(j*2.5f,-4.74f,-.42f),L(j*2.5f,2.7f,-.42f),.22f,Bark);
                        Rod(L(j*2.5f,2.35f,-.42f),L(j*2.5f,2.73f,-.42f),.28f,Gold);
                    }
                    Panel(3.65f,2.2f,-.43f,Ink);
                    Panel(3.48f,2.04f,-.38f,accent);
                    Panel(3.31f,1.87f,-.31f,Ink);
                    for(int i=-1;i<=1;i++){
                        float x=1.89f*i;
                        for(int k=-1;k<=1;k+=2)
                            Face(L(x-1.11f,0,-.19f),L(x-.17f,0,-.19f),L(x+1.05f,k*1.47f,-.19f),i<0?Gold:White,L(x+.11f,k*1.47f,-.19f),f);
                    }
                }
                // A scalloped swag of signal pennants frames the crown without
                // obscuring the passage or lowering the playable lintel.
                Vector3 Line(int i)=>P(i*1.62f,14.55f+.038f*i*i,entrance*7.23f);
                for(int s=-1;s<=1;s+=2)
                    Rod(Line(7*s),P(18*s,12.24f,entrance*3.5f),.09f,Ink,-1,5);
                for(int i=-7;i<7;i++){
                    var a=Line(i);var b=Line(i+1);
                    Rod(a,b,.075f,Ink,-1,4);
                    Face(a,b,(a+b)*.5f-Y*1.18f,(i+7)%3==0?accent:i%2==0?Gold:White,null,Z*entrance);
                }
            }

            // These four distinct silhouettes give the player a compass even
            // when the radar is hidden by split-screen play.
            void Crest(){
                float h=18.5f;
                Rod(Y*17.8f,Y*h,4.25f,Ink,3.94f,12);
                Rod(Y*h,Y*18.92f,3.94f,Brass,3.77f,12);
                Rod(Y*18.92f,Y*19.23f,3.77f,trim,3.58f,12);
                if(id==0){
                    // A broad striped tower, exterior gallery and glazed lantern.
                    for(int i=0;i<4;i++)
                        Rod(Y*(19.2f+i*1.9f),Y*(21.1f+i*1.9f),3.11f-i*.27f,i%2==0?accent:White,2.84f-i*.27f,12);
                    Rod(Y*26.8f,Y*27.31f,2.08f,Ink,3.12f,12);
                    Rod(Y*27.31f,Y*27.58f,3.12f,Gold,-1,12);
                    Rod(Y*27.58f,Y*30.73f,1.68f,0xFFEE8B,-1,10);
                    for(int i=0;i<10;i++){
                        var a=Course.Dir(i*36);var b=Course.Dir(i*36+36);
                        Rod(a*1.68f+Y*27.55f,a*1.68f+Y*30.75f,.113f,Ink,-1,5);
                        Rod(a*2.82f+Y*27.55f,a*2.82f+Y*28.54f,.083f,Ink,-1,5);
                        Rod(a*2.82f+Y*28.54f,b*2.82f+Y*28.54f,.089f,Ink,-1,5);
                    }
                    Rod(Y*30.71f,Y*31.06f,2.37f,Ink,-1,12);
                    Rod(Y*31.06f,Y*32.94f,2.36f,accent,.28f,12);
                    Rod(Y*32.94f,Y*33.64f,.34f,Gold);
                    return;
                }
                Vector3 hub=Y*25.5f;
                Rod(Y*19.17f,hub,.91f,trim,.72f);
                if(id==1){
                    // Gilded compass rose with a long north point.
                    Rod(hub-Z*.55f,hub+Z*.55f,5.57f,Ink,-1,24);
                    for(int side=-1;side<=1;side+=2){
                        Vector3 f=Z*side;
                        Rod(hub+f*.55f,hub+f*.69f,5.25f,Brass,-1,24);
                        Rod(hub+f*.69f,hub+f*.76f,4.71f,Ink,-1,24);
                        for(int i=0;i<8;i++){
                            var q=Quaternion.AngleAxis(i*45,Z);
                            var tip=hub+f*.84f+q*Y*(i==0?7.05f:i%2==0?5.9f:3.98f);
                            var pivot=hub+f*1.6f;
                            var edge=hub+f*.85f+q*Y*1.57f;
                            for(int j=-1;j<=1;j+=2)
                                Face(tip,pivot,edge+q*X*(j*(i%2==0?.94f:.56f)),j<0?White:i==0?accent:Brass,null,(f-q*X*j*.47f).normalized);
                        }
                        Rod(hub+f*1.19f,hub+f*1.8f,.75f,accent,.58f);
                    }
                }
                if(id==2){
                    // Four canvas sails, with separate ribs and yellow tips.
                    Rod(Y*19.22f,hub,2.79f,White,1.76f,12);
                    Rod(hub,hub+Y*2.14f,2.31f,accent,.12f,12);
                    Rod(hub-Z*2.83f,hub+Z*2.83f,.64f,Brass);
                    for(int side=-1;side<=1;side+=2){
                        var f=Z*side;
                        for(int j=0;j<4;j++){
                            var q=Quaternion.AngleAxis(28+90*j,Z);
                            Vector3 Sail(float x,float y)=>hub+f*(2.62f+x*.3f)+q*P(x,y);
                            Rod(Sail(0,.26f),Sail(0,7.34f),.177f,Bark);
                            for(int i=0;i<4;i++){
                                float a=1.68f+i*1.35f,b=a+1.35f;
                                Face(Sail(0,a),Sail(0,b),Sail(b*.31f,b),i==3?Gold:i%2==0?accent:White,Sail(a*.31f,a),f);
                                Rod(Sail(0,a),Sail(a*.31f,a),.069f,Bark,-1,4);
                            }
                        }
                    }
                }
                if(id==3){
                    // Stock anchor with flukes rising from a curved crown.
                    for(int side=-1;side<=1;side+=2){
                        Vector3 a=Y*21.2f,b=P(side*3.51f,22.05f),c=P(side*5.21f,24.53f);
                        Rod(a,b,.97f,trim);Rod(b,c,.92f,trim);
                        Rod(c,c+P(side*.73f,1.95f),1.68f,Brass,.09f,5);
                    }
                    Rod(Y*21,Y*30.4f,1.04f,accent,.77f);
                    Rod(P(-4,28),P(4,28),.66f,Ink);
                    for(int j=0;j<12;j++){
                        Vector3 Eye(int k)=>Y*32.1f+Quaternion.AngleAxis(k*30,Z)*Y*1.62f;
                        Rod(Eye(j),Eye(j+1),.53f,Brass,-1,6);
                    }
                }
            }
        }
    }
}
