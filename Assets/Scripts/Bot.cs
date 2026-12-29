using UnityEngine;
using static UnityEngine.Mathf;

namespace Regatta
{
    // A skipper only writes the same Helm controls available to a human.
    // No boost/fuel cheats, teleport recovery or knowledge of future spawns.
    public sealed class Bot
    {
        static readonly Vector3[] Launches = {
            Course.V(0,-9), Course.V(-32,11), Course.V(33,14), Course.V(14,-44), Course.V(-12,39)
        };
        static readonly Vector3[] Runs = {
            Vector3.forward, Vector3.back, Vector3.forward, Vector3.left, Vector3.right
        };

        Vector3 destination;
        float decide, reverse, stalled, switchDelay, triggerDelay, jumpDelay;
        float lane, escapeTurn, preferredSide, aimError;
        float burstUntil, nextBurst, nextHunt, chaseUntil;
        Skiff quarry;
        int previousGate=-1, previousLoad=-1, obstruction=-1;
        bool banking, tightTurn;
        uint random;

        float Sample()
        {
            // Local generator keeps effects and unrelated bots out of the decisions.
            random=unchecked(1664525u*random+1013904223u);
            return (random>>8)*(1f/16777216f);
        }
        static float Angle(Vector3 from,Vector3 to) =>
            Atan2(from.z*to.x-from.x*to.z,Vector3.Dot(from,to));

        static float Cost(Skiff b, Vector3 pos)
        {
            Vector3 v=Course.Flat(pos-b.p);
            float d=v.magnitude;
            float price=d+Abs(Angle(b.f,v))*4.6f;
            if(d<6f)return price;
            Vector3 dir=v/d;
            // Penalize a pie behind a solid headland when an open lane is nearby.
            foreach(var rock in Course.rocks) {
                Vector3 delta=Course.Flat(rock.p-b.p);
                float along=Vector3.Dot(delta,dir);
                float r=rock.r+1.55f;
                if(along>0 && along<d && delta.sqrMagnitude-along*along<r*r)
                    price+=r*1.22f;
            }
            return price;
        }

        // Keep the player's opening line through the starter pies clear.
        // This also excludes a shortcut across that line to the opposite bank.
        static bool OpeningLane(Vector3 from,Vector3 target,float time)
        {
            if(time>=6f || target.z>6f*Course.scale)return false;
            return Abs(target.x)<4.5f*Course.scale || (from.z<0 && from.x*target.x<0);
        }

        // Occasional short interception runs give the longer crossings a
        // little risk. No dogpiling, and don't chase a rat across the whole map.
        bool Intercept(Skiff b,RaceDirector g,Vector3 fish)
        {
            bool duel=g.hotPie && b.cargo>0;
            float home=Course.Dist(b.p,fish);
            if(g.time<6 || g.left<(duel?home/19f+1f:7f) || (!duel && b.cargo>1) || b.hp<39 ||
               (duel && (home<14 || g.HotLeft(b)>0))) {
                quarry=null;
                return false;
            }
            if(g.time>=chaseUntil || !quarry || quarry.dead>0 || quarry.cargo==0)
                quarry=null;
            if(!quarry && g.time>=nextHunt){
                nextHunt=g.time+1.3f+Sample()*1.6f;
                float best=0;
                foreach(var rival in g.boats) {
                    if(rival==b || rival.dead>0 || rival.cargo<(duel?1:2) || rival.guard>0)continue;
                    float d=Course.Dist(rival.p,b.p);
                    float bank=Course.Dist(rival.p,fish);
                    bool prize=g.HotLeft(rival)>0;
                    if(duel){
                        // Cut across a delivery lane, never turn a six-pie
                        // run around to hunt on the opposite side of the pool.
                        if(d>(prize?47:35) || bank<Course.range || d+bank>home+(prize?35:18))continue;
                    }else if(d>40 || bank<10f+.38f*d)continue;
                    bool marked=false;
                    foreach(var other in g.boats)
                        if(other.bot!=null && other.bot.quarry==rival && other.bot.chaseUntil>g.time)
                            {marked=true;break;}
                    if(marked)continue;
                    float score=24f+rival.cargo*6f-Cost(b,rival.p)+(prize?22:0);
                    if(score>best){ best=score; quarry=rival; }
                }
                if(quarry){
                    chaseUntil=g.time+(duel?.94f:1.3f)+Sample()*.92f;
                    nextHunt=g.time+(duel?4.3f:7.5f)+(b.id%3)*2f+Sample()*3f;
                }
            }
            if(!quarry)return false;
            // Predict the crossing using observed velocity, not future input.
            var v=Course.Flat(quarry.rb.linearVelocity);
            float lead=Clamp(Course.Dist(b.p,quarry.p)/33f,.06f,.91f);
            destination=Vector3.ClampMagnitude(Course.Flat(quarry.p)+v*lead,Course.radius-4f);
            return true;
        }

