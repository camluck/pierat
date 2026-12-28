using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;
using static Regatta.Course;

namespace Regatta
{
    // The clock runs only while the ball is live. Even-numbered pilots defend
    // the cyan goal at -Z. Body contacts, rails and jet currents use the same
    // 120 Hz physics scene as the rest of the fleet.
    public sealed class Flux : MonoBehaviour
    {
        public const float GoalZ=123f, HalfWidth=24.5f, GoalHeight=15f, Radius=3.55f;
        const float FloatHeight=2.35f;
        public readonly int[] Score=new int[2], Touches=new int[8];
        public Vector3 Ball => orb ? orb.position : Vector3.up*FloatHeight;
        public Vector3 Velocity => orb ? orb.linearVelocity : Vector3.zero;
        public int LastTouch {get;private set;}=-1;
        public int Scorer {get;private set;}=-1;
        public int Scored {get;private set;}=-1;
        public float GoalTime {get;private set;}
        public float Kickoff {get;private set;}
        public bool Overtime {get;private set;}
        public static int Team(int i)=>i&1;
        public static Vector3 Attack(int id)=>V(0,(id&1)==0?GoalZ:-GoalZ);
        static readonly Color32[] hues={new Color32(54,217,255,255),new Color32(255,88,89,255)};
        RaceDirector g;
        Rigidbody orb;
        PhysicsMaterial elastic;
        Material finish, shell;
        Transform face, beacon, shock;
        TrailRenderer trail;
        readonly List<Mesh> meshes=new List<Mesh>();
        readonly float[] contactAt=new float[8], jumpAt=new float[8];
        readonly int[] striker={-1,-1}, cover={-1,-1};
        float chooseAt, lastSplash, live, charge;
        Vector3 before, attackPoint;
        int assist=-1;
        bool deciding;

        public void Init(RaceDirector game)
        {
            g=game;
            var shader=Resources.Load<Shader>("Shaders/Flux");
            finish=new Material(shader){name="Stadium • enamel"};
            shell=new Material(shader){name="Flux • reactive composite"};
            shell.SetFloat("_Orb",1);
            elastic=new PhysicsMaterial("Flux • shell"){
                bounciness=.76f,dynamicFriction=.045f,staticFriction=.045f,
                bounceCombine=PhysicsMaterialCombine.Maximum,frictionCombine=PhysicsMaterialCombine.Minimum
            };
            BuildGoals();
            BuildOrb();
            g.left=g.practice?9999:120; g.winner=-1;
            Serve();
        }

        void Serve()
        {
            live=charge=chooseAt=0;
            LastTouch=assist=-1;
            striker[0]=striker[1]=-1;
            orb.isKinematic=false;
            orb.position=Vector3.up*FloatHeight;
            orb.transform.position=orb.position;
            orb.linearVelocity=orb.angularVelocity=before=Vector3.zero;
            orb.detectCollisions=true;
            trail.Clear(); trail.emitting=false;
            foreach(var b in g.boats){
                int seat=b.id/2, side=Team(b.id)==0?1:-1;
                var p=seat==0?V(0,-58):seat==1?V(23,-70):seat==2?V(-16,-91):V(-36,-68);
                p*=side;
                var f=-p.normalized;
                var q=Quaternion.LookRotation(f);
                p.y=.07f;
                b.Spawn(false);
                b.rb.position=p; b.rb.rotation=q;
                b.transform.SetPositionAndRotation(p,q);
                b.f=f; b.speed=0; b.snap=true; b.cmd=new Helm(); b.until=0;
                contactAt[b.id]=jumpAt[b.id]=0;
            }
        }

