// Tub Trouble • a vitreous enamel bath with an inlaid wave frieze.
// All distances on the inner face are in world metres, including the reliefs.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Regatta
{
    public static class Porcelain
    {
        // Four independent arcs can be culled separately in split screen.
        // The CPU vertex buffers are discarded and rematches share these meshes.
        static readonly Mesh[][] banks = { new Mesh[4], new Mesh[4] };

        public static void Build(Transform parent, Material solid)
        {
            var arcs=banks[Course.Wide?1:0];
            for (int i=0; i<arcs.Length; i++)
            {
                if (!arcs[i]) arcs[i] = new Kiln().Fire(i);
                var piece = new GameObject(arcs[i].name, typeof(MeshFilter), typeof(MeshRenderer));
                piece.transform.SetParent(parent, false);
                piece.GetComponent<MeshFilter>().sharedMesh = arcs[i];
                var renderer = piece.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = solid;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        sealed class Kiln
        {
            readonly float R=Course.radius;
            const float Tau=2*PI;
            const int Milk=0xFFFEF2, Ice=0xDFFFFF, Ink=0x132847, Sea=0x069DB8,
                      Mango=0xFFBC1E, Coral=0xFF5244, Orange=0xFF7A25;
            readonly List<Vector3> points = new List<Vector3>(18000);
            readonly List<Vector3> normals = new List<Vector3>(18000);
            readonly List<Color32> colors = new List<Color32>(18000);
            readonly List<int> indices = new List<int>(98000);
            float azimuth;

            static Color32 Tint(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            static Vector3 Axis(float angle) => new Vector3(Sin(angle),0,Cos(angle));

            void Vertex(Vector3 p, Vector3 n, Color32 c)
            {
                points.Add(p); normals.Add(n); colors.Add(c);
            }

            // Connect the last pair of profile rings. An open interval is used
            // on the four wall arcs, a closed loop on the reliefs and toys.
            void Stitch(int n, bool open=false)
            {
                int start=points.Count-2*n;
                for (int j=0; j<(open?n-1:n); j++)
                {
                    int a=start+j, b=start+(j+1)%n;
                    indices.Add(a); indices.Add(a+n); indices.Add(b);
                    indices.Add(b); indices.Add(a+n); indices.Add(b+n);
                }
            }

            // +X follows the lip, Y is up and negative Z faces the racing area.
            // Wrap even small painted motifs around the true cylindrical surface.
            void Relief(Vector3 p, Vector3 n, Color32 color)
            {
                float a=azimuth+p.x/R, s=Sin(a), c=Cos(a);
                Vertex(new Vector3((R+p.z)*s,p.y,(R+p.z)*c),
                       new Vector3(c*n.x+s*n.z,n.y,c*n.z-s*n.x),color);
            }

            void Enamel(int sector)
            {
                // The straight portion follows the collision barrel precisely.
                // The upper quarter-round rolls away to join the outer tub at
                // the crown of its rim. The turquoise band is fired into it.
                const int N=128;
                bool first=true;
                void Row(float y, int rgb, float wave=0, float outset=0, float tilt=0)
                {
                    var tint=Tint(rgb);
                    float up=Sin(tilt*Deg2Rad), inward=Cos(tilt*Deg2Rad);
                    for (int i=0; i<=N; i++)
                    {
                        int tick=(sector*N+i+4*N-N/2)%(4*N);
                        float a=tick*(Tau/(4*N));
                        float swell=.35f*Sin(a*24)+.08f*Sin(a*48+.43f);
                        Vector3 d=Axis(a);
                        Vertex(d*(R+outset)+Vector3.up*(y+wave*swell),
                               Vector3.up*up-d*inward,tint);
                    }
                    if (!first) Stitch(N+1,true);
                    first=false;
                }

                Row(-3,0x3D95B5);
                Row(.82f,0x75CFDF);
                Row(1.42f,0xBCEEF8);
                Row(1.56f,0xBBEDF7);
                Row(1.59f,Sea);
                Row(1.88f,0x24C9CC);
                Row(1.92f,Ice);
                Row(3.3f,0xEFFCFF);
                Row(6.75f,Milk);
                Row(7.70f,0xE8FCFF);
                Row(7.75f,0x0876A8);
                Row(7.97f,0x118DB8);
                Row(8.01f,0x0AB6BF);
                Row(8.69f,0x16CAC6,1);
                Row(8.74f,0xDCFDFC,1);
                Row(9.06f,Milk,1);
                Row(9.11f,0x0FAEBE,1);
                Row(9.81f,0x4EDBD4);
                Row(9.86f,0x0E8AAA);
                Row(10.03f,0x0D8DAD);
                Row(10.07f,Ice);
                Row(10.43f,Milk);
                Row(10.47f,0xE89931);
                Row(10.66f,0xFFE581);
                Row(10.70f,0xC9E7EF);
                Row(11.15f,0xEAF8FD);
                Row(11.79f,0xF4FDFD,0,.065f,11);
                Row(12.44f,Milk,0,.28f,25);
                Row(13.09f,0xFFFFFF,0,.71f,41);
                Row(13.70f,0xFFFEF8,0,1.41f,55);
                Row(14.11f,0xFCFAF3,0,2.27f,70);
                Row(14.39f,Milk,0,3.46f,79);
                Row(14.67f,0xFFFFF5,0,5.49f,84);
                Row(14.97f,0xFFFDF5,0,8.14f,86);
                Row(15.15f,Milk,0,11.27f,89);
                Row(15.17f,Milk,0,14.20f,90);
                Row(14.67f,0xDEEAF8,0,16.86f,107);
            }

            // The meridians run along local X so a coloured band on a fish
            // wraps around its entire body. Normals use the inverse scale.
            void Oval(float x,float y,float z,float rx,float ry,float rz,int paint,
                      float roll=0,int steps=12,bool striped=false)
            {
                var centre=new Vector3(x,y,z);
                var rot=Quaternion.AngleAxis(roll,Vector3.forward);
                int rings=steps/2;
                // One vertex per pole keeps the little soap highlights cheap
                // and avoids submitting strips of zero-area triangles.
                int left=points.Count;
                Vector3 axis=rot*Vector3.right;
                Relief(centre-axis*rx,-axis,Tint(paint));
                for (int i=1; i<rings; i++)
                {
                    float a=(i/(float)rings-.5f)*PI;
                    float u=Sin(a), r=Cos(a);
                    var color=Tint(striped && (Abs(u-.20f)<.15f || Abs(u+.58f)<.11f)?Milk:paint);
                    for (int j=0; j<steps; j++)
                    {
                        float b=j*Tau/steps, v=r*Sin(b), w=r*Cos(b);
                        Vector3 p=new Vector3(u*rx,v*ry,w*rz);
                        Vector3 n=new Vector3(u/rx,v/ry,w/rz).normalized;
                        Relief(centre+rot*p,rot*n,color);
                    }
                    if (i>1) Stitch(steps);
                }
                int right=points.Count;
                Relief(centre+axis*rx,axis,Tint(paint));
                for (int j=0; j<steps; j++)
                {
                    int next=(j+1)%steps;
                    indices.Add(left); indices.Add(left+1+j); indices.Add(left+1+next);
                    indices.Add(right-steps+j); indices.Add(right); indices.Add(right-steps+next);
                }
            }

            // Recessed overflow grilles, with a cool reflected horizon in the
            // polished surround. Shallow profiles keep the chase lens clear.
            void Overflow()
            {
                const int segments=48;
                const float y=4.86f;
                bool first=true;
                void Bezel(float r,float depth,float tilt,int color,float shine)
                {
                    for (int j=0; j<segments; j++)
                    {
                        float a=j*Tau/segments;
                        var radial=new Vector3(Sin(a),Cos(a),0);
                        float streak=Pow(Max(0,Cos(2*a+1.43f)),8)*shine;
                        var c=Color32.Lerp(Tint(color),Tint(Milk),streak);
                        Relief(Vector3.up*y+radial*r-Vector3.forward*depth,
                               radial*Sin(tilt)-Vector3.forward*Cos(tilt),c);
                    }
                    if (!first) Stitch(segments);
                    first=false;
                }
                Bezel(.001f,.121f,0,0x82AFCC,.18f);
                Bezel(1.91f,.122f,0,0xBADFF1,.5f);
                Bezel(2.04f,.136f,-.68f,0x477B9D,.28f);
                Bezel(2.13f,.231f,-.91f,0x2C5474,.44f);
                Bezel(2.24f,.282f,-.31f,Milk,1);
                Bezel(2.43f,.296f,.09f,0xC9EEFF,1);
                Bezel(2.57f,.248f,.52f,0x84ABCB,.92f);
                Bezel(2.68f,.151f,1,0x437695,.78f);
                Bezel(2.72f,.083f,.9f,0x1B526C,.18f);
                Bezel(2.86f,.049f,.22f,0x89C9DA,0);
                Bezel(3.02f,.019f,.06f,0xCFEBF2,0);
                for (int i=-1;i<=1;i++)
                {
                    float row=y+i*.63f, span=1.62f-.26f*Abs(i);
                    Oval(0,row-.06f,-.132f,span,.268f,.035f,Ice,0,20);
                    Oval(0,row,-.158f,span,.205f,.038f,Ink,0,20);
                }
                for (int i=0;i<6;i++)
                {
                    float a=i*Tau/6;
                    float x=2.35f*Sin(a), h=y+2.35f*Cos(a);
                    Oval(x,h,-.295f,.135f,.135f,.05f,0x3A6381);
                    Oval(x,h+.012f,-.335f,.084f,.084f,.025f,Ice);
                }
            }

            void Bubble(float x,float y,float z,float r,int color=0xBCF4FF)
            {
                Oval(x,y,z,r,r,r,color);
                Oval(x-.32f*r,y+.37f*r,z-.82f*r,.28f*r,.155f*r,.10f*r,Milk,29,8);
                Oval(x+.36f*r,y-.45f*r,z-.78f*r,.13f*r,.109f*r,.12f*r,Ice,0,8);
            }

            void Eye(float x,float y,float depth,float r)
            {
                Oval(x,y,-depth,r,r*1.15f,.045f,Ink);
                Oval(x-.27f*r,y+.36f*r,-depth-.041f,.33f*r,.33f*r,.018f,Milk,0,8);
            }

            void Fish()
            {
                // A striped squeeze toy with a split tail and a trail of bubbles.
                Oval(-3.28f,5.51f,-.105f,1.84f,.79f,.082f,Orange,-32);
                Oval(-3.28f,4.21f,-.106f,1.84f,.79f,.082f,Mango,32);
                Oval(-.59f,6.43f,-.106f,1.34f,.69f,.089f,Orange,-16);
                Oval(-.28f,3.27f,-.107f,1.04f,.63f,.082f,Orange,12);
                Oval(.28f,4.92f,-.146f,3.25f,2.02f,.112f,Coral,2,32,true);
                Oval(-.64f,4.62f,-.264f,.95f,.49f,.056f,Mango,23);
                Eye(2.04f,5.31f,.247f,.327f);
                Oval(2.14f,4.47f,-.254f,.43f,.19f,.032f,0xFFA691);
                Oval(3.41f,4.95f,-.218f,.32f,.25f,.054f,Orange);
                Oval(3.32f,4.60f,-.219f,.28f,.19f,.051f,Orange);
                for (int i=0; i<3; i++)
                {
                    float r=i==1?.52f:.32f;
                    Oval(4.77f+i*.9f,5.35f+.69f*i,-.102f,r,r,.067f,Sea);
                    Oval(4.77f+i*.9f,5.35f+.69f*i,-.148f,r*.66f,r*.66f,.052f,Ice);
                }
            }

            void Starfish(int tone,float offset)
            {
                const int n=60;
                const float y=4.78f;
                // Rounded, pillow-shaped lobes with a hand-painted pip on
                // each extended arm, sunk slightly into the enamel.
                for (int row=0;row<5;row++)
                {
                    float size=row==0?.001f:row==1?.50f:row==2?.91f:row==3?1f:1.05f;
                    float d=row==0?.267f:row==1?.238f:row==2?.172f:row==3?.087f:.018f;
                    int c=row==4?0xABDAE5:row==3?Orange:row==0?0xFFDA55:tone;
                    for (int i=0;i<n;i++)
                    {
                        float a=Tau*i/n;
                        float distance=size*(1.68f+1.06f*Pow(.5f+.5f*Cos(5*a),2));
                        Vector3 ray=new Vector3(Sin(a+offset),Cos(a+offset),0);
                        Relief(ray*distance+new Vector3(0,y,-d),
                               (ray*(row==3?.87f:row*.093f)-Vector3.forward).normalized,Tint(c));
                    }
                    if (row>0) Stitch(n);
                }
                for (int i=0;i<5;i++)
                {
                    float a=Tau*i/5+offset;
                    Oval(2.08f*Sin(a),y+2.08f*Cos(a),-.225f,.165f,.165f,.035f,Milk);
                }
                for (int s=-1;s<=1;s+=2)
                {
                    Eye(s*.58f,y+.24f,.264f,.216f);
                    Oval(.81f*s,y-.21f,-.261f,.276f,.141f,.026f,Coral);
                }
                Oval(0,y-.31f,-.278f,.35f,.27f,.044f,Ink);
                Oval(0,y-.458f,-.311f,.19f,.087f,.022f,Coral);
            }

            void Duckling(float x,float z,float size,int facing)
            {
                // Perched on the flat crown, well outside the camera envelope.
                const float baseY=15.14f;
                void Part(float a,float h,float depth,float w,float b,float d,int c,float angle=0,int n=12)
                {
                    Oval(x+a*size*facing,baseY+h*size,z+depth*size,
                         w*size,b*size,d*size,c,angle*facing,n);
                }
                Part(0,.024f,0,2.34f,.085f,1.56f,0xACD6E5);
                Part(-1.83f,1.42f,.1f,1.03f,.55f,.72f,Mango,-32);
                Part(0,1.14f,0,2.38f,1.35f,1.60f,Mango,0,20);
                Part(-.53f,1.21f,-1.21f,1.48f,.74f,.61f,0xFFE054,-11,16);
                Part(-.58f,1.24f,-1.739f,.77f,.126f,.105f,0xFFB534,-10);
                Part(.8f,2.28f,-.20f,1.23f,.30f,1.04f,Coral);
                Part(.86f,3.19f,-.28f,1.41f,1.32f,1.34f,0xFFCD25,0,20);
                Part(1.81f,2.79f,-.99f,.89f,.22f,.81f,0xDF4D1C);
                Part(1.86f,2.98f,-1.02f,.94f,.265f,.83f,Orange);
                Part(1.27f,3.53f,-1.51f,.256f,.293f,.145f,Ink);
                Part(1.22f,3.64f,-1.634f,.092f,.097f,.057f,Milk,0,8);
                Part(.78f,2.99f,-1.574f,.29f,.156f,.065f,0xFF9260);
                Part(.34f,4.13f,-1.02f,.36f,.138f,.105f,0xFFF7AE,19);
            }

            public Mesh Fire(int sector)
            {
                Enamel(sector);
                azimuth=sector*PI*.5f;
                Overflow();
                for (int side=-1;side<=1;side+=2)
                {
                    azimuth=(90*sector+30*side)*Deg2Rad;
                    if ((sector&1)==0) Fish();
                    else Starfish(side>0?0xFF9871:Mango,side*.32f);
                }

                if ((sector&1)==1)
                {
                    int direction=sector==1?1:-1;
                    azimuth=direction*54*Deg2Rad;
                    Duckling(3.2f*direction,11.56f,1.48f,direction);
                    Duckling(-3.4f*direction,10.97f,.93f,direction);
                    Duckling(-8.2f*direction,11.64f,.70f,direction);
                    azimuth=direction*128*Deg2Rad;
                    Duckling(0,11.49f,1.12f,-direction);
                }

                // Little drifts of foam on the outer crown. Keep the cardinal
                // sight lines to the tap, towel rail and bath caddy clear.
                for (int side=-1;side<=1;side+=2)
                {
                    azimuth=(90*sector+side*24)*Deg2Rad;
                    for (int j=0;j<9;j++)
                    {
                        float x=(j-4)*2f;
                        float r=(2.1f-.26f*Abs(j-4))*(.88f+.25f*Sin(j*1.84f+sector));
                        Bubble(x,14.93f,9.5f+1.2f*Cos(j*4),r,j%2==0?Ice:0xADF0F9);
                        if (j%3==1) Bubble(x+.46f,14.84f+1.03f*r,9.23f,r*.61f,Milk);
                    }
                }

                var result=new Mesh {name="Porcelain • "+(sector+1)};
                if (points.Count>65535) result.indexFormat=IndexFormat.UInt32;
                result.SetVertices(points);
                result.SetNormals(normals);
                result.SetColors(colors);
                result.SetTriangles(indices,0,true);
                result.UploadMeshData(true);
                return result;
            }
        }
    }
}