        void Decide(Skiff b, RaceDirector g)
        {
            decide=.137f+.105f*Sample();
            aimError=(Sample()-.5f)*(.088f+.031f*(b.id%3));
            previousLoad=b.cargo;
            previousGate=b.passed;
            banking=false;
            if(g.race) {
                // Cut towards the exit, staying well inside the scoring radius.
                int i=b.nextGate;
                var gate=Course.gates[i];
                int total=Course.gates.Length;
                var entry=(gate-Course.gates[(i+total-1)%total]).normalized;
                var exit=(Course.gates[(i+1)%total]-gate).normalized;
                tightTurn=Vector3.Dot(entry,exit)<.625f;
                // Aim for the inside hip, not a line through the middle of the
                // arch that sends the boat straight into the next headland.
                destination=gate+(exit-entry).normalized*(4.18f+.52f*lane);
                return;
            }
            // Only plan for the next location during the visible warning.
            float direct=Max(0,Cost(b,g.goal)-Course.range);
            float arrival=direct/(b.fuel>44?23f:18f)+.19f;
            bool forecast=g.move<=6 && g.move<arrival && g.move+.32f<g.left;
            var fish=forecast ? g.next : g.goal;
            float bank=Course.Dist(b.p,fish);
            float stop=Cost(b,fish);
            if(g.HotLeft(b)>0) {
                quarry=null;
                destination=fish;
                banking=true;
                return;
            }
            if(Intercept(b,g,fish))return;
            // Some skippers bank in pairs; greedy ones are worth hunting.
            int limit=b.hp<38?1:2+(b.id*3)%4;
            bool rush=g.left<Max(4.8f,stop/18f+1.65f) || (g.left<12 && b.cargo>=2);
            bool commit=b.cargo>0 && (b.cargo>=limit || bank<14f || rush);
            float best=float.PositiveInfinity;
            Vector3 target=fish;
            if(!commit) {
                foreach(var p in g.course.items) {
                    if(p.due>g.time || OpeningLane(b.p,p.p,g.time))continue;
                    if(p.kind>=0 && (b.rack==63 || b.cargo>1 || Course.Dist(b.p,p.p)>20))continue;
                    float cost=Cost(b,p.p);
                    if(p.kind>=0)cost+=b.rack==1?2f:8f;
                    else {
                        // Take the open pie rather than following the pack.
                        foreach(var rival in g.boats) {
                            if(rival==b || rival.dead>0 || rival.cargo>=6) continue;
                            float d=Course.Dist(rival.p,p.p);
                            if(d<18f && d+1.2f<Course.Dist(b.p,p.p))cost+=11f;
                        }
                    }
                    cost+=Course.Dist(p.p,fish)*(b.cargo>0?.39f:.075f);
                    if(Course.Dist(p.p,destination)<.15f)cost-=4.6f;
                    if(cost<best){best=cost;target=p.p;}
                }
                foreach(var drop in g.drops) {
                    if(!drop.tr || (drop.owner==b.id && g.time-drop.born<1.2f))continue;
                    var p=drop.tr.position;
                    if(OpeningLane(b.p,p,g.time))continue;
                    float cost=Cost(b,p)-5.8f+Course.Dist(p,fish)*(b.cargo>0?.36f:.05f);
                    if(cost<best){best=cost;target=p;}
                }
            }
            // Avoid a long diversion on the way to a certain delivery.
            if(b.cargo>0 && (commit || best>stop*.46f+10.4f*Course.scale-2.1f*b.cargo)) {
                target=fish;
                banking=true;
            }
            // Stay on the original flank when crossing the opening straight
            // en route to a distant pie or the fish. Release at the far end.
            if(g.time<6f && b.p.z<6f*Course.scale && target.z>6f*Course.scale) {
                float side=Sign(Course.starts[b.id].x);
                if(target.x*side<8f)target=Course.V(side*8f,8f*Course.scale);
            }
            destination=Course.Flat(target);
        }