        // Called by RaceDirector before Physics.Simulate. A goal is counted
        // once at the plane, after the posts and crossbar have had their say.
        public bool Step(float dt)
        {
            if(GoalTime>0){
                GoalTime=Max(0,GoalTime-dt);
                if(GoalTime>0){foreach(var b in g.boats)b.Drive(dt);return false;}
                if(deciding)return End();
                Serve();
                Kickoff=1.65f;
                g.fx.Pop("count",g.boats[0].p,0);
                return false;
            }
            if(Kickoff>0){
                int n=CeilToInt(Kickoff);
                Kickoff=Max(0,Kickoff-dt);
                if(CeilToInt(Kickoff)!=n)g.fx.Pop(Kickoff>0?"count":"go",g.boats[0].p,0);
                return false;
            }
            var p=Ball;
            if(Abs(p.z)>=GoalZ && Abs(before.z)<GoalZ){
                float line=Sign(p.z)*GoalZ;
                var crossing=Vector3.Lerp(before,p,(line-before.z)/(p.z-before.z));
                if(Abs(crossing.x)<HalfWidth && crossing.y<GoalHeight){
                    Goal(line>0?0:1);
                    return false;
                }
            }
            if(!Overtime&&!g.practice){
                g.left=Max(0,g.left-dt);
                if(g.left<=0){
                    if(Score[0]!=Score[1])return End();
                    Overtime=true;
                    g.fx.Pop("go",g.boats[0].p,0);
                }
            }
            live+=dt;
            before=p;
            Float(dt);
            if(live>=chooseAt){
                chooseAt=live+.19f;
                Roles(0);Roles(1);
            }
            foreach(var b in g.boats){
                if(b.id>=g.humans)b.cmd=HelmFor(b);
                b.Drive(dt);
            }
            return false;
        }

        void Goal(int team)
        {
            Scored=team;Score[team]++;
            Scorer=LastTouch>=0 && Team(LastTouch)==team?LastTouch:assist;
            if(Scorer>=0 && Team(Scorer)!=team)Scorer=-1;
            if(Scorer>=0)g.boats[Scorer].score++;
            GoalTime=1.85f;
            deciding=Overtime;
            orb.linearVelocity=orb.angularVelocity=Vector3.zero;
            orb.isKinematic=true; orb.detectCollisions=false;
            g.fx.Pop("bank",Ball,0);
            g.fx.Pop("slam",Ball,0);
            attackPoint=Ball;
            shock.position=attackPoint;
            trail.emitting=false;
        }
        bool End()
        {
            g.winner=Score[0]>Score[1]?0:1;
            return true;
        }

        void Float(float dt)
        {
            var p=Ball;var v=Velocity;
            float speed=Flat(v).magnitude;
            // Deep strikes break free of the water, skip, then plane. Backspin
            // bends long shots slightly but cannot accelerate a stationary ball.
            var roll=orb.angularVelocity;
            bool skim=p.y<=FloatHeight+.055f && v.y<=.6f;
            float drag=skim?.20f:.085f;
            var current=Flat(v);
            v-=current*(drag*dt);
            v+=Vector3.Cross(Vector3.up,current)*Clamp(roll.y*.012f,-.11f,.11f)*dt;
            v.y-=20f*dt;
            if(p.y<=FloatHeight && v.y<=0){
                if(v.y< -6.8f && g.time>lastSplash){
                    lastSplash=g.time+.33f;
                    g.fx.Pop("land",Flat(p));
                }
                v.y=v.y< -2.8f?Min(12,-v.y*.52f):0;
                orb.position=Flat(p)+Vector3.up*FloatHeight;
            }
            if(skim){
                float friction=Min(1,dt*2.3f);
                roll=Vector3.Lerp(roll,Vector3.Cross(Vector3.up,current)*.14f,friction);
                if(speed<.55f)v-=Vector3.ClampMagnitude(current,dt*.9f);
            }
            if(p.y>22 && v.y>0)v.y=-v.y*.68f;
            // The round board is also solid to the physical sphere above the
            // water. A numerical escape should never cost a full kickoff.
            if(Flat(p).sqrMagnitude>radius*radius){
                Vector3 n=Flat(p).normalized;
                orb.position=n*(radius-Radius-.25f)+Vector3.up*p.y;
                v-=n*Max(0,Vector3.Dot(n,v))*1.83f;
            }
            orb.angularVelocity=roll;
            orb.linearVelocity=Vector3.ClampMagnitude(v,72);
        }

