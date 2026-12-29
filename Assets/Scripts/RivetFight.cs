using System;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Regatta {
    // All distances in metres. Contact resolution, weapon sweeps and AI
    // share one clock, independent of the browser's presentation rate.
    public sealed class RivetFight {
        public struct Build {
            public int mouse,frame,tool,mod;
            public Build(int m,int f,int t,int u){mouse=m;frame=f;tool=t;mod=u;}
            public int Part(int i)=>i==0?mouse:i==1?frame:i==2?tool:mod;
            public void Set(int i,int v){if(i==0)mouse=v;if(i==1)frame=v;if(i==2)tool=v;if(i==3)mod=v;}
        }
        public static readonly string[] Pilots={"Pip","Skiff","Pickle","Scamp","Jelly","Miso","Blitz","Toast"};
        public static readonly string[] Frames={"Buggy","Tank","Wedge"};
        public static readonly string[] Tools={"Buzzsaw","Hammer","Flipper","Punch"};
        public static readonly string[] Mods={"Turbo","Shield","EMP"};
        public static readonly Vector2[] Pads={new Vector2(-5,4),new Vector2(5,-4)};
        public static readonly int[] Hull={192,261,219};
        public static readonly float[] Pace={14.8f,10.8f,12.4f},Mass={.85f,1.32f,1.05f};
        public static readonly float[] Reload={.55f,1.4f,1.08f,.9f},Warm={.08f,.27f,.145f,.13f},Reach={2.9f,3.7f,2.92f,4.08f},Cooldown={3.3f,5.2f,4.8f};
        public static readonly int[] Damage={12,32,18,16};
        static readonly float[] Force={5.9f,12.6f,14.7f,13},Cone={-.12f,.59f,.4f,.79f};
        public struct Stick {
            public Vector2 drive;
            public bool attack,gadget;
            public Stick(Vector2 d,bool a=false,bool g=false){drive=Vector2.ClampMagnitude(d,1);attack=a;gadget=g;}
        }
        public sealed class Rig {
            public Build build;
            public int id,hp,hits,damage;
            public float yaw,height,vy,hurt,lockout,stun,active,reload,cool,wind,twist,turn,flip,roll,flipRate,beam,buffer;
            public Vector2 p,v;
            public bool striking,outside;
            public string cause="WRECKED";
            public int frame=>build.frame;
            public int tool=>build.tool;
            public int mod=>build.mod;
            public float radius=>frame==0?1.21f:frame==1?1.46f:1.35f;
            public float mass=>Mass[frame];
            public Vector2 nose=>new Vector2(Sin(yaw*Deg2Rad),Cos(yaw*Deg2Rad));
            public bool shield=>active>0&&mod==1;
            public float life=>hp/(float)Hull[frame];
            public float attackPose=>striking?SmoothStep(0,1,1-wind/Warm[tool]):Clamp01(beam);
            public Vector3 point=>World(p,height);
            public Vector3 velocity=>World(v,vy);
            public Rig(int side,Build parts){id=side;build=parts;hp=Hull[frame];p=new Vector2(side==0?-10:10,0);yaw=side==0?90:-90;}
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
            reason="";warning=pulse=ramLock=think=0;padTime=4.5f;cpu=default;
            fired[0]=fired[1]=0;
        }
        public Stick Robot(int difficulty){
            if(think>clock)return cpu;
            think=clock+(difficulty==0?.21f:difficulty==1?.134f:.082f);
            var a=rigs[1];var b=rigs[0];Vector2 d=b.p-a.p;float dist=d.magnitude;
            float cycle=Repeat(clock+1.15f,4.5f);
            Vector2 aim=(d+b.v*Min(dist*.019f,.22f)).normalized;
            Vector2 side=new Vector2(-aim.y,aim.x);
            Vector2 move=aim;
            if(dist<4.9f&&a.reload>.32f)move=side*Sign(Sin(clock*2))-.55f*aim;
            if(dist>5.3f)move+=side*Sin(clock*2.08f)*.5f;
            if(difficulty<2&&cycle<.56f)move*=.3f;
            if(difficulty==0&&cycle>3.4f)move=-aim*.5f;
            if(Abs(a.p.y)>6.9f&&Abs(a.p.x)<5)move.y=-Sign(a.p.y)*1.35f;
            if(warning>.22f)foreach(var pad in Pads)if(Vector2.Distance(a.p,pad)<3.5f)move=(a.p-pad).normalized;
            if(b.shield&&difficulty>0)move=-aim;
            bool weapon=dist<Reach[a.tool]+b.radius*.65f+Max(0,Vector2.Dot(a.v-b.v,aim))*Warm[a.tool]&&
                b.height<1.75f&&Vector2.Dot(a.nose,aim)>.28f&&(difficulty>0||cycle<3.15f);
            bool skill=difficulty>0&&(a.mod==0?dist>6&&dist<12&&Vector2.Dot(aim,move)>.72f:
                a.mod==1?dist<4.6f&&b.reload<.22f:dist<5.3f&&!b.shield);
            cpu=new Stick(move,weapon,skill);return cpu;
        }
        void Emit(Rig a,Vector2 p,Vector2 dir,float power,int type,int damage=0){
            impact?.Invoke(a.id,World(p,Max(.44f,a.height+.65f)),World(dir),power,type,damage);
        }
        void Hit(Rig target,Vector2 dir,int damage,float thrust,float lift,int kind,Rig attacker=null){
            if(target.hp<=0||target.outside)return;
            Vector2 contact=target.p-dir*target.radius*.73f;
            if(target.shield){
                target.v+=dir*(thrust*.2f/target.mass);Emit(target,contact,-dir,.63f,4);
                if(attacker!=null)attacker.v-=dir*4;
                return;
            }
            float flank=Vector2.Dot(dir,target.nose);
            if(attacker!=null&&damage>0){
                if(flank>.54f)damage=RoundToInt(damage*1.32f);
                if(target.frame==2&&flank<-.72f)damage=CeilToInt(damage*.7f);
                attacker.hits++;attacker.damage+=Min(target.hp,damage);
            }
            target.hp=Max(0,target.hp-damage);target.hurt=1;
            target.v+=dir*thrust/target.mass;target.v=Vector2.ClampMagnitude(target.v,27);
            target.vy=Max(target.vy,lift/Sqrt(target.mass));
            target.twist+=Sign(dir.x*target.nose.y-dir.y*target.nose.x)*thrust*13;
            target.stun=Max(target.stun,kind==5?.92f:Min(.34f,.04f+.012f*thrust));
            if(lift>=9){target.flip=.01f;target.flipRate=29/(2*target.vy);target.roll=Sign(dir.x+.05f);}
            if(kind==5||lift>8){target.striking=false;target.wind=0;}
            target.cause=kind==0?(attacker==null?"WALL SLAM":"RAM KO"):kind==2?"PISTON KO":kind==5?"SHORT CIRCUIT":attacker==null?"KNOCKOUT":Tools[attacker.tool].ToUpperInvariant()+" KO";
            Emit(target,contact,dir,Clamp(.18f+thrust/20,.24f,1),kind,damage);
        }
        static float Angle(Vector2 v)=>Atan2(v.x,v.y)*Rad2Deg;
        void Drive(Rig a,Rig b,Stick input,float dt){
            a.lockout-=dt;a.cool-=dt;a.reload-=dt;a.active-=dt;a.stun-=dt;
            a.hurt=Max(0,a.hurt-dt*3.75f);a.beam=Max(0,a.beam-dt*4.5f);
            a.buffer=input.attack?.145f:a.buffer-dt;
            Vector2 dir=b.p-a.p;float dist=dir.magnitude;
            Vector2 move=Vector2.ClampMagnitude(input.drive,1);
            bool ground=a.height<=.02f,free=a.stun<=0&&ground;
            bool charging=a.active>0&&a.mod==0;
            bool target=(dist<6.55f||move.sqrMagnitude<.02f||a.buffer>0||a.striking)&&!charging;
            var aim=target?dir:move;
            float turn=DeltaAngle(a.yaw,Angle(aim));
            a.turn=Clamp(turn/35,-1,1);
            float rotate=(a.frame==1?347:a.frame==0?554:435)*(a.striking?.55f:1);
            if(aim.sqrMagnitude>.001f&&a.stun<=0)a.yaw=MoveTowardsAngle(a.yaw,Angle(aim),rotate*dt*(ground?1:.43f));
            a.yaw+=a.twist*dt;a.twist*=Exp(-dt*5);
            if(free&&input.gadget&&a.cool<=0){
                a.cool=Cooldown[a.mod];a.active=a.mod==0?.235f:a.mod==1?1.12f:.45f;
                if(a.mod==0){
                    var line=move.sqrMagnitude>.09f?move.normalized:a.nose;
                    a.v=line*24;a.yaw=Angle(line);charging=true;Emit(a,a.p-line,-line,.8f,6);
                }else if(a.mod==1)Emit(a,a.p,a.nose,.65f,4);
                else{
                    Emit(a,a.p,a.nose,.86f,5);
                    if(dist<=6.0f&&b.height<2)Hit(b,dir.normalized,5,4,1,5,a);
                }
            }
            if(free&&a.buffer>0&&a.reload<=0&&!a.striking){
                a.buffer=0;a.striking=true;a.wind=Warm[a.tool];a.reload=Reload[a.tool];
            }
            if(a.striking)a.wind-=dt;
            if(free&&!charging){
                float pace=Pace[a.frame]*(a.striking&&a.tool==1?.63f:1);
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
        void Swing(Rig a,Rig b){
            if(!a.striking||a.wind>0)return;
            a.striking=false;a.beam=1;
            var d=b.p-a.p;var f=d.normalized;
            if(d.magnitude>Reach[a.tool]+b.radius*.78f||Vector2.Dot(a.nose,f)<Cone[a.tool]||
                Abs(b.height-a.height)>(a.tool==1?2.35f:1.42f))return;
            float close=Clamp(Vector2.Dot(a.v-b.v,f),0,15);
            float burst=Force[a.tool]+close*.28f;
            float pop=a.tool==2?11.8f:a.tool==1?6.4f:a.tool==3?3.9f:1.7f;
            Hit(b,f,Damage[a.tool]+RoundToInt(close*.26f),burst,pop,1,a);
            a.v-=f*burst*.23f/a.mass;
        }
        void Bodies(Rig a,Rig b){
            var d=b.p-a.p;float sep=d.magnitude,depth=a.radius+b.radius-sep;
            if(depth<=0||Abs(a.height-b.height)>1.68f)return;
            var normal=sep>.001f?d/sep:Vector2.right;
            float wa=b.mass/(a.mass+b.mass);
            a.p-=normal*depth*wa;b.p+=normal*depth*(1-wa);
            float closing=Vector2.Dot(a.v-b.v,normal);
            if(closing<=0)return;
            float kick=closing*1.37f;
            float left=Vector2.Dot(a.v,normal)*a.mass+(a.frame==2?3:0)+(a.mod==0&&a.active>0?5:0);
            float right=Vector2.Dot(b.v,-normal)*b.mass+(b.frame==2?3:0)+(b.mod==0&&b.active>0?5:0);
            a.v-=normal*wa*kick;b.v+=normal*(1-wa)*kick;
            if(closing<7||ramLock>0)return;
            ramLock=.46f;
            var hitter=left>=right?a:b;var victim=hitter==a?b:a;
            var dir=hitter==a?normal:-normal;
            bool boosted=hitter.mod==0&&hitter.active>0;
            int dmg=RoundToInt(Clamp((closing-5)*.33f,2,12))+(boosted?6:0)+(hitter.frame==2?4:0);
            if(Abs(left-right)<2.5f)Hit(hitter,-dir,dmg,3,1,0,victim);
            Hit(victim,dir,dmg,boosted?10:5,hitter.frame==2?5:2,0,hitter);
            if(boosted)hitter.active=0;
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
            clock+=dt;remaining=Max(0,Duration-clock);ramLock-=dt;
            float t=clock-padTime;
            warning=Clamp01(1+t/1.28f);pulse=t>=0&&t<.48f?Sin(PI*t/.48f):0;
            if(t>.48f){padTime+=sudden?2.5f:5;fired[0]=fired[1]=0;warning=0;}
            var x=rigs[0];var y=rigs[1];
            Drive(x,y,a,dt);Drive(y,x,b,dt);
            // Both weapons can land on a simultaneous contact, including a double KO.
            bool trade=x.striking&&y.striking&&x.wind<=0&&y.wind<=0;
            Swing(x,y);if(trade)y.striking=true;Swing(y,x);
            Bodies(x,y);Bounds(x);Bounds(y);
            if(x.hp<=0||y.hp<=0){
                winner=x.hp==y.hp?2:x.hp>y.hp?0:1;reason=winner==2?"DOUBLE KO":rigs[1-winner].cause;
            }else if(remaining<=0){
                int delta=x.hp*Hull[y.frame]-y.hp*Hull[x.frame];
                winner=delta==0?2:delta>0?0:1;reason=delta==0?"DRAW":"ON ARMOR";
            }
        }
    }
}