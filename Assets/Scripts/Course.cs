using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace Regatta
{
    public class Course
    {
        public const int terrain=8, hull=9;
        public const float range=9.1f, ClassicScale=2.15f, WideScale=3.2f;
        public static Vector3 V(float x,float z,float y=0)=>new Vector3(x,y,z);
        public static Vector3 Flat(Vector3 p)=>V(p.x,p.z);
        public static float Dist(Vector3 a,Vector3 b)=>Flat(a-b).magnitude;
        public static Quaternion Yaw(float yaw)=>Quaternion.Euler(0,yaw,0);
        public static Vector3 Dir(float degrees)=>Yaw(degrees)*Vector3.forward;
        // All crews in the one active match share a chart. Build each set
        // once from the raw coordinates so rematches never rescale a prior map.
        sealed class Layout {
            public readonly Vector3[] starts={V(0,-48),V(9,-46),V(-10,-44),V(17,-36),V(-19,-40),V(-1,40),V(43,28),V(-41,29)};
            public readonly Vector3[] zones={V(0,16),V(-42,-20),V(28,40),V(-7,-31),V(49,-21),V(-30,39),V(29,6),V(-2,36)};
            public readonly Vector3[] gates={V(0,-49),V(-33,-32),V(-43,-10),V(-38,19),V(-20,47),V(14,47),V(38,23),V(34,-8),V(39,-28)};
            public readonly Vector3[] pies={V(0,-34),V(0,-23),V(0,-15),V(8,1),V(-9,0),V(0,31),V(0,39),V(-11,42),V(12,39),V(26,45),V(34,33),V(36,20),V(33,8),V(33,-7),V(30,-24),V(22,-32),V(16,-40),V(7,-48),V(-10,-49),V(-21,-41),V(-32,-31),V(-33,-19),V(-29,-8),V(-33,2),V(-32,17),V(-37,25),V(-29,39),V(-18,37),V(-14,12),V(12,12),V(10,-19),V(-13,-29)};
            public readonly Vector3[] boxes={V(0,-4),V(0,26),V(36,-15),V(-35,-5),V(-33,32),V(19,-49),V(34,28),V(-19,-53)};
            public readonly Vector3[] traps={V(-20,4),V(23,-29),V(5,34)};
            public readonly (Vector3 p,float r,string art)[] rocks={
                (V(-19,-17),6.4f,"light"),(V(22,-14),5.6f,"palm"),(V(18,23),7.3f,"port"),(V(-19,25),6.9f,"skull"),(V(-48,3),5,"mill"),(V(45,3),5,"rock"),(V(-3,49),5.2f,"palm"),(V(-34,-42),4.2f,"rock"),(V(36,-41),5.4f,"palm")};
            // The world expands independently of boat size, jump forces and sight lines.
            public Layout(float scale,bool wide,int map=0){
                float radius=65*scale;
                foreach(var a in new[]{starts,zones,gates,pies,boxes,traps})
                    for(int i=0;i<a.Length;i++)a[i]*=scale;
                for(int i=0;i<rocks.Length;i++){
                    var o=rocks[i];rocks[i]=(o.p*scale,o.r*1.24f,o.art);
                }
                if(wide){
                    var outcrops=new List<(Vector3 p,float r,string art)> {
                        (V(-69,-69),8,"light"),(V(69,-69),7,"palm"),
                        (V(69,69),9,"port"),(V(-69,69),8.5f,"skull")
                    };
                    if(map==2){
                        // Staggered pylons break the straight firing line. Commit to
                        // the slalom or take the empty northeast/southwest flanks.
                        outcrops.Clear();
                        foreach(int i in new[]{-1,1}){
                            outcrops.Add((V(8*i,56*i),12,"beacon"));
                            outcrops.Add((V(74*i,-74*i),10,"beacon"));
                        }
                    }else if(map==3){
                        // Leave a clear bowl for the four opposing launch lines.
                        outcrops.Clear();
                        for(int i=0;i<4;i++)outcrops.Add((Yaw(90*i)*V(78,70),14,"vent"));
                    }
                    foreach(var port in SeaLanes.Cuts)foreach(int side in new[]{-1,1})
                        outcrops.Add((port+side*20*port.normalized,11,"passage"));
                    rocks=outcrops.ToArray();
                    traps=map==2?new[]{V(-52,-9),V(52,9),V(0,89)}:
                          map==3?new[]{V(-61,19),V(61,-19),V(0,0)}:
                          new[]{V(-44,7),V(64,-97),V(5,57)};
                }
                // Long, contested crossing routes. Leave a clear landing past the middle deck.
                var supply=new List<Vector3>(pies);
                foreach(var d in new[]{V(0,-42),V(0,-28.5f),V(0,5),V(-8,-7),V(9,-7),
                        V(-17,4),V(18,6),V(12,21),V(-11,21),V(5,26),V(-6,27),
                        V(-22,-25),V(-29,-19),V(20,-28),V(22,-19),V(-8,-37),
                        V(-21,37),V(-32,26),V(31,27),V(31,39),V(-38,-29),
                        V(4,44),V(22,49),V(-17,51),V(-43,31),V(43,29)})supply.Add(d*scale);
                for(int i=0;i<24;i++){
                    var pos=Dir((i+.5f)*15)*(radius-13);
                    bool free=true;
                    foreach(var o in rocks)if(Dist(pos,o.p)<o.r+5)free=false;
                    if(free)supply.Add(pos);
                }
                if(wide){
                    // Keep the straight line stocked, with the faster current off to
                    // one side. Avoid stacking the new approaches on a legacy pickup.
                    foreach(float x in RaceDirector.Banks)foreach(int side in new[]{-1,1}){
                        Vector3 p=V(x,side*(Abs(x)<50?137:130));
                        supply.RemoveAll(v=>Dist(p,v)<10);
                        supply.Add(p);
                    }
                }
                pies=supply.ToArray();
                var supplies=new List<Vector3>(boxes);
                foreach(var v in new[]{V(0,-25),V(18,-33),V(-26,7),V(26,2),V(-44,22),V(2,51),V(-51,-9),V(46,-23)})supplies.Add(v*scale);
                if(wide){
                    foreach(float x in RaceDirector.Banks)foreach(int side in new[]{-1,1}){
                        // Opposite the swirl, so loadout and speed are distinct lines.
                        var p=V(x-Sign(x)*10,side*(Abs(x)<50?123:114));
                        supplies.RemoveAll(v=>Dist(p,v)<10);
                        supplies.Add(p);
                    }
                    // Stock both exits and leave tunnel mouths, launch lips and
                    // solid land clear. The outer circuit is also a supply route.
                    bool Blocked(Vector3 p){
                        foreach(var rock in rocks)if(Dist(p,rock.p)<rock.r+3)return true;
                        foreach(var ramp in SeaLanes.For(map))if(Dist(p,ramp.p)<10)return true;
                        foreach(var cut in SeaLanes.Cuts)if(Dist(p,cut)<19)return true;
                        foreach(var trap in traps)if(Dist(p,trap)<6)return true;
                        return false;
                    }
                    if(map>=2){
                        // Give the outer shoreline a reason to run wide.
                        for(int i=0;i<4;i++){
                            var p=Yaw(i*90)*V(map==2?171:157,map==2?56:87);
                            supplies.RemoveAll(v=>Dist(v,p)<10);
                            supplies.Add(p);
                        }
                    }
                    supplies.RemoveAll(Blocked);
                    var ammo=new List<Vector3>(pies);
                    foreach(var gate in SeaLanes.Cuts){
                        Vector3 tangent=SeaLanes.Along(gate);
                        var stock=gate+37*tangent;
                        supplies.RemoveAll(v=>Dist(v,stock)<10);
                        supplies.Add(stock);
                        ammo.Add(gate-37*tangent);
                    }
                    ammo.RemoveAll(p=>Blocked(p)||supplies.Exists(b=>Dist(b,p)<6));
                    for(int i=ammo.Count-1;i>=0;i--)
                        for(int j=0;j<i;j++)if(Dist(ammo[i],ammo[j])<5){ammo.RemoveAt(i);break;}
                    pies=ammo.ToArray();
                }
                boxes=supplies.ToArray();
            }
        }
        // Coordinate helpers are also used during the construction of
        // SeaLanes. Defer layout creation until a match selects its map.
        static class Maps {
            internal static readonly Layout Classic=new Layout(ClassicScale,false);
            internal static readonly Layout WideWater=new Layout(WideScale,true);
            internal static readonly Layout Neon=new Layout(WideScale,true,2);
            internal static readonly Layout Cinder=new Layout(WideScale,true,3);
            internal static Layout Active=Classic;
        }
        static Layout active=>Maps.Active;
        public static int Theme {get;private set;}
        public static void SelectLayout(bool wide,int map=0){
            Theme=wide&&(map==2||map==3)?map:0;
            Maps.Active=Theme==2?Maps.Neon:Theme==3?Maps.Cinder:wide?Maps.WideWater:Maps.Classic;
        }
        public static bool Wide=>active!=Maps.Classic;
        public static float scale=>Wide?WideScale:ClassicScale;
        public static float radius=>65*scale;
        public static Vector3[] starts=>active.starts;
        public static Vector3[] zones=>active.zones;
        public static Vector3[] gates=>active.gates;
        public static Vector3[] pies=>active.pies;
        public static Vector3[] boxes=>active.boxes;
        public static Vector3[] traps=>active.traps;
        public static (Vector3 p,float r,string art)[] rocks=>active.rocks;
        public static (Vector3 p,float r,string art)[] PreviewRocks(int map)=>
            (map==2?Maps.Neon:map==3?Maps.Cinder:Maps.WideWater).rocks;
        public static Vector3 Rail(float t,int s)=>Wide?RailLines.Point(t,s):V(scale*s*(-38-18*Sin(PI*t)),scale*s*(60*t-30),.5f+8.4f*Sin(PI*t));
        public static Vector3 Tangent(float t,int s)=>(Rail(t+.001f,s)-Rail(t-.001f,s)).normalized;
        public static Vector3 GateDir(int g)=>(gates[(g+1)%9]-gates[(g+8)%9]).normalized;
        public class Pickup {public Vector3 p;public Transform tr; public int kind; public float due;}
        public class Danger {public Transform arm,warning; public float cycle; public bool fired;}
        public List<Pickup> items=new List<Pickup>();
        public Danger[] dangers=new Danger[3];
        public Transform fish,forecast;
        public Transform[] arches=new Transform[9],lit=new Transform[9];
        public PhysicsMaterial rubber;
        PhysicsMaterial bank,deck;
        readonly List<Mesh> solids=new List<Mesh>();
        static PhysicsMaterial Surface(string name,float friction,float bounce) =>
            new PhysicsMaterial(name){dynamicFriction=friction,staticFriction=friction,
                bounciness=bounce,frictionCombine=PhysicsMaterialCombine.Minimum,
                bounceCombine=PhysicsMaterialCombine.Minimum};
        void Solid(GameObject obj,Vector3[] points,int[] indices,bool convex,PhysicsMaterial mat){
            var mesh=new Mesh{name=obj.name+" • contact",vertices=points,triangles=indices};
            mesh.RecalculateBounds();solids.Add(mesh);
            var col=obj.AddComponent<MeshCollider>();col.convex=convex;col.sharedMaterial=mat;col.sharedMesh=mesh;
        }
        void Breakwater(){
            // A single inward-facing surface removes the box corners along the perimeter.
            const int count=256;
            var vertices=new Vector3[count*2];var triangles=new int[count*6];
            for(int i=0;i<count;i++){
                Vector3 v=Dir(i*360f/count)*radius;
                vertices[2*i]=v+Vector3.down*14;
                vertices[2*i+1]=v+Vector3.up*29;
                int a=2*i,b=(a+2)%(2*count),j=6*i;
                triangles[j]=a;triangles[j+1]=a+1;triangles[j+2]=b;
                triangles[j+3]=b;triangles[j+4]=a+1;triangles[j+5]=b+1;
            }
            Solid(Block("Breakwater",Vector3.zero,0),vertices,triangles,false,bank);
        }
        void Reef(Vector3 centre,float size,string art,bool bath){
            // Keep the foot of the shoreline nearly vertical so that the bow
            // cannot climb a cliff. Airborne boats can clear the upper lip.
            float k=size/6;
            const int count=32;
            float cap=bath?2.93f:art=="skull"?5.9f:art=="port"?3.1f:2.42f;
            float[] heights={-3,.78f,1.72f,cap};
            float[] radii=bath?new float[]{5.54f,5.54f,5.28f,4.25f}:new float[]{5.6f,5.6f,4.32f,art=="skull"?3.1f:3.35f};
            var points=new Vector3[count*4];var ix=new List<int>();
            for(int ring=0;ring<4;ring++)for(int j=0;j<count;j++){
                int a=ring*count+j,b=ring*count+(j+1)%count;
                points[a]=k*(Dir(j*360f/count)*radii[ring]+Vector3.up*heights[ring]);
                if(ring!=3)ix.AddRange(new[]{a,b,a+count,b,b+count,a+count});
                if(j>0&&j<count-1&&ring==0)ix.AddRange(new[]{0,b,a});
                if(j>0&&j<count-1&&ring==3)ix.AddRange(new[]{3*count,a,b});
            }
            var block=Block(art+" reef",centre,0);
            Solid(block,points,ix.ToArray(),true,bank);
            if(!bath&&(art=="light"||art=="mill"||art=="palm")){
                var tower=block.AddComponent<CapsuleCollider>();tower.center=Vector3.up*(5.2f*k);
                tower.height=9.4f*k;tower.radius=(art=="palm"?.52f:1.5f)*k;tower.sharedMaterial=bank;
            }
        }
        void Arch(Vector3 centre,float yaw){
            var g=Block("Gate frame",centre,yaw);
            for(int s=-1;s<=1;s+=2){
                var shaft=g.AddComponent<CapsuleCollider>();shaft.center=new Vector3(s*8.58f,4.23f,0);
                shaft.height=8.75f;shaft.radius=.51f;shaft.sharedMaterial=bank;
                var foot=g.AddComponent<SphereCollider>();foot.center=new Vector3(s*8.58f,.1f,0);
                foot.radius=.93f;foot.sharedMaterial=bank;
            }
            var header=g.AddComponent<BoxCollider>();header.center=new Vector3(0,9.03f,0);
            header.size=new Vector3(16.42f,1.57f,.81f);header.sharedMaterial=bank;
        }
        void Launch(Vector3 pos,float yaw){
            // One solid wedge, including the rear: a gently submerged entry
            // meets the painted surface, then rises 1.8 metres over seven.
            const float x=5.49f;
            var vertices=new[]{new Vector3(-x,-.8f,-4.92f),new Vector3(x,-.8f,-4.92f),
                new Vector3(-x,-.365f,-4.92f),new Vector3(x,-.365f,-4.92f),
                new Vector3(-x,-.8f,3.5f),new Vector3(x,-.8f,3.5f),
                new Vector3(-x,1.8f,3.5f),new Vector3(x,1.8f,3.5f)};
            int[] indices={0,2,3,0,3,1,2,6,7,2,7,3,4,5,7,4,7,6,0,1,5,0,5,4,0,4,6,0,6,2,1,3,7,1,7,5};
            if(Wide)for(int i=0;i<vertices.Length;i++)vertices[i]=Vector3.Scale(vertices[i],SeaLanes.RampScale);
            Solid(Block("Launch",pos,yaw),vertices,indices,true,deck);
        }
        public Transform root;
        public TideLook look;
        public GameObject Art(string key,Vector3 p,float angle=0){
            var go=RegattaArt.Make(key,root,look.Solid);
            go.transform.SetPositionAndRotation(p,Yaw(angle));return go;
        }
        GameObject Block(string name,Vector3 p,float a){
            var go=new GameObject(name); go.layer=terrain;go.transform.SetParent(root,false);go.transform.SetPositionAndRotation(p,Yaw(a));return go;
        }
        public Course(Transform parent,TideLook dressing,bool bath,bool race,Handling tuning){
            root=parent;look=dressing;
            rubber=Surface("Waxed hull",.058f,tuning.hullBounce);
            bank=Surface("Sea wall",.018f,tuning.wallBounce);
            bank.bounceCombine=PhysicsMaterialCombine.Average;
            deck=Surface("Ramp",.012f,.018f);
            if(Theme!=0)BroadsideWorld.Build(this,bank);
            else Art(bath?"bath":"backdrop",Vector3.zero).transform.localScale=new Vector3(scale,1.45f,scale);
            foreach(var o in rocks){
                if(o.art=="passage"||Theme!=0)continue;
                var a=Art((bath?"bath_":"")+o.art,o.p,Atan2(o.p.x,o.p.z)*Rad2Deg*.55f);
                a.transform.localScale=Vector3.one*(o.r/6);
                Reef(o.p,o.r,o.art,bath);
            }
            Breakwater();
            if(Wide){
                CutwaterArt.Build(this,bath,bank,solids);
                foreach(var r in SeaLanes.Ramps)Launch(r.p,r.yaw);
            }
            else foreach(var r in new[]{(V(0,-9),0),(V(-32,11),180),(V(33,14),0),(V(14,-44),-90),(V(-12,39),90)}){
                Art("ramp",r.Item1*scale,r.Item2).transform.localScale=new Vector3(1.43f,1,1);
                Launch(r.Item1*scale,r.Item2);
            }
            void Stock(Vector3 p,int kind){
                var pickup=Art(kind<0?"pie":"crate",p).transform;
                pickup.localScale=Vector3.one*(kind<0?1.16f:1.12f);
                items.Add(new Pickup{p=p,kind=kind,tr=pickup});
            }
            for(int i=0;i<boxes.Length;i++)Stock(boxes[i],1+i%5);
            if(!race){
                foreach(var p in pies)Stock(p,-1);
                fish=Art("fish",zones[0],180).transform;fish.localScale=Vector3.one*1.18f;
                forecast=Circle("Incoming",4,new Color32(170,254,255,255));
                forecast.gameObject.SetActive(false);
            } else for(int i=0;i<gates.Length;i++){
                float yaw=Quaternion.LookRotation(GateDir(i)).eulerAngles.y;
                Arch(gates[i],yaw);
                arches[i]=Art("gate",gates[i],yaw).transform;
                lit[i]=Art("gateLit",gates[i],yaw).transform;
            }
            for(int i=0;i<3;i++){
                var d=dangers[i]=new Danger{arm=Art("tentacle",traps[i]).transform,warning=Circle("Danger",5.6f,new Color32(255,60,65,255))};
                d.warning.position=traps[i]+Vector3.up*.16f;
            }
        }
        Transform Circle(string n,float r,Color32 tint){
            Vector3[] p=new Vector3[65];for(int i=0;i<65;i++)p[i]=Dir(i*360/64f)*r;
            return Tube(n,p,.11f,tint);
        }
        Transform Tube(string n,Vector3[] path,float radius,Color32 col,bool bands=false){
            var go=new GameObject(n,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(root,false);
            var mesh=new Mesh{name=n};int m=path.Length*10;
            Vector3[] pts=new Vector3[m], normals=new Vector3[m];Color32[] colors=new Color32[m];int[] tris=new int[(m-10)*6];
            for(int i=0;i<path.Length;i++){
                var q=Quaternion.LookRotation(path[Min(path.Length-1,i+1)]-path[Max(0,i-1)]);
                for(int j=0;j<10;j++){
                    int k=i*10+j,l=i*10+(j+1)%10;
                    normals[k]=q*new Vector3(Cos(j*PI/5),Sin(j*PI/5),0);
                    pts[k]=path[i]+normals[k]*radius;colors[k]=bands&&i%5==0?new Color32(243,54,46,255):col;
                    if(i>0){int t=(k-10)*6;tris[t]=k-10;tris[t+1]=l-10;tris[t+2]=k;tris[t+3]=k;tris[t+4]=l-10;tris[t+5]=l;}
                }
            }
            mesh.vertices=pts;mesh.normals=normals;mesh.colors32=colors;mesh.triangles=tris;mesh.RecalculateBounds();
            go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<MeshRenderer>().sharedMaterial=look.Solid;
            return go.transform;
        }
        internal void Own(Mesh mesh)=>solids.Add(mesh);
        public void Dispose(){
            foreach(var mf in root.GetComponentsInChildren<MeshFilter>(true))
                if(mf.sharedMesh&&(mf.sharedMesh.name=="Danger"||mf.sharedMesh.name=="Incoming"))Object.Destroy(mf.sharedMesh);
            foreach(var m in solids)Object.Destroy(m);
            Object.Destroy(bank);Object.Destroy(deck);Object.Destroy(rubber);
        }
    }
}
