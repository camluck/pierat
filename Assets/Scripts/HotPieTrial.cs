#if UNITY_STANDALONE || UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using UnityEngine;
using static Regatta.Course;

namespace Regatta
{
    // Run the native player with -batchmode -hotpie-test [-hotpie-capture] [-trial-output <directory>].
    // The test places boats to reproduce encounters. Attacks, contacts, points,
    // cargo spills, boosts and countdowns all use the shipping simulation.
    public sealed class HotPieTrial : MonoBehaviour
    {
        RaceDirector g;
        string report,output;
        bool capture;
        int checks, failures, exceptions;
        const int W=1440,H=810;
        static bool Flag(string name)=>Array.IndexOf(Environment.GetCommandLineArgs(),name)>=0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot(){
            if(!Flag("-hotpie-test"))return;
            var game=FindAnyObjectByType<RaceDirector>();
            if(!game){Debug.LogError("No RaceDirector");Application.Quit(2);return;}
            AudioListener.volume=0;AudioListener.pause=true;game.muted=true;game.sound.Apply();
            var trial=game.gameObject.AddComponent<HotPieTrial>();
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
            string path=Path.Combine(output,"HotPie-"+name+".png");
            File.WriteAllBytes(path,pixels.EncodeToPNG());Record("CAPTURE "+path);
            canvas.renderMode=mode;canvas.worldCamera=old;canvas.planeDistance=distance;
            RenderTexture.active=active;lens.targetTexture=null;Destroy(lens.gameObject);
            RenderTexture.ReleaseTemporary(rt);Destroy(pixels);
        }

