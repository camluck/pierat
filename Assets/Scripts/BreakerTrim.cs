using System.Collections.Generic;
using UnityEngine;
namespace Regatta {
    // The outer side of the bumper sits behind the contact plane. This continuous
    // visual mesh and the welded collider share all 256 angular stations.
    public static class BreakerTrim {
        static readonly Mesh[] rims=new Mesh[2];
        public static void Build(Transform parent,Material paint){
            int slot=Course.Wide?1:0;
            if(!rims[slot])rims[slot]=Create();
            var g=new GameObject("Candy stripe • safety rubber",typeof(MeshFilter),typeof(MeshRenderer));
            g.transform.SetParent(parent,false);g.GetComponent<MeshFilter>().sharedMesh=rims[slot];
            g.GetComponent<MeshRenderer>().sharedMaterial=paint;
        }
        static Mesh Create(){
            var v=new List<Vector3>();var f=new List<int>();var c=new List<Color32>();
            Color32 ink=new Color32(23,36,69,255),gold=new Color32(255,166,26,255),white=new Color32(255,247,220,255),red=new Color32(255,55,51,255);
            void Quad(Vector3 a,Vector3 b,Vector3 d,Vector3 e,Color32 color){
                int n=v.Count;
                v.Add(a);v.Add(b);v.Add(d);v.Add(e);for(int k=0;k<4;k++)c.Add(color);
                f.Add(n);f.Add(n+1);f.Add(n+2);f.Add(n+2);f.Add(n+3);f.Add(n);
            }
            for(int i=0;i<256;i++){
                Vector3 A=Course.Dir(i*360f/256),B=Course.Dir((i+1)*360f/256);
                Vector3 P(float u,float r,float h)=>Vector3.LerpUnclamped(A,B,u)*(Course.radius+r)+Vector3.up*h;
                void Band(float r,float h,float s,float y,Color32 color){
                    Quad(P(0,r,h),P(0,s,y),P(1,s,y),P(1,r,h),color);
                }
                Band(.06f,-.5f,-.08f,.12f,ink);
                Band(-.08f,.12f,-.095f,.22f,gold);
                Band(-.095f,.22f,-.1f,.85f,i%2==0?red:white);
                Band(-.1f,.85f,.03f,.99f,white);
                Band(.03f,.99f,.44f,1.03f,ink);
                Band(.44f,1.03f,.94f,.77f,gold);
                Band(.94f,.77f,.97f,-.4f,ink);
                if(i%4!=0)continue;
                // Riveted yellow hazard seam at every fourth segment.
                Quad(P(.41f,-.14f,.11f),P(.41f,-.14f,.98f),P(.59f,-.14f,.98f),P(.59f,-.14f,.11f),ink);
                Quad(P(.45f,-.16f,.23f),P(.45f,-.16f,.84f),P(.55f,-.16f,.84f),P(.55f,-.16f,.23f),gold);
            }
            var m=new Mesh{name="Regatta • segmented bumper"};m.SetVertices(v);m.SetColors(c);m.SetTriangles(f,0);m.RecalculateNormals();m.RecalculateBounds();return m;
        }
    }
}