        // Find the first solid obstruction along the intended line. Keep the
        // chosen side until the tangent clears to prevent left/right indecision.
        Vector3 Detour(Skiff b, RaceDirector g, Vector3 route, float distance, out bool vault)
        {
            Vector3 p=Course.Flat(b.p);
            float nearest=Min(distance,20f+.64f*b.speed);
            int found=-1;
            float radius=0, side=0;
            Vector3 obstacle=Vector3.zero;
            vault=false;
            var rocks=Course.rocks;
            int n=rocks.Length, end=n+Launches.Length;
            for(int i=0;i<end+Course.traps.Length;i++){
                Vector3 center;
                float r;
                if(i<n) {
                    var rock=rocks[i];
                    center=rock.p;
                    r=rock.r+2.55f;
                } else if(i<end){
                    int j=i-n;
                    // A ramp is free speed from the low side. Avoid its lip from behind.
                    if(Vector3.Dot(route,Runs[j])>.49f || b.p.y>1.4f)continue;
                    center=Launches[j]*Course.scale+Runs[j]*1.5f;
                    r=4.9f;
                } else {
                    int j=i-end;
                    var d=g.course.dangers[j];
                    if(d==null || ((!d.warning || !d.warning.gameObject.activeSelf) &&
                       (!d.arm || !d.arm.gameObject.activeSelf || d.arm.position.y< -4))) continue;
                    center=Course.traps[j];
                    r=5.9f;
                }
                Vector3 to=center-p;
                float ahead=Vector3.Dot(route,to);
                if(ahead<=0 || ahead>nearest)continue;
                float across=route.z*to.x-route.x*to.z;
                if(Abs(across)>r+(i==obstruction?.4f:0))continue;
                if(i>=n&&i<end&&b.wet&&b.speed>10&&ahead<10.9f&&
                   Vector3.Dot(b.f,route)>.82f&&jumpDelay<=0) { vault=true; continue; }
                nearest=ahead;found=i;radius=r;side=across;obstacle=to;
            }
            if(found<0){obstruction=-1;return route;}
            if(found!=obstruction) {
                obstruction=found;
                preferredSide=Abs(side)<.6f ? (lane>0?1:-1) : -Sign(side);
            }
            var normal=obstacle.normalized;
            var right=Course.V(normal.z,-normal.x);
            float sin=Clamp01(radius/Max(.01f,obstacle.magnitude));
            float cos=Sqrt(1f-sin*sin);
            if(obstacle.sqrMagnitude<radius*radius)cos=-.31f;
            return (normal*cos+right*(preferredSide*sin)).normalized;
        }

        bool Attack(Skiff b,RaceDirector g,ref float error)
        {
            if(triggerDelay>0 || Abs(error)>1.75f)return false;
            float best=-1e5f;
            Skiff mark=null;
            float d=0, dot=0, bearing=0;
            foreach(var o in g.boats) {
                if(o==b || o.dead>0 || Abs(o.p.y-b.p.y)>2.8f || g.hotPie && o.guard>0)continue;
                if(!g.race && g.time<6 && o.bot==null && o.p.z<6f*Course.scale && Abs(o.p.x)<4.5f*Course.scale)continue;
                Vector3 delta=Course.Flat(o.p-b.p);
                float range=delta.magnitude;
                if(range>30 || range<.01f)continue;
                float alignment=Vector3.Dot(delta,b.f)/range;
                if(range>7f && alignment<.87f)continue;
                float value=(g.race?(o.passed>=b.passed?2:0):o.cargo*1.4f)-range+.5f*alignment;
                if(g.hotPie)value+=g.HotLeft(o)>0?14:o==quarry?6:0;
                if(value<=best) continue;
                best=value; mark=o; d=range; dot=alignment; bearing=Angle(b.f,delta);
            }
            if(mark==null)return false;
            int w=b.weapon;
            if(g.hotPie){
                if(b.active>0 || b.reel>0)return false;
                bool Ready(int n)=>(b.rack&(1<<n))!=0 && b.ready[n]<=g.time;
                int tool=d<6.6f && dot>-.06f && Ready(3)?3:
                         d<6.4f && Ready(4)?4:
                         d<6.1f && Ready(2)?2:
                         d<8.3f && dot>.5f && Ready(0)?0:
                         d>8 && dot>.94f && !banking && Ready(5)?5:
                         d>5 && dot>.95f && Ready(1)?1:-1;
                if(tool<0)return false;
                if(tool!=w){
                    if(switchDelay<=0){
                        b.Equip(tool);switchDelay=.8f;triggerDelay=.11f+.07f*Sample();
                    }
                    return false;
                }
                if((tool==1 || tool==5) && !banking)error=Lerp(error,bearing,.39f);
                triggerDelay=(tool==1?.48f:.64f)+.16f*Sample();
                return true;
            }
            if(switchDelay<=0) {
                int next=w;
                if(d<6.3f && dot<-.42f && (b.rack&4)!=0)next=2;
                else if(d<7.1f && dot>-.1f && (b.rack&8)!=0)next=3;
                else if(d<5.7f && dot>-.45f && w!=4 && w!=1)next=0;
                else if(d>8f && dot>.94f && (b.rack&2)!=0)next=1;
                if(next!=w) {
                    b.Equip(next);
                    switchDelay=1.05f+Sample()*.45f;
                    triggerDelay=.09f+Sample()*.11f;
                    return false;
                }
            }
            bool fire=w==0 ? d<5.65f && dot>-.36f :
                      w==1 ? d<28f && dot>.95f :
                      w==2 ? d<6.3f && dot<.22f :
                      w==3 ? d<7.25f && dot>-.08f :
                      w==4 ? d<5.34f && b.wet :
                      d>8f && d<23f && dot>.95f && !banking;
            if(!fire)return false;
            if((w==1 || w==5) && !g.race && !banking)
                error=Lerp(error,bearing,.43f);
            triggerDelay=(w==1?.31f:.58f)+.17f*Sample();
            return true;
        }

