using UnityEngine;
using static UnityEngine.Mathf;

namespace Regatta {
    public sealed partial class RivetFight {
        public const float StandDuration=6, LaunchTime=.68f, DodgeTime=.245f, DodgeReload=1.48f;
        public const float SwingTime=.24f, WrenchReload=.48f;
        public int runner=-1;
        public bool lastStand=>runner>=0&&!done;
        public float standTime,launch,wreckYaw;
        public Vector2 wreck;
        public Vector2 battery=>rigs[1-runner].p-rigs[1-runner].nose*1.5f;
        Vector2 landing;
        float startHeight;
        void ResetScramble(){
            runner=-1;standTime=launch=wreckYaw=startHeight=0;
            wreck=landing=Vector2.zero;
        }
        // Start from the garage loadout without altering scores or the collection.
        internal void Drill(){
            clock=12;
            rigs[0].p=new Vector2(-1.5f,0);rigs[0].hp=0;
            rigs[1].p=new Vector2(2.75f,0);
            Eject(0);
            landing=new Vector2(-5.3f,0);
        }
        void Eject(int side){
            runner=side;
            var rat=rigs[side];var bot=rigs[1-side];
            wreck=rat.p;wreckYaw=rat.yaw;startHeight=rat.height+1.05f;
            // Favour a clear, playable landing even after a corner slam.
            Vector2 away=(wreck-bot.p).normalized;
            if(away.sqrMagnitude<.1f)away=-bot.nose;
            var tangent=new Vector2(away.y,-away.x);
            float best=-100;
            for(int i=0;i<12;i++){
                float t=(i%2==0?1:-1)*(i/2+.5f)*PI/6;
                var p=wreck+4.55f*(away*Cos(t)+tangent*Sin(t));
                if(Abs(p.x)>14.8f||Abs(p.y)>8.7f||Abs(p.x)+Abs(p.y)>20.1f)continue;
                float score=Min((p-bot.p).magnitude,6.6f)-p.magnitude*.115f+Abs(Sin(t))*.7f;
                if(score>best){best=score;landing=p;}
            }
            if(best==-100)landing=Vector2.MoveTowards(wreck,Vector2.zero,4.55f);
            standTime=StandDuration;launch=LaunchTime;warning=pulse=0;think=0;cpu=default;
            foreach(var r in rigs){
                r.v=Vector2.zero;r.vy=r.twist=r.stun=r.active=r.wind=r.buffer=r.gadgetBuffer=0;
                r.beam=r.flip=r.turn=r.magneticPull=0;r.striking=r.gadgetDown=false;
            }
            rat.onFoot=true;rat.cool=rat.reload=0;rat.height=startHeight;
            bot.reload=Min(bot.reload,.55f);
            Emit(rat,wreck,away,1,3);
        }
        void Tag(Rig rat,Vector2 dir,int kind){
            winner=1-runner;reason=kind==0?"RAM TAG":kind==5?"EMP TAG":"PILOT TAG";
            Emit(rat,rat.p,dir,.8f,4);
        }
        Stick Chase(int difficulty){
            if(launch>0)return default;
            var rat=rigs[runner];var bot=rigs[1-runner];
            var v=rat.p-bot.p;float dist=v.magnitude;
            var lead=(v+rat.v*(.035f*difficulty)).normalized;
            float delay=StandDuration-standTime;
            if(runner==1){
                if(delay<.43f-.12f*difficulty)return default;
                bool rear=Vector2.Dot(v.normalized,bot.nose)<-.23f;
                bool roll=rat.cool<=0&&dist<4.1f&&!rear&&
                    (difficulty>0||delay>1.8f);
                Vector2 side=new Vector2(-bot.nose.y,bot.nose.x);
                var goal=battery-bot.nose*.8f;
                if(!rear&&!roll&&dist<5)goal+=side*Sign(Vector2.Dot(v,side))*2.65f;
                var walk=roll?(bot.p-rat.p).normalized:Vector2.ClampMagnitude((goal-rat.p)*1.6f,1);
                return new Stick(walk*(.68f+.13f*difficulty),rear&&dist<3.6f,roll);
            }
            if(delay<.59f-.14f*difficulty)return default;
            var steer=lead;
            if(Abs(bot.p.y)>6.7f&&Abs(bot.p.x)<4.2f&&steer.y*bot.p.y>0)steer.y=-Sign(bot.p.y);
            // Commit to a pass. On a miss a human can turn the corner on the bot.
            if(rat.dodge>0||dist<1.55f)steer=bot.nose;
            bool lined=bot.tool==5||Vector2.Dot(lead,bot.nose)>.62f;
            return new Stick(steer*(.58f+.13f*difficulty),
                lined&&rat.dodge<=0&&dist<Reach[bot.tool]+.28f,
                difficulty==2&&bot.mod==0&&dist>7&&dist<10&&lined);
        }
        void Scramble(float dt,Stick feet,Stick drive){
            var rat=rigs[runner];var bot=rigs[1-runner];
            // The fight clock and pistons stop. Neither side spends a cooldown
            // or loses scramble time until the pilot has landed.
            if(launch>0){
                launch=Max(0,launch-dt);
                float t=1-launch/LaunchTime;
                rat.p=Vector2.Lerp(wreck,landing,t);
                rat.height=startHeight*(1-t)+13.6f*t*(1-t);
                rat.yaw=Angle(bot.p-rat.p);
                bot.height=MoveTowards(bot.height,0,dt*10);
                bot.hurt=Max(0,bot.hurt-dt*4);rat.hurt=Max(0,rat.hurt-dt*4);
                if(launch==0)Emit(rat,rat.p,rat.nose,.48f,0);
                return;
            }
            clock+=dt;standTime=Max(0,standTime-dt);
            if(standTime<=0){winner=bot.id;reason="HELD OUT";return;}
            rat.cool=Max(0,rat.cool-dt);rat.reload=Max(0,rat.reload-dt);
            // Brake at the end of the roll so the pilot can pivot into a strike.
            if(rat.dodge>0&&rat.dodge<=dt)rat.v*=.31f;
            rat.dodge=Max(0,rat.dodge-dt);
            rat.buffer=feet.attack?.15f:Max(0,rat.buffer-dt);
            rat.gadgetBuffer=feet.gadget&&!rat.gadgetDown?.14f:Max(0,rat.gadgetBuffer-dt);
            rat.gadgetDown=feet.gadget;
            var aim=(bot.p-rat.p).normalized;
            if(rat.gadgetBuffer>0&&rat.cool<=0){
                rat.gadgetBuffer=0;rat.cool=DodgeReload;rat.dodge=DodgeTime;
                rat.v=(feet.drive.sqrMagnitude>.05f?feet.drive.normalized:aim)*21;
                rat.striking=false;rat.wind=0;rat.yaw=Angle(rat.v);
                Emit(rat,rat.p,rat.v.normalized,.53f,6);
            }
            if(rat.dodge<=0){
                rat.v=Vector2.MoveTowards(rat.v,feet.drive*11.9f,dt*124);
                if(rat.buffer>0&&rat.reload<=0){
                    rat.striking=true;rat.wind=SwingTime;rat.buffer=0;rat.reload=WrenchReload;
                }
                var face=rat.striking||feet.drive.sqrMagnitude<.02f?aim:feet.drive;
                rat.yaw=MoveTowardsAngle(rat.yaw,Angle(face),dt*1480);
            }
            rat.p+=rat.v*dt;
            Bounds(rat);
            if(rat.outside){winner=bot.id;reason="RING OUT";return;}
            bool pulseNow=Prepare(bot,rat,drive,dt);
            if(pulseNow)Pulse(bot,rat);
            if(done)return;
            Drive(bot,drive,dt);Bounds(bot);
            if(bot.outside||bot.hp<=0){winner=rat.id;reason=bot.cause;return;}
            var gap=rat.p-bot.p;float distance=gap.magnitude;
            var n=distance>.0001f?gap/distance:bot.nose;
            if(rat.striking){
                float previous=rat.wind;
                rat.wind=Max(0,rat.wind-dt);
                if(previous>SwingTime*.5f&&rat.wind<=SwingTime*.5f){
                    // A rear arc test prevents hitting the battery through the chassis.
                    if((rat.p-battery).sqrMagnitude<=2.38f*2.38f&&Vector2.Dot(n,bot.nose)<-.27f){
                        winner=rat.id;reason="BATTERY BREAK";
                        rat.hits++;rat.damage+=bot.hp;bot.hp=0;bot.hurt=1;
                        Emit(bot,battery,-n,1,5);
                        return;
                    }
                    if(distance<3.45f)Emit(bot,bot.p+n*bot.radius,n,.31f,0);
                }
                if(rat.wind<=0)rat.striking=false;
            }
            if(bot.striking&&bot.wind<=0){
                Swing(bot,rat,0);
                if(done)return;
            }
            if(rat.dodge<=0&&distance<rat.radius+bot.radius){
                if(Vector2.Dot(bot.v,n)>4.8f&&standTime<StandDuration-.23f){
                    Tag(rat,n,0);return;
                }
                rat.p=bot.p+n*(bot.radius+rat.radius);
                rat.v-=Min(0,Vector2.Dot(rat.v,n))*n;
                Bounds(rat);
                if(rat.outside){winner=bot.id;reason="RING OUT";}
            }
        }
    }
}
