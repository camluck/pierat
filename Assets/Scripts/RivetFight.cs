using System;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Regatta {
    // All distances in metres. Contact resolution, weapon sweeps and AI
    // share one clock, independent of the browser's presentation rate.
    public sealed partial class RivetFight {
        public struct Build {
            public int mouse,frame,tool,mod,core;
            public Build(int m,int f,int t,int u,int core=0){mouse=m;frame=f;tool=t;mod=u;this.core=core;}
            public int Part(int i)=>i==0?mouse:i==1?frame:i==2?tool:i==3?mod:core;
            public void Set(int i,int v){if(i==0)mouse=v;if(i==1)frame=v;if(i==2)tool=v;if(i==3)mod=v;if(i==4)core=v;}
        }
        public static readonly string[] Pilots={"Pip","Skiff","Pickle","Scamp","Jelly","Miso","Blitz","Toast","Pi"};
        public static readonly string[] Frames={"Buggy","Tank","Wedge","Sprint","Dozer"};
        public static readonly string[] Tools={"Buzzsaw","Hammer","Flipper","Punch","Drill","Rotor","Magnet","Breaker"};
        public static readonly string[] Mods={"Turbo","Shield","EMP","Repulsor","Overdrive","Repair"};
        public static readonly string[] Cores={"Stock","Flywheel","Plating","Bearings","Anchor"};
        public static readonly Vector2[] Pads={new Vector2(-5,4),new Vector2(5,-4)};
        public static readonly int[] Hull={192,261,219,168,246};
        public static readonly float[] Pace={14.8f,10.8f,12.4f,17.2f,10.3f},Mass={.85f,1.32f,1.05f,.77f,1.46f};
        static readonly float[] Radii={1.21f,1.46f,1.35f,1.17f,1.5f},TurnRate={554,347,435,640,320};
        static readonly int[] RamBonus={0,0,4,0,7};
        public static readonly float[] Reload={.55f,1.4f,1.08f,.9f,.45f,.83f,1.15f,1.8f};
        public static readonly float[] Warm={.08f,.27f,.145f,.13f,.10f,.16f,.14f,.32f};
        public static readonly float[] Reach={2.9f,3.7f,2.92f,4.08f,3.55f,3.10f,5.5f,2.65f};
        public static readonly int[] Damage={12,32,18,16,10,17,14,43};
        static readonly float[] Force={5.9f,12.6f,14.7f,13,3.3f,9.1f,13.5f,10};
        static readonly float[] Cone={-.12f,.59f,.4f,.79f,.90f,-1,.72f,.58f};
        static readonly float[] Lift={1.7f,6.4f,11.8f,3.9f,.8f,2.65f,1.9f,4.5f};
        public static readonly float[] Cooldown={3.3f,5.2f,4.8f,4.2f,6,7};
        static readonly float[] ActiveTime={.235f,1.12f,.45f,.36f,2,.72f};
        static readonly int[] ExtraHP={0,-20,36,-24,0};
        static readonly float[] SpeedFactor={1,1,.90f,1.13f,.92f};
        public static int MaxHP(Build b)=>Hull[b.frame]+ExtraHP[b.core];
        public static float TopSpeed(Build b)=>Pace[b.frame]*SpeedFactor[b.core];
        public static int Power(Build b)=>b.core==1?RoundToInt(Damage[b.tool]*1.2f):Damage[b.tool];
        public static float ToolDelay(Build b)=>Reload[b.tool];
        public struct Stick {
            public Vector2 drive;
            public bool attack,gadget;
            public Stick(Vector2 d,bool a=false,bool g=false){drive=Vector2.ClampMagnitude(d,1);attack=a;gadget=g;}
        }
        public sealed class Rig {
            public Build build;
            public int id,hp,hits,damage;
            public int rams,blocks,launches,utilities,weaponHits;
            public float gadgetBuffer,magneticPull,dodge;
            public bool gadgetDown;
            public float yaw,height,vy,hurt,lockout,stun,active,reload,cool,wind,twist,turn,flip,roll,flipRate,beam,buffer;
            public Vector2 p,v;
            public bool striking,outside,onFoot;
            public string cause="WRECKED";
            public int frame=>build.frame;
            public int tool=>build.tool;
            public int mod=>build.mod;
            public float radius=>onFoot?.44f:Radii[frame];
            public float knockback=>build.core==4?.7f:1;
            public bool overdrive=>active>0&&mod==4;
            public float mass=>Mass[frame];
            public Vector2 nose=>new Vector2(Sin(yaw*Deg2Rad),Cos(yaw*Deg2Rad));
            public bool shield=>active>0&&mod==1;
            public float life=>hp/(float)MaxHP(build);
            public float attackPose=>striking?SmoothStep(0,1,1-wind/Warm[tool]):Clamp01(beam);
            public Vector3 point=>World(p,height);
            public Vector3 velocity=>World(v,vy);
            public Rig(int side,Build parts){id=side;build=parts;hp=MaxHP(parts);p=new Vector2(side==0?-10:10,0);yaw=side==0?90:-90;}
        }
        public static Vector3 World(Vector2 p,float y=0)=>new Vector3(p.x,y,p.y);
        public const float Duration=45;
        public Rig[] rigs;
        public float clock,remaining,warning,pulse;
        public int winner=-1;
        public string reason="";
        public bool done=>winner!=-1;
        public bool sudden=>remaining<=10;
        public Action<int,Vector3,Vector3,float,int,int> impact;
        float padTime,ramLock,think;
        int[] fired=new int[2];
        Stick cpu;
        public void Start(Build a,Build b){
            rigs=new[]{new Rig(0,a),new Rig(1,b)};clock=0;remaining=Duration;winner=-1;
            ResetScramble();
            reason="";warning=pulse=ramLock=think=0;padTime=4.5f;cpu=default;
            fired[0]=fired[1]=0;
        }
        public Stick Robot(int difficulty){
            if(think>clock)return cpu;
            think=clock+(difficulty==0?.21f:difficulty==1?.134f:.082f);
            if(lastStand)return cpu=Chase(difficulty);
            var a=rigs[1];var b=rigs[0];Vector2 d=b.p-a.p;float dist=d.magnitude;
            float cycle=Repeat(clock+1.15f,4.5f);
            Vector2 aim=(d+b.v*Min(dist*.019f,.22f)).normalized;
            Vector2 side=new Vector2(-aim.y,aim.x);
            Vector2 move=aim;
            // The jaws need to stay on target through their long windup.
            // After a magnetic catch keep the opponent pinned.
            if(dist<4.9f&&a.reload>.32f&&!a.striking&&a.tool!=6)move=side*Sign(Sin(clock*2))-.55f*aim;
            if(dist>5.3f)move+=side*Sin(clock*2.08f)*.5f;
            if(difficulty<2&&cycle<.56f)move*=.3f;
            if(difficulty==0&&cycle>3.4f)move=-aim*.5f;
            if(b.shield&&difficulty>0)move=-aim;
            if(Abs(a.p.y)>6.9f&&Abs(a.p.x)<5)move.y=-Sign(a.p.y)*1.35f;
            if(warning>.22f)foreach(var pad in Pads)if(Vector2.Distance(a.p,pad)<3.5f)move=(a.p-pad).normalized;
            bool aligned=a.tool==5||Vector2.Dot(a.nose,aim)>(a.tool==4?.66f:.28f);
            bool weapon=dist<Reach[a.tool]+b.radius*.65f+Max(0,Vector2.Dot(a.v-b.v,aim))*Warm[a.tool]&&
                b.height<1.75f&&aligned&&(difficulty>0||cycle<3.15f);
            bool skill=false;
            if(difficulty>0&&a.cool<.12f&&a.stun<.12f&&a.height<.4f){
                switch(a.mod){
                    case 0:skill=dist>6&&dist<12&&Vector2.Dot(aim,move)>.72f;break;
                    case 1:skill=dist<4.6f&&(b.reload<.22f||b.striking);break;
                    case 2:skill=dist<5.3f&&!b.shield;break;
                    case 3:skill=dist<4.9f&&!b.shield&&(a.reload>.15f||Abs(b.p.y)>6);break;
                    case 4:skill=dist<7&&!b.shield;break;
                    case 5:skill=MaxHP(a.build)-a.hp>=36;break;
                }
            }
            cpu=new Stick(move,weapon,skill);return cpu;
        }
        void Emit(Rig a,Vector2 p,Vector2 dir,float power,int type,int damage=0){
            impact?.Invoke(a.id,World(p,Max(.44f,a.height+.65f)),World(dir),power,type,damage);
        }
        // Use a separate type internally for the repulsor. Its actual hit
        // reuses the solid impact effect, without counting as a weapon or ram.
        const int Push=7;
        void Hit(Rig target,Vector2 dir,int damage,float thrust,float lift,int kind,Rig attacker=null){
            if(target.onFoot){
                if(!done&&target.dodge<=0&&standTime<StandDuration-.23f){
                    Tag(target,dir,kind);
                }
                return;
            }
            if(target.hp<=0||target.outside)return;
            Vector2 contact=target.p-dir*target.radius*.73f;
            bool pull=kind==1&&attacker!=null&&attacker.tool==6;
            if(target.shield){
                if(attacker!=null)target.blocks++;
                target.v+=dir*(thrust*.2f*target.knockback/target.mass);Emit(target,contact,-dir,.63f,4);
                if(attacker!=null)attacker.v-=dir*(4*attacker.knockback);
                return;
            }
            float flank=Vector2.Dot(dir,target.nose);
            if(attacker!=null&&damage>0){
                if(flank>.54f)damage=RoundToInt(damage*1.32f);
                bool piercing=kind==1&&attacker.tool==4;
                if(target.frame==2&&flank<-.72f&&!piercing)damage=CeilToInt(damage*.7f);
                attacker.hits++;attacker.damage+=Min(target.hp,damage);
                if(kind==0)attacker.rams++;
                if(kind==1){
                    attacker.weaponHits++;
                    if(attacker.tool==2)attacker.launches++;
                }
            }
            target.hp=Max(0,target.hp-damage);target.hurt=1;
            // Damage and angle use the side struck. The magnet reverses only
            // the horizontal impulse, so a head-on pull isn't a rear hit.
            target.magneticPull=pull?.32f:0;
            target.v+=dir*((pull?-thrust:thrust)*target.knockback/target.mass);
            target.v=Vector2.ClampMagnitude(target.v,27);
            target.vy=Max(target.vy,lift/Sqrt(target.mass));
            target.twist+=Sign(dir.x*target.nose.y-dir.y*target.nose.x)*thrust*13;
            target.stun=Max(target.stun,kind==5?.92f:Min(.34f,.04f+.012f*thrust));
            if(lift>=9){target.flip=.01f;target.flipRate=29/(2*target.vy);target.roll=Sign(dir.x+.05f);}
            if(kind==5||lift>8){target.striking=false;target.wind=0;}
            target.cause=kind==0?(attacker==null?"WALL SLAM":"RAM KO"):kind==2?"PISTON KO":kind==5?"SHORT CIRCUIT":
                kind==Push?"REPULSOR KO":attacker==null?"KNOCKOUT":Tools[attacker.tool].ToUpperInvariant()+" KO";
            Emit(target,contact,pull?-dir:dir,Clamp(.18f+thrust/20,.24f,1),kind==Push?0:kind,damage);
        }
        static float Angle(Vector2 v)=>Atan2(v.x,v.y)*Rad2Deg;
        // Arm both pilots before resolving either pulse. A same-tick shield
        // blocks a pulse regardless of which driver is on the left.
        bool Prepare(Rig a,Rig b,Stick input,float dt){
            a.lockout-=dt;a.cool-=dt;a.reload-=dt*(a.overdrive?1.5f:1);a.active-=dt;a.stun-=dt;
            a.hurt=Max(0,a.hurt-dt*3.75f);a.beam=Max(0,a.beam-dt*4.5f);
            a.buffer=input.attack?.145f:a.buffer-dt;
            a.gadgetBuffer=input.gadget&&!a.gadgetDown?.18f:Max(0,a.gadgetBuffer-dt);
            a.gadgetDown=input.gadget;
            a.magneticPull=Max(0,a.magneticPull-dt);
            Vector2 dir=b.p-a.p;float dist=dir.magnitude;
            Vector2 move=Vector2.ClampMagnitude(input.drive,1);
            bool ground=a.height<=.02f,free=a.stun<=0&&ground;
            bool charging=a.active>0&&a.mod==0;
            bool target=(dist<6.55f||move.sqrMagnitude<.02f||a.buffer>0||a.striking)&&!charging;
            var aim=target?dir:move;
            // The survivor must actually steer to guard the exposed rear.
            if(b.onFoot)aim=charging?Vector2.zero:move;
            float turn=DeltaAngle(a.yaw,Angle(aim));
            a.turn=Clamp(turn/35,-1,1);
            float rotate=TurnRate[a.frame]*(a.striking?.55f:1)*(b.onFoot?.55f:1);
            if(aim.sqrMagnitude>.001f&&a.stun<=0)a.yaw=MoveTowardsAngle(a.yaw,Angle(aim),rotate*dt*(ground?1:.43f));
            a.yaw+=a.twist*dt;a.twist*=Exp(-dt*5);
            if(!free||a.gadgetBuffer<=0||a.cool>0)return false;
            a.gadgetBuffer=0;
            if(a.mod==5&&a.hp>=MaxHP(a.build))return false;
            a.cool=Cooldown[a.mod];a.active=ActiveTime[a.mod];a.utilities++;
            switch(a.mod){
                case 0:
                    var line=move.sqrMagnitude>.09f?move.normalized:a.nose;
                    a.v=line*24;a.yaw=Angle(line);Emit(a,a.p-line,-line,.8f,6);
                    break;
                case 1:Emit(a,a.p,a.nose,.65f,4);break;
                case 2:case 3:
                    Emit(a,a.p,a.nose,.86f,5);
                    return true;
                case 4:Emit(a,a.p-a.nose,-a.nose,.95f,6);break;
                case 5:
                    a.hp=Min(MaxHP(a.build),a.hp+36);
                    Emit(a,a.p,a.nose,.42f,4);
                    break;
            }
            return false;
        }
        void Pulse(Rig a,Rig b){
            var dir=b.p-a.p;
            if(b.height>=2)return;
            if(a.mod==2&&dir.sqrMagnitude<=36)Hit(b,dir.normalized,5,4,1,5,a);
            if(a.mod==3&&dir.sqrMagnitude<=5.5f*5.5f)Hit(b,dir.normalized,6,15.6f,3.6f,Push,a);
        }
        void Drive(Rig a,Stick input,float dt){
            bool ground=a.height<=.02f,free=a.stun<=0&&ground&&a.hp>0;
            bool charging=a.active>0&&a.mod==0;
            if(free&&a.buffer>0&&a.reload<=0&&!a.striking){
                a.buffer=0;a.striking=true;a.wind=Warm[a.tool];a.reload=ToolDelay(a.build);
            }
            if(a.striking)a.wind-=dt;
            if(free&&!charging){
                var move=Vector2.ClampMagnitude(input.drive,1);
                float pace=TopSpeed(a.build)*(a.overdrive?1.25f:1);
                if(a.striking&&(a.tool==1||a.tool==7))pace*=.63f;
                float accel=move.magnitude<.1f?41:53/a.mass;
                a.v=Vector2.MoveTowards(a.v,move*pace,dt*accel);
            }else if(!charging)a.v*=Exp(-dt*(ground?1.12f:.47f));
            a.p+=a.v*dt;
            a.vy-=dt*29;a.height+=a.vy*dt;
            if(a.height<=0){
                if(a.vy< -8)Emit(a,a.p,a.nose,.56f,0);
                a.height=a.vy=a.flip=0;
            }else if(a.flip>0)a.flip=Min(1,a.flip+dt*a.flipRate);
        }
        void Swing(Rig a,Rig b,float close){
            a.striking=false;a.beam=1;
            var d=b.p-a.p;var f=d.normalized;
            if(d.magnitude>Reach[a.tool]+b.radius*.78f||(a.tool!=5&&Vector2.Dot(a.nose,f)<Cone[a.tool])||
                Abs(b.height-a.height)>(a.tool==1?2.35f:1.42f))return;
            float burst=Force[a.tool]+close*.28f;
            Hit(b,f,Power(a.build)+RoundToInt(close*.26f),burst,Lift[a.tool],1,a);
            if(a.tool!=6)a.v-=f*burst*.23f/a.mass;
        }
        static float RamPower(Rig a,Vector2 normal){
            return Vector2.Dot(a.v,normal)*a.mass+(a.frame==2?3:a.frame==4?5:0)+(a.mod==0&&a.active>0?5:0);
        }
        void Ram(Rig hitter,Rig victim,Vector2 dir,float closing){
            bool boosted=hitter.mod==0&&hitter.active>0;
            int dmg=RoundToInt(Clamp((closing-5)*.33f,2,12))+(boosted?6:0)+RamBonus[hitter.frame];
            Hit(victim,dir,dmg,boosted?10:5,hitter.frame==2?5:2,0,hitter);
            if(boosted)hitter.active=0;
        }
        void Bodies(Rig a,Rig b){
            var d=b.p-a.p;float sep=d.magnitude,depth=a.radius+b.radius-sep;
            if(depth<=0||Abs(a.height-b.height)>1.68f)return;
            var normal=sep>.001f?d/sep:Vector2.right;
            float wa=b.mass/(a.mass+b.mass);
            a.p-=normal*depth*wa;b.p+=normal*depth*(1-wa);
            float closing=Vector2.Dot(a.v-b.v,normal);
            if(closing<=0)return;
            // A magnet catch holds its target at contact. The captured bot
            // cannot steal ram credit from the speed of the pull.
            bool caught=a.magneticPull>0||b.magneticPull>0;
            float kick=closing*(caught?1:1.37f);
            float left=RamPower(a,normal),right=RamPower(b,-normal);
            a.v-=normal*wa*kick;b.v+=normal*(1-wa)*kick;
            if(caught||closing<7||ramLock>0)return;
            ramLock=.46f;
            // An even clash scores each rig's own ram, including its own
            // blade and boost bonuses. Neither side inherits its rival's build.
            if(left>right-2.5f)Ram(a,b,normal,closing);
            if(right>left-2.5f)Ram(b,a,-normal,closing);
        }
        void Bounds(Rig a){
            float r=a.radius;
            void Wall(Vector2 n,float limit){
                float overlap=Vector2.Dot(a.p,n)+r-limit;
                if(overlap<=0)return;
                a.p-=n*overlap;
                float speed=Vector2.Dot(a.v,n);
                if(speed<=0)return;
                a.v-=n*speed*1.52f;
                if(speed>8&&a.lockout<=0){
                    a.lockout=.38f;
                    if(a.stun>0||a.height>.25f)Hit(a,-n,RoundToInt(speed*.48f),2,1.6f,0);
                    else Emit(a,a.p+n*r,-n,speed/24,0);
                }
            }
            Wall(new Vector2(Sign(a.p.x),0),16);
            Wall(new Vector2(Sign(a.p.x),Sign(a.p.y))*.70710678f,22*.70710678f);
            float gap=3f;
            if(clock<6||Abs(a.p.x)>=gap)Wall(new Vector2(0,Sign(a.p.y)),10);
            else{
                if(Abs(a.p.y)>10.1f){a.hp=0;a.outside=true;a.cause="RING OUT";return;}
                var edge=new Vector2(Sign(a.p.x)*gap,Sign(a.p.y)*10);
                var away=a.p-edge;
                if(away.sqrMagnitude<r*r){var n=away.normalized;a.p=edge+n*r;a.v-=Min(0,Vector2.Dot(a.v,n))*n;}
            }
            if(pulse>.27f&&a.height<.9f)for(int j=0;j<2;j++){
                Vector2 d=a.p-Pads[j];
                if(fired[j]==0&&d.sqrMagnitude<5.4f){
                    fired[j]=1;Hit(a,(d+new Vector2(.01f,Sign(a.p.y)*.85f)).normalized,14,12,10.5f,2);
                }
            }
        }
        public void Tick(float dt,Stick a,Stick b){
            if(done)return;
            if(lastStand){Scramble(dt,runner==0?a:b,runner==0?b:a);return;}
            clock+=dt;remaining=Max(0,Duration-clock);ramLock-=dt;
            float t=clock-padTime;
            warning=Clamp01(1+t/1.28f);pulse=t>=0&&t<.48f?Sin(PI*t/.48f):0;
            if(t>.48f){padTime+=sudden?2.5f:5;fired[0]=fired[1]=0;warning=0;}
            var x=rigs[0];var y=rigs[1];
            bool px=Prepare(x,y,a,dt),py=Prepare(y,x,b,dt);
            if(px)Pulse(x,y);
            if(py)Pulse(y,x);
            Drive(x,a,dt);Drive(y,b,dt);
            // Sample both swings and their common closing velocity before
            // resolving the impacts. A lethal hit can still trade for a KO.
            bool sx=x.hp>0&&x.striking&&x.wind<=0,sy=y.hp>0&&y.striking&&y.wind<=0;
            if(sx||sy){
                float close=Clamp(Vector2.Dot(x.v-y.v,(y.p-x.p).normalized),0,15);
                if(sx)Swing(x,y,close);
                if(sy)Swing(y,x,close);
            }
            Bodies(x,y);Bounds(x);Bounds(y);
            if(x.hp<=0||y.hp<=0){
                if(x.hp==y.hp){winner=2;reason="DOUBLE KO";}
                else if(x.outside||y.outside){winner=x.outside?1:0;reason="RING OUT";}
                else Eject(x.hp<=0?0:1);
            }else if(remaining<=0){
                int delta=x.hp*MaxHP(y.build)-y.hp*MaxHP(x.build);
                winner=delta==0?2:delta>0?0:1;reason=delta==0?"DRAW":"ON ARMOR";
            }
        }
    }
}
