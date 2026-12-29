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
        }
        Vector3 upFan(int i)=>Dir(i*137.5f+time*179);
        void Hurt(Skiff b,Skiff who,int damage,Vector3 kick,bool physicalContact=false,int tool=-1,bool aerial=false){
            if(b.guard>0||b.dead>0)return;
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
            int spillAt=broadside?28:10;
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
            float speed=Min(closing,Max(0,approachA+approachB));
            if(speed<2.5f)return;
            ramAgain[a.id,b.id]=time+.32f;
            float weight=Clamp01(Max(impulse/((a.rb.mass+b.rb.mass)*.5f),speed*.39f)/21);
            a.Knock(-dir,weight);b.Knock(dir,weight);
            fx.Pop(speed>6?"hit":"land",at,a.bot==null?a.id:b.id);
            if(speed<tune.ramThreshold)return;
            // PhysX has already exchanged momentum. Only damage and cargo
            // loss belong here. A rear-end cannot count as two direct hits.
            float va=Max(0,approachA),vb=Max(0,approachB);
            float payment=va/(va+vb+.001f);
            float severity=InverseLerp(tune.ramThreshold,55,speed);
            int damage=RoundToInt(Lerp(10,36,severity));
            int Debit(Skiff source,float share){
                if(share<.24f)return 0;
                float bonus=source.boost?1.18f:1;
                return Clamp(RoundToInt(damage*bonus*SmoothStep(.37f,1,InverseLerp(.24f,.53f,share))),1,38);
            }
            int toB=Debit(a,payment),toA=Debit(b,1-payment);
            if(toB>0)Hurt(b,a,toB,dir,true);
            if(toA>0)Hurt(a,b,toA,-dir,true);
        }
        static float ShotSpeed(Skiff a)=>49+a.speed*.42f;

        // One solution for the sight and the trigger. Lead a visible boat only
        // if we can intercept inside the forward arc. No steering after launch.
        internal Vector3 GunAim(Skiff a,out float range,out bool assisted){
            var top=a.p+Vector3.up;
            Vector3 aim=a.f;
            range=38;assisted=false;
            float speed=ShotSpeed(a),best=.96f;
            foreach(var b in boats){
                if(b==a||b.dead>0||b.guard>0)continue;
                Vector3 d=b.p-a.p;
                if(d.sqrMagnitude>46*46)continue;
                float dot=Vector3.Dot(a.f,d.normalized);
                if(dot<best||Physics.Linecast(top,top+d,1<<terrain))continue;
                var v=b.rb.linearVelocity;
                // Solve |d + vt| = muzzle offset + speed*t for positive t.
                float c=d.sqrMagnitude-2.7f*2.7f;
                float r=Vector3.Dot(d,v)-2.7f*speed;
                float f=speed*speed-v.sqrMagnitude;
                if(f<=0)continue;
                float t=c>0?(r+Sqrt(r*r+f*c))/f:0;
                Vector3 lead=d+v*t;
                if(t>1.22f||Vector3.Dot(a.f,lead.normalized)<.94f||
                   Physics.SphereCast(top,.46f,lead.normalized,out _,lead.magnitude,1<<terrain))continue;
                best=dot;assisted=true;range=lead.magnitude;aim=lead.normalized;
            }
            return aim;
        }
        // Dedicated primary fire must never switch or animate the mounted tool.
        internal void Shoot(Skiff a){
            a.ready[1]=time+Skiff.cooldown[1];
            if(a.weapon==1)a.Strike();
            LaunchShot(a,GunAim(a,out _,out _));
        }
        void LaunchShot(Skiff a,Vector3 aim){
            Vector3 top=a.p+Vector3.up;
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name="Sharp cheddar";
            go.transform.SetParent(match.transform,false);go.transform.localScale=new Vector3(.56f,.52f,.8f);
            go.transform.position=top+aim*2.7f;go.transform.rotation=Quaternion.LookRotation(aim);
            go.GetComponent<Collider>().enabled=false;
            var mr=go.GetComponent<MeshRenderer>();mr.sharedMaterial=look.Solid;
            var block=new MaterialPropertyBlock();block.SetColor("_Tint",new Color(1,.56f,.015f));mr.SetPropertyBlock(block);
            var body=go.AddComponent<Rigidbody>();body.useGravity=false;body.linearVelocity=aim*ShotSpeed(a);
            body.angularVelocity=new Vector3(0,3,5);shots.Add(new Shot{owner=a,aerial=a.p.y>=1.5f,rb=body,born=time});
            fx.Pop("cheese",go.transform.position,a.id);
            a.rb.AddForce(-a.f*.68f,ForceMode.VelocityChange);
        }
        public void Fire(Skiff a){
            int n=a.weapon;
            if(broadside&&a.bot==null&&n==1){Shoot(a);return;}
            a.ready[n]=time+Skiff.cooldown[n];a.Strike();
            Vector3 bow=a.f,top=a.p+Vector3.up;
            Vector3 aim=bow;float best=.886f;Skiff lockOn=null;
            foreach(var b in boats){
                if(b==a||b.dead>0||broadside&&b.guard>0)continue;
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
        void Ordnance(float dt){
            foreach(var a in boats)if(a.active>0&&a.dead<=0){
                int n=a.weapon;
                foreach(var b in boats){
                    if(a==b||b.dead>0||bladeAgain[a.id,b.id]>time)continue;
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
                if(Physics.SphereCast(p-dir*gap,.46f,dir,out var h,gap+s.rb.linearVelocity.magnitude*dt+.1f,(1<<terrain)|(1<<hull))){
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
                    if((p-b.p).sqrMagnitude<9.25f){Collect(b,b.id!=d.owner);taken=true;break;}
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