        // PhysX already exchanges momentum. Shape the follow-through from
        // incidence and bow speed, preserving tangential blocks and glancing cuts.
        internal void Hit(Skiff b,Vector3 where,Vector3 normal,float closing)
        {
            if(GoalTime>0||Kickoff>0||g.page!=Page.Run||closing<1.4f||contactAt[b.id]>live)return;
            contactAt[b.id]=live+.12f;
            if(LastTouch!=b.id){assist=LastTouch;LastTouch=b.id;}
            Touches[b.id]++;
            Vector3 v=Velocity;
            var n=Flat(normal).normalized;
            if(n.sqrMagnitude<.1f)n=b.f;
            var incoming=Flat(b.incoming);
            float approach=Max(0,Vector3.Dot(incoming,n));
            float aligned=Clamp01(Vector3.Dot(b.f,n));
            float pace=Clamp01((approach-3)/30);
            if(approach>2){
                var direction=Vector3.Lerp(n,b.f,.32f*aligned*aligned).normalized;
                float impulse=Min(68,approach*1.37f+pace*(b.boost?12:7));
                var line=Flat(v);
                line+=direction*Max(0,impulse-Vector3.Dot(direction,line));
                line=Vector3.Lerp(line,direction*line.magnitude,.32f*aligned*pace);
                v.x=line.x;v.z=line.z;
                // A low bow scoops, a high strike drives the ball downward.
                float lift=Clamp(1.3f+approach*.32f+Max(0,b.incoming.y)*.47f,0,17);
                float high=InverseLerp(-.45f,.32f,normal.y);
                v.y=Clamp(Lerp(Min(-1,-lift*.78f),lift,high)+.13f*v.y,-17,17);
                orb.linearVelocity=Vector3.ClampMagnitude(v,72f);
            }
            b.Knock(-n,Min(.55f,closing/71));
            charge=1;
            g.fx.Pop(closing>18?"slam":"hit",where,b.id);
        }

