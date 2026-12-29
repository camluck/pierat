// Pie-Rat Bomb Brigade | Native Unity mesh catalogue and articulated rigs.
// PRM2 stores mesh buffers only. The rendering path is ordinary MeshFilters
// sharing immutable meshes and a vertex-colour material across every pilot.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Regatta
{
    public static class RegattaArt
    {
        sealed class Model
        {
            public int offset, length;
            public Piece[] pieces;
        }
        sealed class Piece
        {
            public string name;
            public Mesh mesh,helm;
            public Vector3 pivot;
        }
        // File contains independent compressed blocks. Only models used by
        // this match are uploaded. Rematches reuse those same GPU buffers.
        static readonly Dictionary<string,Model> models = new Dictionary<string,Model>(48);
        static byte[] archive;
        static readonly ConditionalWeakTable<GameObject,Rig> rigs = new ConditionalWeakTable<GameObject,Rig>();
        static void Open()
        {
            if (archive != null) return;
            TextAsset file = Resources.Load<TextAsset>("Regatta");
            if (!file) throw new InvalidDataException("Missing Regatta mesh catalogue");
            archive = file.bytes;
            using (var r = new BinaryReader(new MemoryStream(archive, false))) {
                if (r.ReadUInt32()!=0x324D5250) throw new InvalidDataException("Invalid Regatta mesh catalogue");
                int count=r.ReadInt32();
                for (int i=0; i<count; i++) {
                    var key=r.ReadString();
                    int length=r.ReadInt32();
                    models.Add(key, new Model { offset=(int)r.BaseStream.Position, length=length });
                    r.BaseStream.Position+=length;
                }
            }
        }
        static Vector3 ReadVector(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        static int U16(byte[] src,int i) => src[i] | src[i+1]<<8;
        static int S8(byte b) => b<128 ? b : b-256;
        static Piece ReadPiece(BinaryReader r, string key)
        {
            var piece=new Piece {name=r.ReadString(), pivot=ReadVector(r)};
            var low=ReadVector(r);
            var step=ReadVector(r);
            int n=r.ReadInt32(), m=r.ReadInt32();
            var packed=r.ReadBytes(n*12);
            var positions=new Vector3[n];
            var normals=new Vector3[n];
            var colors=new Color32[n];
            const float k=1f/127f;
            for(int i=0, j=0; i<n; i++,j+=12) {
                positions[i]=new Vector3(low.x+step.x*U16(packed,j),low.y+step.y*U16(packed,j+2),low.z+step.z*U16(packed,j+4));
                normals[i]=new Vector3(S8(packed[j+6])*k,S8(packed[j+7])*k,S8(packed[j+8])*k);
                colors[i]=new Color32(packed[j+9],packed[j+10],packed[j+11],255);
            }
            bool wide=n>65535;
            var indices=r.ReadBytes(m*(wide ? 4 : 2));
            var triangles=new int[m];
            if(wide) Buffer.BlockCopy(indices,0,triangles,0,indices.Length);
            else for(int i=0; i<m; i++) triangles[i]=U16(indices,2*i);
            // In PRM2, the sailor's torso, paws and steering column share a
            // static batch with the hull. Split once at import so picking a
            // different paint never replaces the driver's arms. None of the
            // deck triangles fit wholly inside the helm's bounds.
            if(piece.name=="Hull" && key.StartsWith("boat",StringComparison.Ordinal)){
                bool Helm(int i){
                    var p=positions[i];
                    return p.y>.57f && Mathf.Abs(p.x)<.65f && Mathf.Abs(p.z)<1.1f;
                }
                var deck=new List<int>(m);
                var body=new List<int>();
                for(int i=0;i<m;i+=3){
                    int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                    var dst=Helm(a)&&Helm(b)&&Helm(c)?body:deck;
                    dst.Add(a);dst.Add(b);dst.Add(c);
                }
                if(body.Count==0||deck.Count==0)throw new InvalidDataException("Invalid cockpit in "+key);
                piece.mesh=Upload(piece.name,deck.ToArray());
                piece.helm=Upload("Helm",body.ToArray());
            }else piece.mesh=Upload(piece.name,triangles);
            return piece;

            Mesh Upload(string name,int[] tris){
                // Each part gets only the range of vertices its indices use.
                int lo=n,hi=0;
                foreach(int i in tris){lo=Math.Min(lo,i);hi=Math.Max(hi,i);}
                int count=hi-lo+1;
                if(lo!=0)for(int i=0;i<tris.Length;i++)tris[i]-=lo;
                var mesh=new Mesh {name=key+"/"+name,
                    indexFormat=count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
                mesh.SetVertices(positions,lo,count);
                mesh.SetNormals(normals,lo,count);
                mesh.SetColors(colors,lo,count);
                mesh.SetTriangles(tris,0,true);
                mesh.UploadMeshData(true);
                return mesh;
            }
        }
        static Piece[] GetPieces(string key)
        {
            Open();
            if(!models.TryGetValue(key,out var model))
                throw new KeyNotFoundException("Unknown Regatta model: "+key);
            if(model.pieces!=null && model.pieces[0].mesh) return model.pieces;
            using(var stream=new MemoryStream(archive,model.offset,model.length,false))
            using(var inflater=new DeflateStream(stream, CompressionMode.Decompress))
            using(var r=new BinaryReader(inflater)) {
                var result=new Piece[r.ReadInt32()];
                Piece helm=null;
                for(int i=0; i<result.Length; i++){
                    var p=result[i]=ReadPiece(r,key);
                    if(p.helm)helm=new Piece {name="Helm",mesh=p.helm,pivot=p.pivot};
                }
                if(helm!=null){
                    Array.Resize(ref result,result.Length+1);
                    result[result.Length-1]=helm;
                }
                return model.pieces=result;
            }
        }

        internal static GameObject MakeBoat(Transform parent,Material material,int rat,int paint)
        {
            var rig=Make("boat"+rat,parent,material);
            if(rat!=paint){
                var hull=Array.Find(GetPieces("boat"+paint),part=>part.name=="Hull");
                rig.transform.Find("Hull").GetComponent<MeshFilter>().sharedMesh=hull.mesh;
            }
            return rig;
        }

        public static GameObject Make(string key, Transform parent, Material material)
        {
            var parts=GetPieces(key);
            var root=new GameObject(key);
            root.transform.SetParent(parent,false);
            bool horizon=key=="backdrop" || key=="bath";
            foreach(var part in parts) {
                var piece=new GameObject(part.name);
                var t=piece.transform;
                t.SetParent(root.transform,false);
                t.localPosition=part.pivot;
                piece.AddComponent<MeshFilter>().sharedMesh=part.mesh;
                var renderer=piece.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=material;
                renderer.lightProbeUsage=LightProbeUsage.Off;
                renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                if (horizon) {
                    renderer.shadowCastingMode=ShadowCastingMode.Off;
                    renderer.receiveShadows=false;
                }
            }
            if(key.StartsWith("boat",StringComparison.Ordinal) || key.StartsWith("weapon",StringComparison.Ordinal) || key=="fish") {
                var rig = new Rig(root.transform,key);
                rigs.Add(root,rig);
                if (rig.weapon>=0) PoseWeapon(root,0f,0f);
            }
            return root;
        }

        // Pivots are in model space in the file. Link only the moving joints,
        // leaving the hull and the suspended mounting blocks as static batches.
        sealed class Rig
        {
            public readonly Transform head, wheel, tail, scarf, rotor, mouth, crown, launcher, cup, drum;
            public readonly Vector3 headRest, mouthRest, crownRest;
            public readonly Transform[] hand=new Transform[2], fore=new Transform[2], upper=new Transform[2], jaw=new Transform[2];
            public readonly int weapon;
            public readonly float phase;
            public float time,spin;
            public Rig(Transform root,string key)
            {
                weapon=key.StartsWith("weapon",StringComparison.Ordinal) ? key[key.Length-1]-'0' : -1;
                phase=key.StartsWith("boat",StringComparison.Ordinal) ? (key[key.Length-1]-'0')*1.761f : 0f;
                head=root.Find("Head");
                wheel=root.Find("Wheel");
                tail=root.Find("Tail");
                scarf=root.Find("Scarf");
                rotor=root.Find("Rotor");
                mouth=root.Find("Mouth");
                crown=root.Find("Crown");
                launcher=root.Find("Launcher");
                cup=root.Find("Cup");
                drum=root.Find("Drum");
                if(head)headRest=head.localPosition;
                if(mouth)mouthRest=mouth.localPosition;
                if(crown)crownRest=crown.localPosition;
                Attach(scarf,head);
                Attach(cup,launcher);
                for(int i=0; i<2; i++) {
                    string suffix=i==0 ? "L" : "R";
                    hand[i]=root.Find(i==0 ? "Left" : "Right");
                    fore[i]=root.Find("Fore"+suffix);
                    upper[i]=root.Find("Upper"+suffix);
                    jaw[i]=root.Find("Jaw"+suffix);
                    Attach(jaw[i],hand[i]);
                }
            }
            static void Attach(Transform child,Transform parent)
            {
                if(!child || !parent)return;
                var offset=child.localPosition-parent.localPosition;
                child.SetParent(parent,false);
                child.localPosition=offset;
            }
        }
        public static void PoseBoat(GameObject root,float time,float steer,float speed,bool boosting,float glance=0)
        {
            if(!root || !rigs.TryGetValue(root,out var a) || !a.head)return;
            float t=time+a.phase, v=Mathf.Clamp01(Mathf.Abs(speed)/23f);
            float flutter=Mathf.Sin(12f*t), bob=Mathf.Sin(5.5f*t);
            float lean=Mathf.Clamp(steer,-1f,1f);
            a.head.localPosition=a.headRest+new Vector3(.09f*lean,.026f*bob+.012f*v*flutter,.036f*v);
            a.head.localRotation=Quaternion.Euler((boosting?10f:3f)*v+2.1f*bob,
                Mathf.Clamp(lean*24f+glance,-65,65)+Mathf.Sin(2.8f*t)*3f,-lean*11f+1.8f*Mathf.Sin(3.3f*t));
            a.wheel.localRotation=Quaternion.AngleAxis(-lean*56f,new Vector3(0f,.359f,.933f));
            a.tail.localRotation=Quaternion.Euler(2.4f*Mathf.Sin(t*4.3f),lean*4.4f+Mathf.Sin(t*5f)*3.3f,0f);
            a.scarf.localRotation=Quaternion.Euler((boosting?26f:15f)*v-4f+flutter*6f,
                lean*7f+Mathf.Sin(7.1f*t)*9f,13f*Mathf.Sin(9.6f*t));
        }
        static void Link(Transform t,Vector3 from,Vector3 to)
        {
            var d=to-from;
            t.localPosition=from;
            t.localScale=new Vector3(1f,1f,d.magnitude);
            t.localRotation=Quaternion.LookRotation(d,Vector3.up);
        }
        public static void PoseWeapon(GameObject root,float time,float punch,float yaw=0)
        {
            if(!root || !rigs.TryGetValue(root,out var a) || a.weapon<0)return;
            float k=Mathf.Clamp01(punch), mid=Mathf.Sin(k*Mathf.PI);
            if(a.rotor) {
                a.spin=(a.spin+Mathf.Clamp(time-a.time,0f,.125f)*(160f+1510f*k))%360f;
                a.time=time;
                a.rotor.localRotation=Quaternion.Euler(0,a.spin,0);
                return;
            }
            if(a.launcher) {
                a.launcher.localPosition=new Vector3(-1.33f,1.14f,1.26f-.26f*k);
                a.launcher.localRotation=Quaternion.Euler(-7f*k,0,0);
                if(a.cup.gameObject.activeSelf!=(k<.14f))a.cup.gameObject.SetActive(k<.14f);
                a.drum.localRotation=Quaternion.Euler(0,0,k*470f);
                return;
            }
            for(int i=0;i<2;i++) {
                int s=i==0?-1:1;
                var hand=a.hand[i];
                float sw=Mathf.Sin(time*4f+s);
                if(a.weapon==0) {
                    Vector3 anchor=new Vector3(.924f*s,.838f,.534f);
                    var aim=Quaternion.Euler(-4f-sw*2f,s*(57.8f+31f*k),0f);
                    var to=anchor+(aim*Vector3.forward)*(.921f+2.87f*k);
                    Link(a.fore[i],anchor,to);
                    hand.localPosition=to;
                    hand.localRotation=Quaternion.Euler(0f,s*31f*k,s*18f*k);
                    hand.localScale=Vector3.one*(1f+.28f*k);
                } else if(a.weapon==1) {
                    hand.localRotation=Quaternion.Euler(-9f*k+1.4f*sw,yaw,0);
                    hand.localPosition=new Vector3(1.37f*s,1.049f,.557f)-Course.Dir(yaw)*(.303f*k);
                } else if(a.weapon==2) {
                    Vector3 anchor=new Vector3(1.31f*s,.817f,-.13f);
                    var to=new Vector3(s*(1.916f+.434f*k+.381f*mid),.91f-.218f*k+.038f*sw,-.207f-3.443f*k);
                    Link(a.fore[i],anchor,to);
                    hand.localPosition=to;
                    hand.localRotation=Quaternion.Euler(12f*sw,s*(60f*time+152f*k),s*57f*k);
                    hand.localScale=Vector3.one*(1f+.691f*k);
                } else if(a.weapon==3) {
                    var from=new Vector3(.943f*s,.759f,.33f);
                    var elbow=new Vector3(s*(2.726f-.556f*k),.901f+.396f*k,-.265f+2.22f*k);
                    var to=new Vector3(s*(4.5f-2.8f*k),.998f+.262f*mid+.064f*sw,.184f+3.316f*k+.491f*mid);
                    Link(a.upper[i],from,elbow);
                    Link(a.fore[i],elbow,to);
                    hand.localPosition=to;
                    hand.localRotation=Quaternion.Euler(-8f*mid,-s*30f*k,-s*19f*k);
                    a.jaw[i].localRotation=Quaternion.Euler(0f,s*(22f*k*k*k+2f*sw),0f);
                }
            }
        }

        public static void PoseFish(GameObject root,float time,float bite)
        {
            if(!root || !rigs.TryGetValue(root,out var a) || !a.mouth)return;
            float k=Mathf.Clamp01(bite), fin=Mathf.Sin(5.6f*time);
            a.mouth.localScale=new Vector3(1f+.12f*k,(1f-.79f*k)*(1f+.045f*Mathf.Sin(time*3.3f)),1f);
            a.mouth.localPosition=a.mouthRest+new Vector3(0f,.068f*fin+.19f*k,-.142f*k);
            a.tail.localRotation=Quaternion.Euler(8f*fin,34f*Mathf.Sin(2.87f*time),0f);
            for(int i=0;i<2;i++) a.hand[i].localRotation=Quaternion.Euler(6f*fin,0f,(i==0?1:-1)*22f*fin);
            a.crown.localPosition=a.crownRest+Vector3.up*(.298f*k);
            a.crown.localRotation=Quaternion.Euler(2.8f*fin,4f*Mathf.Sin(1.6f*time),12f*k);
        }
    }
}
