using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static Regatta.Course;
using static UnityEngine.Mathf;

namespace Regatta
{
    public sealed partial class RaceDirector
    {
        public const int TeamRule=4;
        public bool teamRun=>broadside&&rule==TeamRule;
        public bool together;
        int[] onlineTeams;
        public int Team(int pilot){
            if(online&&onlineTeams!=null)return onlineTeams[pilot];
            // Swap the second and third seats to put local pilots together.
            if(together&&crewSize==2&&(pilot==1||pilot==2))return pilot-1;
            return pilot&1;
        }
        public static string TeamName(int team)=>team==0?"Tide":"Ember";
        public static Color TeamColor(int team)=>team==0?new Color32(42,244,231,255):new Color32(255,105,79,255);
        internal bool Allies(Skiff a,Skiff b)=>teamRun&&a&&b&&Team(a.id)==Team(b.id);
        internal int TeamLane(int pilot){
            int side=Team(pilot),lane=side;
            for(int i=0;i<pilot;i++)if(Team(i)==side)lane+=2;
            return lane;
        }
        public int TeamScore(int side){
            int result=0;
            foreach(var b in boats)if(Team(b.id)==side)result+=b.score;
            return result;
        }
        static void ValidateTeams(int[] teams,int count){
            if(count<4||count>8||(count&1)!=0||teams==null||teams.Length!=count)throw new InvalidDataException();
            int sum=0;
            foreach(int t in teams){if((uint)t>1)throw new InvalidDataException();sum+=t;}
            if(sum!=count/2)throw new InvalidDataException();
        }

        public readonly int[] assists=new int[8],passes=new int[8];
        public readonly float[] assistUntil=new float[8];
        readonly int[] helper=new int[8];
        readonly float[] nextPass=new float[8];
        readonly Mesh[] insignia=new Mesh[2],passMark=new Mesh[2];
        internal void ClearRelay(int pilot){assistUntil[pilot]=0;helper[pilot]=-1;}
        void ResetTeams(){
            for(int i=0;i<8;i++){
                assists[i]=passes[i]=0;nextPass[i]=0;ClearRelay(i);
            }
        }

        // The same pick is shown to the driver and resolved on the host.
        // Favor a boat downfield or in the direction of the bow, with a clear
        // lane. The receiver never needs to stop steering to accept a throw.
        public Skiff Receiver(Skiff from){
            if(!teamRun||from.dead>0||from.cargo<1||nextPass[from.id]>time)return null;
            float best=float.PositiveInfinity;Skiff pick=null;
            foreach(var to in boats){
                if(to==from||!Allies(from,to)||to.dead>0||to.cargo>=3)continue;
                var d=to.p-from.p;
                if(d.sqrMagnitude>66*66)continue;
                float rank=d.magnitude*.47f+Dist(to.p,goal)*.62f-Vector3.Dot(from.f,d.normalized)*14-to.cargo*2;
                if(rank>=best||Physics.Linecast(from.p+Vector3.up*1.5f,to.p+Vector3.up*1.5f,1<<terrain))continue;
                best=rank;pick=to;
            }
            return pick;
        }