        // Role bids include turning cost and an advantage for approaching from
        // behind the ball. All drivers still have to turn, brake, and spend fuel.
        void Roles(int side)
        {
            float best=9999;int chosen=-1;
            float sign=side==0?1:-1;
            foreach(var b in g.boats){
                if(Team(b.id)!=side)continue;
                Vector3 to=Flat(Ball-b.p);
                float d=to.magnitude;
                float facing=Vector3.Dot(to.normalized,b.f);
                float bid=d+10*(1-facing)+Clamp(-to.z*sign,0,22);
                if(striker[side]==b.id)bid-=8;
                if(b.id<g.humans && live>1.15f && (b.speed<2 || facing<.1f))bid+=55;
                if(bid<best){best=bid;chosen=b.id;}
            }
            striker[side]=chosen;
            float nearest=9999;
            cover[side]=-1;
            foreach(var b in g.boats){
                if(Team(b.id)!=side||b.id==chosen||b.id<g.humans)continue;
                float d=Dist(b.p,-Attack(b.id))-(b.id==cover[side]?6:0);
                if(d<nearest){nearest=d;cover[side]=b.id;}
            }
        }
        Vector3 Predict(float t)
        {
            var v=Flat(Velocity);
            var p=Flat(Ball)+v*(t*(1-.085f*t));
            float max=radius-Radius;
            if(p.sqrMagnitude>max*max)p=p.normalized*Max(max*.6f,2*max-p.magnitude);
            return p;
        }
        Helm HelmFor(Skiff b)
        {
            var h=new Helm();
            int side=Team(b.id);
            float sign=side==0?1:-1;
            var ball=Flat(Ball);var v=Flat(Velocity);var p=Flat(b.p);
            float d=(p-ball).magnitude;
            bool chase=striker[side]==b.id, last=cover[side]==b.id;
            if(live<.21f+.032f*b.id)return h;
            var target=Attack(b.id);
            bool danger=sign*ball.z< -57 && v.z*sign< -4;
            float t=Clamp(d/38f,.03f,1.2f);
            for(int i=0;i<2;i++)t=Clamp((Predict(t)-p).magnitude/37f,.03f,1.28f);
            var forecast=Predict(t);
            if(!chase && ((d<16 && (ball.z-p.z)*sign> -3) || (last&&danger&&sign*forecast.z< -89)))chase=true;
            if(chase){
                var aim=(target-forecast).normalized;
                float alignment=Vector3.Dot((forecast-p).normalized,aim);
                bool wrong=alignment<-.25f && d<39 && !danger && Abs(ball.x)<120;
                if(wrong){
                    // Take the outside lane to attack from the right side.
                    float lane=Sign((p.x-ball.x)*sign);
                    forecast+=Vector3.Cross(Vector3.up,aim)*(lane*10f)-aim*12;
                }else{
                    // Intercept off-center to cut across the bow. Over the final
                    // few metres drive through the ball, not at the aiming point.
                    var cut=aim-Vector3.Dot(aim,(forecast-p).normalized)*(forecast-p).normalized;
                    forecast-=cut*Min(9,d*.24f);
                    forecast+=aim*2.5f*InverseLerp(9,3,d);
                    forecast.x+=Sin(live*.91f+b.id*3f)*Min(1.35f,d*.036f);
                }
            }else if(last){
                float z=Clamp(ball.z*sign*.23f-84,-111,-56);
                float x=Clamp(ball.x*.55f+v.x*.38f,-24,24);
                forecast=V(x,sign*z);
            }else{
                float lane=ball.x>0?-1:1;
                forecast=V(Clamp(ball.x*.51f+lane*26,-73,73),sign*Clamp(ball.z*sign-21,-83,73));
            }
            forecast=Vector3.ClampMagnitude(forecast,radius-3f);
            var delta=forecast-p;
            float gap=delta.magnitude;
            if(!chase&&gap<9)delta=ball-p;
            float ang=Atan2(b.f.z*delta.x-b.f.x*delta.z,Vector3.Dot(b.f,delta));
            float error=Abs(ang);
            h.turn=Clamp(ang*1.93f-b.rb.angularVelocity.y*.115f,-1,1);
            h.slide=error>1.06f && b.speed>10 && b.wet;
            h.gas=error>1.48f?(b.speed>9?-.42f:0):error>.78f?.34f:1;
            if(!chase && gap<13)h.gas=gap<8?0:Min(h.gas,.4f);
            h.boost=error<.31f && (chase||gap>32) && b.fuel>8 && (d>11 || b.speed>12);
            if(d<16 && b.wet && error<.43f && Ball.y>4.9f && live>jumpAt[b.id]){
                h.jump=true; jumpAt[b.id]=live+1.8f;
            }
            return h;
        }

