#if UNITY_STANDALONE || UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using UnityEngine;
using static Regatta.RivetFight;

namespace Regatta
{
    // Only enabled by the standalone trial command. Simulate controls with
    // the shipped code, render the real HUD, and keep the player silent.
    public sealed class RivetTrial : MonoBehaviour
    {
        RivetDirector g;
        string report,output;
        int checks,failures,exceptions;
        const int W=1440,H=810;
        const float dt=1f/120;
        static readonly int FightTicks=Mathf.CeilToInt((Duration+LaunchTime+StandDuration)/dt)+4;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot(){
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-rivet-test")<0)return;
            AudioListener.volume=0;AudioListener.pause=true;
            var game=FindAnyObjectByType<RivetDirector>();
            if(!game||!game.test){Debug.LogError("Missing RivetDirector");Application.Quit(2);return;}
            var trial=game.gameObject.AddComponent<RivetTrial>();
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
        IEnumerator Frame(string name){
            g.Present(.016f);
            yield return null;
            var canvas=FindAnyObjectByType<Canvas>();
            var pixels=new Texture2D(W,H,TextureFormat.RGB24,false);
            var active=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(W,H,24,RenderTextureFormat.ARGB32);
            var eye=g.eye;var target=eye.targetTexture;var aspect=eye.aspect;
            eye.targetTexture=rt;eye.aspect=(float)W/H;
            eye.Render();
            eye.targetTexture=target;eye.aspect=aspect;
            var lens=new GameObject("Capture HUD").AddComponent<Camera>();
            lens.enabled=false;lens.targetTexture=rt;lens.aspect=(float)W/H;
            lens.clearFlags=CameraClearFlags.Depth;lens.cullingMask=1<<5;
            var layers=canvas.GetComponentsInChildren<Transform>(true);
            foreach(var child in layers)child.gameObject.layer=5;
            var old=canvas.worldCamera;var mode=canvas.renderMode;float distance=canvas.planeDistance;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=lens;canvas.planeDistance=1;
            Canvas.ForceUpdateCanvases();g.Present(0);Canvas.ForceUpdateCanvases();
            lens.Render();
            RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,W,H),0,0);pixels.Apply();
            string path=Path.Combine(output,"Rivet-"+name+".png");
            File.WriteAllBytes(path,pixels.EncodeToPNG());Record("CAPTURE "+path);
            canvas.renderMode=mode;canvas.worldCamera=old;canvas.planeDistance=distance;
            RenderTexture.active=active;lens.targetTexture=null;Destroy(lens.gameObject);
            RenderTexture.ReleaseTemporary(rt);Destroy(pixels);
        }