        public Helm Think(Skiff b,RaceDirector g,float dt)
        {
            if(random==0) {
                random=(uint)(71+b.id*173);
                lane=((b.id*5)%7-3)*.43f;
                triggerDelay=.5f;
            }
            var h=new Helm();
            jumpDelay-=dt;
            triggerDelay-=dt;
            switchDelay-=dt;
            if(g.time<.11f+.046f*(b.id%5) || b.dead>0)return h;
            if(b.rail!=0){stalled=0;decide=0;return h;}
            if((decide-=dt)<=0f || previousLoad!=b.cargo || previousGate!=b.passed) Decide(b,g);
            if(reverse>0f) {
                reverse-=dt;
                h.gas=-.82f; h.turn=escapeTurn;
                if(reverse<=0){decide=0;obstruction=-1;}
                return h;
            }
            Vector3 to=Course.Flat(destination-b.p);
            float d=to.magnitude;
            var path=Detour(b,g,to.normalized,d,out var vault);
            float error=Angle(b.f,path)+aimError;
            float turn=Abs(error);
            if(b.wet && b.speed<2.35f)stalled+=dt;
            else stalled=0;
            if(stalled>.62f) {
                stalled=0;reverse=.41f+Sample()*.18f;
                escapeTurn=Abs(error)>.26f?Sign(error):(lane>0?1:-1);
                h.jump=jumpDelay<=0;
                if(h.jump)jumpDelay=1.64f;
                return h;
            }
            h.fire=Attack(b,g,ref error);
            h.turn=Clamp(error*(g.race?2.43f:2.12f),-1f,1f);
            bool close=d<12 && !banking;
            float cruise=g.race?.935f+.016f*(b.id%4):.735f+.048f*(b.id%4);
            float corner=Clamp01((turn-.22f)/1.34f);
            h.gas=Lerp(cruise,close?.13f:.28f,corner);
            if(turn>1.99f)h.gas=b.speed>6 ? -.22f:.04f;
            if(obstruction>=0 && turn>.55f)h.gas=Min(h.gas,.52f);
            h.slide=b.wet && b.speed>11.5f && turn>1.02f && turn<2.38f && obstruction<0;
            if(g.race && tightTurn && d<10.4f && b.speed>12f+.4f*lane)
                h.gas=-.73f;
            // Meter long runs in bursts. Leave enough distance to turn into
            // the gate or collect the pie, with no fuel threshold stuttering.
            float rollout=g.race ? (tightTurn?32f:23f) : banking?14f:21f;
            bool clear=obstruction<0 && !vault && turn<.17f && d>rollout && b.wet;
            if(clear && g.time>=nextBurst && b.fuel>37f+3f*(b.id%4) &&
               (g.race || banking || quarry!=null || b.cargo>=2 || d>45f)) {
                burstUntil=g.time+.50f+.31f*Sample()+(banking?.21f:0);
                nextBurst=burstUntil+.87f+.18f*(b.id%3)+.4f*Sample();
            }
            h.boost=clear && g.time<burstUntil && b.fuel>13;
            if(vault && jumpDelay<=0 && b.wet) {
                h.jump=true;
                jumpDelay=1.58f;
            }
            return h;
        }
    }
}
