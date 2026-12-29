using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;
using static Regatta.Course;

namespace Regatta
{
    public sealed partial class RaceDirector
    {
        public class Drop { public Transform tr; public int owner; public float born; public Rigidbody body; }
        [System.NonSerialized] public List<Drop> drops=new List<Drop>();
        internal class Shot {public bool aerial;public Skiff owner;public Rigidbody rb;public float born;}
        List<Shot> shots=new List<Shot>();
        readonly float[,] ramAgain=new float[8,8],bladeAgain=new float[8,8];
        struct ContactHold { public float last,held,retry; }
        readonly ContactHold[,] pressures=new ContactHold[8,8];

        // Finish only the missing horizontal rebound. A glancing hit retains
        // both boats' travel along the seam. Never compound a springy solve.
        static void Rebound(Skiff a,Skiff b,Vector3 axis,float speed,float drive){
            float separating=Vector3.Dot(b.rb.linearVelocity-a.rb.linearVelocity,axis);
            float target=Min(32,speed*(.43f+.11f*drive));
            float push=Clamp((target-separating)*.5f,0,5.8f);
            if(push<=0)return;
            a.rb.AddForce(-axis*push,ForceMode.VelocityChange);
            b.rb.AddForce( axis*push,ForceMode.VelocityChange);
        }

