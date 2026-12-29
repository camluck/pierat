#if UNITY_STANDALONE || UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using UnityEngine;
using static Regatta.Course;

namespace Regatta
{
    // Run the native player with -batchmode -broadside-test [-broadside-capture] [-trial-output <directory>].
    // The test places boats to reproduce encounters. Attacks, contacts, points,
    // knockback, respawns and countdowns all use the shipping simulation.
    public sealed partial class BroadsideTrial : MonoBehaviour
    {
        RaceDirector g;
        string report,output;
        bool capture;
        int checks, failures, exceptions;
        const int W=1440,H=810;
        static bool Flag(string name)=>Array.IndexOf(Environment.GetCommandLineArgs(),name)>=0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot(){
            if(!Flag("-broadside-test"))return;
            var game=FindAnyObjectByType<RaceDirector>();
            if(!game){Debug.LogError("No RaceDirector");Application.Quit(2);return;}
            AudioListener.volume=0;AudioListener.pause=true;game.muted=true;game.sound.Apply();
            var trial=game.gameObject.AddComponent<BroadsideTrial>();
            trial.g=game;
            trial.StartCoroutine(trial.Run());
        }
        void Record(string line){File.AppendAllText(report,line+"\n");Debug.Log(line);}
        void Check(string title,bool ok){checks++;if(!ok)failures++;Record((ok?"PASS ":"FAIL ")+title);}
        void OnLog(string message,string stack,LogType type){
            if(type!=LogType.Exception)return;
            exceptions++;File.AppendAllText(report,message+"\n"+stack+"\n");
            Application.Quit(2);
        }
        void StartRound(int mode,int size=2,int humans=1,int stage=0){
            g.mode=mode;g.size=size;g.crewSize=humans;g.stage=stage;
            g.testInput=default;g.StartGame();g.countdown=0;g.SetPage(Page.Run);
        }
        static void Place(Skiff b,Vector3 pos,Vector3 heading){
            b.bot=null;b.cmd=default;b.f=heading;b.guard=0;b.snap=true;
            b.rb.position=pos;b.rb.rotation=Quaternion.LookRotation(heading);
            b.transform.SetPositionAndRotation(pos,b.rb.rotation);
            b.rb.linearVelocity=b.rb.angularVelocity=Vector3.zero;
            Physics.SyncTransforms();
        }