        static void Close(RivetFight f){
            f.rigs[0].p=new Vector2(-1.5f,0);
            f.rigs[1].p=new Vector2(1.5f,0);
        }
        static bool Stable(Rig r){
            // Explicit inequalities also reject NaNs. Check both components of
            // position and velocity along with the airborne and armor state.
            float z=Mathf.Abs(r.p.y);
            bool inLane=z<=10.1f||(Mathf.Abs(r.p.x)<3.01f&&z<=10.1f+r.radius+.25f);
            return Mathf.Abs(r.p.x)<=16.01f&&inLane&&
                r.v.sqrMagnitude<10000&&Mathf.Abs(r.vy)<100&&r.height>=0&&r.height<20&&
                !float.IsNaN(r.yaw)&&!float.IsInfinity(r.yaw)&&r.hp>=0&&r.hp<=MaxHP(r.build);
        }
        void Loadouts(){
            var f=new RivetFight();
            int count=0;
            for(int frame=0;frame<Frames.Length;frame++)
            for(int tool=0;tool<Tools.Length;tool++)
            for(int mod=0;mod<Mods.Length;mod++)
            for(int core=0;core<Cores.Length;core++){
                var b=new Build(count%Pilots.Length,frame,tool,mod,core);
                var rebuilt=default(Build);
                for(int slot=0;slot<5;slot++)rebuilt.Set(slot,b.Part(slot));
                f.Start(b,rebuilt);
                var a=f.rigs[0];var mirror=f.rigs[1];
                if(rebuilt.mouse!=b.mouse||rebuilt.frame!=frame||rebuilt.tool!=tool||
                    rebuilt.mod!=mod||rebuilt.core!=core||a.hp!=MaxHP(b)||mirror.hp!=a.hp||
                    a.hp<=0||a.life!=1||mirror.life!=1||!(TopSpeed(b)>0)||!(ToolDelay(b)>0)||
                    !(Power(b)>0)||!(Reach[tool]>0)||!(Cooldown[mod]>0)){
                    Check($"Invalid stats for {frame}/{tool}/{mod}/{core}",false);return;
                }
                f.Tick(dt,new Stick(Vector2.right,true,true),new Stick(Vector2.left,true,true));
                if(!Stable(a)||!Stable(mirror)){
                    Check($"Invalid launch for {frame}/{tool}/{mod}/{core}",false);return;
                }
                count++;
            }
            Check("All 1200 builds start with matching stats and respond to input",count==1200);
            var stock=new Build(0,0,0,0);
            var pi=new Build(8,0,0,0);
            Check("Pi is pilot nine with standard stats",Pilots.Length==9&&Pilots[8]=="Pi"&&
                MaxHP(pi)==MaxHP(stock)&&Power(pi)==Power(stock)&&TopSpeed(pi)==TopSpeed(stock));
            var flywheel=new Build(0,0,0,0,1);
            var plating=new Build(0,0,0,0,2);
            var bearings=new Build(0,0,0,0,3);
            Check("Flywheel trades armor for damage",Power(flywheel)>Power(stock)&&MaxHP(flywheel)<MaxHP(stock));
            Check("Plating trades speed for armor",MaxHP(plating)>MaxHP(stock)&&TopSpeed(plating)<TopSpeed(stock));
            Check("Bearings trade armor for speed",MaxHP(bearings)<MaxHP(stock)&&TopSpeed(bearings)>TopSpeed(stock));
            f.Start(stock,plating);f.clock=Duration-.001f;f.Tick(dt,default,default);
            Check("Full armor is a tie across cores",f.winner==2);
        }
        void Sweep(){
            // Exercise each weapon/utility pairing as the CPU. Rotate the other
            // slots and use a moving challenger to stress contacts and hazards.
            var f=new RivetFight();
            int count=0;
            for(int t=0;t<Tools.Length;t++)
            for(int m=0;m<Mods.Length;m++){
                var cpu=new Build(t%Pilots.Length,count%Frames.Length,t,m,(t+m)%Cores.Length);
                var challenger=new Build(2,(count+2)%Frames.Length,(t+3)%Tools.Length,
                    (m+1)%Mods.Length,(count+1)%Cores.Length);
                f.Start(challenger,cpu);
                var a=f.rigs[0];var b=f.rigs[1];
                for(int i=0;i<FightTicks&&!f.done;i++){
                    var path=b.p-a.p;
                    f.Tick(dt,new Stick(path.normalized,path.sqrMagnitude<20,i%97==0),f.Robot(1+count%2));
                    if(!Stable(a)||!Stable(b)){
                        Check($"Unstable collision vs {Tools[t]} and {Mods[m]} at tick {i}",false);
                        return;
                    }
                }
                if(!f.done||f.winner<0||f.winner>2||string.IsNullOrEmpty(f.reason)){
                    Check($"Unresolved CPU fight vs {Tools[t]} and {Mods[m]}",false);return;
                }
                count++;
            }
            Check("48 CPU weapon and utility pairings resolve in bounds",count==48);
        }
        void Mechanics(){
            var f=new RivetFight();
            var hit=new Stick(Vector2.zero,true);
            var use=new Stick(Vector2.zero,false,true);
            for(int i=0;i<Tools.Length;i++){
                f.Start(new Build(0,0,i,0),default);
                Close(f);
                for(int j=0;j<48;j++)f.Tick(dt,j==0?hit:default,default);
                Check(Tools[i]+" fires once on a tap",f.rigs[0].weaponHits==1&&f.rigs[1].hp<Hull[0]);
                if(i==2)Check("Flipper launches",f.rigs[1].height>1&&f.rigs[0].launches==1);
            }
            f.Start(new Build(0,0,4,0),new Build(1,2,0,0));Close(f);
            for(int i=0;i<48&&f.rigs[0].weaponHits==0;i++)f.Tick(dt,hit,default);
            Check("Drill pierces wedge nose",Hull[2]-f.rigs[1].hp==Power(f.rigs[0].build));
            f.Start(new Build(0,1,5,0),default);Close(f);
            f.rigs[0].yaw=-90;
            for(int i=0;i<48;i++)f.Tick(dt,hit,default);
            Check("Rotor hits directly behind",f.rigs[0].weaponHits==1);
            f.Start(new Build(0,0,6,0),default);
            f.rigs[0].p=Vector2.zero;f.rigs[1].p=new Vector2(5.4f,0);
            for(int i=0;i<22;i++)f.Tick(dt,hit,default);
            Check("Magnet pulls from range",f.rigs[1].v.x<0&&f.rigs[1].p.x<5.4f);
            for(int i=0;i<25;i++)f.Tick(dt,default,default);
            Check("Magnet catch denies free ram damage",f.rigs[0].life==1&&f.rigs[1].rams==0);
            float Knockback(int core){
                f.Start(new Build(0,0,7,0),new Build(0,0,0,0,core));Close(f);
                for(int i=0;i<48&&f.rigs[0].weaponHits==0;i++)f.Tick(dt,hit,default);
                return f.rigs[1].v.x;
            }
            float force=Knockback(0),anchored=Knockback(4);
            Check("Anchor resists breaker knockback",anchored>0&&anchored<force);
            f.Start(default,new Build(0,0,0,1));Close(f);
            f.Tick(dt,hit,use);
            for(int j=0;j<20;j++)f.Tick(dt,hit,default);
            Check("Shield blocks",f.rigs[1].shield&&f.rigs[1].hp==Hull[0]&&
                f.rigs[1].blocks==1&&f.rigs[0].weaponHits==0);
            f.Start(new Build(0,0,0,2),default);Close(f);f.Tick(dt,use,default);
            Check("EMP disables drive",f.rigs[1].stun>.8f);
            for(int side=0;side<2;side++){
                f.Start(new Build(0,0,0,side==0?1:2),new Build(0,0,0,side==0?2:1));
                Close(f);f.Tick(dt,use,use);
                var defender=f.rigs[side];
                Check("P"+(side+1)+" shield counters same-tick EMP",
                    defender.shield&&defender.stun<=0&&defender.life==1);
            }
            f.Start(default,default);Close(f);
            f.Tick(dt,new Stick(Vector2.right,false,true),new Stick(Vector2.left,false,true));
            for(int j=0;j<8;j++)f.Tick(dt,default,default);
            Check("Mirrored turbo collision is fair",f.rigs[0].hp==f.rigs[1].hp&&f.rigs[0].life<1&&
                Mathf.Abs(f.rigs[0].v.x+f.rigs[1].v.x)<.01f);
            f.Start(default,default);Close(f);f.Tick(dt,new Stick(Vector2.right,false,true),default);
            for(int j=0;j<10;j++)f.Tick(dt,default,default);
            Check("Turbo ram",f.rigs[1].hp<Hull[0]&&f.rigs[1].v.x>0&&f.rigs[0].rams==1);
            f.Start(new Build(0,0,3,3),default);Close(f);f.Tick(dt,use,default);
            Check("Repulsor shoves a nearby rival",f.rigs[1].v.x>0&&f.rigs[1].hp<Hull[0]);
            f.Start(new Build(0,0,0,4),default);
            f.rigs[0].reload=f.rigs[1].reload=1;
            for(int j=0;j<40;j++)f.Tick(dt,new Stick(Vector2.right,false,j==0),new Stick(Vector2.left));
            Check("Overdrive boosts pace and reload",f.rigs[0].v.magnitude>f.rigs[1].v.magnitude&&
                f.rigs[0].reload<f.rigs[1].reload);
            var repair=new Build(0,3,0,5,2);
            f.Start(repair,default);f.Tick(dt,use,default);
            Check("Repair stays ready at full armor",f.rigs[0].utilities==0&&f.rigs[0].cool<=0);
            f.rigs[0].hp-=12;f.Tick(dt,use,default);
            Check("Holding a rejected repair does not spend it later",f.rigs[0].utilities==0);
            f.Tick(dt,default,default);f.Tick(dt,use,default);
            Check("Repair respects armor cap",f.rigs[0].hp==MaxHP(repair)&&f.rigs[0].utilities==1);
            f.rigs[0].hp-=50;f.Tick(dt,default,default);f.Tick(dt,use,default);
            Check("Repair cannot be spammed",f.rigs[0].hp==MaxHP(repair)-50&&f.rigs[0].utilities==1);
            f.Start(new Build(0,0,0,1),default);f.rigs[0].cool=.08f;
            for(int i=0;i<24;i++)f.Tick(dt,i==0?use:default,default);
            Check("Utility tap just before readiness fires once",f.rigs[0].shield&&f.rigs[0].utilities==1);
            f.Start(new Build(0,0,0,1),default);f.rigs[0].cool=.5f;
            for(int i=0;i<72;i++)f.Tick(dt,i==0?use:default,default);
            Check("Expired tap never fires",f.rigs[0].utilities==0);
            f.Start(new Build(0,4,0,0),new Build(1,3,0,0));
            f.rigs[0].p=f.rigs[1].p=Vector2.zero;f.Tick(dt,default,default);
            Check("Coincident rigs separate",Stable(f.rigs[0])&&Stable(f.rigs[1])&&
                Vector2.Distance(f.rigs[0].p,f.rigs[1].p)>=f.rigs[0].radius+f.rigs[1].radius-.001f);
            f.Start(default,default);f.rigs[1].p=new Vector2(0,10.5f);
            f.Tick(dt,default,default);
            Check("Pit gate protects the opener",!f.done&&f.rigs[1].p.y<10);
            f.clock=6.01f;f.rigs[1].p=new Vector2(0,10.5f);f.Tick(dt,default,default);
            Check("Ring out skips ejection",f.winner==0&&f.reason=="RING OUT"&&f.runner<0);
            f.Start(default,default);f.rigs[1].p=Pads[0];f.clock=4.6f;
            f.Tick(dt,default,default);
            Check("Piston pops bot",f.rigs[1].vy>8);
            f.Start(default,new Build(0,1,0,1));f.clock=Duration-.001f;
            f.rigs[0].hp=180;f.rigs[1].hp=195;f.Tick(dt,default,default);
            Check("Timeout uses percentage",f.winner==0&&f.reason=="ON ARMOR"&&f.runner<0);
            f.Start(default,default);Close(f);f.rigs[0].hp=f.rigs[1].hp=1;
            for(int j=0;j<20;j++)f.Tick(dt,hit,hit);
            Check("Simultaneous KO skips ejection",f.winner==2&&f.reason=="DOUBLE KO"&&f.runner<0);
            for(int level=0;level<3;level++){
                f.Start(default,new Build(0,1,1,1));
                for(int i=0;i<FightTicks&&!f.done;i++)f.Tick(dt,default,f.Robot(level));
                Check("CPU plays to finish "+level,f.done&&f.rigs[0].hp<Hull[0]);
            }
        }
        // Start every scramble with an actual lethal strike on a damaged chassis.
        static void Wreck(RivetFight f,int victim){
            Close(f);
            f.rigs[victim].hp=1;
            var hit=new Stick(Vector2.zero,true);
            for(int i=0;i<48&&!f.done&&!f.lastStand;i++)
                f.Tick(dt,victim==0?default:hit,victim==1?default:hit);
        }
        static void Land(RivetFight f){
            // Let the initial landing protection expire before testing hits.
            int ticks=Mathf.CeilToInt((LaunchTime+.55f)/dt);
            for(int i=0;i<ticks&&f.lastStand;i++)f.Tick(dt,default,default);
        }
        static void FaceOff(RivetFight f,int victim,bool behind){
            var rat=f.rigs[victim];var bot=f.rigs[1-victim];
            bot.p=bot.v=rat.v=Vector2.zero;
            bot.yaw=90;rat.yaw=behind?90:-90;
            rat.p=bot.nose*(behind?-2.2f:2.2f);
        }
        void LastStands(){
            var f=new RivetFight();
            var hit=new Stick(Vector2.zero,true);
            for(int side=0;side<2;side++){
                f.Start(default,default);Wreck(f,side);
                Check("Eject P"+(side+1)+" without a point",f.runner==side&&f.lastStand&&
                    f.launch>0&&f.rigs[side].hp==0&&f.winner==-1);
                for(int i=0;i<36;i++)f.Tick(dt,default,default);
                Check("Launch preserves the entire scramble timer",f.launch>0&&f.standTime==StandDuration);
                Land(f);FaceOff(f,side,true);
                for(int i=0;i<36&&!f.done;i++)f.Tick(dt,side==0?hit:default,side==1?hit:default);
                Check("P"+(side+1)+" steals the round from behind",f.winner==side&&f.reason=="BATTERY BREAK");
                f.Start(default,default);
                Check("Next round clears ejection",!f.lastStand&&f.runner<0&&f.rigs[side].life==1);
            }
            Wreck(f,0);Land(f);FaceOff(f,0,false);
            for(int i=0;i<36;i++)f.Tick(dt,hit,default);
            Check("Wrench cannot break the battery from the front",f.lastStand);
            f.Tick(dt,new Stick(Vector2.up,false,true),default);
            Check("Utility becomes a dodge on foot",f.rigs[0].dodge>0&&f.rigs[0].cool>0);
            f.Start(default,default);Wreck(f,0);Land(f);FaceOff(f,0,false);
            for(int i=0;i<60&&!f.done;i++)f.Tick(dt,default,hit);
            Check("Bot can tag the runner with a weapon",f.winner==1&&f.reason=="PILOT TAG");
            f.Start(default,default);Wreck(f,0);Land(f);FaceOff(f,0,false);
            for(int i=0;i<45&&!f.done;i++)f.Tick(dt,default,new Stick(Vector2.right));
            Check("Bot can tag the runner with a ram",f.winner==1&&f.reason=="RAM TAG");
            // Roll through a live saw swing and hit its battery on landing.
            f.Start(default,default);Wreck(f,0);Land(f);FaceOff(f,0,false);
            f.rigs[0].p=Vector2.right*3.8f;
            for(int i=0;i<72&&!f.done;i++)f.Tick(dt,new Stick(i==0?Vector2.left:Vector2.zero,i>=29,i==0),i==0?hit:default);
            Check("Dodge through a weapon into a battery break",f.winner==0&&f.reason=="BATTERY BREAK");
            for(int side=0;side<2;side++){
                f.Start(default,default);Wreck(f,0);Land(f);
                f.clock=8;f.rigs[side].p=new Vector2(0,10.5f);
                f.Tick(dt,default,default);
                Check((side==0?"Pilot":"Hunter")+" can still fall into the pit",f.winner==1-side&&f.reason=="RING OUT");
            }
            f.Start(default,default);Wreck(f,1);Land(f);
            f.rigs[0].p=new Vector2(-7,0);f.rigs[1].p=new Vector2(7,0);
            int left=Mathf.CeilToInt(f.standTime/dt);
            for(int i=0;i<left-2&&!f.done;i++)f.Tick(dt,default,default);
            Check("No early win while the scramble clock runs",f.lastStand&&f.standTime>0);
            for(int i=0;i<4;i++)f.Tick(dt,default,default);
            Check("Surviving bot wins at the buzzer",f.winner==0&&f.reason=="HELD OUT");
            for(int level=0;level<3;level++){
                f.Start(default,default);Wreck(f,0);
                for(int i=0;i<900&&!f.done;i++)f.Tick(dt,default,f.Robot(level));
                Check("CPU hunter tags an idle pilot "+level,f.winner==1&&f.reason!="HELD OUT");
                f.Start(default,default);Wreck(f,1);
                for(int i=0;i<900&&!f.done;i++)f.Tick(dt,default,f.Robot(level));
                Check("CPU pilot targets an idle battery "+level,f.winner==1&&f.reason=="BATTERY BREAK");
            }
        }
        IEnumerator Run(){
            var args=Environment.GetCommandLineArgs();int idx=Array.IndexOf(args,"-trial-output");
            output=idx>=0&&idx+1<args.Length?args[idx+1]:Application.temporaryCachePath;
            Directory.CreateDirectory(output);
            report=Path.Combine(output,"RivetTrial.txt");File.WriteAllText(report,"Rivet Rats\n");
            Application.logMessageReceived+=OnLog;
            yield return null;
            Check("Silent boot",g.muted&&AudioListener.pause&&g.page==RivetDirector.Scene.Garage);
            Loadouts();Mechanics();LastStands();Sweep();
            yield return g.CheckShop(Check,Frame);
            yield return Frame("Garage");
            var initial=g.parts[0];
            g.Edit(0,-1);
            Check("Cycle from Pip to Pi",g.parts[0].mouse==8&&g.NameOf(0)=="PI");
            yield return Frame("Pi");
            var showcase=new[]{
                new Build(1,3,4,4,3),new Build(6,4,5,3,4),
                new Build(4,2,6,5,2),new Build(7,1,7,0,1)
            };
            foreach(var b in showcase){
                g.parts[0]=b;g.NewSeries();
                yield return Frame(Tools[b.tool]);
            }
            g.parts[0]=initial;g.NewSeries();
            g.local=true;g.NextPilot();
            Check("Local build handoff",g.editing==1&&g.page==RivetDirector.Scene.Garage);
            g.Edit(2,1);g.Edit(1,1);
            yield return Frame("Wedge");
            g.NextPilot();
            for(int round=1;round<=3;round++){
                Check("Round "+round+" repaired",g.round==round&&g.page==RivetDirector.Scene.Count&&g.sim.rigs[1].life==1);
                g.Present(0);g.Step(2.1f);
                g.Pause();g.Step(.25f);Check("Pause freezes time",g.sim.clock==0);g.Pause();
                if(round==1){
                    g.age=1;
                    yield return Frame("Arena");
                }
                Close(g.sim);
                for(int i=0;i<26;i++)g.Present(.016f);
                Wreck(g.sim,1);
                g.Finish();
                Check("No premature verdict",g.wins[0]==round-1&&g.page==RivetDirector.Scene.Fight&&g.sim.lastStand);
                if(round==1){
                    for(int i=0;i<7;i++){g.Step(.016f);g.Present(.016f);}
                    yield return Frame("Impact");
                }
                Land(g.sim);
                g.sim.rigs[1].p=new Vector2(7,0);
                g.sim.rigs[1].v=Vector2.zero;
                float time=g.sim.standTime;
                g.Pause();g.Step(.25f);g.Pause();
                Check("Pause freezes last stand",g.sim.standTime==time&&g.sim.lastStand);
                for(int i=0;i<450&&!g.sim.done;i++)g.Step(1f/60);
                g.Finish();
                Check("Win awarded once",g.wins[0]==round&&g.page==RivetDirector.Scene.Verdict);
                g.age=1.5f;
                if(round<3){
                    g.Between();if(round==1)yield return Frame("PitStop");
                    int old=g.parts[0].tool;g.Refit(2);g.Refit(0);
                    Check("Single weapon swap",g.parts[0].tool==(old+1)%Tools.Length);
                }
            }
            Check("First to three",g.IsChampion&&g.wins[1]==0);
            yield return Frame("Champion");
            g.Replay();Check("Rematch",g.round==1&&!g.IsChampion&&g.wins[0]==0);
            g.NewSeries();Check("Return to garage",g.page==RivetDirector.Scene.Garage);
            g.parts[0]=new Build(8,0,0,0);
            g.parts[1]=new Build(5,0,0,0);
            g.Round();g.Step(2.1f);Wreck(g.sim,0);
            for(int i=0;i<72;i++){g.Step(.016f);g.Present(.016f);}
            var rat=g.sim.rigs[0];var bot=g.sim.rigs[1];
            rat.p=new Vector2(-2.55f,-1.3f);rat.v=Vector2.zero;
            bot.p=new Vector2(2.5f,.5f);bot.yaw=65;bot.v=Vector2.zero;
            g.sim.wreck=new Vector2(-4.5f,2.5f);
            for(int i=0;i<38;i++){g.Step(.016f);g.Present(.016f);}
            for(int i=0;i<11;i++)g.sim.Tick(dt,new Stick(new Vector2(.8f,-.6f)),default);
            Check("Pi on foot with rival battery exposed",g.sim.lastStand&&g.sim.runner==0);
            yield return Frame("LastStand");
            FaceOff(g.sim,0,true);
            for(int i=0;i<36&&!g.sim.done;i++)g.sim.Tick(dt,new Stick(Vector2.zero,true),default);
            g.Finish();g.Finish();
            Check("Battery break awards Pi exactly one point",g.wins[0]==1&&g.wins[1]==0&&g.page==RivetDirector.Scene.Verdict);
            g.NewSeries();g.local=false;g.StartPractice();
            Check("Practice enters the chase with Pi",g.practice&&g.sim.runner==0&&g.sim.lastStand&&g.NameOf(0)=="PI");
            for(int j=0;j<460&&g.page==RivetDirector.Scene.Fight;j++)g.Step(1f/60);
            Check("Practice hunter tags without scoring",g.page==RivetDirector.Scene.Verdict&&g.Winner==1&&g.wins[1]==0);
            g.Between();Check("Practice retry",g.sim.lastStand&&g.sim.standTime==StandDuration);
            g.NewSeries();Check("Garage leaves practice",!g.practice&&g.page==RivetDirector.Scene.Garage);
            yield return Frame("PiPractice");
            Application.logMessageReceived-=OnLog;
            Record(checks+" checks, "+failures+" failures, "+exceptions+" exceptions");
            Application.Quit(failures+exceptions==0?0:1);
        }
    }
}
#endif
