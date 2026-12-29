using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;
using static Regatta.Course;

namespace Regatta
{
    public sealed partial class RaceDirector
    {
        // Four straits between reefs. Mirrored opponents are across the water,
        // never off the side of the starting boat. Odd grids get a free flanker.
        internal static readonly float[] Banks={27,-27,87,-87};
        readonly Vector4[] battleJets={
            new Vector4(39,-105,4.4f,0),new Vector4(39,105,4.4f,0),
            new Vector4(-39,-105,4.4f,0),new Vector4(-39,105,4.4f,0),
            new Vector4(99,-98,4.4f,0),new Vector4(99,98,4.4f,0),
            new Vector4(-99,-98,4.4f,0),new Vector4(-99,98,4.4f,0),
            new Vector4(132,-45,4.4f,0),new Vector4(-132,45,4.4f,0),
            new Vector4(12,-25,4.4f,0),new Vector4(-12,25,4.4f,0)
        };
        internal static Vector3 LaunchPoint(int id){
            float x=Banks[id/2];
            return V(x,(id%2==0?-1:1)*(Abs(x)<50?158:150));
        }
        internal Skiff Opposite(int id){
            int other=id^1;
            if(other>=boats.Length)other=id==6?3:1; // unpaired flank faces the nearest occupied lane
            return boats[other];
        }
        // Return just outside the fight. Search two rings on the open water,
        // avoiding reefs, ramps, active smash zones and occupied spawn sites.
        internal Vector3 Reentry(Skiff pilot,out Vector3 heading){
            Vector3 best=LaunchPoint(pilot.id);
            heading=-best.normalized;
            float cost=float.PositiveInfinity;
            for(int j=0;j<32;j++){
                Vector3 p=Dir(22.5f*(j%16+pilot.id*3)+11.25f*(j/16))*(j<16?76:122);
                if(Physics.CheckSphere(p+Vector3.up,6,1<<terrain,QueryTriggerInteraction.Ignore))continue;
                bool danger=false;
                foreach(var arm in traps)if(Dist(p,arm)<12)danger=true;
                if(danger)continue;
                float nearest=1000;Vector3 toward=Vector3.zero;
                foreach(var o in boats){
                    if(!o||o==pilot||o.dead>0)continue;
                    float d=Dist(p,o.p);
                    if(d<nearest){nearest=d;toward=Flat(o.p);}
                }
                float price=Abs(nearest-61)+4*Max(0,45-nearest)+(j<16?0:7);
                if(price>=cost)continue;
                cost=price;best=p;heading=(toward-p).normalized;
            }
            return best;
        }
        public sealed class Volley {
            public int chain, best, points;
            public float last=-10, reload;
            public string call;
            public Vector3 impact;
            public Skiff rival;
            public float focus;
        }
        [System.NonSerialized] public Volley[] volleys;
        static readonly string[] Calls={"POW!","ZING!","PRICKLE!","SNIP!","WHIRR!","YOINK!","CRUNCH!","SLAM!","SPLAT!"};
        sealed class Pastry {
            public Skiff owner;
            public Transform art;
            public Vector3 origin, end;
            public float start, duration;
            public bool aerial;
            public Vector3 At(float t)=>Vector3.Lerp(origin,end,t)+Vector3.up*(4*t*(1-t)*Min(3,duration*4));
        }
        readonly List<Pastry> flights=new List<Pastry>(12);

