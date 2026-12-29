using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;
using static Regatta.Course;

namespace Regatta
{
    public sealed partial class RaceDirector
    {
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
            course.fish.gameObject.SetActive(false);
            volleys=new Volley[boats.Length];
            foreach(var b in boats){
                volleys[b.id]=new Volley();
                int tool=b.bot==null?1:1+(b.id-1)%5;
                b.rack=1|(1<<tool);
                b.Equip(b.bot==null?0:tool);
            }
            BuildUndertow();
        }
        Vector3 Rival(Skiff b){
            // Keep the camera on the same rival through a pass. A new hit
            // transfers focus, otherwise favour reachable boats in front.
            var v=volleys[b.id];
            if(v.rival&&v.rival.dead<=0&&v.focus>time)return v.rival.p;
            float best=float.MaxValue;
            v.rival=null;
            foreach(var o in boats){
                if(o==b||o.dead>0)continue;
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
            int points=damage+(aerial?10:0)+(sink?25:0);
            a.score+=points;
            v.points=points;
            v.call=sink?"SUNK!":aerial?"AIR HIT!":Calls[kind];
            v.last=time;
            v.impact=b.p+Vector3.up*2.5f;
            v.rival=b;v.focus=time+1.6f;
            if(sink){volleys[b.id].chain=0;a.Say("Sank "+b.nick+"   +25",1.05f);}
            else if(aerial)a.Say("Air bonus   +10",.75f);
            if(a.bot==null&&v.chain==3)fx.Pop("full",a.p,a.id);
        }

        // Aimed on release, never homes. The arc is swept against both the
        // shoreline and moving hulls so a miss can be dodged or intercepted.
        public void Fling(Skiff b){
            if(!broadside||page!=Page.Run||b.dead>0||time<volleys[b.id].reload)return;
            if(b.cargo==0){if(b.bot==null)b.Say("Out of pies",.65f);return;}
            var from=b.p+Vector3.up*1.58f+b.f*1.65f;
            var end=from+b.f*47-Vector3.up*.82f;
            float best=float.MaxValue;
            foreach(var o in boats){
                if(o==b||o.dead>0||o.guard>0)continue;
                var d=Flat(o.p-b.p);float len=d.magnitude,dot=Vector3.Dot(d.normalized,b.f);
                if(len>46||dot<.85f||Physics.Linecast(from,o.p+Vector3.up,1<<terrain))continue;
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
            b.rb.AddForce(-b.f*1.45f,ForceMode.VelocityChange);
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
                if(delta.sqrMagnitude>.000001f&&Physics.SphereCast(p.art.position,.8f,delta.normalized,out var hit,delta.magnitude,(1<<terrain)|(1<<hull))){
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