        // Batch players have no end-of-frame backbuffer. Render each chase
        // camera into its actual viewport size, then draw the native HUD once.
        IEnumerator Frame(string name){
            if(!capture)yield break;
            yield return null;
            var canvas=FindAnyObjectByType<Canvas>();
            // Help and Audio can also be opened over a paused race. Select
            // the active backdrop by camera, independently of the page.
            var foyer=GameObject.Find("Front desk");
            var pixels=new Texture2D(W,H,TextureFormat.RGB24,false);
            var active=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(W,H,24,RenderTextureFormat.ARGB32);
            int count=foyer?1:g.humans;
            for(int i=0;i<count;i++){
                Camera eye=foyer?foyer.GetComponent<Camera>():g.views[i].cam;
                var part=count==1?rt:RenderTexture.GetTemporary(W,H/2,24,RenderTextureFormat.ARGB32);
                var rect=eye.rect;var target=eye.targetTexture;float aspect=eye.aspect;
                eye.targetTexture=part;eye.rect=new Rect(0,0,1,1);eye.aspect=(float)W/part.height;
                eye.Render();
                eye.targetTexture=target;eye.rect=rect;eye.aspect=aspect;
                if(count>1){
                    RenderTexture.active=part;pixels.ReadPixels(new Rect(0,0,W,H/2),0,(1-i)*H/2);
                    RenderTexture.active=active;RenderTexture.ReleaseTemporary(part);
                }
            }
            if(count>1){pixels.Apply();Graphics.Blit(pixels,rt);}
            var lens=new GameObject("Capture HUD").AddComponent<Camera>();
            lens.enabled=false;lens.targetTexture=rt;lens.aspect=(float)W/H;
            lens.clearFlags=CameraClearFlags.Depth;lens.cullingMask=1<<5;
            var layers=canvas.GetComponentsInChildren<Transform>(true);
            foreach(var child in layers)child.gameObject.layer=5;
            var old=canvas.worldCamera;var mode=canvas.renderMode;float distance=canvas.planeDistance;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=lens;canvas.planeDistance=1;
            Canvas.ForceUpdateCanvases();g.GetComponent<Deck>().Paint();Canvas.ForceUpdateCanvases();
            lens.Render();
            RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,W,H),0,0);pixels.Apply();
            string path=Path.Combine(output,"Broadside-"+name+".png");
            File.WriteAllBytes(path,pixels.EncodeToPNG());Record("CAPTURE "+path);
            canvas.renderMode=mode;canvas.worldCamera=old;canvas.planeDistance=distance;
            RenderTexture.active=active;lens.targetTexture=null;Destroy(lens.gameObject);
            RenderTexture.ReleaseTemporary(rt);Destroy(pixels);
        }

        IEnumerator MenuFrames(){
            var before=(g.stage,g.rule,g.size,g.crewSize);
            g.stage=0;g.rule=0;g.size=6;g.crewSize=1;
            foreach(var p in new[]{Page.Help,Page.Audio,Page.Setup}){
                g.SetPage(p);
                yield return Frame(p.ToString());
            }
            g.stage=2;g.rule=1;g.size=8;g.crewSize=2;
            yield return Frame("SetupNeon");
            (g.stage,g.rule,g.size,g.crewSize)=before;
            g.SetPage(Page.Home);
        }

        static string OutputDirectory(){
            var args=Environment.GetCommandLineArgs();
            int index=Array.IndexOf(args,"-trial-output");
            if(index>=0 && index+1<args.Length && !string.IsNullOrWhiteSpace(args[index+1]) &&
                !args[index+1].StartsWith("-",StringComparison.Ordinal))
                return Directory.CreateDirectory(args[index+1]).FullName;
            return Application.persistentDataPath;
        }
        // No repositioning, invulnerability or scripted hits in the opening test.
        // Pilot one holds the throttle. The regular bots choose their own routes.
        IEnumerator Opening(int count,int map,bool boost=false){
            StartRound(4,count,1,map);
            float gap=999,first=-1,player=-1;
            bool clear=true;
            foreach(var b in g.boats){
                foreach(var rival in g.boats)if(b!=rival)gap=Mathf.Min(gap,Dist(b.p,rival.p));
                if(Physics.SphereCast(b.p+Vector3.up,1.4f,b.f,out var collision,94,1<<terrain))clear=false;
            }
            Check($"clear {count}-boat grid with no in-range rivals",clear&&gap>=53&&Mathf.Abs(radius-208)<.01f);
            var pilot=g.boats[0];
            g.testInput=new Helm{gas=1,boost=boost};
            int early=0;bool view=count==6&&!boost;
            Time.timeScale=4;
            bool opened=false,route=false,pass=false;
            while(g.time<11){
                int hits=0;foreach(var b in g.boats)hits+=b.hits;
                if(hits>0&&first<0)first=g.time;
                if(pilot.hp<100&&player<0)player=g.time;
                if(g.time<=4.4f)early=hits;
                if(view&&!opened&&g.time>.88f){
                    opened=true;yield return Frame("Launch");
                    if(capture){
                        bool hints=g.hints;
                        g.hints=true;
                        yield return Frame("Hints");
                        g.hints=hints;
                    }
                }
                if(view&&!route&&g.time>2.65f){
                    route=true;
                    Check("straight lane loads ammo and keeps the selected weapon",pilot.cargo==3&&pilot.weapon==0);
                    yield return Frame("Approach");
                }
                if(view&&!pass&&g.time>5.48f){pass=true;yield return Frame("Crossing");}
                yield return null;
            }
            Time.timeScale=1;
            Record($"OPEN boats={count} map={map} boost={boost} gap={gap:F1} hits4.4={early} first={first:F2} pilotDamage={player:F2}");
            Check("room to choose a line before combat",early==0&&(first<0||first>4.4f)&&(player<0||player>4.4f));
            // Inspect full standings with the simulation frozen after all
            // opening assertions. The two-boat trial covers the actual horn.
            if(capture&&count==8){
                g.SetPage(Page.Pause);
                yield return Frame("Pause");
                g.SetPage(Page.Results);
                yield return Frame("FullResults");
                g.SetPage(Page.Run);
            }
        }


        Skiff Alone(Vector3 p,Vector3 f,int stage=0){
            StartRound(4,2,1,stage);
            var a=g.boats[0];
            Place(g.boats[1],V(-176,7),Vector3.forward);
            Place(a,Flat(p)+Vector3.up*.05f,Flat(f).normalized);
            a.rb.linearVelocity=a.f*20;
            g.testInput=new Helm{gas=1};
            Time.timeScale=3;
            return a;
        }
        IEnumerator Guns(){
            StartRound(4);
            var a=g.boats[0];var b=g.boats[1];
            var here=V(-12,-5,.05f);
            Place(a,here,Vector3.forward);Place(b,here+V(2,21),Vector3.back);
            // Model a down and up between physics ticks. A pause must flush
            // every pending attack, even when it ends before the next tick.
            int cargo=a.cargo;
            a.ApplyInput(new Helm{shootDown=true,fireDown=true,pie=true});
            g.SetPage(Page.Pause);g.SetPage(Page.Run);
            yield return new WaitForSeconds(.85f);
            Check("pause clears pending attacks",a.ready[0]==0&&a.ready[1]==0&&a.cargo==cargo);
            a.ApplyInput(new Helm{shootDown=true});a.ApplyInput(default);
            yield return new WaitForSeconds(.068f);
            Check("quick shot keeps Haymaker equipped and ready",a.weapon==0&&a.ready[0]==0&&a.ready[1]>g.time);
            yield return new WaitForSeconds(.13f);
            yield return Frame("Fire");
            yield return new WaitForSeconds(.35f);
            Check("single shot hits once at range",b.hp==86&&a.hits==1&&a.score==14);

            // A guarding target would conceal a duplicate impact. Count live
            // projectiles before even the first one can reach the other boat.
            Place(b,here+V(0,41),Vector3.back);
            a.Equip(1);g.testInput=new Helm{fire=true,shoot=true};
            yield return new WaitForSeconds(.54f);g.testInput=default;
            int rounds=0;
            foreach(var body in a.transform.parent.GetComponentsInChildren<Rigidbody>())
                if(body.name=="Sharp cheddar")rounds++;
            float ready=a.ready[1];
            Record($"GUN rounds={rounds} ready={ready:F3} t={g.time:F3}");
            Check("held primary and equipped gun share one cadence",a.weapon==1&&rounds==3);
            yield return new WaitForSeconds(.28f);
            Check("release stops the burst",a.ready[1]==ready);
            a.Equip(0);
            a.ApplyInput(new Helm{pie=true});a.ApplyInput(default);
            yield return new WaitForSeconds(.93f);
            Check("secondary press spends one pie",cargo>0&&a.cargo==cargo-1&&a.ready[0]==0);

            StartRound(4);
            a=g.boats[0];b=g.boats[1];
            Place(a,here,Vector3.forward);Place(b,here+V(-2,23),Vector3.right);
            b.rb.linearVelocity=Vector3.right*13;
            var lead=g.GunAim(a,out float range,out bool assisted);
            Check("sight leads across the bow",assisted&&lead.x>.08f&&range>22);
            a.ApplyInput(new Helm{shootDown=true});
            yield return new WaitForSeconds(.62f);
            Check("shot intercepts a moving skiff",b.hp==86);
            Place(a,V(69,-88,.05f),Vector3.forward);
            Place(b,V(69,-51,.05f),Vector3.back);
            g.GunAim(a,out _,out bool throughRock);
            int hp=b.hp;
            a.ApplyInput(new Helm{shootDown=true});
            yield return new WaitForSeconds(.92f);
            Check("palm island blocks assist and damage",!throughRock&&b.hp==hp);
            Place(a,here,Vector3.forward);Place(b,here+V(0,4.33f),Vector3.back);
            a.ApplyInput(new Helm{shootDown=true});
            yield return new WaitForSeconds(.058f);
            Check("point blank shot sweeps from inside the muzzle",b.hp==hp-14);
            g.Home();yield return null;
        }
        IEnumerator DriveBy(){
            StartRound(4,3);
            var a=g.boats[0];var b=g.boats[1];var front=g.boats[2];
            var view=g.views[0];
            Vector2 CursorAt(Vector3 p)=>view.cam.WorldToViewportPoint(p+Vector3.up);
            var start=V(18,-105,.05f);
            Place(a,start,Vector3.forward);
            Place(b,start+V(10,0),Vector3.forward);
            Place(front,start+V(0,38),Vector3.back);
            a.rb.linearVelocity=b.rb.linearVelocity=Vector3.forward*20;
            g.testInput=b.cmd=new Helm{gas=1};
            yield return new WaitForSeconds(.83f);

            // A tempting straight-ahead target must not steal a sideways shot.
            var cross=CursorAt(b.p);
            var before=a.p;
            g.testInput=a.cmd=new Helm{gas=1,pointing=true,cursor=cross,shoot=true};
            var aim=g.GunAim(a,out _,out bool picked);
            Check("cursor picks beam target over bow target",cross.x>.5f&&cross.x<1&&picked&&aim.x>.9f);
            yield return new WaitForSeconds(.05f);
            yield return Frame("DriveBy");
            g.testInput=new Helm{gas=1,pointing=true,cursor=cross};
            yield return new WaitForSeconds(.21f);
            Record($"DRIVEBY aim={aim} cursor={cross} delta={a.p-before} sideHP={b.hp} frontHP={front.hp}");
            Check("underway shot hits only the boat alongside",b.hp==86&&front.hp==100&&a.hits==1);
            Check("gun leaves throttle and heading independent",a.p.z-before.z>4&&Mathf.Abs(a.p.x-before.x)<.45f&&a.f.z>.99f);

            // Keep the rival ahead but put the cursor over empty water on both sides.
            g.testInput=default;
            Place(a,start,Vector3.forward);Place(b,start+V(-10,26),Vector3.forward);
            view.Follow(a,b.p,0);
            foreach(int side in new[]{-1,1}){
                a.cmd=new Helm{pointing=true,cursor=CursorAt(a.p+V(side*9,0))};
                var free=g.GunAim(a,out _,out bool magnet);
                Check("free aim across open water "+side,!magnet&&side*free.x>.95f);
            }
            Place(b,start+V(-10,0),Vector3.forward);
            int cargo=a.cargo;
            a.ApplyInput(new Helm{pointing=true,cursor=CursorAt(b.p),pie=true});
            a.ApplyInput(default);
            yield return new WaitForSeconds(.4f);
            Check("buffered side throw hits port rival",cargo>0&&a.cargo==cargo-1&&b.hp==63&&front.hp==100);

            Place(b,start+V(0,-18),Vector3.forward);
            a.cmd=new Helm{rear=true};
            view.Follow(a,b.p,0);
            g.testInput=a.cmd=new Helm{rear=true,pointing=true,cursor=CursorAt(b.p),shoot=true};
            var astern=g.GunAim(a,out _,out bool behind);
            yield return new WaitForSeconds(.07f);
            g.testInput=new Helm{rear=true};
            yield return new WaitForSeconds(.4f);
            Check("rear view shot goes astern",behind&&astern.z<-.95f&&b.hp==49&&front.hp==100);

            Place(a,V(69,-88,.05f),Vector3.forward);Place(b,V(69,-51,.05f),Vector3.back);
            Place(front,V(27,-106,.05f),Vector3.back);
            view.Follow(a,b.p,0);
            g.testInput=a.cmd=new Helm{pointing=true,cursor=CursorAt(b.p),shoot=true};
            g.GunAim(a,out _,out bool throughRock);
            int hp=b.hp;
            yield return new WaitForSeconds(.07f);g.testInput=default;
            yield return new WaitForSeconds(.85f);
            Check("cursor cannot acquire or shoot through an island",!throughRock&&b.hp==hp);
            g.Home();yield return null;
        }
        IEnumerator Coast(){
            // A live full-speed transfer. A swept center line and personal
            // lockout prevent a parked boat from farming the passage.
            for(int index=0;index<4;index++){
                var cut=SeaLanes.Cuts[index];var f=SeaLanes.Along(cut)*(index%2==0?1:-1);
                var a=Alone(cut-f*37,f,index%2);
                a.cargo=0;a.hp=61;
                if(index==0||index==3){
                    g.time=1;
                    yield return new WaitForSeconds(.21f);yield return Frame("Passage"+index);
                    yield return new WaitForSeconds(.6f);yield return Frame("Inside"+index);
                }
                while(g.time<(index==0||index==3?3.5f:2.5f))yield return null;
                Record($"GATE {index} pos={a.p} score={a.score} hp={a.hp} pies={a.cargo}");
                Check("clear tunnel, points, ammo and repair "+index,a.score==(index==0?55:20)&&a.cargo>0&&a.hp==83&&!g.CutReady(0,index)&&Vector3.Dot(a.p-cut,f)>8);
                if(index==0){
                    Place(a,cut+f*7,-f);
                    a.rb.linearVelocity=-f*17;
                    yield return new WaitForSeconds(.9f);
                    Check("no second payout while recharging",a.score==55);
                    g.time=15.1f;
                    Check("gold moves north",g.FeaturedCut==1);
                    g.time=17;
                    Check("arch reopens",g.CutReady(0,0));
                }
            }
            foreach(int id in RailLines.Ids)foreach(int sign in new[]{1,-1}){
                float t=sign>0?0:1;
                var axis=Flat(Tangent(t,id)).normalized*sign;
                var boat=Alone(Flat(Rail(t,id))-axis*15,axis);
                float peak=0;bool seen=false;bool captured=false;
                while(g.time<(id<=4?7.9f:4.2f)){
                    if(boat.rail==id)seen=true;
                    peak=Mathf.Max(boat.p.y,peak);
                    if(!captured&&id==1&&sign==1&&boat.rail==id&&boat.p.y>10.4f){
                        captured=true;yield return Frame("HighLine");
                    }
                    if(id<=4&&g.links[0]>0)break;
                    if(id>4&&seen&&boat.rail==0)break;
                    yield return null;
                }
                bool clear=seen&&peak>8&&boat.grindMetres>(id<=4?104:70)&&(id>4||g.links[0]==1);
                Record($"RAIL {id} dir={sign} saw={seen} peak={peak:0.00} run={boat.grindMetres:0.0} links={g.links[0]} pos={boat.p}");
                Check("traversal "+id+" direction "+sign,clear);
            }
            // Follow a complete link with no steering. Catch the next rail
            // after the ring, then use an actual jump input to break off.
            var loop=Alone(V(41,132),Vector3.right);
            while(g.time<10&&loop.rail!=2)yield return null;
            bool transfer=loop.rail==2 && g.links[0]==1 && loop.score==75;
            Record($"TRANSFER rail={loop.rail} pos={loop.p} links={g.links[0]} score={loop.score}");
            Check("through the gold arch and on to the next rail",transfer);
            if(transfer){
                yield return new WaitForSeconds(.75f);
                loop.ApplyInput(new Helm{shootDown=true});
                yield return new WaitForSeconds(.10f);
                Check("shooting keeps the grind",loop.rail==2&&loop.ready[1]>g.time);
                g.testInput=new Helm{gas=1,turn=-1,jump=true};
                yield return new WaitForSeconds(.25f);
                Check("jump input breaks a rail chain",loop.rail==0&&!loop.wet);
            }
            int launched=0;float lowestAngle=1;
            for(int n=0;n<SeaLanes.Ramps.Length;n++){
                var r=SeaLanes.Ramps[n];var f=Dir(r.yaw);
                var a=Alone(r.p-f*16,f);
                float peak=0;
                while(g.time<1.88f){
                    peak=Mathf.Max(a.p.y,peak);
                    if(n==0&&g.time>=.22f&&g.time<.27f)yield return Frame("Kicker");
                    if(n==0&&g.time>=1.29f&&g.time<1.34f)yield return Frame("Takeoff");
                    if(g.time>1&&g.time<1.6f)
                        lowestAngle=Mathf.Min(lowestAngle,Flat(g.views[0].cam.transform.forward).magnitude);
                    yield return null;
                }
                if(g.takeoffs[0]>0&&peak>4)launched++;
                else Record($"RAMP {n} pos={r.p} boat={a.p} top={peak:0.00} takeoffs={g.takeoffs[0]}");
            }
            Record($"LAUNCH {launched}/{SeaLanes.Ramps.Length} forward={lowestAngle:0.00}");
            Check("camera retains the horizon on takeoff",lowestAngle>.64f);
            Check("all ramps give clean air",launched==SeaLanes.Ramps.Length);
            g.Home();yield return null;
        }
        IEnumerator Run(){
            output=OutputDirectory();
            report=Path.Combine(output,"BroadsideTrial.txt");
            File.WriteAllText(report,"Broadside standalone regression\n");
            Application.logMessageReceived+=OnLog;
            Time.captureFramerate=60;
            capture=Flag("-broadside-capture")&&SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null;
            for(int i=0;i<38;i++)yield return null;
            Check("Broadside is the opening six-boat match",g.mode==4&&g.size==6);
            yield return Frame("Home");
            g.muted=true;g.testDrive=true;g.hints=false;
            StartRound(4);
            var a=g.boats[0];var b=g.boats[1];
            Check("90s, no delivery fish, two pies, glove and gun",g.left==90&&!g.course.fish.gameObject.activeSelf&&a.cargo==2&&a.rack==3);
            var here=V(-12,-5,.05f);
            Place(a,here,Vector3.forward);Place(b,here+V(2.8f,4.3f),Vector3.left);
            yield return new WaitForSeconds(.84f);
            a.Equip(0);g.testInput=new Helm{fire=true};
            yield return new WaitForSeconds(.066f);g.testInput=default;
            int damage=100-b.hp;
            Check("glove pays actual hull once",damage>0&&a.hits==1&&a.score==damage);
            yield return Frame("Glove");
            yield return new WaitForSeconds(.32f);
            Place(a,here,Vector3.forward);Place(b,here+V(3,22),Vector3.back);
            int cargo=a.cargo,hp=b.hp;
            g.Fling(a);g.Fling(a);
            Check("two requests in cooldown use one pie",cargo>0&&a.cargo==cargo-1);
            yield return new WaitForSeconds(.12f);yield return Frame("Pie");
            yield return new WaitForSeconds(.32f);
            Check("pie impacts the target and extends the chain",b.hp<hp&&a.score==100-b.hp&&g.volleys[0].chain==2);
            yield return Frame("Splat");
            yield return new WaitForSeconds(.42f);
            int score=a.score;b.hp=4;
            Place(a,here+Vector3.up*1.95f,Vector3.forward);
            Place(b,here+V(1.5f,4.7f),Vector3.left);
            g.testInput=new Helm{fire=true};
            yield return new WaitForSeconds(.09f);g.testInput=default;
            Check("aerial KO pays 4 remaining + 25 sink + 10 air",a.score-score==39&&a.sunk==1&&b.dead>0);
            yield return Frame("Sink");
            yield return new WaitForSeconds(1.28f);
            Check("respawn restores hull and gives protection",b.hp==100&&b.guard>0&&Dist(a.p,b.p)>30);
            Place(a,V(-5,-5,.04f),Vector3.forward);Place(b,V(4,3,.04f),Vector3.back);
            while(g.blowIn>.6f)yield return null;
            yield return Frame("Pull");
            a.fuel=4;
            while(g.blowIn<2)yield return null;
            yield return new WaitForSeconds(.29f);
            Check("pressure pulse launches a wet skiff with dodge and fuel",a.p.y>1.5f&&a.canDodge&&a.fuel>=39);
            yield return Frame("Blowhole");
            g.left=.02f;
            for(int i=0;i<30;i++)yield return null;
            Check("clock selects highest score",g.page==Page.Results&&g.winner==0);
            yield return Frame("Results");
            StartRound(4,6,2,1);
            Check("split rematch resets score, chain and pressure",g.views.Length==2&&g.boats[0].score==0&&g.volleys[0].chain==0&&g.blowIn==6);
            g.testInput=new Helm{gas=1,fire=true};
            yield return new WaitForSeconds(1.32f);yield return Frame("Split");
            for(int count=2;count<=8;count++)yield return Opening(count,count%2);
            yield return Opening(6,1,true);
            StartRound(4,8,1,1);
            if(capture){
                g.countdown=2.75f;g.SetPage(Page.Grid);
                yield return Frame("Grid");
                g.countdown=0;g.SetPage(Page.Run);
            }
            bool spaced=true;
            foreach(var pilot in g.boats){
                pilot.Spawn();
                foreach(var o in g.boats)if(o!=pilot&&Dist(pilot.p,o.p)<30)spaced=false;
            }
            Check("eight consecutive respawns avoid occupied water",spaced);
            Check("wide tub wall and trim use 208m",Physics.Raycast(V(0,176,1),Vector3.forward,out var wall,45,1<<terrain)&&Mathf.Abs(wall.distance+176-radius)<.25f);
            StartRound(0,2,1,1);
            Check("classic tub restores 07 bounds and swirl",Mathf.Abs(radius-139.75f)<.01f&&g.jets[0].y==-78&&Mathf.Abs(starts[0].z+103.2f)<.01f);
            StartRound(0);a=g.boats[0];b=g.boats[1];
            Place(a,here,Vector3.forward);Place(b,here+V(2,4.4f),Vector3.left);
            g.testInput=new Helm{fire=true};yield return new WaitForSeconds(.13f);g.testInput=default;
            Check("classic keeps combat separate from delivery points",b.hp<100&&a.score==0&&g.course.fish.gameObject.activeSelf&&!FindAnyObjectByType<Undertow>());
            Place(a,g.goal-Vector3.forward*10.6f,Vector3.forward);a.cargo=3;
            yield return new WaitForSeconds(.74f);yield return Frame("Classic");
            int load=a.cargo;Place(a,g.goal,Vector3.forward);yield return new WaitForSeconds(.14f);
            Check("classic fish banks cargo",a.score==load&&a.cargo==0);
            g.Home();yield return null;
            StartRound(4,4);
            for(int i=0;i<4;i++)g.boats[i].score=i==1?33:36;
            bool shared=Deck.PlaceFor(g.boats,g.boats[3],out int row)==1&&row==2;
            Check("shared first place, distinct rows, next place fourth",shared&&Deck.PlaceFor(g.boats,g.boats[1],out row)==4&&row==3);
            Check("clock ignores fractional tick after horn",Deck.Elapsed(120.004f)=="2:00"&&Deck.Elapsed(90.007f)=="1:30");
            g.Home();yield return null;
            yield return CarveTrial();
            yield return PieRunTrial();
            yield return TeamPieTrial();
            yield return Guns();
            yield return DriveBy();
            yield return PartyRulesTrial();
            yield return FleetTrial();
            yield return DockTrial();
            yield return Coast();
            if(capture)yield return MenuFrames();
            Check("no exceptions",exceptions==0);
            Record($"RESULT {checks-failures}/{checks} passed, {failures} failed");
            Application.logMessageReceived-=OnLog;
            Application.Quit(failures==0?0:1);
        }
    }
}
#endif
