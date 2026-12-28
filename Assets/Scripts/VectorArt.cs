using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Regatta {
    public static class VectorArt {
        static readonly Dictionary<Color,Material> materials=new Dictionary<Color,Material>();
        static readonly Color graphite=new Color(.058f,.102f,.15f), alloy=new Color(.40f,.53f,.64f),
            white=new Color(.78f,.89f,.95f), energy=new Color(.38f,1,.73f), power=new Color(.66f,.43f,1),
            amber=new Color(1,.67f,.15f), blue=new Color(.12f,.67f,1);
        static Material Paint(Color tint){
            if(!materials.TryGetValue(tint,out var m)||!m){
                var shader=Resources.Load<Shader>("Shaders/Flux");
                m=new Material(shader){name="Vector composite",color=tint};materials[tint]=m;
            }return m;
        }
        static GameObject Root(string title,Transform parent){
            var go=new GameObject(title);if(parent){go.transform.SetParent(parent,false);go.layer=parent.gameObject.layer;}return go;
        }
        static GameObject Part(Transform parent,PrimitiveType type,Vector3 at,Vector3 size,Color color,Quaternion q=default){
            var g=GameObject.CreatePrimitive(type);g.name="Composite";g.transform.SetParent(parent,false);g.layer=parent.gameObject.layer;
            g.transform.localPosition=at;g.transform.localRotation=q==default?Quaternion.identity:q;g.transform.localScale=size;
            var col=g.GetComponent<Collider>();col.enabled=false;Object.Destroy(col);
            g.GetComponent<MeshRenderer>().sharedMaterial=Paint(color);return g;
        }
        static void Box(Transform p,Vector3 at,Vector3 size,Color c,Quaternion q=default)=>Part(p,PrimitiveType.Cube,at,size,c,q);
        static void Disk(Transform p,Vector3 at,Vector3 size,Color c,Quaternion q=default)=>Part(p,PrimitiveType.Cylinder,at,size,c,q);
        static void Rim(Transform p,float radius,float height,float width,Color c,int count=40){
            for(int i=0;i<count;i++){
                float a=360f*(i+.5f)/count;var dir=Course.Dir(a);
                Box(p,dir*radius+Vector3.up*height,new Vector3(2*PI*radius/count*1.04f,.09f,width),c,Course.Yaw(a));
            }
        }
        static void Cell(Transform p,Vector3 center,float sz,Color trim){
            var box=Root("Cargo cell",p);box.transform.localPosition=center;box.transform.localScale=Vector3.one*sz;
            Box(box.transform,Vector3.zero,new Vector3(.84f,.53f,.84f),graphite,Quaternion.Euler(0,45,0));
            Box(box.transform,Vector3.up*.266f,new Vector3(.80f,.10f,.80f),trim,Quaternion.Euler(0,45,0));
            Box(box.transform,Vector3.up*.35f,new Vector3(.38f,.115f,.38f),white,Quaternion.Euler(0,45,0));
            for(int side=-1;side<=1;side+=2){
                Box(box.transform,new Vector3(.44f*side,0,0),new Vector3(.12f,.21f,.36f),trim);
                Box(box.transform,new Vector3(0,0,.44f*side),new Vector3(.36f,.21f,.12f),trim);
            }
        }
        public static GameObject Tray(Transform parent,int n,Color trim){
            var go=Root(n+" secured energy cells",parent);
            // Visible load follows the hull without changing collider geometry or fairness.
            for(int i=0;i<n;i++){
                float x=(i%2==0?-.38f:.38f),z=-.78f-(i/2)*.46f;
                Cell(go.transform,new Vector3(x,1.14f,z),.49f,energy);
            }
            return go;
        }
        public static GameObject Gear(Transform parent,int gear,Color trim){
            var go=Root("Equipped module "+gear,parent);var p=go.transform;
            for(int s=-1;s<=1;s+=2){
                Box(p,new Vector3(s*.89f,.87f,-.24f),new Vector3(.27f,.19f,.66f),graphite);
                Box(p,new Vector3(s*.89f,.977f,-.24f),new Vector3(.14f,.035f,.51f),power);
                if(gear==1||gear==4)Disk(p,new Vector3(s*.89f,.92f,.05f),new Vector3(.23f,.32f,.23f),alloy,Quaternion.Euler(90,0,0));
            }
            return go;
        }
        public static GameObject Make(string key,Transform parent){
            var go=Root(key=="pie"?"Energy cell":key=="crate"?"Power module":key=="fish"?"Delivery port":key,parent);var p=go.transform;
            if(key=="pie"){Cell(p,Vector3.zero,1.0f,energy);return go;}
            if(key=="crate"){
                Box(p,Vector3.zero,new Vector3(.95f,.76f,.95f),graphite,Quaternion.Euler(0,45,0));
                Box(p,Vector3.up*.38f,new Vector3(.91f,.08f,.91f),power,Quaternion.Euler(0,45,0));
                Part(p,PrimitiveType.Sphere,Vector3.up*.54f,new Vector3(.37f,.37f,.37f),white);
                Rim(p,.79f,-.35f,.14f,power,12);return go;}
            if(key=="fish"){
                // A transparent-open docking zone. Ring geometry is scaled
                // by the same value as the original port: score radius 9.1m.
                Rim(p,Course.range/1.18f,.17f,.43f,amber,48);Rim(p,Course.range/1.18f-.7f,.11f,.09f,white,48);
                for(int i=0;i<4;i++){
                    var dir=Course.Dir(i*90+45);
                    var center=dir*(Course.range/1.18f-.3f);
                    Disk(p,center+Vector3.up*.34f,new Vector3(.59f,.34f,.59f),graphite);
                    Box(p,center+Vector3.up*.69f,new Vector3(.11f,.79f,.11f),amber);
                }
                return go;
            }
            if(key=="tentacle"){
                Disk(p,Vector3.up*4.2f,new Vector3(.90f,3.2f,.90f),graphite);
                Disk(p,Vector3.up*6.4f,new Vector3(1.45f,.35f,1.45f),amber);
                Box(p,Vector3.up*6.8f,new Vector3(.65f,.54f,.65f),white);return go;
            }
            if(key=="ramp"){
                // Matches 7.0m incline and 11m width after Course scales X.
                var g=BoxRamp(p);return go;
            }
            // Engineered obstacles follow existing reef collision footprints.
            float top=key=="skull"?5.9f:key=="port"?3.1f:2.42f;
            Disk(p,new Vector3(0,.22f,0),new Vector3(11.08f,1.03f,11.08f),graphite);
            Disk(p,new Vector3(0,.99f,0),new Vector3(9.5f,.28f,9.5f),alloy);
            Disk(p,new Vector3(0,1.31f,0),new Vector3(8.2f,.27f,8.2f),graphite);
            Disk(p,new Vector3(0,top*.50f+.6f,0),new Vector3(6.7f,top*.42f,6.7f),white);
            Rim(p,4.6f,1.31f,.14f,blue,24);
            for(int i=0;i<6;i++){
                var d=Course.Dir(60*i)*4.15f;Box(p,d+Vector3.up*1.42f,new Vector3(.72f,.15f,.31f),blue,Course.Yaw(60*i));
            }
            if(key=="light"||key=="mill"||key=="palm"){
                float width=key=="palm"?1.02f:2.9f;
                Disk(p,new Vector3(0,5.2f,0),new Vector3(width,4.68f,width),graphite);
                Disk(p,new Vector3(0,7.5f,0),new Vector3(width*1.12f,.23f,width*1.12f),blue);
                Box(p,new Vector3(0,9.7f,0),new Vector3(width*1.08f,.32f,width*1.08f),white);
            }
            return go;
        }
        static GameObject BoxRamp(Transform p){
            var go=Root("Launch composite",p);
            const float x=3.84f;var v=new[]{new Vector3(-x,-.8f,-4.92f),new Vector3(x,-.8f,-4.92f),new Vector3(-x,-.365f,-4.92f),new Vector3(x,-.365f,-4.92f),new Vector3(-x,-.8f,3.5f),new Vector3(x,-.8f,3.5f),new Vector3(-x,1.8f,3.5f),new Vector3(x,1.8f,3.5f)};
            var m=new Mesh{vertices=v,triangles=new[]{0,2,3,0,3,1,2,6,7,2,7,3,4,5,7,4,7,6,0,1,5,0,5,4,0,4,6,0,6,2,1,3,7,1,7,5}};m.RecalculateNormals();m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh=m;go.AddComponent<MeshRenderer>().sharedMaterial=Paint(alloy);
            for(int s=-1;s<=1;s+=2)Box(go.transform,new Vector3(s*3.5f,.78f,-.63f),new Vector3(.17f,.09f,8.5f),blue,Quaternion.Euler(-14.4f,0,0));
            return go;
        }
    }
}
