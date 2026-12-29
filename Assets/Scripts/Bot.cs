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
        // Broadside ramps are already in world space. Cache their headings
        // once rather than rebuilding every angle for every boat at 120 Hz.
        static class RampLines
        {
            public static Vector3[] Forward=>SeaLanes.Directions;
        }

        Vector3 destination;
        float decide, reverse, stalled, switchDelay, triggerDelay, jumpDelay;
        float lane, escapeTurn, preferredSide, aimError;
        float burstUntil, nextBurst, nextHunt, chaseUntil;
        float peelUntil, nextPie;
        Vector3 peelPoint;
        Transform pickup, missed;
        float pickupUntil, skipUntil, nextRelay;
        int cut=-1;
        bool linedUp, linking;
        float routeUntil, nextRoute;
        Vector3 run;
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
            if(g.time<6 || g.left<7 || b.cargo>1 || b.hp<39) {
                quarry=null;
                return false;
            }
            if(g.time>=chaseUntil || !quarry || quarry.dead>0 || quarry.cargo==0)
                quarry=null;
            if(!quarry && g.time>=nextHunt){
                nextHunt=g.time+1.3f+Sample()*1.6f;
                float best=0;
                foreach(var rival in g.boats) {
                    if(rival==b || rival.dead>0 || rival.guard>0 || g.Allies(b,rival))continue;
                    if(rival.cargo<2 && !(g.teamRun&&rival.cargo==1&&g.assistUntil[rival.id]>g.time))continue;
                    float d=Course.Dist(rival.p,b.p);
                    if(d>40 || Course.Dist(rival.p,fish)<10f+.38f*d)continue;
                    bool marked=false;
                    foreach(var other in g.boats)
                        if(other.bot!=null && other.bot.quarry==rival && other.bot.chaseUntil>g.time)
                            {marked=true;break;}
                    if(marked)continue;
                    float score=24f+rival.cargo*6f-Cost(b,rival.p);
                    if(g.teamRun&&g.assistUntil[rival.id]>g.time)score+=9;
                    if(score>best){ best=score; quarry=rival; }
                }
                if(quarry){
                    chaseUntil=g.time+1.3f+Sample()*.92f;
                    nextHunt=g.time+7.5f+(b.id%3)*2f+Sample()*3f;
                }
            }
            if(!quarry)return false;
            // Predict the crossing using observed velocity, not future input.
            var v=Course.Flat(quarry.rb.linearVelocity);
            float lead=Clamp(Course.Dist(b.p,quarry.p)/33f,.06f,.91f);
            destination=Vector3.ClampMagnitude(Course.Flat(quarry.p)+v*lead,Course.radius-4f);
            return true;
        }

        // Approach a channel from either mouth. The line through the middle
        // intersects solid land if targeted directly from the inner basin.
        bool RunChannel(Skiff b,RaceDirector g)
        {
            bool capture=g.rule==2;
            if(cut<0){
                if(g.time<nextRoute || g.left<2)return false;
                nextRoute=g.time+.76f+Sample()*.65f;
                bool hurt=b.hp<49;
                bool duel=g.boats.Length==2;
                float best=capture?float.PositiveInfinity:duel?(hurt?95:52):(hurt?170:134);
                if(!capture && !hurt && quarry && quarry.dead<=0 && quarry.hp<30 && Course.Dist(quarry.p,b.p)<28)return false;
                for(int i=0;i<SeaLanes.Cuts.Length;i++){
                    if(!g.CutReady(b.id,i)||(capture&&g.portOwner[i]==b.id))continue;
                    var center=SeaLanes.Cuts[i];
                    var axis=Vector3.Cross(center.normalized,Vector3.up);
                    bool featured=g.rule==0&&g.FeaturedCut==i;
                    int inbound=0;
                    foreach(var other in g.boats)
                        if(other!=b && other.bot!=null && other.bot.cut==i && other.dead<=0)inbound++;
                    // One defender and one challenger can share a rich port.
                    // A third skipper usually has a better lane elsewhere.
                    float crowd=featured?Max(0,inbound-1)*84+inbound*14:inbound*74;
                    for(int side=-1;side<=1;side+=2){
                        var dir=axis*side;
                        var entry=center-dir*32;
                        var approach=Course.Flat(entry-b.p);
                        if(approach.magnitude>25*g.left-22)continue;
                        float cost=Cost(b,entry)+crowd+19*(1-Vector3.Dot(approach.normalized,dir));
                        if(featured)cost-=duel?18:58;
                        if(capture&&g.portOwner[i]>=0)cost-=19;
                        if(cost>=best)continue;
                        best=cost;cut=i;run=dir;
                        routeUntil=g.time+3.2f+approach.magnitude/19;
                    }
                }
                if(cut<0)return false;
                linedUp=false;
                linking=!duel && g.left>8 && Sample()<.43f;
                chaseUntil=0;
            }
            var gate=SeaLanes.Cuts[cut];
            var offset=Course.Flat(b.p)-gate;
            float along=Vector3.Dot(offset,run);
            float across=Abs(Vector3.Dot(offset,gate.normalized));
            bool scored=!g.CutReady(b.id,cut);
            // Steer clear of the far shoulder before peeling away. Some runs
            // continue straight onto the outer rail and into the next channel.
            if(g.time>=routeUntil || (scored && (along>(linking?68:23) || across>15)) || (linedUp && !scored && along>8)){
                cut=-1;nextRoute=g.time+(capture?.14f+Sample()*.31f:(scored?6.4f:2.2f)+Sample()*3.2f);
                return false;
            }
            if(!linedUp && ((along<-21 && along>-46 && across<10) || (along<0 && across<5)))
                linedUp=true;
            if(linedUp && !scored && across>15)linedUp=false;
            destination=gate+run*(scored?76:linedUp?5:-32);
            banking=true;
            aimError*=.2f;
            return true;
        }

        // The boat carrying the crown tries to break the line of fire.
        // Other skippers vary their interception angle by leading the runner.
        void ChaseCrown(Skiff b,RaceDirector g)
        {
            cut=-1;
            if(g.crownId!=b.id){
                quarry=g.boats[g.crownId];
                var speed=Course.Flat(quarry.rb.linearVelocity);
                float lead=Clamp(Course.Dist(b.p,quarry.p)/(29+8*(b.id%3)),.06f,1.6f);
                destination=Vector3.ClampMagnitude(Course.Flat(quarry.p)+speed*lead,Course.radius-7);
                peelUntil=0;
                return;
            }
            quarry=null;
            if(g.time>=peelUntil || Course.Dist(b.p,peelPoint)<10){
                var origin=Course.Flat(b.p);
                float best=float.NegativeInfinity;
                for(int i=0;i<12;i++){
                    var heading=Course.Dir(i*30);
                    var target=Vector3.ClampMagnitude(origin+heading*51,Course.radius-22);
                    float escape=132;
                    foreach(var other in g.boats)
                        if(other!=b&&other.dead<=0)escape=Min(escape,Course.Dist(target,other.p));
                    float value=escape+Vector3.Dot(b.f,heading)*18+Course.Dist(origin,target)*.67f;
                    if(value>best){best=value;peelPoint=target;}
                }
                peelUntil=g.time+1.2f+Sample()*.57f;
            }
            destination=peelPoint;
        }

        // A pass has three beats: pick a lane, cross a rival's bow, then
        // break clear. Give the other skipper a chance to turn and retaliate.
        void PickPass(Skiff b,RaceDirector g)
        {
            // Sail the open channel before cutting across. Human pilots can
            // leave their lane or boost early and still be attacked normally.
            if(g.rule==1&&g.crownId>=0){ChaseCrown(b,g);return;}
            if(g.time<(g.rule==2?.65f:4.2f)){
                quarry=g.Opposite(b.id);
                destination=RaceDirector.LaunchPoint(b.id);
                destination.z*=-.45f;
                chaseUntil=6.4f;
                return;
            }
            if(g.time<peelUntil){destination=peelPoint;return;}
            if(g.rule!=1&&RunChannel(b,g))return;
            if(!quarry || quarry.dead>0 || quarry.guard>0 || g.time>=chaseUntil) {
                float best=float.PositiveInfinity;
                int lead=0;
                foreach(var rival in g.boats)lead=Max(lead,rival.score);
                quarry=null;
                foreach(var rival in g.boats) {
                    if(rival==b || rival.dead>0 || rival.guard>0)continue;
                    int hunters=0;
                    foreach(var boat in g.boats) {
                        if(boat==b || boat.dead>0 || boat.bot==null)continue;
                        if(boat.bot.quarry==rival && boat.bot.chaseUntil>g.time)hunters++;
                    }
                    // A free rival usually beats even a nearby, marked leader.
                    float cost=Cost(b,rival.p)+hunters*92f+Sample()*6f;
                    if(lead>0 && rival.score==lead)cost-=b.id%3==0?16:8;
                    if(g.boats.Length>2)cost+=Max(0,Course.Flat(rival.p).magnitude-Course.radius*.75f)*.6f;
                    if(cost<best){best=cost;quarry=rival;}
                }
                chaseUntil=g.time+1.7f+Sample()*1.1f;
            }
            if(!quarry){destination=Course.Dir(65*b.id)*(Course.radius*.45f);return;}
            float range=Course.Dist(b.p,quarry.p);
            // Bold skippers take the launch if they can reach the visible
            // warning ring. The rest stay on course to catch the landing.
            if(g.time>8 && b.id%3==0 && g.blowIn<RaceDirector.BlowWarning && range>9
               && Course.Flat(b.p).magnitude<RaceDirector.BlowRadius+g.blowIn*14){
                destination=Course.Dir(65*b.id)*3;
                return;
            }
            var velocity=Course.Flat(quarry.rb.linearVelocity);
            // Vary the lead so some boats cut across and others give chase.
            float leadTime=Clamp(range/(28+5*(b.id%3)),.08f,.58f);
            destination=Vector3.ClampMagnitude(Course.Flat(quarry.p)+velocity*leadTime,Course.radius-4);
            if(range<4.8f || (range<9 && b.shock>.45f)){
                var side=Course.V(b.f.z,-b.f.x)*(b.id%2==0?1:-1);
                var escape=Course.Flat(b.p)+b.f*26+side*16;
                peelPoint=Vector3.ClampMagnitude(escape,Course.radius-12);
                peelUntil=g.time+1.05f+.47f*Sample();
                chaseUntil=0;quarry=null;destination=peelPoint;
                return;
            }
            if(range<18 || b.cargo>0)return;
            // Restock only on the way through, never abandon a duel for a pie.
            var path=destination-Course.Flat(b.p);
            float nearest=Min(23,path.magnitude);
            var heading=path.normalized;
            foreach(var item in g.course.items){
                if(item.due>g.time || (item.kind>=0 && (b.rack&(1<<item.kind))!=0))continue;
                var offset=item.p-Course.Flat(b.p);
                float along=Vector3.Dot(offset,heading);
                if(along<3 || along>nearest || (offset-heading*along).sqrMagnitude>25)continue;
                nearest=along;destination=item.p;
            }
        }

        // Lead the swimming fish into a crossing. The visible three-second
        // preview bends the tangent around turns. Never lead past that cue.
        static Vector3 FeedingLine(Skiff b,RaceDirector g)
        {
            var now=Course.Flat(g.goal);
            var velocity=Course.Flat(g.fishVelocity);
            var bend=Course.Flat(g.next)-now-velocity*3;
            float speed=Clamp(b.speed,20f,34f);
            var target=now;
            for(int i=0;i<3;i++){
                float t=Min(Min(3,g.left),Course.Dist(b.p,target)/speed);
                target=now+velocity*t+bend*(t*t/9);
            }
            return target;
        }

        // Pass to an open runner ahead, or complete a teammate's tray on
        // the way in. A catch is a commitment to finish, never a return pass.
        bool Relay(Skiff b,RaceDirector g)
        {
            if(b.cargo==0||g.time<nextRelay||g.assistUntil[b.id]>g.time)return false;
            nextRelay=g.time+.28f+.16f*Sample();
            var mate=g.Receiver(b);
            if(!mate||g.assistUntil[mate.id]>g.time)return false;
            foreach(var pass in g.relays)if(pass.to==mate)return false;
            float own=Course.Dist(b.p,g.goal);
            if(own<18)return false;
            float leg=Course.Dist(b.p,mate.p);
            float flight=Clamp(leg/70,.18f,.94f);
            var catchAt=Course.Flat(mate.p+mate.velocity*flight);
            var fish=Vector3.Lerp(g.goal,g.next,flight/3);
            float remaining=Course.Dist(catchAt,fish);
            if(remaining>own+3 || remaining>145)return false;
            bool finish=mate.cargo==2&&remaining<84;
            float advantage=own-remaining;
            float cost=leg*.17f+(b.cargo==3?20:6);
            if(!finish&&advantage<cost&&!(b.hp<=30&&advantage>3))return false;
            // Avoid feeding an opponent sitting directly in the lane.
            var path=catchAt-Course.Flat(b.p);
            foreach(var opponent in g.boats){
                if(opponent==b||opponent.dead>0||opponent.cargo==3||g.Allies(b,opponent))continue;
                float t=Vector3.Dot(opponent.p-b.p,path)/Max(1,path.sqrMagnitude);
                if(t>.06f&&t<.94f&&Course.Dist(opponent.p,b.p+path*t)<4)return false;
            }
            nextRelay=g.time+2.15f+.52f*Sample();
            return true;
        }

        // Hold the lead line until the pie arrives. Only use ordinary helm
        // controls, and let obstacle avoidance take priority near shore.
        bool Receiving(Skiff b,RaceDirector g,ref Helm h)
        {
            if(b.cargo>=3)return false;
            foreach(var pass in g.relays){
                if(pass.to!=b)continue;
                nextRelay=g.time+.6f;
                if(b.rail!=0||!b.wet)return false;
                var to=Course.Flat(pass.end-b.p);
                float distance=to.magnitude;
                if(distance>2){
                    var path=Detour(b,g,to.normalized,distance,out var vault);
                    if(obstruction>=0||vault)return false;
                    h.turn=Clamp(Angle(b.f,path)*1.3f,-1,1);
                    float required=distance/Max(.08f,pass.duration-(g.time-pass.born));
                    h.gas=Clamp(.14f+(required-b.speed)*.15f,-.32f,1f);
                }
                decide=reverse=stalled=0;
                return true;
            }
            return false;
        }

        void RunPies(Skiff b,RaceDirector g)
        {
            var fish=FeedingLine(b,g);
            float leg=Course.Dist(b.p,fish);
            bool loaded=b.cargo>0;
            bool rush=g.left<leg/22f+2.3f;
            bool deliver=loaded && (b.cargo==3 || leg<22 || rush || b.hp<30);
            if(g.teamRun){
                // A received pass is worth finishing while the assist is live.
                // Empty pilots occasionally cut off loaded opposition, one
                // interceptor per carrier, before returning to pickup lanes.
                deliver|=loaded&&g.assistUntil[b.id]>g.time;
                if(!deliver&&Intercept(b,g,fish)){pickup=null;return;}
                quarry=null;
                decide*=1.35f;
                aimError*=1.45f;
            }
            var target=fish;
            Transform choice=null;
            if(!deliver){
                // A missed pie on the inside of a fast turn can trap a boat
                // in a loop. Give another pickup a chance for a few seconds.
                if(pickup && g.time>=pickupUntil){
                    missed=pickup;skipUntil=g.time+3;
                }
                float best=float.PositiveInfinity;
                void Consider(Transform item,Vector3 point,bool loose){
                    if(item==missed && g.time<skipUntil)return;
                    float d=Course.Dist(b.p,point);
                    if(loaded && d>Min(60,leg+6))return;
                    float approach=Cost(b,point);
                    float detour=approach+Course.Dist(point,fish)-leg;
                    // Some skippers chase the full-tray bonus more aggressively.
                    // A useful pickup should still leave a short feeding run.
                    if(loaded && detour>10+5*(b.id%3)+(b.cargo==2?7:0))return;
                    float cost=Lerp(approach,detour,loaded?.68f:rush?.75f:.23f);
                    if(item==pickup)cost-=7;
                    if(loose)cost-=6;
                    if(cost>=best)return;
                    foreach(var rival in g.boats){
                        if(rival==b || rival.dead>0 || rival.cargo>=3)continue;
                        if(Course.Dist(rival.p,point)<Min(d-1,17)){cost+=12;break;}
                    }
                    if(cost>=best)return;
                    best=cost;choice=item;target=point;
                }
                foreach(var it in g.course.items)
                    if(it.kind<0 && it.due<=g.time)Consider(it.tr,it.p,false);
                foreach(var drop in g.drops){
                    if(!drop.tr || (drop.owner==b.id && g.time-drop.born<1.2f))continue;
                    float t=Min(.3f,Course.Dist(b.p,drop.tr.position)/23);
                    Consider(drop.tr,Course.Flat(drop.tr.position+drop.body.linearVelocity*t),true);
                }
            }
            if(choice && choice!=pickup)pickupUntil=g.time+1.8f+Course.Dist(b.p,target)/15;
            pickup=choice;
            banking=loaded && !choice;
            destination=target;
            if(banking){aimError*=.25f;decide*=.57f;}
        }

        bool StrikePass(Skiff b,RaceDirector g)
        {
            if(triggerDelay>0 || b.active>0 || b.reel>0)return false;
            // Sample a firing window, not every physics step. Fast crossings
            // can evade the strike, especially while a tool is being swapped.
            triggerDelay=.075f+.065f*Sample();
            float best=float.PositiveInfinity;
            int tool=-1;
            foreach(var rival in g.boats){
                if(rival==b || rival.dead>0 || rival.guard>0 || g.Allies(b,rival))continue;
                // Leave the opening ramp clear of crossfire for a new player.
                if(rival.bot==null && g.time<1.35f)continue;
                var delta=rival.p-b.p;
                float range=delta.magnitude;
                if(range>39 || range<.01f)continue;
                // Long shots stay on the assigned pass. In melee, respond to
                // whoever actually crossed our bow, including during a break.
                if(range>9 && rival!=quarry && cut<0 && b.rail==0 && !g.pieRun)continue;
                if(g.teamRun&&range>10&&rival.cargo==0&&rival!=quarry)continue;
                float dot=Vector3.Dot(delta,b.f)/range;
                int choice=-1;
                bool Ready(int w)=>(b.rack&(1<<w))!=0 && b.ready[w]<=g.time;
                if(range<6.8f && Ready(3) && dot>.03f)choice=3;
                else if(range<6.4f && Ready(2))choice=2;
                else if(range<6.7f && Ready(4))choice=4;
                else if(range<8.6f && Ready(0) && dot>.54f)choice=0;
                else if(range>9 && dot>.94f && Ready(5) && (!g.pieRun || b.cargo==0))choice=5;
                else if(!g.pieRun && range>8 && dot>.95f && b.cargo>0 && nextPie<=g.time)choice=6;
                else if(range<33 && dot>.945f && Abs(delta.y)<2.8f && Ready(1))choice=1;
                if(choice<0 || (choice!=6 && choice!=b.weapon && switchDelay>0))continue;
                float cost=range-(rival==quarry?3:0)-(g.teamRun?2*rival.cargo:0);
                if(cost>=best || Physics.Linecast(b.p+Vector3.up,rival.p+Vector3.up,1<<Course.terrain))continue;
                best=cost;tool=choice;
            }
            if(tool<0)return false;
            if(tool==6){
                g.Fling(b);
                nextPie=g.time+1.45f+Sample()*.55f;
                triggerDelay=.53f;
                return false;
            }
            if(tool!=b.weapon){
                b.Equip(tool);
                switchDelay=.69f;
                triggerDelay=.11f+Sample()*.09f;
                return false;
            }
            triggerDelay=(tool==1?.44f:.76f)+.2f*Sample();
            if(g.teamRun)triggerDelay+=.21f;
            return true;
        }

        void Decide(Skiff b, RaceDirector g)
        {
            decide=.137f+.105f*Sample();
            aimError=(Sample()-.5f)*(.088f+.031f*(b.id%3));
            previousLoad=b.cargo;
            previousGate=b.passed;
            banking=false;
            if(g.pieRun){RunPies(b,g);return;}
            if(g.broadside){PickPass(b,g);return;}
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
            int n=rocks.Length, end=n+(g.broadside?SeaLanes.Ramps.Length:Launches.Length);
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
                    var slope=g.broadside?RampLines.Forward[j]:Runs[j];
                    if(Vector3.Dot(route,slope)>.49f || b.p.y>1.4f)continue;
                    center=(g.broadside?SeaLanes.Ramps[j].p:Launches[j]*Course.scale)+slope*1.5f;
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
                if(o==b || o.dead>0 || Abs(o.p.y-b.p.y)>2.8f)continue;
                if(!g.race && g.time<6 && o.bot==null && o.p.z<6f*Course.scale && Abs(o.p.x)<4.5f*Course.scale)continue;
                Vector3 delta=Course.Flat(o.p-b.p);
                float range=delta.magnitude;
                if(range>30 || range<.01f)continue;
                float alignment=Vector3.Dot(delta,b.f)/range;
                if(range>7f && alignment<.87f)continue;
                float value=(g.race?(o.passed>=b.passed?2:0):o.cargo*1.4f)-range+.5f*alignment;
                if(value<=best) continue;
                best=value; mark=o; d=range; dot=alignment; bearing=Angle(b.f,delta);
            }
            if(mark==null)return false;
            int w=b.weapon;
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
                if(g.broadside){
                    nextPie=.84f+.19f*(b.id%5);nextBurst=3+.21f*(b.id%4);
                    nextRoute=g.time+(g.rule==2?.45f:g.time<1?6.8f+(b.id*3%7)*.88f:1.25f+Sample()*2.4f);
                }
            }
            var h=new Helm();
            jumpDelay-=dt;
            triggerDelay-=dt;
            switchDelay-=dt;
            if(g.time<.11f+.046f*(b.id%5) || b.dead>0)return h;
            if(g.teamRun){
                if(Receiving(b,g,ref h))return h;
                h.pass=Relay(b,g);
            }
            if(b.rail!=0){
                stalled=0;decide=0;
                if(g.broadside){
                    h.fire=!h.pass&&StrikePass(b,g);
                    if(cut>=0 && linking && !g.CutReady(b.id,cut)){
                        // Gate indices run east, north, west, south. After a
                        // quarter turn the inward axis is the next run line.
                        var radial=SeaLanes.Cuts[cut].normalized;
                        int step=Vector3.Dot(run,Vector3.Cross(radial,Vector3.up))>0?1:-1;
                        int next=(cut+step+SeaLanes.Cuts.Length)%SeaLanes.Cuts.Length;
                        if(g.CutReady(b.id,next)&&(g.rule!=2||g.portOwner[next]!=b.id)){
                            run=-radial;
                            cut=next;linedUp=true;routeUntil=g.time+8;
                        }
                        linking=false;
                    }
                }
                return h;
            }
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
            h.fire=g.broadside?!h.pass&&StrikePass(b,g):Attack(b,g,ref error);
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
            bool crosswise=cut>=0 && !linedUp && Vector3.Dot(path,run)<.65f;
            if(crosswise && d<24 && b.speed>17f)h.gas=-.6f;
            float rollout=g.broadside ? (crosswise?40f:12f) : g.race ? (tightTurn?32f:23f) : banking?14f:21f;
            bool clear=obstruction<0 && !vault && turn<.17f && d>rollout && b.wet;
            if(clear && g.time>=nextBurst && b.fuel>37f+3f*(b.id%4) &&
               (g.race || banking || quarry!=null || b.cargo>=2 || d>45f)) {
                burstUntil=g.time+.50f+.31f*Sample()+(banking?.21f:0);
                nextBurst=burstUntil+.87f+.18f*(b.id%3)+.4f*Sample();
                if(g.teamRun&&g.assistUntil[b.id]<=g.time)nextBurst+=.66f;
            }
            h.boost=clear && g.time<burstUntil && b.fuel>13;
            bool evade=g.broadside && b.id%2==1 && g.blowIn<.25f &&
                       Course.Flat(b.p).sqrMagnitude<RaceDirector.BlowRadius*RaceDirector.BlowRadius;
            if((vault || evade) && jumpDelay<=0 && b.wet) {
                h.jump=true;
                jumpDelay=1.58f;
            }
            return h;
        }
    }
}
