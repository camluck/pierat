using UnityEngine;
using static UnityEngine.Mathf;
using static Regatta.Course;

namespace Regatta
{
    public sealed class Skiff:MonoBehaviour
    {
        public static readonly string[] mounts={"Haymaker","Cheese gun","Urchins","Crab claws","Propeller","Plunger"};
        public static readonly float[] cooldown={.78f,.235f,2.2f,1.05f,2.75f,2.1f};
        public int id,cargo,score,weapon,rack,passed,hp,sunk,stolen,hits,lost,best;
        public string nick;
        public int nextGate=>(passed+1)%9;
        public Vector3 p=>rb.position;
        public Vector3 f=Vector3.forward;
        public float dead,fuel,speed,guard,charge,shock,flash,contact,impact,reel,active;
        public float[] ready=new float[6];
        public bool wet,boost,slide,canDodge,lockCam,snap;
        public bool dodging=>flip>0;
        public float surge=>Max(0,spin);
        public float airTime=>rail==0&&!wet?freeFall:0;
        public int rail;
        public int currents {get;private set;}
        public float currentTime {get;private set;}
        int insideJet;
        readonly float[] readyJet=new float[12];
        // One impulse on entry, then a short powered run. Velocity determines
        // the launch direction, even when the player drifts across the pool.
        void Surf(Vector3 v,float dt){
            currentTime=Max(0,currentTime-dt);
            if(cmd.gas<-.2f||rail!=0)currentTime=0;
            if(insideJet>=0){
                var old=g.jets[insideJet];
                if((p-V(old.x,old.y)).sqrMagnitude<(old.z+1)*(old.z+1)&&p.y<1f)return;
                insideJet=-1;
            }
            if(!wet||rail!=0||p.y>.63f||cmd.gas<-.2f)return;
            for(int j=0;j<g.jets.Length;j++){
                var q=g.jets[j];float dx=p.x-q.x,dz=p.z-q.y;
                if(dx*dx+dz*dz>q.z*q.z)continue;
                insideJet=j;
                if(readyJet[j]>g.time)return;
                readyJet[j]=g.time+1.65f;
                g.jets[j].w=1;
                float pace=Flat(v).magnitude;
                var path=pace>2?Flat(v)/pace:f;
                float target=Min(t.limit+7,Max(t.cruise+8,pace+15));
                Impulse(path*Max(0,target-pace));
                if(boost)g.fx.Pop("boost",p,id);
                currentTime=.85f;currents++;
                return;
            }
        }
        public Vector3 hook;
        public Skiff hooked;
        [System.NonSerialized] public Helm cmd;
        // Update can see both edges between physics ticks. Only buffer a
        // fresh press, never the last frame of held automatic fire.
        const float PressWindow=.12f;
        float shotUntil=-1,toolUntil=-1,pieUntil=-1;
        Vector2? pressedShot,pressedPie;
        internal RaceDirector.Aim sight;
        float lookAcross;
        public void ClearInput(){
            cmd=default;
            shotUntil=toolUntil=pieUntil=-1;
            pressedShot=pressedPie=null;
            sight=default;lookAcross=0;
        }
        public void ApplyInput(Helm input){
            if(dead>0)return;
            if(input.change==0)input.change=cmd.change;
            input.pass|=cmd.pass;
            if(input.shootDown){
                shotUntil=g.time+PressWindow;
                pressedShot=input.pointing?input.cursor:(Vector2?)null;
            }
            if(input.fireDown)toolUntil=g.time+PressWindow;
            if(input.pie){
                pieUntil=g.time+PressWindow;
                pressedPie=input.pointing?input.cursor:(Vector2?)null;
            }
            cmd=input;
        }
        void UseWeapons(){
            if((cmd.fire||toolUntil>=g.time)&&ready[weapon]<=g.time){
                g.Fire(this);
                toolUntil=-1;
                if(weapon==1)shotUntil=-1;
            }
            if(!g.broadside||bot!=null)return;
            if((cmd.shoot||shotUntil>=g.time)&&ready[1]<=g.time){
                // A released tap keeps its original aim through the short
                // cooldown buffer. An automatic burst follows the live sight.
                if(cmd.shoot)g.Shoot(this);
                else g.Shoot(this,pressedShot);
                shotUntil=-1;
            }
            if(pieUntil>=g.time&&g.volleys[id].reload<=g.time){
                pieUntil=-1;
                g.Fling(this,pressedPie);
            }
        }
        internal int LocalSeats=>g.humans;
        internal Vector3 wireVelocity;
        public Vector3 velocity=>g.replica?wireVelocity:rb.linearVelocity;
        internal RaceDirector.Aim remoteAim;
        internal float RemoteKick=>kick;
        internal void RemotePose(int tool,float recoil,int boosts,float surf,float grind,float started){
            currents=boosts;currentTime=surf;grindMetres=grind;grindStart=started;
            incoming=wireVelocity;
            if(dead>0){
                if(rig.activeSelf){
                    ClearInput();rig.SetActive(false);tools[weapon].SetActive(false);
                    foreach(var x in tray)x.SetActive(false);
                    visible=0;cord.enabled=false;
                }
                return;
            }
            if(!rig.activeSelf){rig.SetActive(true);elastic.Reset();snap=true;}
            Equip(tool);kick=recoil;
        }
        public Rigidbody rb;
        public GameObject rig;
        [System.NonSerialized] public Bot bot;
        public string notice;
        public float until;
        public Color color;
        public int bleed;
        GameObject[] tools=new GameObject[6],tray=new GameObject[6];
        public float grindMetres {get;private set;}
        public float grindStart {get;private set;}
        int visible=-1;
        RaceDirector g;
        Handling t;
        ElasticSkiff elastic;
        public void Smack(int kind,Vector3 kick)=>elastic?.Hit(kind,kick,g.time);
        float kick,grace,freeFall,buffer,lastWet,jetDelay,flip,control,railLock,railDir,spin,shakeGuard,roundTrip;
        Vector3 axle,shoreNormal;
        // Sampled before contact resolution. The reported transform has already bounced by the callback.
        public Vector3 incoming {get;private set;}
        float peel,peelSide,shoreTime,skid,glide,release,waterGrace;
        bool launched;
        public float jolt {get;private set;}
        public Vector3 bump {get;private set;}
        public void Knock(Vector3 axis,float power){
            power=Clamp01(power);if(power>.44f)currentTime=0;
            control=Max(control,t.impactRecovery*power);
            jolt=Max(jolt,power);bump=axis;
            impact=Max(impact,power);
            if(power>.6f&&rail!=0){rail=0;railLock=.38f;}
        }
        LineRenderer cord;
        static readonly Vector3[] pads={V(-.81f,1.33f),V(.81f,1.33f),V(-.81f,-1.33f),V(.81f,-1.33f)};

