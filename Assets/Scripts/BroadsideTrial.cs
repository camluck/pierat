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
    public sealed class BroadsideTrial : MonoBehaviour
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
            bool home=g.page==Page.Home;
            var pixels=new Texture2D(W,H,TextureFormat.RGB24,false);
            var active=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(W,H,24,RenderTextureFormat.ARGB32);
            int count=home?1:g.humans;
            for(int i=0;i<count;i++){
                Camera eye=home?GameObject.Find("Front desk").GetComponent<Camera>():g.views[i].cam;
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
                if(view&&!opened&&g.time>.88f){opened=true;yield return Frame("Launch");}
                if(view&&!route&&g.time>2.65f){route=true;yield return Frame("Approach");}
                if(view&&!pass&&g.time>5.48f){pass=true;yield return Frame("Crossing");}
                yield return null;
            }
            Time.timeScale=1;
            Record($"OPEN boats={count} map={map} boost={boost} gap={gap:F1} hits4.4={early} first={first:F2} pilotDamage={player:F2}");
            Check("room to choose a line before combat",early==0&&(first<0||first>4.4f)&&(player<0||player>4.4f));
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
            Check("no exceptions",exceptions==0);
            Record($"RESULT {checks-failures}/{checks} passed, {failures} failed");
            Application.logMessageReceived-=OnLog;
            Application.Quit(failures==0?0:1);
        }
    }
}
#endif
