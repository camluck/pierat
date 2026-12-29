using UnityEngine;
using static UnityEngine.Mathf;

namespace Regatta
{
    public static partial class Shipwright
    {
        sealed partial class Builder
        {
            static readonly Color red=Paint(0xf34138),mint=Paint(0x14dfac),lilac=Paint(0x9952e3);

            // The luggage well and the glove pivots stay free. The side pods
            // bracket the hull below the deck and sweep up behind the pilot.
            void Speedster(int s,Color paint)
            {
                var outboard=right*s;
                Vector3 Point(float z,float w,float h){
                    float bow=Max(0,z)/1.87f;
                    float edge=1.28f-.63f*bow*bow;
                    return new Vector3(s*(edge+w*(1-.72f*bow)),h+.08f*bow,z);
                }
                void Stripe(float a,float b,Color c){
                    Vector3 P(float z,float w,float h)=>Point(z,w,h);
                    Face(P(a,-.24f,.29f),P(a,.16f,.23f),P(b,.16f,.23f),-up,ink,P(b,-.24f,.29f));
                    Face(P(a,.16f,.23f),P(a,.23f,.36f),P(b,.23f,.36f),outboard,indigo,P(b,.16f,.23f));
                    Face(P(a,.23f,.36f),P(a,.22f,.63f),P(b,.22f,.63f),outboard,c,P(b,.23f,.36f));
                    Face(P(a,.22f,.63f),P(a,.10f,.74f),P(b,.10f,.74f),up,c,P(b,.22f,.63f));
                    Face(P(a,.10f,.74f),P(a,-.24f,.61f),P(b,-.24f,.61f),up,c,P(b,.10f,.74f));
                    Rod(P(a,.234f,.36f),P(b,.234f,.36f),.019f,aqua,5);
                }
                Stripe(-1.76f,-1.59f,ink);
                Stripe(-1.59f,-.96f,paint);
                Stripe(-.96f,-.88f,indigo);
                Stripe(-.88f,-.68f,ivory);
                Stripe(-.68f,-.58f,indigo);
                Stripe(-.58f,-.47f,ivory);
                Stripe(-.47f,0,paint);
                for(int i=0;i<5;i++)Stripe(i*.34f,(i+1)*.34f,paint);
                void Cap(float z,Vector3 n){
                    var o=Point(z,-.24f,.29f);
                    var a=Point(z,.16f,.23f);var b=Point(z,.23f,.36f);var c=Point(z,.22f,.63f);
                    var d=Point(z,.10f,.74f);var e=Point(z,-.24f,.61f);
                    Face(o,a,b,n,ink,c);Face(o,c,d,n,indigo,e);
                }
                Cap(-1.76f,aft);Cap(1.7f,-aft);
                var pod=Point(-1.76f,0,.48f);
                Rim(pod,.232f,0,.224f,.064f,steel,12);
                Rim(pod,.224f,.064f,.182f,.085f,ivory,12);
                Rim(pod,.182f,.085f,.158f,.074f,ink,12);
                Rim(pod,.158f,.074f,.126f,.061f,aqua,12);
                Rim(pod,.126f,.061f,0,.051f,hot,12);

                // Splayed blades with a checker stripe across both faces.
                // Recessed trailing edges carry an illuminated light strip.
                Vector3 Blade(float t,float chord,float side){
                    float x=1.19f+t*.45f+side*(.102f-.065f*t)+chord*(.12f+.035f*t);
                    float z=-.68f-1.33f*t-chord*(1.04f-.65f*t);
                    return new Vector3(s*x,.56f+1.15f*t,z);
                }
                void Panel(float a,float b,int steps,Color c,bool flip=false){
                    for(int k=0;k<steps;k++){
                        float u=(float)k/steps,v=(k+1f)/steps;
                        Color tone=steps==1?c:((k%2==0)^flip)?ivory:ink;
                        for(int j=-1;j<=1;j+=2)
                            Face(Blade(a,u,j),Blade(a,v,j),Blade(b,v,j),outboard*j,tone,Blade(b,u,j));
                    }
                    Face(Blade(a,0,-1),Blade(a,0,1),Blade(b,0,1),-aft,c,Blade(b,0,-1));
                    Face(Blade(a,1,-1),Blade(a,1,1),Blade(b,1,1),aft,ink,Blade(b,1,-1));
                }
                Panel(0,.23f,1,indigo);Panel(.23f,.62f,1,paint);
                Panel(.62f,.73f,4,ivory);Panel(.73f,.84f,4,ivory,true);
                Panel(.84f,.965f,1,paint);Panel(.965f,1,1,ink);
                Face(Blade(1,0,-1),Blade(1,1,-1),Blade(1,1,1),up,ivory,Blade(1,0,1));
                Rod(Blade(.24f,1,0),Blade(.92f,1,0),.033f,aqua,7,true);
            }