        // A sustained bow lock is one encounter, even when the throttle
        // makes contacts flicker. Let passing boats and idle hulls coast.
        internal void Pressure(Skiff a,Skiff b,Vector3 normal){
            if(a.dead>0||b.dead>0||!a.wet||!b.wet||Abs(normal.y)>.58f)return;
            ref var pair=ref pressures[a.id,b.id];
            if(pair.last==time)return;
            if(time-pair.last>.055f)pair.held=0;
            pair.last=time;
            var dir=Flat(normal).normalized;
            var across=Vector3.Cross(Vector3.up,dir);
            var relative=a.rb.linearVelocity-b.rb.linearVelocity;
            bool pushA=(a.boost||a.cmd.gas>.15f)&&Vector3.Dot(a.f,dir)>.56f;
            bool pushB=(b.boost||b.cmd.gas>.15f)&&Vector3.Dot(b.f,-dir)>.56f;
            if((!pushA&&!pushB)||Abs(Vector3.Dot(relative,across))>3.2f||
               Abs(Vector3.Dot(relative,dir))>3||Max(a.speed,b.speed)>8){
                pair.held=0;
                return;
            }
            pair.held+=Time.fixedDeltaTime;
            if(pair.held<.1f)return;
            ramAgain[a.id,b.id]=Max(ramAgain[a.id,b.id],time+.36f);
            if(time<pair.retry)return;
            pair.retry=time+.52f;
            // Follow the driver's steering or the existing offset. If the
            // bows are perfectly aligned, both bear starboard to pass.
            float intent=(pushA?a.cmd.turn:0)+(pushB?b.cmd.turn:0);
            float offset=Vector3.Dot(a.p-b.p,across);
            float side=Abs(intent)>.18f?Sign(intent):Abs(offset)>.1f?Sign(offset):1;
            var peel=across*(side*4.7f)-dir*2.2f;
            a.rb.AddForce(peel,ForceMode.VelocityChange);
            b.rb.AddForce(-peel,ForceMode.VelocityChange);
            void Turn(Skiff boat){
                float yaw=Abs(boat.cmd.turn)>.18f?Sign(boat.cmd.turn):side;
                boat.rb.AddTorque(Vector3.up*(yaw*2.8f),ForceMode.VelocityChange);
            }
            if(pushA)Turn(a);
            if(pushB)Turn(b);
        }
        void Scatter(Skiff b,int count,Vector3 dir){
            for(int i=0;i<count;i++){
                var p=course.Art("pie",b.p+Vector3.up*1.9f);
                var rb=p.AddComponent<Rigidbody>();rb.useGravity=false;rb.mass=2;
                var c=p.AddComponent<SphereCollider>();c.radius=.42f;c.sharedMaterial=course.rubber;
                // Spilled cargo is pickable immediately. Its body can bounce on the
                // scenery, but it cannot become a second ram against any pilot.
                foreach(var hull in boats)Physics.IgnoreCollision(c,hull.GetComponent<Collider>());
                rb.linearVelocity=dir*3+upFan(i)*6+Vector3.up*8+b.rb.linearVelocity*.31f;
                rb.angularVelocity=new Vector3(4,9,1);
                drops.Add(new Drop{tr=p.transform,owner=b.id,born=time,body=rb});
            }
            b.cargo-=count;b.lost+=count;
            if(teamRun&&b.cargo==0)ClearRelay(b.id);
        }
        Vector3 upFan(int i)=>Dir(i*137.5f+time*179);
        void Hurt(Skiff b,Skiff who,int damage,Vector3 kick,bool physicalContact=false,int tool=-1,bool aerial=false){
            if(b.guard>0||b.dead>0||who&&Allies(b,who))return;
            if(!physicalContact){
                // Spread the hit over the mass centre and the facing side, keeping
                // the torque tied to where the weapon actually came from.
                Vector3 offset=who?Flat(who.p-b.p).normalized:-Flat(kick).normalized;
                var contactPoint=b.rb.worldCenterOfMass+Vector3.up*.19f+offset*.72f;
                b.rb.AddForceAtPosition(kick,contactPoint,ForceMode.VelocityChange);
                b.Knock(kick.normalized,Clamp01(kick.magnitude/16));
            }
            int credited=Min(b.hp,damage);
            b.hp=Max(0,b.hp-damage);b.shock=1;b.impact=.65f;
            if(who!=null){who.hits++;who.flash=.7f;}
            if(!physicalContact)fx.Pop("hit",b.p+Vector3.up,b.id);
            int spillAt=pieRun?20:broadside?28:10;
            b.bleed+=damage;int count=b.hp==0?b.cargo:Min(b.cargo,b.bleed/spillAt);
            b.bleed%=spillAt;
            if(count>0){Scatter(b,count,Flat(kick).normalized);b.Say("-"+count+"  Spilled!");}
            if(broadside){
                int kind=physicalContact?6:who==null?7:tool>=0?tool:who.weapon;
                b.guard=.22f;
                b.Smack(kind,kick);
                if(who!=null)Award(who,b,kind,credited,tool==1||tool==8?aerial:who.p.y>=1.5f);
            }else if(who!=null)who.Say(b.hp==0?"Sunk "+b.nick+"!":count>0?count+" pies loose!":"Direct hit!",.8f);
            if(b.hp==0){
                if(who!=null)who.sunk++;
                fx.Pop("sink",b.p,b.id);b.Down();
            }
        }
        public void Ram(Skiff a,Skiff b,float closing,Vector3 at,Vector3 normal,float impulse){
            if(time<ramAgain[a.id,b.id]||a.dead>0||b.dead>0)return;
            // Use the solver's contact normal from A toward B. The tangential
            // component is a scrape, regardless of either pilot's top speed.
            var dir=Flat(normal);
            if(dir.sqrMagnitude<.12f)return;
            dir.Normalize();
            float approachA=Vector3.Dot(a.incoming,dir);
            float approachB=Vector3.Dot(b.incoming,-dir);
            // A dodge can start in this very step, after the two samples
            // above. Use the measured closing velocity to bound its credit.
            if(broadside&&a.dodging!=b.dodging){
                float extra=Clamp(closing-approachA-approachB,0,tune.dodge);
                if(a.dodging)approachA+=extra;
                else approachB+=extra;
            }
            float speed=Min(closing,Max(0,approachA+approachB));
            if(speed<2.5f)return;
            ramAgain[a.id,b.id]=time+(broadside?.61f:.32f);
            if(broadside){
                float Drive(Skiff boat,float approach)=>(boat.dodging?1:boat.boost?.65f:0)*InverseLerp(3,15,approach);
                Rebound(a,b,dir,speed,Max(Drive(a,approachA),Drive(b,approachB)));
            }
            float weight=Clamp01(Max(impulse/((a.rb.mass+b.rb.mass)*.5f),speed*.39f)/21);
            a.Knock(-dir,weight);b.Knock(dir,weight);
            fx.Pop(speed>6?"hit":"land",at,a.bot==null?a.id:b.id);
            if(speed<tune.ramThreshold)return;
            // A rear-end cannot count as two direct hits.
            float va=Max(0,approachA),vb=Max(0,approachB);
            float payment=va/(va+vb+.001f);
            float severity=InverseLerp(tune.ramThreshold,55,speed);
            int damage=RoundToInt(Lerp(10,36,severity));
            int Debit(Skiff source,float share){
                if(share<.24f)return 0;
                float bonus=broadside&&source.dodging?1.28f:source.boost?1.18f:1;
                return Clamp(RoundToInt(damage*bonus*SmoothStep(.37f,1,InverseLerp(.24f,.53f,share))),1,38);
            }
            int toB=Debit(a,payment),toA=Debit(b,1-payment);
            if(toB>0)Hurt(b,a,toB,dir,true);
            if(toA>0)Hurt(a,b,toA,-dir,true);
        }
        static float ShotSpeed(Skiff a)=>49+a.speed*.42f;