        Material[] teamMaterials;
        void BuildGoals(){
            teamMaterials=new Material[2];
            for(int team=0;team<2;team++){
                int sign=team==0?-1:1;
                var tint=(Color)hues[team];
                var mat=new Material(finish){color=tint};teamMaterials[team]=mat;
                Color steel=new Color(.17f,.19f,.25f);
                var frame=new Material(finish){color=steel};materials.Add(frame);
                float z=GoalZ*sign, depth=7.4f*sign;
                void Beam(string name,Vector3 center,Vector3 size,Material m,bool contact){
                    var beam=GameObject.CreatePrimitive(PrimitiveType.Cube);beam.name=name;beam.layer=terrain;
                    beam.transform.SetParent(transform,false);beam.transform.localPosition=center;beam.transform.localScale=size;
                    beam.GetComponent<MeshRenderer>().sharedMaterial=m;
                    if(!contact)Destroy(beam.GetComponent<Collider>());else beam.GetComponent<Collider>().sharedMaterial=elastic;
                }
                for(int s=-1;s<=1;s+=2){
                    Beam("Goal upright",new Vector3(s*(HalfWidth+.65f),GoalHeight*.5f,z),new Vector3(1.3f,GoalHeight,2.3f),frame,true);
                    Beam("Goal light",new Vector3(s*(HalfWidth+.65f),GoalHeight*.5f,z-sign*1.18f),new Vector3(1.04f,GoalHeight-.18f,.38f),mat,false);
                    Beam("Goal top support",new Vector3(s*(HalfWidth+.65f),GoalHeight+.72f,z+depth*.5f),new Vector3(1.3f,1.3f,Abs(depth)+2),frame,true);
                }
                Beam("Crossbar",new Vector3(0,GoalHeight+.65f,z),new Vector3(HalfWidth*2+2.6f,1.3f,2.3f),frame,true);
                Beam("Goal upper LED",new Vector3(0,GoalHeight+.65f,z-sign*1.18f),new Vector3(HalfWidth*2+1.4f,.91f,.40f),mat,false);
                // Distinct luminous goal mouth, inset net and side wall signage: all visual.
                Beam("Goal line",new Vector3(0,.28f,z),new Vector3(HalfWidth*2,.12f,1.34f),mat,false);
                Beam("Goal crown",new Vector3(0,GoalHeight+3.6f,z+depth),new Vector3(HalfWidth*2+5,3.7f,.5f),frame,false);
                Beam("Goal crown lamp",new Vector3(0,GoalHeight+4.8f,z+depth-.3f*sign),new Vector3(HalfWidth*2+3,.54f,.20f),mat,false);
                // Back net: a visible light lattice, scoring plane remains clear.
                for(int x=-5;x<=5;x++) Beam("Back net",new Vector3(x*HalfWidth/5,GoalHeight*.5f,z+depth),new Vector3(.12f,GoalHeight,.12f),mat,false);
                for(int y=1;y<5;y++) Beam("Back net",new Vector3(0,GoalHeight*y/5,z+depth),new Vector3(HalfWidth*2,.12f,.12f),mat,false);
            }
        }
        readonly List<Material> materials=new List<Material>();
        void BuildOrb(){
            var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);go.name="Velocity • match ball";
            go.transform.SetParent(transform,false);go.transform.localScale=Vector3.one*Radius*2;
            go.GetComponent<MeshRenderer>().sharedMaterial=shell;
            go.GetComponent<Collider>().sharedMaterial=elastic;
            orb=go.AddComponent<Rigidbody>();orb.mass=95;orb.useGravity=false;orb.interpolation=RigidbodyInterpolation.Interpolate;
            orb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;orb.solverIterations=12;orb.maxAngularVelocity=36;
            var touch=go.AddComponent<FluxBody>();touch.game=this;
            var trailGo=new GameObject("Orb trail",typeof(TrailRenderer));trailGo.transform.SetParent(go.transform,false);
            trail=trailGo.GetComponent<TrailRenderer>();trail.material=finish;trail.startColor=new Color(.3f,.95f,1,.9f);trail.endColor=Color.clear;
            trail.startWidth=2.2f;trail.endWidth=.2f;trail.time=.36f;trail.emitting=false;
            shock=new GameObject("Goal burst").transform;shock.SetParent(transform,false);
        }
        void LateUpdate(){if(orb&&trail)trail.emitting=GoalTime<=0&&Kickoff<=0&&Velocity.magnitude>17;}
        public void ResetPractice(){if(g.practice){GoalTime=Kickoff=0;Serve();}}
        internal void PlaceTest(Vector3 at,Vector3 velocity){orb.position=at;orb.transform.position=at;orb.linearVelocity=velocity;before=at;Physics.SyncTransforms();}
        void OnDestroy(){if(finish)Destroy(finish);if(shell)Destroy(shell);if(elastic)Destroy(elastic);foreach(var m in materials)if(m)Destroy(m);if(teamMaterials!=null)foreach(var m in teamMaterials)if(m)Destroy(m);}
    }
    public sealed class FluxBody:MonoBehaviour {
        internal Flux game;
        void OnCollisionEnter(Collision c){
            if(!game||c.contactCount==0||!c.rigidbody||!c.rigidbody.TryGetComponent<Skiff>(out var b))return;
            var p=c.GetContact(0);float closing=Abs(Vector3.Dot(c.relativeVelocity,p.normal));
            game.Hit(b,p.point,p.normal,closing);
        }
    }
}