            void Corsair(int s,Color paint)
            {
                var side=right*s;
                // Gold-edged gun deck and three dark bronze gun ports.
                for(int j=0;j<3;j++){
                    float angle=(j-1)*.42f;
                    var n=new Vector3(s*Cos(angle),0,Sin(angle)*.55f).normalized;
                    var o=new Vector3(s*1.226f*Cos(angle),.485f,2.2f*Sin(angle));
                    Rod(o-n*.092f,o+n*.064f,.203f,shadow,10,true);
                    Rod(o+n*.064f,o+n*.103f,.186f,gold,10,true);
                    Rod(o+n*.103f,o+n*.176f,.125f,steel,10,true);
                    Rod(o+n*.176f,o+n*.234f,.149f,brass,10,true);
                    Rod(o+n*.234f,o+n*.241f,.107f,ink,10,true);
                }
                // The ensigns face outward and aft to read from both the
                // lineup camera and the chase camera without covering the rat.
                var foot=new Vector3(s*.78f,.55f,-1.47f);
                var mast=new Vector3(s*1.04f,2.10f,-1.8f);
                Vector3 Along(float v)=>Vector3.LerpUnclamped(foot,mast,v);
                Rod(foot,mast,.054f,shadow,9,true);
                Rod(Along(.02f),Along(.18f),.104f,brass,9,true);
                Rod(Along(.2f),Along(.24f),.072f,gold,9,true);
                Rod(Along(.4f),Along(.45f),.088f,honey,9,true);
                Rod(Along(.95f),mast,.088f,honey,9,true);
                Bead(mast,new Vector3(.105f,.13f,.105f),gold);
                var axis=(side*.79f+aft*.55f).normalized;
                var normal=(side*(-.55f)+aft*.79f).normalized;
                Vector3 Sail(float u,float v){
                    float wave=Sin(5.5f*u);
                    float notch=Max(0,1-Abs(v-.5f)*2);
                    return Along(.445f+.49f*v)+axis*(.875f*u-.15f*notch*Pow(u,6))
                        +normal*(wave*.053f)+up*(wave*.055f-.052f*u);
                }
                void Band(float v,float w,Color col){
                    for(int k=0;k<10;k++){
                        float a=k*.1f,b=a+.1f;
                        Face(Sail(a,v),Sail(b,v),Sail(b,w),normal,col,Sail(a,w));
                    }
                }
                Band(0,.085f,paint);Band(.085f,.12f,gold);Band(.12f,.88f,ink);
                Band(.88f,.915f,gold);Band(.915f,1,paint);
                // The skull has the same round ears as the pilot. Embossed
                // on both sides of the silk so it remains visible head on.
                for(int sign=-1;sign<=1;sign+=2){
                    var f=normal*sign;
                    var o=Sail(.435f,.545f)+f*.083f;
                    void Disc(Vector3 p,float r,Color c)=>Rod(p,p+f*.016f,r,c,12,true);
                    for(int j=-1;j<=1;j+=2){
                        Disc(o+up*.115f+axis*(.134f*j),.075f,ivory);
                        Rod(o-up*.248f+axis*(.167f*j),o-up*.118f-axis*(.167f*j),.023f,ivory,6,true);
                    }
                    Disc(o,.153f,ivory);
                    for(int j=-1;j<=1;j+=2)Disc(o+axis*(.066f*j)+f*.018f,.042f,ink);
                }
            }

            // Squashed low-poly ellipsoids for the soft details. Each is
            // baked into the pilot's shared insignia mesh, including hats.
            void Bead(Vector3 p,Vector3 size,Color color)
            {
                Vector3 E(int a,int j){
                    float v=(j-3)*PI/6,u=a*tau/12;
                    return p+Vector3.Scale(new Vector3(Cos(u)*Cos(v),Sin(v),Sin(u)*Cos(v)),size);
                }
                for(int a=0;a<12;a++)for(int j=0;j<6;j++){
                    var l=E(a,j);var r=E(a+1,j);
                    var t=E(a+1,j+1);var q=E(a,j+1);
                    var hint=(l+r+t+q)*.25f-p;
                    if(j==0)Face(l,t,q,hint,color);
                    else if(j==5)Face(l,r,t,hint,color);
                    else Face(l,r,t,hint,color,q);
                }
            }