        static readonly Vector3 Port=V(-9,-4,.045f);
        void FaceOff(Skiff a,Skiff b,int carried,int rival){
            Place(a,Port,Vector3.forward);
            Place(b,Port+V(3.8f,4.6f),Vector3.left);
            a.Equip(0);b.Equip(0);
            a.cargo=carried;b.cargo=rival;
        }
        IEnumerator Punch(){
            g.testInput=new Helm{fire=true};
            yield return new WaitForSeconds(.092f);
            g.testInput=default;
        }
        static string OutputDirectory(){
            var args=Environment.GetCommandLineArgs();
            int index=Array.IndexOf(args,"-trial-output");
            if(index>=0 && index+1<args.Length && !string.IsNullOrWhiteSpace(args[index+1]) &&
                !args[index+1].StartsWith("-",StringComparison.Ordinal))
                return Directory.CreateDirectory(args[index+1]).FullName;
            return Application.persistentDataPath;
        }
        IEnumerator Run(){
            output=OutputDirectory();
            report=Path.Combine(output,"HotPieTrial.txt");
            File.WriteAllText(report,"Hot Pie standalone regression\n");
            Application.logMessageReceived+=OnLog;
            Time.captureFramerate=60;
            capture=Flag("-hotpie-capture")&&SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null;
            for(int i=0;i<38;i++)yield return null;
            Check("Hot Pie opens as the default match",g.mode==0&&g.hotPie);
            yield return Frame("Home");
            g.muted=true;g.testDrive=true;g.hints=false;
            StartRound(0);
            var a=g.boats[0];var b=g.boats[1];
            Check("120s, moving fish and a starting cheese gun",g.left==120&&g.course.fish.gameObject.activeSelf&&a.weapon==1);
            FaceOff(a,b,4,4);
            yield return new WaitForSeconds(.85f);
            yield return Punch();
            float initial=g.HotLeft(a);
            Check("loaded pilot earns eight seconds by hitting carrier",initial>7.7f&&initial<=8&&a.score==0&&b.hp<100);
            Check("carrier loses cargo on a hit",b.cargo<4&&g.drops.Count>0);
            yield return Frame("Clash");
            yield return new WaitForSeconds(.28f);
            yield return Frame("Heat");
            // Time a jump on the approach. The real boost, airborne helm,
            // fish trigger and scoring then play out uninterrupted.
            Place(a,V(-6,-4,.05f),Vector3.forward);
            Place(b,V(6,10,.05f),Vector3.left);
            g.testInput=new Helm{gas=1,boost=true};
            yield return new WaitForSeconds(.39f);
            yield return Frame("Wake");
            g.testInput.jump=true;
            yield return new WaitForSeconds(.26f);
            Check("jump preserves heat while the countdown runs",a.p.y>1&&g.HotLeft(a)>0&&g.HotLeft(a)<initial);
            yield return Frame("Air");
            int carried=a.cargo;
            float until=g.time+1.8f;
            while(Dist(a.p,g.goal)>16&&g.time<until){carried=a.cargo;yield return null;}
            yield return Frame("Approach");
            while(a.score==0&&g.time<until){carried=a.cargo;yield return null;}
            g.testInput=default;
            Check("fish doubles the actual hot cargo",carried>0&&a.score==carried*2&&g.Bonus(a)==carried);
            Check("delivery clears heat and cargo",a.cargo==0&&g.HotLeft(a)<=0);
            yield return new WaitForSeconds(.08f);
            yield return Frame("Served");
            int earned=a.score;
            Place(a,g.goal+V(2,-5,.05f),Vector3.forward);a.cargo=2;
            yield return new WaitForSeconds(.2f);
            Check("regular delivery does not inherit multiplier",a.score==earned+2&&g.Bonus(a)==carried);
            g.left=.04f;
            for(int i=0;i<32;i++)yield return null;
            Check("clock finishes the round with the correct winner",g.page==Page.Results&&g.winner==0);
            yield return Frame("Results");

            StartRound(0,2,1,1);
            a=g.boats[0];b=g.boats[1];
            Check("restart clears points, heat and bonus",a.score==0&&g.Bonus(a)==0&&g.HotLeft(a)<=0);
            FaceOff(a,b,4,0);
            yield return new WaitForSeconds(.84f);yield return Punch();
            Check("empty rival still takes damage but grants no heat",b.hp<100&&g.HotLeft(a)<=0);
            yield return new WaitForSeconds(.8f);
            FaceOff(a,b,4,5);
            yield return Punch();yield return new WaitForSeconds(.45f);
            Check("both carrying again activates heat on the tub stage",g.HotLeft(a)>0);
            Place(a,V(10,-6,.05f),Vector3.forward);
            Place(b,V(6, -1,.05f),V(.625f,-.781f).normalized);
            b.cmd=new Helm{fire=true};
            yield return new WaitForSeconds(.1f);b.cmd=default;
            Check("counter knocks heat off before delivery",a.hp<100&&g.HotLeft(a)<=0&&g.HotLeft(b)>0);
            yield return Frame("Counter");
            Place(a,V(8,-5,.05f),Vector3.forward);
            Place(b,V(13,2,.05f),Vector3.forward);
            a.rb.linearVelocity=Vector3.forward*16;b.rb.linearVelocity=Vector3.forward*16;
            g.testInput=new Helm{gas=1};b.cmd=new Helm{gas=1};
            yield return new WaitForSeconds(.43f);yield return Frame("Rival");

            StartRound(0,2,2,1);
            a=g.boats[0];b=g.boats[1];
            FaceOff(a,b,4,4);
            yield return new WaitForSeconds(.83f);yield return Punch();
            yield return new WaitForSeconds(.2f);
            Check("split players have independent heat",g.humans==2&&g.views.Length==2&&g.HotLeft(a)>0&&g.HotLeft(b)<=0);
            yield return Frame("Split");
            // Keep both craft stationary away from spawns until heat times out.
            Place(a,V(17,11,.05f),Vector3.forward);Place(b,V(29,8,.05f),Vector3.back);
            Time.timeScale=4;
            yield return new WaitForSeconds(8.1f);
            Time.timeScale=1;
            Check("timer expiry keeps cargo without a multiplier",a.cargo>0&&g.HotLeft(a)<=0&&a.score==0);
            StartRound(1);a=g.boats[0];
            Place(a,g.goal,Vector3.forward);a.cargo=3;
            yield return new WaitForSeconds(.14f);
            Check("solo rush retains single-value delivery",!g.hotPie&&a.score==3&&a.cargo==0);
            StartRound(2);
            Check("circuit keeps its gates",!g.hotPie&&g.race&&g.course.arches[0]);
            g.Home();yield return null;
            StartRound(0,4);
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
