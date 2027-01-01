using UnityEngine;
using static UnityEngine.Mathf;

namespace Regatta
{
    public static class RivetPi
    {
        // The catalogue goggles are baked into the face. Give Pi a complete
        // portrait on the same joint so the glasses follow every head turn.
        static Mesh portrait;
        public static void Dress(Transform driver,Material solid)
        {
            if(!portrait)portrait=Shipwright.MakePi();
            driver.GetComponent<MeshFilter>().sharedMesh=portrait;
            driver.GetComponent<MeshRenderer>().sharedMaterial=solid;
            var pin=driver.Find("Shipyard");
            if(pin)pin.gameObject.SetActive(false);
        }
    }

    public static partial class Shipwright
    {
        internal static Mesh MakePi()
        {
            var shop=new Builder();
            shop.Professor();
            return shop.Finish("Pi / arithmetic department");
        }

        sealed partial class Builder
        {
            static readonly Color board=Paint(0x115650),coat=Paint(0x277e7c),cream=Paint(0xffebc8),
                cloud=Paint(0xe0f4ee),sky=Paint(0xa1c8da),rim=Paint(0x10142a),jade=Paint(0x4bdabe);
            static Vector3 At(float x,float y,float z)=>new Vector3(x,y,z);

            // Elliptical forms share vertices between adjacent parallels.
            void Orb(Vector3 center,Vector3 scale,Color c,int sides=16,Quaternion? tilt=null)
            {
                var rot=tilt??Quaternion.identity;
                int rows=sides/2;
                for(int j=0;j<=rows;j++){
                    float v=PI*((float)j/rows-.5f);
                    int row=pos.Count;
                    for(int i=0;i<sides;i++){
                        float u=tau*i/sides;
                        var q=At(Sin(u)*Cos(v),Sin(v),Cos(u)*Cos(v));
                        var n=At(q.x/scale.x,q.y/scale.y,q.z/scale.z).normalized;
                        Vertex(center+rot*Vector3.Scale(q,scale),rot*n,c);
                        if(j==0)continue;
                        int a=row+i,b=row+(i+1)%sides;
                        if(j<rows){triangles.Add(a-sides);triangles.Add(b);triangles.Add(a);}
                        if(j>1){triangles.Add(a-sides);triangles.Add(b-sides);triangles.Add(b);}
                    }
                }
            }

            // Sweep a lock through a quadratic arc. The pointed ends give
            // the white mane its silhouette in the overhead arena view.
            void Lock(Vector3 root,Vector3 bend,Vector3 tip,float radius,Color color)
            {
                Vector3 side=Vector3.Cross(bend-root,tip-bend).normalized;
                for(int i=0;i<5;i++){
                    float t=i*.2f;
                    var a=Vector3.Lerp(root,bend,t);
                    var b=Vector3.Lerp(bend,tip,t);
                    var center=Vector3.Lerp(a,b,t);
                    var other=Vector3.Cross(side,b-a).normalized;
                    for(int k=0;k<8;k++){
                        float angle=tau*k/8;
                        var n=side*Cos(angle)+other*Sin(angle);
                        Vertex(center+n*(radius*(1-t*t)),n,Color.Lerp(color,Color.white,t*.62f));
                    }
                }
                int end=pos.Count;
                Vertex(tip,(tip-bend).normalized,Color.white);
                for(int i=end-40;i<end;i++){
                    int j=i+1-((i+1-(end-40))%8==0?8:0);
                    triangles.Add(i);triangles.Add(j);triangles.Add(i+8<end?i+8:end);
                    if(i+8<end){triangles.Add(j);triangles.Add(j+8);triangles.Add(i+8);}
                }
            }

            void Spectacle(int s)
            {
                var o=At(.242f*s,.067f,.535f);
                var tilt=Quaternion.Euler(-9,19*s,0);
                Vector3 Q(float x,float y,float z)=>o+tilt*At(x,y,z);
                var front=tilt*Vector3.forward;
                void Band(float r0,float d0,float r1,float d1,Color paint){
                    for(int i=0;i<24;i++){
                        var a=tilt*Radial(i*tau/24);
                        var b=tilt*Radial((i+1)*tau/24);
                        Face(o+a*r0+front*d0,o+b*r0+front*d0,o+b*r1+front*d1,
                            (a+b)*(.5f*(d1-d0))+front*(r0-r1),paint,o+a*r1+front*d1);
                    }
                }
                Orb(o,At(.211f,.21f,.079f),Paint(0xfff9de),20,tilt);
                var iris=Q(-s*.021f,.006f,.074f);
                Orb(iris,At(.101f,.139f,.036f),board,16,tilt);
                Orb(iris+front*.019f,At(.086f,.126f,.036f),rim,16,tilt);
                Orb(iris+tilt*At(.025f,.05f,.052f),At(.033f,.036f,.016f),hot,10,tilt);
                Orb(iris+tilt*At(-.025f,-.067f,.049f),At(.012f,.012f,.009f),aqua,8,tilt);
                Band(.184f,-.037f,.231f,-.037f,rim);
                Band(.231f,-.037f,.231f,.03f,ink);
                Band(.231f,.03f,.217f,.054f,rim);
                Band(.217f,.054f,.186f,.054f,rim);
                Band(.186f,.054f,.181f,.041f,jade);
                Band(.181f,.041f,.184f,-.037f,board);
                var hinge=Q(s*.222f,.017f,.002f);
                Rod(hinge,At(s*.578f,.13f,.015f),.031f,rim);
                Orb(hinge,At(.049f,.045f,.043f),brass,10);
                Orb(hinge+front*.03f,At(.023f,.025f,.021f),gold,8);
                Lock(At(s*.067f,.285f,.457f),At(s*.191f,.414f,.436f),At(s*.428f,.273f,.369f),.054f,cloud);
            }