        internal sealed class RelayPie {
            public Skiff from,to;
            public Vector3 start,end;
            public float born,duration;
            public Transform art;
        }
        internal readonly List<RelayPie> relays=new List<RelayPie>(8);
        internal void PassPie(Skiff from){
            if(!teamRun||replica||page!=Page.Run||from.dead>0||time<nextPass[from.id])return;
            var to=Receiver(from);
            if(!to){
                if(from.bot==null)from.Say(from.cargo==0?"Pick up a pie":"No open teammate within 66 m",.76f);
                return;
            }
            Vector3 start=from.p+Vector3.up*1.65f;
            float flight=Clamp(Dist(start,to.p)/70,.18f,.94f);
            // Lead the moving receiver at release. A hard turn or boost can
            // still miss. Only a small correction is allowed during flight.
            Vector3 end=to.p+Vector3.up*1.14f+Flat(to.velocity)*flight;
            var art=course.Art("pie",start).transform;
            art.localScale=Vector3.one*1.95f;
            DressPass(art,Team(from.id));
            relays.Add(new RelayPie{from=from,to=to,start=start,end=end,born=time,duration=flight,art=art});
            nextPass[from.id]=time+.46f;
            if(--from.cargo==0)ClearRelay(from.id);
            from.Say("Pass to "+to.nick,.58f);to.Say("Pass incoming",flight);
            fx.Pop("punch",start,from.id);
        }
        static float Reach(Vector3 a,Vector3 step,Vector3 target){
            return Clamp01(Vector3.Dot(target-a,step)/Max(.00001f,step.sqrMagnitude));
        }
        void TickRelays(){
            for(int i=relays.Count-1;i>=0;i--){
                var p=relays[i];
                float u=Clamp01((time-p.born)/p.duration);
                var correction=Vector3.ClampMagnitude(p.to.p+Vector3.up*1.14f-p.end,6.5f);
                var at=Vector3.Lerp(p.start,p.end,u)+Vector3.up*(4*u*(1-u)*Min(1.55f,p.duration*3))
                    +correction*SmoothStep(0,1,InverseLerp(.52f,1,u));
                Vector3 prev=p.art.position,step=at-prev;
                bool blocked=Physics.Linecast(prev,at,out var hit,1<<terrain,QueryTriggerInteraction.Ignore);
                if(blocked){at=hit.point+hit.normal*.46f;step=at-prev;}
                Skiff caught=null;float first=2;
                foreach(var b in boats){
                    if(b==p.from||b.dead>0||b.cargo>=3)continue;
                    Vector3 catchAt=b.p+Vector3.up*1.14f;
                    float t=Reach(prev,step,catchAt);
                    float radius=b==p.to?3.85f:2.8f;
                    if(t>=first||(catchAt-prev-step*t).sqrMagnitude>radius*radius||
                       Physics.Linecast(prev+step*t,catchAt,1<<terrain))continue;
                    caught=b;first=t;
                }
                if(caught){
                    bool friendly=Allies(caught,p.from);
                    Collect(caught,!friendly);
                    if(friendly){
                        passes[p.from.id]++;
                        helper[caught.id]=p.from.id;assistUntil[caught.id]=time+6;
                        caught.Say("Caught!    Feed for +5",1.05f);
                        p.from.Say("Pass complete",.68f);
                    }else{
                        caught.Say("Intercepted!",1.08f);p.from.Say(caught.nick+" intercepted",1.08f);
                    }
                    Destroy(p.art.gameObject);
                }else if(blocked||u>=1){
                    // A live drop goes through the same collection logic as
                    // spilled cargo, including the thrower's retrieval delay.
                    DressPass(p.art,-1);
                    p.art.localScale=Vector3.one;
                    p.art.position=at;
                    var body=p.art.gameObject.AddComponent<Rigidbody>();body.useGravity=false;body.mass=2;
                    var col=p.art.gameObject.AddComponent<SphereCollider>();col.radius=.42f;col.sharedMaterial=course.rubber;
                    foreach(var b in boats)Physics.IgnoreCollision(col,b.GetComponent<Collider>());
                    body.linearVelocity=(blocked?Flat(hit.normal):Flat(step).normalized)*4+Vector3.up*2;
                    drops.Add(new Drop{tr=p.art,owner=p.from.id,born=time,body=body});
                    fx.Pop("land",at);p.from.Say("Loose pie",.72f);
                }else{
                    p.art.SetPositionAndRotation(at,Quaternion.Euler(9,u*700,8));
                    continue;
                }
                relays.RemoveAt(i);
            }
        }

        // Keep player paints intact. Port and starboard stripes and the
        // spinning pass rings use the same two colours as the radar.
        void PaintTeams(){
            for(int team=0;team<2;team++){
                insignia[team]=TeamMesh(team,false);passMark[team]=TeamMesh(team,true);
            }
            foreach(var b in boats)Badge(b.rig.transform,"Crew stripes",insignia[Team(b.id)]);
        }
        Transform Badge(Transform parent,string name,Mesh mesh){
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(parent,false);
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=look.Solid;renderer.receiveShadows=false;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }
        void DressPass(Transform pie,int team){
            var rim=pie.Find("Pass ring");
            if(team<0){if(rim)rim.gameObject.SetActive(false);return;}
            if(!rim)Badge(pie,"Pass ring",passMark[team]);
            else{rim.gameObject.SetActive(true);rim.GetComponent<MeshFilter>().sharedMesh=passMark[team];}
        }
        Mesh TeamMesh(int team,bool ring){
            var vertices=new List<Vector3>();var indices=new List<int>();var colors=new List<Color32>();
            Color32 ink=TeamColor(team);ink.a=128;
            void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d){
                int i=vertices.Count;
                vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
                for(int j=0;j<4;j++)colors.Add(ink);
                indices.AddRange(new[]{i,i+1,i+2,i,i+2,i+3,i,i+2,i+1,i,i+3,i+2});
            }
            if(ring){
                for(int j=0;j<32;j++)if(j%8!=0){
                    var a=Dir(j*11.25f);var b=Dir((j+1)*11.25f);
                    Face(a*.65f,b*.65f,b*.78f,a*.78f);
                    Face(a*.78f,b*.78f,b*.78f+Vector3.up*.1f,a*.78f+Vector3.up*.1f);
                }
            }else{
                for(int s=-1;s<=1;s+=2){
                    Face(V(1.20f*s,-1.4f,.67f),V(1.20f*s,-1.4f,.88f),V(1.24f*s,.72f,.93f),V(1.24f*s,.72f,.72f));
                    Face(V(.52f*s,-1.91f,.72f),V(.52f*s,-1.91f,.93f),V(.95f*s,-1.83f,.93f),V(.95f*s,-1.83f,.72f));
                }
            }
            var mesh=new Mesh{name=TeamName(team)+(ring?" pass":" pennant")};
            mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();
            mesh.UploadMeshData(true);course.Own(mesh);return mesh;
        }
    }
}