            // All pieces use the animated head joint, never a free-standing
            // object. The lower edge sits behind the existing flight goggles.
            public void Headgear(int rat)
            {
                var o=up*.52f+aft*.045f;
                switch(rat){
                    case 0:break; // Pip keeps the original aviator silhouette.
                    case 1:{
                        var axis=(up+right*.16f).normalized;
                        Rod(o-axis*.065f,o+axis*.085f,.363f,indigo,18,true);
                        Rod(o+axis*.066f,o+axis*.108f,.393f,honey,18,true);
                        Bead(o+axis*.19f,new Vector3(.422f,.19f,.36f),ivory);
                        var crest=o+axis*.175f-aft*.357f;
                        Bead(crest,new Vector3(.101f,.11f,.035f),indigo);
                        Bead(crest-aft*.033f,new Vector3(.06f,.064f,.017f),honey);
                        break;
                    }
                    case 2:{
                        var stem=o+up*.24f;
                        Rod(o,stem,.044f,teal,7);
                        for(int j=-1;j<=1;j+=2){
                            var a=stem+right*(.205f*j)+up*.13f;
                            var b=stem+right*(.383f*j)+up*(j==1?.294f:.209f);
                            var blade=new Vector3(-j*.096f,.113f,.023f);
                            var ridge=a-aft*.095f;
                            Face(stem,a+blade,b,-aft,mint,ridge);
                            Face(stem,a-blade,b,-aft,Paint(0x05a977),ridge);
                            Rod(stem,ridge,.018f,Paint(0xc6fe65),6);
                            Rod(ridge,b,.013f,Paint(0xc6fe65),6);
                        }
                        break;
                    }
                    case 3:{
                        for(int k=0;k<5;k++){
                            var p=o+aft*(k*.143f-.215f)-up*.055f;
                            var t=p+up*(.43f-.014f*(k-2)*(k-2))+aft*(.085f+.043f*k);
                            var a=p+right*.123f;var b=p-right*.123f;
                            var c=p-aft*.119f;var d=p+aft*.119f;
                            Face(a,c,t,right,honey);Face(a,d,t,right,red);
                            Face(b,c,t,-right,Paint(0xff831c));Face(b,d,t,-right,brass);
                        }
                        break;
                    }
                    case 4:{
                        var jewel=Paint(0xfd4387);
                        o+=up*.126f+right*.248f-aft*.14f;
                        for(int j=-1;j<=1;j+=2){
                            var tip=o+right*(.322f*j)+up*(.09f*j);
                            Bead(tip,new Vector3(.117f,.195f,.116f),jewel);
                            Rod(o,tip,.128f,jewel,9);
                            Bead(tip-aft*.094f+up*.063f,Vector3.one*.046f,ivory);
                        }
                        Bead(o,Vector3.one*.15f,Paint(0xad184f));
                        Bead(o-aft*.108f,Vector3.one*.092f,gold);
                        break;
                    }
                    case 5:{
                        Rod(o,o+up*.057f,.493f,indigo,24,true);
                        Rod(o+up*.055f,o+up*.086f,.498f,lilac,24,true);
                        var peak=o+up*.56f-right*.215f+aft*.141f;
                        for(int i=0;i<16;i++){
                            Vector3 Base(int n)=>o+up*.082f+YawAxis(n)*.353f;
                            Vector3 YawAxis(int n)=>new Vector3(Cos(tau*n/16),0,Sin(tau*n/16));
                            Vector3 Stripe(int n)=>Vector3.Lerp(Base(n),peak,.19f);
                            Face(Base(i),Base(i+1),Stripe(i+1),YawAxis(i),honey,Stripe(i));
                            Face(Stripe(i),Stripe(i+1),peak,YawAxis(i),i%4==0?lilac:Paint(0x6539b9));
                        }
                        Bead(peak,Vector3.one*.069f,gold);
                        break;
                    }
                    case 6:{
                        // A pair of little winged lightning crests.
                        for(int j=-1;j<=1;j+=2){
                            Vector3 P(float x,float y)=>o+right*(j*x)+up*y;
                            var a=P(.08f,-.034f);var b=P(.14f,.25f);
                            var c=P(.267f,.228f);var d=P(.43f,.496f);
                            var e=P(.382f,.112f);var f=P(.272f,.128f);var g=P(.22f,-.04f);
                            Face(a,b,c,-aft,gold,g);Face(g,c,f,-aft,honey);Face(c,d,e,-aft,gold,f);
                            Rod(a,b,.024f,red);Rod(b,c,.024f,red);Rod(c,d,.024f,red);
                            Rod(d,e,.024f,brass);Rod(e,f,.024f,brass);Rod(f,g,.024f,brass);
                        }
                        break;
                    }
                    case 7:{
                        // Slice of toast, butter and toasted edge.
                        o+=up*.179f;
                        var crust=Paint(0xb4571b);
                        var crumb=Paint(0xffdf99);
                        Vector3 P(float x,float y,float z)=>o+right*(x+.16f*y)+up*(y-.16f*x)-aft*z;
                        for(int side=-1;side<=1;side+=2){
                            var z=.08f*side;
                            Face(P(-.247f,-.235f,z),P(.247f,-.235f,z),P(.247f,.157f,z),-aft*side,crust,P(-.247f,.157f,z));
                            z+=.005f*side;
                            Face(P(-.199f,-.196f,z),P(.199f,-.196f,z),P(.199f,.155f,z),-aft*side,crumb,P(-.199f,.155f,z));
                            Face(P(-.105f,-.047f,z*1.18f),P(.049f,-.111f,z*1.18f),P(.102f,.036f,z*1.18f),-aft*side,honey,P(-.055f,.096f,z*1.18f));
                            var x=.247f*side;
                            Face(P(x,-.235f,-.08f),P(x,-.235f,.08f),P(x,.157f,.08f),right*side,crust,P(x,.157f,-.08f));
                        }
                        Bead(P(0,.151f,0),new Vector3(.293f,.136f,.096f),crust);
                        Bead(P(0,.143f,0),new Vector3(.237f,.099f,.108f),crumb);
                        break;
                    }
                }
            }
        }
    }
}