        public void Init(RaceDirector game,int index){
            g=game;t=g.tune;id=index;
            var outfit=g.Outfit(id);
            nick=(g.humans==2&&id<2?"P"+(id+1):RaceDirector.crew[id]);color=RaceDirector.livery[outfit.paint];
            name=nick+" • hydroplane";gameObject.layer=hull;
            var shell=gameObject.AddComponent<CapsuleCollider>();
            shell.direction=2;shell.height=4.15f;shell.radius=1.13f;shell.center=new Vector3(0,.84f,.04f);shell.sharedMaterial=g.course.rubber;
            rb=gameObject.AddComponent<Rigidbody>();rb.mass=t.mass;rb.useGravity=false;rb.maxAngularVelocity=22;
            rb.maxDepenetrationVelocity=7;rb.solverIterations=12;rb.solverVelocityIterations=5;
            rb.interpolation=RigidbodyInterpolation.Interpolate;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            rb.centerOfMass=new Vector3(0,.425f,-.05f);rb.inertiaTensor=new Vector3(312,305,240)*(t.mass/210);
            rb.inertiaTensorRotation=Quaternion.identity;
            if(g.online&&id<g.PilotCount)rig=Shipwright.Outfit(transform,g.look.Solid,outfit.rat,outfit.paint,outfit.kit);
            else{
                rig=RegattaArt.Make("boat"+id,transform,g.look.Solid);
                Shipwright.Dress(rig,g.look.Solid,id);
            }
            for(int i=0;i<6;i++){
                tools[i]=RegattaArt.Make("weapon"+i,transform,g.look.Solid);tools[i].SetActive(false);
                tray[i]=RegattaArt.Make("cargo"+(i+1),transform,g.look.Solid);tray[i].SetActive(false);
            }
            if(g.broadside)elastic=new ElasticSkiff(this,tools,tray,g.look.Solid);
            cord=new GameObject("Reel").AddComponent<LineRenderer>();cord.transform.SetParent(transform,false);
            cord.sharedMaterial=g.look.Foam;cord.positionCount=3;cord.widthMultiplier=.1f;cord.startColor=cord.endColor=new Color(1,.63f,.03f,1);cord.enabled=false;
            if(id>=g.PilotCount)bot=new Bot();
            rack=g.practice?63:1;Equip(0);
            g.fx.Attach(id,transform);
            Spawn(false);
        }
        public void Spawn(bool revive=true){
            if(g.broadside)ClearInput();
            if(g.teamRun)g.ClearRelay(id);
            Vector3 start=starts[id],dir=Dir((new float[]{0,-2,2,26,-26,180,180,180})[id]);
            if(g.broadside){
                int lane=g.teamRun?g.TeamLane(id):id;
                dir=lane%2==0?Vector3.forward:Vector3.back;
                start=revive?g.Reentry(this,out dir):RaceDirector.LaunchPoint(lane);
                if(revive && bot!=null)bot=new Bot();
                elastic.Reset();
            }else if(g.race){
                start=gates[passed%9];dir=(gates[nextGate]-start).normalized;
                if(!revive)start+=Vector3.Cross(Vector3.up,dir)*(id%3==0?0:id%3==1?-4.6f:4.6f)-dir*(id/3*5.2f);
            }
            rb.isKinematic=false;rb.detectCollisions=true;
            transform.SetPositionAndRotation(start+Vector3.up*.07f,Quaternion.LookRotation(dir));
            rb.position=start+Vector3.up*.07f;rb.rotation=Quaternion.LookRotation(dir);f=dir;rb.linearVelocity=rb.angularVelocity=Vector3.zero;
            grindMetres=0;grindStart=-10;
            insideJet=-1;currentTime=0;currents=0;System.Array.Clear(readyJet,0,readyJet.Length);
            guard=revive?1.5f:g.race?1.3f:0;hp=100;fuel=100;bleed=cargo=rail=0;dead=active=reel=spin=contact=shock=flash=charge=0;
            if(g.broadside&&!g.pieRun&&!g.freeRide)cargo=revive?1:2;
            jetDelay=freeFall=flip=grace=buffer=railLock=control=roundTrip=impact=kick=0;canDodge=wet=snap=true;
            slide=boost=launched=false;hooked=null;
            peel=peelSide=shoreTime=skid=glide=release=jolt=waterGrace=shakeGuard=0;
            bump=shoreNormal=incoming=Vector3.zero;lastWet=g.time;cord.enabled=false;rig.SetActive(true);Equip(weapon);
            for(int i=0;i<6;i++){ready[i]=0;tray[i].SetActive(false);}visible=0;
        }
        public void Down(){
            if(g.broadside)ClearInput();
            dead=g.broadside?1.15f:t.sinkDelay;rb.linearVelocity=rb.angularVelocity=Vector3.zero;rb.detectCollisions=false;rb.isKinematic=true;
            rig.SetActive(false);tools[weapon].SetActive(false);foreach(var x in tray)x.SetActive(false);cord.enabled=false;
            currentTime=0;jetDelay=active=0;reel=0;boost=slide=false;
        }
        public void Say(string s,float seconds=1.15f){notice=s;until=g.time+seconds;}
        public void Equip(int n){
            if((rack&(1<<n))==0||dead>0)return;
            if(n!=weapon){tools[weapon].SetActive(false);reel=active=kick=0;}
            weapon=n;tools[n].SetActive(!g.freeRide);
        }
        public void Cycle(int d){
            for(int i=1;i<=6;i++){int n=(weapon+i*d+6)%6;if((rack&(1<<n))!=0){Equip(n);break;}}
            if(rack==1)Say("Find a purple crate");
        }
        public void Paint(){
            bool alive=dead<=0;
            g.fx.Drive(id,speed,boost||surge>0,slide,!wet,alive,rail!=0);
            elastic?.Burst(g.time);
            if(!alive)return;
            if(cargo!=visible){if(visible>0)tray[visible-1].SetActive(false);if(cargo>0)tray[cargo-1].SetActive(true);visible=cargo;}
            float yaw=cmd.pointing?Vector3.SignedAngle(f,Flat(sight.dir),Vector3.up):0;
            lookAcross=Lerp(lookAcross,Clamp(yaw,-58,58),1-Exp(-16*Time.deltaTime));
            RegattaArt.PoseBoat(rig,g.time,cmd.turn,speed,boost,lookAcross);
            float strike=Max(kick,active>0?1:0);
            if(elastic!=null){
                if(weapon==0)strike=SmoothStep(0,1,kick/.46f);
                if(weapon==2||weapon==4)strike=SmoothStep(0,1,active/.14f);
                if(weapon==3)strike=SmoothStep(0,1,active/.12f)*(.85f+.15f*Cos((.48f-active)*34));
            }
            RegattaArt.PoseWeapon(tools[weapon],g.time,strike,yaw);
            elastic?.Pose(g.time,strike);
            cord.enabled=reel>0;
            if(cord.enabled){
                var a=tools[weapon].transform.TransformPoint(new Vector3(-1.33f,1.14f,1.26f));
                cord.SetPosition(0,a);cord.SetPosition(1,(a+hook)*.5f+Vector3.down*.21f);cord.SetPosition(2,hook);
            }
        }
        public void Strike(){kick=1;}
        void Impulse(Vector3 a)=>rb.AddForce(a,ForceMode.VelocityChange);
        void Push(Vector3 a)=>rb.AddForce(a,ForceMode.Acceleration);
        public void Drive(float dt){
            if(dead>0){dead-=dt;if(dead<=0)Spawn();return;}
            if(bot!=null)cmd=bot.Think(this,g,dt);
            incoming=rb.linearVelocity;
            jolt=Max(0,jolt-dt*4.8f);
            peel-=dt;shoreTime-=dt;waterGrace-=dt;glide-=dt;release-=dt;
            Vector3 v=rb.linearVelocity,w=rb.angularVelocity,up=Vector3.up,n=rb.rotation*up,bow=rb.rotation*Vector3.forward;
            if(flip<=0&&Flat(bow).sqrMagnitude>.025f)f=Flat(bow).normalized;
            Vector3 side=Vector3.Cross(up,f);speed=Flat(v).magnitude;
            float fore=Vector3.Dot(f,v),slip=Vector3.Dot(side,v);
            contact-=dt;guard-=dt;railLock-=dt;spin-=dt;jetDelay-=dt;grace-=dt;control-=dt;roundTrip-=dt;
            flash=Max(0,flash-dt*2.3f);shock=Max(0,shock-dt*3.3f);kick=Max(0,kick-dt*3.6f);impact=Max(0,impact-dt*6);
            active-=dt;reel-=dt;
            if(cmd.jump)buffer=.115f;else buffer-=dt;cmd.jump=false;
            if(g.teamRun&&cmd.pass){cmd.pass=false;g.PassPie(this);}
            if(!g.freeRide){
                if(cmd.change!=0){Cycle(cmd.change);cmd.change=0;}
                UseWeapons();
            }
            if(reel>0){
                if(hooked!=null){hook=hooked.p+up;if(hooked.dead>0)reel=0;}
                var tug=hook-p;
                if(tug.magnitude<3.1f)reel=0;
                else if(reel>0){
                    Vector3 tension=tug.normalized*Clamp(tug.magnitude*4.3f-Vector3.Dot(v,tug.normalized),0,67);
                    Push(tension);if(hooked!=null)hooked.rb.AddForce(-tension*.57f,ForceMode.Acceleration);
                }
            }
            // Each spring sees velocity at its own point on the rotating rigidbody.
            Push(-up*t.gravity);
            bool before=wet;int touches=0;
            if(grace<=0&&rail==0){
                foreach(var loc in pads){
                    Vector3 pt=p+rb.rotation*loc;
                    float water=.038f*Sin(pt.x*.68f+g.time*3.4f)+.025f*Sin(pt.z*.86f-g.time*4);
                    float height=water-pt.y;
                    if(height<-.16f)continue;
                    touches++;
                    float a=Clamp(t.gravity+height*t.spring-rb.GetPointVelocity(pt).y*t.damping,0,188);
                    rb.AddForceAtPosition(up*(a*.25f),pt,ForceMode.Acceleration);
                }
            }
            // A single tip touching while mid-flip is not a second jump reset.
            bool supported=(touches>=2&&p.y<.36f||contact>0)&&n.y>.52f&&grace<=0&&flip<=0;
            if(supported)waterGrace=.033f;
            wet=supported||before&&waterGrace>0&&grace<=0&&rail==0&&flip<=0;
            if(!before&&wet)launched=false;
            if(wet){
                if(!before&&freeFall>.17f){
                    // Water entry dissipates the slam once. Preserve plane speed
                    // and avoid a second takeoff from the compressed springs.
                    if(v.y< -7&&touches>=2&&contact<=0)
                        Impulse(up*Min(26,(-6.5f-v.y)*.96f));
                    glide=Min(.22f,.04f+freeFall*.15f);
                    impact=Clamp01(freeFall*.69f+Abs(v.y)*.018f);g.fx.Pop("land",p,id);
                    if(n.y>.91f&&speed>14&&Abs(slip)<6){
                        fuel=Min(100,fuel+10);
                        if(g.broadside&&fore>14&&freeFall>.46f&&control<=0&&contact<=0&&cmd.gas>0){
                            float kick=Min(4.2f,Max(0,t.limit+3-fore));
                            Impulse(f*kick);spin=Max(spin,.08f);
                            Say("Clean landing",.59f);
                        }else if(freeFall>.65f)Say(g.freeRide?"Clean landing":"Clean landing   +10 boost",.74f);
                    }
                }
                lastWet=g.time;freeFall=0;canDodge=true;
            }else freeFall+=dt;
            // Assist a directional rail entry. The spring never writes the transform.
            if(rail==0&&railLock<=0&&speed>8&&flip<=0&&RailLines.Catch(p,v,out int track,out float heading)){
                currentTime=0;rail=track;railDir=heading;g.fx.Pop("rail",p,id);
                grindMetres=0;grindStart=g.time;until=0;
            }
            if(rail!=0){
                if(g.broadside)freeFall=0;
                float u=RailLines.Parameter(p,rail);
                Vector3 tangent=Tangent(u,rail)*railDir;
                Vector3 offset=Vector3.ProjectOnPlane(Rail(u,rail)+up*.85f-p,tangent);
                grindMetres+=Max(0,Vector3.Dot(v,tangent))*dt;
                // At the mouth, lateral drift can project a few centimetres
                // past the end. Release only if travelling out of that end.
                if(buffer>0||offset.magnitude>3.85f||(railDir>0?u>1:u<0)){
                    bool pop=buffer>0;
                    var line=Flat(tangent).normalized;
                    // Preserve tangent speed. A steered pop adds a lateral impulse
                    // while the nose rotates under the usual airborne controls.
                    Vector3 carve=Vector3.Cross(up,line)*Clamp(cmd.turn,-1,1);
                    Impulse(up*((pop?12f:7f)-Clamp(v.y,-6,4)*.68f)+line*3+(pop?carve*11:Vector3.zero));
                    if(pop)rb.AddTorque(up*cmd.turn*1.4f,ForceMode.VelocityChange);
                    rail=0;railLock=.53f;buffer=0;grace=.14f;canDodge=true;launched=true;
                    g.fx.Pop("jump",p,id);Say("Grind   "+RoundToInt(grindMetres)+" m",.82f);
                }else{
                    Push(up*t.gravity+offset*155-Vector3.ProjectOnPlane(v,tangent)*22+tangent*(39-Vector3.Dot(v,tangent))*6);
                    Vector3 axis=Vector3.Cross(bow,tangent)*65+Vector3.Cross(n,up)*50-w*9;
                    rb.AddTorque(axis,ForceMode.Acceleration);fuel=Min(100,fuel+60*dt);wet=slide=boost=false;return;
                }
            }
            float steer=cmd.turn*(bot==null?g.Steering(id):1);
            bool prev=boost;
            Surf(v,dt);
            bool riding=currentTime>0;
            boost=riding||cmd.boost&&fuel>.15f&&jetDelay<=0;
            if(boost){
                if(!prev)g.fx.Pop("boost",p,id);
                if(!g.practice&&!g.freeRide&&!riding)fuel=Max(0,fuel-dt*26);
                if(fuel<.16f)jetDelay=.66f;
            }else fuel=Min(100,fuel+dt*18);
            bool drifting=wet&&cmd.slide&&speed>5;
            if(slide&&!drifting)release=g.broadside?.14f:t.slideRecovery;
            if(slide&&!drifting&&!cmd.slide&&charge>.42f&&cmd.gas>0&&shoreTime<=0){
                if(g.broadside){
                    // Preserve speed while hooking the stern back in line.
                    // Cap the exit impulse so a near-spin can't become a teleport.
                    float pace=Min(t.limit+3,speed+t.driftKick*Lerp(.72f,1,charge));
                    var exit=(f*.83f+Flat(v).normalized*.17f).normalized;
                    Impulse(Vector3.ClampMagnitude(exit*pace-Flat(v),18f));
                    spin=.17f;skid=0;release=0;
                }else{Impulse(f*Min(Max(0,t.limit-fore),Min(6,charge*10)));spin=.14f;}
                g.fx.Pop("boost",p,id);Say("Slingshot!",.65f);
            }
            slide=drifting;
            if(!g.broadside)charge=slide&&Abs(steer)>.2f?Min(1,charge+dt):0;
            else if(!slide)charge=0;
            else if(Abs(steer)>.25f&&speed>10&&control<=0)
                charge=Min(1,charge+dt*Lerp(.5f,1.15f,Abs(slip)/9));
            else charge=Max(0,charge-dt*.63f);
            if(buffer>0&&grace<=0&&flip<=0){
                // A rim kick uses the same jump. There is no midair wall reset.
                if(g.broadside&&!launched&&wet&&shoreTime>0&&shoreNormal.sqrMagnitude>.5f){
                    var tangent=Vector3.Cross(up,shoreNormal);
                    float across=Vector3.Dot(v,tangent);
                    float sign=Abs(steer)>.1f?-Sign(steer):Abs(across)>.5f?Sign(across):-peelSide;
                    Impulse(shoreNormal*Max(0,t.wallKick-Vector3.Dot(v,shoreNormal))+tangent*(sign*5));
                    peel=control=0;Say("Wall kick",.62f);
                }
                if(!launched&&(wet||g.time-lastWet<.078f&&roundTrip<=0)){
                    Impulse(up*(t.jump-Clamp(v.y,-3,5)*.7f));grace=.105f;roundTrip=.26f;launched=true;canDodge=true;wet=false;buffer=0;
                    g.fx.Pop("jump",p,id);
                }else if(canDodge){
                    float x=cmd.turn,z=cmd.gas;
                    if(Abs(x)+Abs(z)<.23f)z=1;
                    Vector3 dir=(side*x+f*z).normalized;
                    axle=Vector3.Cross(up,dir);flip=t.flipTime;canDodge=false;grace=.105f;buffer=0;
                    Impulse(dir*t.dodge+up*(2.4f-Clamp(v.y,-6,2)));g.fx.Pop("dodge",p,id);
                }
            }
            float rudder=steer*t.yaw*Lerp(1,.51f,Clamp01(speed/t.limit))*(slide?1.58f:1);
            if(g.broadside&&wet){
                float rate=Lerp(3.84f,t.jetTurn,SmoothStep(0,1,Clamp01(speed/38)));
                rudder=steer*(slide?Lerp(t.driftYaw,3.1f,InverseLerp(24,42,speed)):rate);
            }
            // Grip is a force with a finite recovery time. A slide, landing or
            // impact should trace an arc before the keel bites again.
            float lockout=SmoothStep(0,1,Clamp01(control/t.impactRecovery));
            float recovery=1-SmoothStep(0,1,Clamp01(release/t.slideRecovery));
            skid=MoveTowards(skid,slide?1:0,dt*(slide?19:5));
            Vector3 driveForce=Vector3.zero;
            if(wet&&g.broadside){
                driveForce=Hydroplane(v,fore,slip,lockout,dt);
            }else if(wet){
                float gas=boost?1:cmd.gas;
                float drive=gas*fore<0?gas*t.brake:gas*t.acceleration*Clamp01(((gas>=0?t.cruise:10)-Abs(fore))/5);
                float drag=Abs(gas)<.06f?1.13f:.21f;
                float grip=Lerp(t.slideGrip,t.grip,Min(1-skid,recovery));
                grip*=Lerp(1,.16f,lockout)*Lerp(1,.33f,Clamp01(glide/.22f));
                float sideDrag=Clamp(-slip*grip,-78,78);
                driveForce=f*(drive-drag*fore)+side*sideDrag;
            }
            if(boost||spin>0)driveForce+=(wet?f:bow)*t.jet;
            if(g.broadside&&!wet&&flip<=0){
                // Turn the flight path a little with the bow while coasting.
                // The flip and a held roll still have independent angular control.
                if(!cmd.slide&&fore>0)driveForce+=side*Clamp(-slip*1.15f,-11,11);
                if(cmd.gas>0&&!boost)driveForce+=f*(cmd.gas*3.2f);
            }
            if(peel>0&&(cmd.gas<-.1f||Vector3.Dot(f,shoreNormal)>=-.035f))peel=0;
            if((shoreTime>0||peel>0)&&wet){
                // Cut thrust into solid surfaces. A deliberate steer away always
                // wins. The tangential component stays available for wall rides.
                float into=Vector3.Dot(driveForce,shoreNormal);
                if(into<0)driveForce-=shoreNormal*into;
                float facing=-Vector3.Dot(f,shoreNormal);
                if(facing>.06f&&cmd.gas>=0){
                    Vector3 along=Vector3.ProjectOnPlane(Flat(v),shoreNormal);
                    float yawError=Atan2(Vector3.Dot(side,along),Max(.25f,Vector3.Dot(f,along)));
                    float assist=Clamp(yawError*4.8f,-3,3)*Clamp01(along.magnitude/4)*t.wallAssist;
                    // Near a square hit the tangent can vanish. Pick the side once
                    // from the approach, then let the driver override immediately.
                    if(peel>0&&(boost||cmd.gas>.1f)){
                        if(Abs(steer)>.12f)peelSide=Sign(steer);
                        assist=peelSide*4.15f*t.wallAssist*SmoothStep(0,1,facing*2.7f);
                    }
                    if(Abs(steer)<.12f)rudder+=assist;
                    else if(assist*steer>0)rudder+=assist*.32f;
                }
            }
            Push(driveForce);
            float cap=t.limit+(riding?7:boost||g.broadside&&spin>0?2:0);
            if(speed>cap)Push(-Flat(v).normalized*((speed-cap)*8.5f+(boost?t.jet:0)));
            if(v.y>19)Push(-up*(v.y-19)*8);
            if(flip>0){
                // A finite angular servo drives the flip. PhysX still resolves impacts mid-rotation.
                float progress=1-flip/t.flipTime;
                float rate=2*PI/t.flipTime*(1-.52f*Cos(2*PI*progress));
                rb.AddTorque((axle*Min(21.8f,rate)-w)*54,ForceMode.Acceleration);flip-=dt;
            }else if(wet||p.y<.71f&&v.y<0||n.y<-.2f&&freeFall>.85f){
                var correction=Vector3.Cross(n,up);
                if(n.y<-.86f)correction+=f*1.2f;
                // Let an off-centre hit turn the bow before the yaw servo takes control.
                float authority=Lerp(1,.38f,lockout);
                Vector3 torque=correction*t.recovery-Flat(w)*9.7f+up*(Clamp((rudder-w.y)*t.yawResponse*(g.broadside?1.53f:1)*authority,-82,82));
                torque+=f*(-steer*Min(speed,20)*(slide?1.82f:.94f));
                rb.AddTorque(torque,ForceMode.Acceleration);
            }else{
                var aim=side*(cmd.pitch*t.airRate)+up*((cmd.slide?0:steer)*(g.broadside?2.72f:2.26f))+f*(cmd.roll*(g.broadside?6.35f:4));
                rb.AddTorque((aim-w)*8.7f+Vector3.Cross(n,up)*(Abs(cmd.roll)>.1f?2:11),ForceMode.Acceleration);
            }
            if(p.y< -4||Flat(p).magnitude>radius+7)Spawn(!g.freeRide);
        }
        // Rotate horizontal momentum with the keel instead of killing the
        // entire lateral velocity. Rotating a vector preserves its length.
        // Only spray drag dissipates speed. A recent hit relaxes grip.
        Vector3 Hydroplane(Vector3 v,float fore,float slip,float lockout,float dt){
            var planar=Flat(v);
            float gas=boost?1:cmd.gas;
            bool brake=gas*fore<0;
            float maxSpeed=gas>=0?t.planeSpeed:11;
            float drive=gas*(brake?t.brake*1.36f:t.launchForce*Clamp01((maxSpeed-Abs(fore))*.2f));
            float grip=Lerp(t.keelRate,t.driftRate,skid)*Lerp(1,.12f,lockout)*Lerp(1,.45f,Clamp01(glide/.22f));
            if(release>0)grip*=Lerp(1,.56f,release/.14f);
            // Never turn a backwards rebound into free forward velocity.
            float angle=Atan2(-slip,Max(.1f,Abs(fore)))*(fore>=0?1:-1);
            float delta=Clamp(angle*(1-Exp(-grip*dt)),-4.1f*dt,4.1f*dt);
            var rotated=Yaw(delta*Rad2Deg)*planar;
            float loss=Abs(gas)<.06f?1.12f:.145f;
            loss+=Clamp01(Abs(slip)/Max(speed,1))*Lerp(.54f,.31f,skid);
            if(shoreTime>0||peel>0||fore<0&&gas>=0){
                // Leave the solver's outgoing normal intact after a rebound.
                return f*(drive-fore*loss)-Vector3.Cross(Vector3.up,f)*Clamp(slip*grip,-80,80);
            }
            // A drift cannot repeatedly accelerate off a sideways component.
            if(!brake&&speed>=maxSpeed)drive=0;
            return f*drive+(rotated-planar)/dt-planar*loss;
        }
        // Classify contacts using the local surface. Upward ramp faces
        // support the hull. Reef sides and the back of the deck deflect it.
        void OnCollisionStay(Collision c){
            if(!g||dead>0)return;
            if(g.broadside&&c.contactCount>0&&c.rigidbody&&c.rigidbody.TryGetComponent<Skiff>(out var peer)&&id<peer.id)
                g.Pressure(this,peer,-c.GetContact(0).normal);
            if(c.gameObject.layer!=terrain)return;
            for(int i=0;i<c.contactCount;i++)Surface(c.GetContact(i));
        }
        void Surface(ContactPoint pt){
            if(pt.normal.y>.64f){contact=.038f;return;}
            if(Abs(pt.normal.y)>.7f)return;
            shoreNormal=Flat(pt.normal).normalized;
            shoreTime=Max(shoreTime,.095f);
        }
        void OnCollisionEnter(Collision c){
            if(!g||dead>0||c.contactCount==0)return;
            bool land=c.gameObject.layer==terrain;
            var pt=c.GetContact(0);
            float closing=0;
            for(int i=0;i<c.contactCount;i++){
                var q=c.GetContact(i);
                if(land){Surface(q);if(q.normal.y>.64f)continue;}
                float vn=Abs(Vector3.Dot(c.relativeVelocity,q.normal));
                if(vn>closing){closing=vn;pt=q;}
            }
            if(closing<2.4f)return;
            if(!land){
                if(c.rigidbody&&c.rigidbody.TryGetComponent<Skiff>(out var other)&&id<other.id)
                    g.Ram(this,other,closing,pt.point,-pt.normal,c.impulse.magnitude);
                return;
            }
            // Protect the outward component of the solver rebound from a held jet.
            if(Abs(pt.normal.y)<.55f){
                var outward=Flat(pt.normal).normalized;
                float square=-Vector3.Dot(f,outward);
                shoreTime=Max(shoreTime,Lerp(.10f,.34f,InverseLerp(7,28,closing)));
                bool outer=c.gameObject.name=="Breakwater";
                if(outer||g.broadside){
                    if(outer&&g.glass&&closing>4)g.glass.Hit(pt.point);
                    if(square>(g.broadside?.75f:.86f)&&closing>(g.broadside?3:5)&&peel<=0){
                        var side=Vector3.Cross(Vector3.up,f);
                        float drift=Vector3.Dot(Vector3.ProjectOnPlane(incoming,outward),side);
                        peelSide=Abs(cmd.turn)>.12f?Sign(cmd.turn):Abs(drift)>.6f?Sign(drift):1;
                        peel=g.broadside?.69f:.87f;
                    }
                }
            }
            // Physical rebound is produced once by the contact material.
            Knock(pt.normal,Clamp01(closing/26));
            glide=Max(glide,.19f);
            if(shakeGuard<=g.time){
                shakeGuard=g.time+.24f;
                if(closing>5)g.fx.Pop("hit",pt.point,id);
                else if(speed>6)g.fx.Pop("land",pt.point,id);
            }
        }
    }
}