            void Badge(Vector3 p,Quaternion angle)
            {
                var n=angle*Vector3.forward;
                void Layer(float a,float b,float r,Color tint)=>Rod(p+n*a,p+n*b,r,tint,24,true);
                Layer(-.062f,.001f,.185f,ink);
                Layer(0,.024f,.176f,honey);
                Layer(.021f,.033f,.146f,board);
                Vector3 Mark(float x,float y)=>p+angle*At(x,y,.041f);
                void Line(float x,float y,float u,float v)=>Rod(Mark(x,y),Mark(u,v),.022f,hot,8,true);
                // A raised lowercase pi with a short swept foot.
                Line(-.104f,.062f,.085f,.062f);
                Line(.078f,.062f,.105f,.028f);
                Line(.05f,.061f,.066f,-.087f);
                Line(-.043f,.061f,-.038f,-.064f);
                Line(-.037f,-.059f,-.084f,-.082f);
            }

            public void Professor()
            {
                Orb(Vector3.zero,At(.592f,.564f,.538f),coat,24);
                Orb(At(0,-.27f,.445f),At(.239f,.143f,.139f),Paint(0x641e39));
                Orb(At(0,-.331f,.528f),At(.134f,.041f,.056f),Paint(0xf35e71));
                for(int s=-1;s<=1;s+=2){
                    var ear=At(s*.577f,.346f,-.009f);
                    var turn=Quaternion.Euler(-7,28*s,10*s);
                    Orb(ear,At(.387f,.42f,.156f),ink,20,turn);
                    Orb(ear+turn*At(0,0,-.042f),At(.357f,.394f,.146f),coat,18,turn);
                    Orb(ear+turn*At(0,0,.076f),At(.313f,.353f,.113f),Paint(0xffa185),18,turn);
                    Orb(ear+turn*At(0,-.046f,.12f),At(.246f,.278f,.086f),Paint(0xd9596a),16,turn);
                    if(s>0)Badge(ear+turn*At(.11f,.007f,.186f),Quaternion.Euler(-14,39,0));
                    Orb(At(.246f*s,-.215f,.308f),At(.252f,.219f,.214f),cream);
                    Orb(At(.069f*s,-.268f,.55f),At(.066f,.091f,.054f),Color.white,12);
                    for(int j=0;j<2;j++){
                        var w=At(.287f*s,-.197f,.494f);
                        Rod(w,At(.751f*s,-.302f+.171f*j,.62f),.01f,ink,5);
                    }
                    Spectacle(s);
                }
                Orb(At(0,-.161f,.537f),At(.204f,.121f,.27f),coat);
                Orb(At(0,-.083f,.801f),At(.136f,.091f,.107f),Paint(0xe64b59));
                Orb(At(.037f,-.039f,.881f),At(.039f,.019f,.018f),Paint(0xffcaa0),10);
                Rod(At(-.064f,.076f,.634f),At(.064f,.076f,.634f),.024f,honey,10,true);

                // A pencil tucked behind the far ear, clear of the spectacles.
                var point=At(-.487f,.168f,.092f);
                var shaft=At(-.452f,.892f,-.093f).normalized;
                Vector3 Pen(float d)=>point+shaft*d;
                Rod(point,Pen(.771f),.048f,honey,6,true);
                Rod(Pen(.708f),Pen(.779f),.052f,silver,10,true);
                Rod(Pen(.774f),Pen(.873f),.048f,Paint(0xf5566a),10,true);

                Orb(At(0,.393f,-.11f),At(.515f,.293f,.441f),sky,18);
                for(int s=-1;s<=1;s+=2){
                    Lock(At(s*.31f,.26f,-.362f),At(s*.557f,.326f,-.465f),At(s*.729f,.117f,-.413f),.16f,sky);
                    Lock(At(s*.23f,.413f,-.277f),At(s*.559f,.573f,-.412f),At(s*.853f,.435f,-.343f),.192f,cloud);
                    Lock(At(s*.252f,.393f,-.119f),At(s*.432f,.771f,-.24f),At(s*.605f,.845f,-.409f),.175f,cloud);
                }
                Lock(At(.25f,.421f,.103f),At(.327f,.739f,.114f),At(.088f,.927f,-.189f),.174f,cloud);
                Lock(At(-.219f,.452f,.096f),At(-.404f,.622f,.127f),At(-.393f,.887f,-.142f),.176f,cloud);
                Lock(At(.002f,.475f,.188f),At(-.109f,.797f,.148f),At(-.037f,.99f,-.213f),.203f,Color.white);
            }
        }
    }
}