        void StartBroadside(){
            course.fish.gameObject.SetActive(pieRun);
            volleys=new Volley[boats.Length];
            foreach(var b in boats){
                volleys[b.id]=new Volley();
                int tool=b.bot==null?1:1+(b.id-1)%5;
                b.rack=1|(1<<tool);
                b.Equip(b.bot==null?0:tool);
            }
            BuildUndertow();
            OpenPorts();
            BeginParty();
            if(freeRide){
                foreach(var item in course.items)item.tr.gameObject.SetActive(false);
                course.items.Clear();
                foreach(var trap in course.dangers){
                    trap.arm.gameObject.SetActive(false);
                    trap.warning.gameObject.SetActive(false);
                }
                OpenDrive();
            }
        }
        void OpenDrive(){
            priorBow[0]=boats[0].p;
            takeoffs[0]=links[0]=0;railUntil[0]=launchReady[0]=-1;
            for(int j=0;j<4;j++)due[0,j]=0;
        }
        Vector3 Rival(Skiff b){
            // Keep the camera on the same rival through a pass. A new hit
            // transfers focus, otherwise favour reachable boats in front.
            var v=volleys[b.id];
            if(rule==1&&crownId>=0&&crownId!=b.id){
                v.rival=boats[crownId];v.focus=time;
                return v.rival.p;
            }
            if(v.rival&&v.rival.dead<=0&&v.focus>time&&!Allies(b,v.rival))return v.rival.p;
            if(time<6 && v.last<0){
                var across=Opposite(b.id);
                if(across.dead<=0&&!Allies(b,across)){
                    v.rival=across;v.focus=time+.3f;
                    return across.p;
                }
            }
            float best=float.MaxValue;
            v.rival=null;
            foreach(var o in boats){
                if(o==b||o.dead>0||Allies(b,o))continue;
                var d=Flat(o.p-b.p);
                float cost=d.magnitude-12*Vector3.Dot(b.f,d.normalized)+(o.guard>0?7:0);
                if(cost<best){best=cost;v.rival=o;}
            }
            v.focus=time+.85f;
            return v.rival?v.rival.p:Vector3.zero;
        }
        void Award(Skiff a,Skiff b,int kind,int damage,bool aerial){
            // Score actual hull removed, irrespective of the number of ticks
            // in an attack. A sink cannot claim overkill. No reward for hazards.
            var v=volleys[a.id];
            bool sink=b.hp==0;
            v.chain=time-v.last<2.25f?v.chain+1:1;
            v.best=Max(v.best,v.chain);
            bool stolen=rule==1&&ClaimCrown(a,b,sink);
            int points=rule==0?damage+(aerial?10:0)+(sink?25:0):0;
            a.score+=points;
            v.points=points;
            v.call=stolen?"CROWN!":sink?"SUNK!":aerial?"AIR HIT!":Calls[kind];
            v.last=time;
            v.impact=b.p+Vector3.up*2.5f;
            v.rival=b;v.focus=time+1.6f;
            if(sink)volleys[b.id].chain=0;
            if(rule==0&&sink)a.Say("Sank "+b.nick+"   +25",1.05f);
            else if(rule==0&&aerial)a.Say("Air bonus   +10",.75f);
            if(a.bot==null&&v.chain==3)fx.Pop("full",a.p,a.id);
        }

        // Aimed on release, never homes. The arc is swept against both the
        // shoreline and moving hulls so a miss can be dodged or intercepted.
        public void Fling(Skiff b)=>Fling(b,Pointer(b));
        internal void Fling(Skiff b,Vector2? pointer){
            if(!broadside||page!=Page.Run||b.dead>0||time<volleys[b.id].reload)return;
            if(b.cargo==0){if(b.bot==null)b.Say("Out of pies",.65f);return;}
            var aim=pointer.HasValue?ResolveAim(b,pointer):default;
            var bearing=pointer.HasValue?Flat(aim.dir).normalized:b.f;
            var from=b.p+Vector3.up*1.58f+bearing*1.65f;
            var end=from+bearing*47-Vector3.up*.82f;
            if(pointer.HasValue)
                end=b.p+bearing*Clamp(Flat(aim.dir*aim.range).magnitude,4,48)+Vector3.up*.87f;
            float best=float.MaxValue;
            foreach(var o in boats){
                if(o==b||o.dead>0||Allies(b,o)||(pointer.HasValue?o!=aim.target:o.guard>0))continue;
                var d=Flat(o.p-b.p);float len=d.magnitude,dot=Vector3.Dot(d.normalized,bearing);
                if(len>46||(!pointer.HasValue&&dot<.85f)||Physics.Linecast(from,o.p+Vector3.up,1<<terrain))continue;
                float cost=len+(1-dot)*108;
                if(cost>=best)continue;
                best=cost;
                var point=o.p+Vector3.up*.87f;
                var lead=Flat(o.rb.linearVelocity);
                end=point+lead*Min(.56f,Dist(point,from)/55);
                end=point+lead*Min(.62f,Dist(end,from)/55);
            }
            var pie=course.Art("pie",from).transform;
            pie.localScale=Vector3.one*1.65f;
            flights.Add(new Pastry{owner=b,art=pie,origin=from,end=end,start=time,duration=Clamp(Dist(end,from)/55,.09f,.97f),aerial=b.p.y>=1.5f});
            b.cargo--;volleys[b.id].reload=time+.82f;
            if(teamRun&&b.cargo==0)ClearRelay(b.id);
            b.rb.AddForce(-bearing*1.45f,ForceMode.VelocityChange);
            fx.Pop("punch",from,b.id);
        }
        void TickFling(float dt){
            for(int i=flights.Count-1;i>=0;i--){
                var p=flights[i];
                float age=(time-p.start)/p.duration;
                var at=p.At(Clamp01(age));
                var delta=at-p.art.position;
                var dir=Flat(p.end-p.origin).normalized;
                bool stop=age>=1;
                if(delta.sqrMagnitude>.000001f&&VolleyCast(p.owner,p.art.position,.8f,delta.normalized,delta.magnitude,out var hit)){
                    if(hit.rigidbody&&hit.rigidbody.TryGetComponent<Skiff>(out var rival)){
                        if(rival!=p.owner){
                            Hurt(rival,p.owner,23,dir*14+Vector3.up*7,false,8,p.aerial);
                            stop=true;
                        }
                    }else stop=true;
                }
                if(stop){
                    fx.Pop("land",at);
                    Destroy(p.art.gameObject);flights.RemoveAt(i);
                }else p.art.SetPositionAndRotation(at,Quaternion.Euler(22,age*980,-15));
            }
        }
    }
}