        // Dedicated primary fire must never switch or animate the mounted tool.
        internal void Shoot(Skiff a)=>Shoot(a,Pointer(a));
        internal void Shoot(Skiff a,Vector2? pointer){
            a.ready[1]=time+Skiff.cooldown[1];
            if(a.weapon==1)a.Strike();
            LaunchShot(a,ResolveAim(a,pointer).dir);
        }
        GameObject Cheese(){
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name="Sharp cheddar";
            go.transform.SetParent(match.transform,false);go.transform.localScale=new Vector3(.56f,.52f,.8f);
            go.GetComponent<Collider>().enabled=false;
            var mr=go.GetComponent<MeshRenderer>();mr.sharedMaterial=look.Solid;
            var block=new MaterialPropertyBlock();block.SetColor("_Tint",new Color(1,.56f,.015f));mr.SetPropertyBlock(block);
            return go;
        }
        void LaunchShot(Skiff a,Vector3 aim){
            Vector3 top=a.p+Vector3.up;
            var go=Cheese();
            go.transform.position=top+aim*2.7f;go.transform.rotation=Quaternion.LookRotation(aim);
            var body=go.AddComponent<Rigidbody>();body.useGravity=false;body.linearVelocity=aim*ShotSpeed(a);
            body.angularVelocity=new Vector3(0,3,5);shots.Add(new Shot{owner=a,aerial=a.p.y>=1.5f,rb=body,born=time});
            fx.Pop("cheese",go.transform.position,a.id);
            var recoil=broadside&&a.bot==null?Flat(aim).normalized:a.f;
            a.rb.AddForce(-recoil*.68f,ForceMode.VelocityChange);
        }
        public void Fire(Skiff a){
            int n=a.weapon;
            if(broadside&&a.bot==null&&n==1){Shoot(a);return;}
            a.ready[n]=time+Skiff.cooldown[n];a.Strike();
            Vector3 bow=a.f,top=a.p+Vector3.up;
            Vector3 aim=bow;float best=.886f;Skiff lockOn=null;
            foreach(var b in boats){
                if(b==a||b.dead>0||broadside&&b.guard>0||Allies(a,b))continue;
                Vector3 offset=b.p-a.p;
                if(offset.magnitude>46)continue;
                float dot=Vector3.Dot(bow,offset.normalized);
                if(dot<best||Physics.Linecast(top,b.p+Vector3.up,1<<terrain))continue;
                best=dot;lockOn=b;
            }
            if(n==1){
                if(lockOn&&best>.96f){
                    Vector3 predicted=lockOn.p-a.p+lockOn.rb.linearVelocity*Dist(a.p,lockOn.p)/51;
                    aim=Vector3.RotateTowards(bow,predicted.normalized,.235f,0);
                }
                LaunchShot(a,aim);return;
            }
            if(n==5){
                fx.Pop("hook",top,a.id);
                a.hooked=lockOn;a.reel=.62f;
                if(lockOn){a.hook=lockOn.p+Vector3.up;Hurt(lockOn,a,10,-bow*3);}
                else if(Physics.Raycast(top,bow,out var hit,49,1<<terrain)){a.hook=hit.point;}
                else if(!race&&!broadside&&Vector3.Dot((goal-a.p).normalized,bow)>.9f&&Dist(goal,a.p)<50)a.hook=goal+Vector3.up*3;
                else{a.reel=.125f;a.hook=top+bow*6;a.Say("Aim at a boat or island",.78f);}
                return;
            }
            fx.Pop(n==0?"punch":n==2?"urchin":n==3?"punch":"rotor",top,a.id);
            a.active=n==0?.2f:n==2?1.24f:n==3?.48f:1.45f;
            for(int i=0;i<boats.Length;i++)bladeAgain[a.id,i]=0;
            if(n==0||n==3)a.rb.AddForce(bow*(n==0?3:4.7f),ForceMode.VelocityChange);
        }
        // Offensive volleys pass through teammates. Sweep the terrain
        // separately so even a crowded tunnel can block a shot. At most
        // eight pilots, each with one physical hull. Hits arrive unordered.
        readonly RaycastHit[] volleyHits=new RaycastHit[8];
        bool VolleyCast(Skiff owner,Vector3 start,float size,Vector3 axis,float length,out RaycastHit hit){
            if(!teamRun)return Physics.SphereCast(start,size,axis,out hit,length,(1<<terrain)|(1<<hull));
            bool found=Physics.SphereCast(start,size,axis,out hit,length,1<<terrain);
            int count=Physics.SphereCastNonAlloc(start,size,axis,volleyHits,found?hit.distance:length,1<<hull);
            for(int i=0;i<count;i++){
                var candidate=volleyHits[i];
                if(found&&candidate.distance>=hit.distance)continue;
                if(!candidate.rigidbody||!candidate.rigidbody.TryGetComponent<Skiff>(out var target)||
                   owner==target||target.dead>0||Allies(owner,target))continue;
                hit=candidate;found=true;
            }
            return found;
        }
        void Ordnance(float dt){
            foreach(var a in boats)if(a.active>0&&a.dead<=0){
                int n=a.weapon;
                foreach(var b in boats){
                    if(a==b||b.dead>0||bladeAgain[a.id,b.id]>time||Allies(a,b))continue;
                    var diff=b.p-a.p;float len=diff.magnitude,dot=Vector3.Dot(diff.normalized,a.f);
                    if(n==0&&(len>7.55f||dot<.47f)||n==3&&(len>5.65f||dot<-.15f)||n==2&&len>5.1f||n==4&&len>5.75f)continue;
                    if(Physics.Linecast(a.p+Vector3.up,b.p+Vector3.up,1<<terrain))continue;
                    bladeAgain[a.id,b.id]=time+(n==2?.42f:n==4?.26f:2);
                    Hurt(b,a,n==0?20:n==3?26:n==2?17:10,Flat(diff).normalized*(n==4?1:n==2?10:broadside&&n==0?21:15)+Vector3.up*(broadside&&n==0?10:n==4?1:5));
                }
            }
            for(int i=shots.Count-1;i>=0;i--){
                var s=shots[i];var p=s.rb.position;bool clear=time-s.born>1.22f;
                // On the first tick include the gap between the hull and the
                // muzzle so a boat alongside or the lip of a reef stops a shot.
                float gap=broadside&&s.born==time?2.7f:0;
                var dir=s.rb.linearVelocity.normalized;
                if(VolleyCast(s.owner,p-dir*gap,.46f,dir,gap+s.rb.linearVelocity.magnitude*dt+.1f,out var h)){
                    if(h.rigidbody&&h.rigidbody.TryGetComponent<Skiff>(out var other)){
                        if(other!=s.owner){Hurt(other,s.owner,14,s.rb.linearVelocity.normalized*6+Vector3.up*2,false,1,s.aerial);clear=true;}
                    }else clear=true;
                }
                if(clear){Destroy(s.rb.gameObject);shots.RemoveAt(i);}
            }
            for(int i=drops.Count-1;i>=0;i--){
                var d=drops[i];var p=d.body.position;float age=time-d.born;
                if(p.y<.85f)d.body.AddForce(Vector3.up*((.85f-p.y)*112-d.body.linearVelocity.y*12)-Flat(d.body.linearVelocity)*2.7f,ForceMode.Acceleration);
                else d.body.AddForce(Vector3.down*26,ForceMode.Acceleration);
                bool taken=false;
                foreach(var b in boats){
                    if(b.dead>0||b.cargo>=(broadside?3:6)||d.owner==b.id&&age<1.2f)continue;
                    if((p-b.p).sqrMagnitude<9.25f){
                        Collect(b,b.id!=d.owner&&(uint)d.owner<boats.Length&&!Allies(b,boats[d.owner]));
                        taken=true;break;
                    }
                }
                if(taken||age>12||Flat(p).magnitude>radius+2){Destroy(d.tr.gameObject);drops.RemoveAt(i);}
            }
            for(int i=0;i<traps.Length;i++){
                var d=course.dangers[i];var center=traps[i];float phase=(time+3.62f*i)%11;
                if(phase>=7.5f&&d.cycle<7.5f)fx.Pop("danger",center);
                d.cycle=phase;d.warning.gameObject.SetActive(phase>=7.5f&&phase<9.18f);
                d.warning.localScale=Vector3.one*(1+.09f*Sin(phase*18));
                d.arm.gameObject.SetActive(phase>=7.5f);
                d.arm.position=center+Vector3.up*(-9*(1-SmoothStep(0,1,(phase-7.5f)*1.7f)*SmoothStep(0,1,(11-phase)*2)));
                d.arm.rotation=Quaternion.Euler(Clamp01((phase-8.92f)*5)*76,120*i,9*Sin(phase*7));
                if(phase>=9.05f&&!d.fired){
                    fx.Pop("slam",center);d.fired=true;
                    foreach(var b in boats)if(Dist(b.p,center)<5.8f&&b.p.y<3.4f)Hurt(b,null,20,Flat(b.p-center).normalized*14+Vector3.up*8);
                }
                if(phase<7)d.fired=false;
            }
        }
    }
}
