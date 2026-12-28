using System;
using System.Collections;
using System.IO;
using UnityEngine;
namespace Regatta {
    // A real standalone-player run. Inputs and placement arrange repeatable
    // encounters; the game physics, pickups, ramming, drops and scoring run normally.
    public sealed class VectorTrial:MonoBehaviour {
        RaceDirector g;int checks,failed,exceptions;string output;
        public void Begin(RaceDirector game){g=game;output=Path.Combine(Application.persistentDataPath,"VelocityTrial.txt");File.WriteAllText(output,"VELOCITY standalone regression\n");Application.logMessageReceived+=CaptureError;StartCoroutine(Run());}
        void CaptureError(string message,string stack,LogType type){if(type==LogType.Exception)exceptions++;}
        void Assert(string name,bool ok){checks++;if(!ok)failed++;string line=(ok?"PASS ":"FAIL ")+name;Debug.Log(line);File.AppendAllText(output,line+Environment.NewLine);}
        static void Warp(Skiff b,Vector3 p,Vector3 heading,Vector3 velocity){b.rb.isKinematic=false;b.rb.position=p;b.rb.rotation=Quaternion.LookRotation(heading);b.transform.SetPositionAndRotation(p,b.rb.rotation);b.rb.linearVelocity=velocity;b.rb.angularVelocity=Vector3.zero;b.guard=0;b.f=heading;b.snap=true;Physics.SyncTransforms();}
        IEnumerator Pause(float t){yield return new WaitForSecondsRealtime(t);}
        IEnumerator Capture(string name){
            if(!System.Array.Exists(System.Environment.GetCommandLineArgs(),a=>a=="-velocity-capture")||SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)yield break;
            Camera camera=null;
            if(g.page==Page.Run||g.page==Page.Grid)camera=g.views[0].cam;
            else foreach(var c in FindObjectsByType<Camera>(FindObjectsSortMode.None))if(c.gameObject.name=="Front desk"){camera=c;break;}
            var canvas=FindFirstObjectByType<Canvas>();
            if(!camera||!canvas)yield break;
            var rt=new RenderTexture(1440,810,24,RenderTextureFormat.ARGB32){name="Vector QA capture",antiAliasing=1};
            rt.Create();
            var oldTarget=camera.targetTexture;var oldRect=camera.rect;float oldAspect=camera.aspect;int mask=camera.cullingMask;
            var oldMode=canvas.renderMode;var oldCam=canvas.worldCamera;float oldDistance=canvas.planeDistance;
            camera.targetTexture=rt;camera.rect=new Rect(0,0,1,1);camera.aspect=1440f/810;camera.cullingMask|=1<<canvas.gameObject.layer;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            yield return Pause(.1f);
            Canvas.ForceUpdateCanvases();camera.Render();
            var active=RenderTexture.active;RenderTexture.active=rt;
            var shot=new Texture2D(1440,810,TextureFormat.RGB24,false);shot.ReadPixels(new Rect(0,0,1440,810),0,0);shot.Apply();
            string file=Path.Combine(Application.persistentDataPath,name+".png");File.WriteAllBytes(file,shot.EncodeToPNG());Debug.Log("CAPTURE "+file);
            RenderTexture.active=active;Destroy(shot);
            canvas.renderMode=oldMode;canvas.worldCamera=oldCam;canvas.planeDistance=oldDistance;
            camera.targetTexture=oldTarget;camera.rect=oldRect;camera.aspect=oldAspect;camera.cullingMask=mask;
            rt.Release();Destroy(rt);
        }
        IEnumerator Run(){
            yield return Pause(.45f);Assert("Velocity opens with team ball game as flagship",g.mode==2&&g.ballGame);yield return Capture("Velocity-Home");g.SetPage(Page.Garage);yield return Pause(.4f);yield return Capture("Velocity-Garage");g.testDrive=true;g.muted=true;g.size=2;g.crewSize=1;g.mode=0;g.model=0;
            g.StartGame();g.SetPage(Page.Run);yield return Pause(.35f);
            Assert("cargo match has real colliders, two crafts and no orb",g.boats.Length==2&&g.course.items.Count>50&&!g.flux&&g.boats[0].rb&&g.boats[0].rig.name=="RIFT");
            yield return Capture("Velocity-Cargo");
            var a=g.boats[0];var b=g.boats[1];b.bot=null;b.cmd=new Helm();g.testInput=new Helm();
            var item=g.course.items.Find(i=>i.kind<0);int cargo=a.cargo;Warp(a,item.p+Vector3.up*.07f,Vector3.forward,Vector3.zero);
            yield return Pause(.35f);Assert("actual pickup equips visible cell",a.cargo>cargo);yield return Capture("Velocity-Loaded");
            var module=g.course.items.Find(i=>i.kind>=0);int rack=a.rack;Warp(a,module.p+Vector3.up*.07f,Vector3.forward,Vector3.zero);
            yield return Pause(.26f);Assert("actual power module changes equipment",a.rack!=rack&&a.weapon!=0);
            a.cargo=0;b.cargo=3;
            Vector3 origin=new Vector3(12,.07f,-63);
            Warp(a,origin,Vector3.forward,Vector3.forward*32);Warp(b,origin+Vector3.forward*6,-Vector3.forward,Vector3.zero);
            yield return Pause(.67f);Assert("ram damage is produced by real rigidbody collision",b.hp<100&&a.hits>0);
            Assert("meaningful ram produces loose physical cargo",b.cargo<3&&g.drops.Count>0);
            if(g.drops.Count>0){var drop=g.drops[0];int before=a.cargo;Warp(a,drop.body.position,Vector3.forward,Vector3.zero);yield return Pause(.35f);Assert("rival can recover ejected cargo",a.cargo>before&&a.stolen>0);}
            else Assert("rival can recover ejected cargo",false);
            int oldScore=a.score;int carry=a.cargo;if(carry==0){a.cargo=1;carry=1;}
            Warp(a,g.goal+Vector3.up*.07f,Vector3.forward,Vector3.zero);yield return Pause(.35f);
            Assert("delivery zone banks entire payload exactly once",a.score==oldScore+carry&&a.cargo==0);
            Assert("fixed step is 120 Hz",Mathf.Abs(Time.fixedDeltaTime-1f/120)<.000001f);
            g.Home();g.model=1;g.paint=4;g.stripe=2;g.number=27;g.mode=2;g.size=2;g.StartGame();g.SetPage(Page.Run);
            yield return Pause(.25f);Assert("orb mode isolated from cargo rules",g.flux&&g.course.items.Count==0&&g.boats[0].rig.name=="TALON");
            yield return Capture("Velocity-Orb");
            Assert("second hull has non-empty mesh",g.boats[0].rig.GetComponent<MeshFilter>().sharedMesh.vertexCount>1000);
            g.boats[1].bot=null;g.testInput=new Helm();
            var pilot=g.boats[0];
            g.flux.PlaceTest(new Vector3(0,2.35f,0),Vector3.zero);
            Warp(pilot,new Vector3(0,.07f,-13),Vector3.forward,Vector3.forward*32);
            Warp(g.boats[1],new Vector3(45,.07f,35),Vector3.right,Vector3.zero);
            g.testInput=new Helm{gas=1,boost=true};
            yield return Pause(.6f);
            Assert("boosting expends real fuel",pilot.fuel<99);
            Assert("physical hull contact registers touch credit and drives ball",g.flux.Touches[0]>0&&g.flux.Velocity.magnitude>2);
            yield return Capture("Velocity-Contact");
            g.testInput=new Helm();
            // Actual ball crosses the scoring plane under rigidbody integration.
            g.flux.PlaceTest(new Vector3(0,Flux.Radius,Flux.GoalZ-3),Vector3.forward*34);yield return Pause(.45f);
            Assert("orb goal scores exactly once for attacking cyan",g.flux.Score[0]==1&&g.flux.Score[1]==0);
            yield return Pause(3.8f);
            Assert("goal resets ball and starts next kickoff",g.flux.Score[0]==1&&Mathf.Abs(g.flux.Ball.z)<20);
            g.flux.PlaceTest(new Vector3(0,Flux.Radius,-Flux.GoalZ+3),-Vector3.forward*34);yield return Pause(.45f);
            Assert("opponent goal scores distinctly",g.flux.Score[1]==1&&g.flux.Score[0]==1);
            g.Home();g.model=2;g.mode=0;g.StartGame();g.SetPage(Page.Grid);yield return Pause(.35f);
            Assert("third selectable hull renders non-empty mesh",g.boats[0].rig.name=="KRAKEN"&&g.boats[0].rig.GetComponent<MeshFilter>().sharedMesh.vertexCount>1000);
            g.Home();g.testDrive=false;yield return Pause(.15f);Assert("no runtime exceptions across tested menus and matches",exceptions==0);Application.logMessageReceived-=CaptureError;
            File.AppendAllText(output,$"RESULT {checks-failed}/{checks} passed, {failed} failed"+Environment.NewLine);
            Debug.Log($"VELOCITY TESTS {checks-failed}/{checks} PASSED; output {output}");Application.Quit(failed==0?0:1);
        }
    }
}
