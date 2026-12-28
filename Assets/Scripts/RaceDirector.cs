using UnityEngine;
using System.Collections.Generic;
using static Regatta.Course;
using static UnityEngine.Mathf;

namespace Regatta
{
    public enum Page {Home,Setup,Help,Grid,Run,Pause,Results,Audio,Garage}
    public sealed partial class RaceDirector : MonoBehaviour
    {
        public Handling tune;
        public static string[] crew={"You","Volt","Arc","Neo","Pulse","Echo","Jet","Apex"};
        public static Color[] livery={new Color32(255,196,25,255),new Color32(74,203,255,255),new Color32(79,235,145,255),new Color32(255,106,57,255),new Color32(250,99,177,255),new Color32(191,151,255,255),new Color32(251,56,70,255),new Color32(255,233,144,255)};
        public static string[] modes={"Cargo League","Solo Challenge","Velocity Match","Training"};
        public Flux flux;
        public bool sport=>true;
        public bool ballGame=>mode==2;
        public int model,paint,stripe,number=1;
        public static readonly Color[] finishes={new Color32(30,112,191,255),new Color32(224,52,76,255),new Color32(242,244,247,255),new Color32(36,40,53,255),new Color32(131,86,218,255),new Color32(205,159,71,255)};
        public static readonly string[] finishNames={"COBALT","SCARLET","PORCELAIN","CARBON","ULTRAVIOLET","CHAMPAGNE"};
        public static Color TeamColor(int id)=>((id&1)==0)?new Color32(54,217,255,255):new Color32(255,88,89,255);
        public Page page;
        public Skiff[] boats;
        public TideLook look;
        public Glasshouse glass;
        // A shared set of water coordinates drives the shader, map, spray
        // and physics. Activation is visual, so a following boat can chain too.
        public readonly Vector4[] jets={
            new Vector4(0,-78,4.4f,0), new Vector4(0,65,4.4f,0),
            new Vector4(-59,-88.6f,4.4f,0),new Vector4(59,88.6f,4.4f,0),
            new Vector4(-59,88.6f,4.4f,0),new Vector4(59,-88.6f,4.4f,0),
            new Vector4(-68,-5,4.4f,0),new Vector4(70,-3,4.4f,0),
            new Vector4(-22,25,4.4f,0),new Vector4(24,-16,4.4f,0),
            new Vector4(85,30,4.4f,0),new Vector4(-84,-38,4.4f,0)
        };
        public Juice fx;
        public Soundtrack sound;
        [System.NonSerialized] public Course course;
        [System.NonSerialized] public Chase[] views;
        public int mode=2,size=4,humans=1,crewSize=1,stage,handling=1;
        public bool race=>false;
        public bool rush=>mode==1;
        public bool practice=>mode==3;
        public bool solo=>rush||practice;
        public bool muted,hints=true;
        public float sensitivity=>handling==0?.79f:handling==1?1:1.19f;
        public Vector3 goal=>zones[zone];
        public Vector3 next=>zones[future];
        public Vector3 Target(Skiff b)=>flux?flux.Ball:goal;
        public float time,left,move,bite,countdown;
        public int winner=-1;
        int zone,future,padCount,beat;
        float poll;
        Vector4[] fleet=new Vector4[8];
        GameObject match,foyer;
        Deck ui;

        void Awake(){
            if(!tune)tune=ScriptableObject.CreateInstance<Handling>();
            Time.fixedDeltaTime=1f/120;Time.maximumDeltaTime=.09f;
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLInput.captureAllKeyboardInput=false;
            QualitySettings.vSyncCount=1;Application.targetFrameRate=-1;Application.runInBackground=false;
            QualitySettings.antiAliasing=2;
#else
            QualitySettings.vSyncCount=1;Application.targetFrameRate=120;Application.runInBackground=true;
            QualitySettings.antiAliasing=4;
#endif
            muted=PlayerPrefs.GetInt("Mute",0)==1;handling=PlayerPrefs.GetInt("Rudder",1);
            hints=PlayerPrefs.GetInt("Coach",1)!=0;
            model=Clamp(PlayerPrefs.GetInt("Craft",0),0,2);paint=Clamp(PlayerPrefs.GetInt("Livery",0),0,finishes.Length-1);stripe=Clamp(PlayerPrefs.GetInt("Stripe",0),0,2);number=Clamp(PlayerPrefs.GetInt("Number",1),0,99);
            foyer=new GameObject("Front desk");var c=foyer.AddComponent<Camera>();c.clearFlags=CameraClearFlags.SolidColor;c.cullingMask=0;c.backgroundColor=new Color(.028f,.06f,.14f);foyer.AddComponent<AudioListener>();
            sound=gameObject.AddComponent<Soundtrack>();sound.Init(this);
            ui=gameObject.AddComponent<Deck>();ui.Init(this);SetPage(Page.Home);
            if(System.Array.Exists(System.Environment.GetCommandLineArgs(),a=>a=="-velocity-test"))gameObject.AddComponent<VectorTrial>().Begin(this);
        }
        public void Save(){
            sound.Apply();
            PlayerPrefs.SetInt("Craft",model);PlayerPrefs.SetInt("Livery",paint);PlayerPrefs.SetInt("Stripe",stripe);PlayerPrefs.SetInt("Number",number);
            PlayerPrefs.SetInt("Mute",muted?1:0);PlayerPrefs.SetInt("Rudder",handling);PlayerPrefs.SetInt("Coach",hints?1:0);PlayerPrefs.Save();
        }
        public void SetPage(Page p){
            page=p;Time.timeScale=p==Page.Run?1:0;
            Cursor.visible=p!=Page.Run&&p!=Page.Grid;
            sound.Apply();
            ui.Open(p);
        }
        void OnDestroy(){Time.timeScale=1;Cursor.visible=true;}
        void Release(){
            if(match){sound.End(fx);match.SetActive(false);course.Dispose();Destroy(match);fx=null;flux=null;}
            drops.Clear();shots.Clear();System.Array.Clear(ramAgain,0,64);foyer.SetActive(true);
        }
        public void Home(){Release();SetPage(Page.Home);}
        public void StartGame(){
            Release();foyer.SetActive(false);
            time=0;zone=0;future=Random.Range(1,8);move=45;bite=0;winner=-1;
            left=rush?60:120;countdown=practice?.62f:2.75f;beat=4;
            humans=solo?1:crewSize;
            match=new GameObject("VELOCITY • Meridian Arena");
            look=match.AddComponent<TideLook>();look.Initialize(false);look.Field(ballGame);
            fx=match.AddComponent<Juice>();fx.Initialize(look.Solid,look.Foam);
            sound.Begin(fx);
            course=new Course(match.transform,look,false,false,tune,true,ballGame);
            glass=null;
            glass=match.AddComponent<Glasshouse>();glass.Initialize();
            for(int j=0;j<jets.Length;j++)jets[j].w=0;
            look.Jets(jets);
            match.AddComponent<JetSpray>().Initialize(look.Solid,look.Foam,jets);
            match.AddComponent<RailArt>().Initialize(look.Solid);

            boats=new Skiff[solo?1:size];views=new Chase[humans];
            for(int i=0;i<boats.Length;i++){
                var go=new GameObject();go.transform.SetParent(match.transform,false);
                var b=boats[i]=go.AddComponent<Skiff>();b.Init(this,i);
                if(i<humans)views[i]=new Chase(match.transform,i,humans);
            }
            views[0].cam.gameObject.AddComponent<AudioListener>();
            if(ballGame){flux=match.AddComponent<Flux>();flux.Init(this);}
            Physics.SyncTransforms();
            SetPage(Page.Grid);
        }
        void Update(){
            if(Time.unscaledTime>poll){padCount=0;foreach(var n in Input.GetJoystickNames())if(!string.IsNullOrEmpty(n))padCount++;poll=Time.unscaledTime+1;}
#if !UNITY_WEBGL || UNITY_EDITOR
            if(JetCheck()||RailCheck()||BoundaryCheck()||ImpactCheck()||TrialUpdate())return;
#endif
            if(page!=Page.Grid&&page!=Page.Run){ui.Navigate();return;}
            if(Input.GetKeyDown(KeyCode.Escape)||Input.GetKeyDown(KeyCode.P)||Input.GetKeyDown(KeyCode.JoystickButton7)){
                SetPage(Page.Pause);sound.Navigate(-1);return;
            }
            if(Input.GetKeyDown(KeyCode.H)){hints=!hints;Save();}
            if(humans==1&&Input.GetKeyDown(KeyCode.M)){muted=!muted;Save();sound.Navigate(2);}
            if(practice&&Input.GetKeyDown(KeyCode.R)){if(flux)flux.ResetPractice();else boats[0].Spawn();}
            for(int i=0;i<humans;i++){
                var b=boats[i];int pad=padCount==1&&humans==2?i-1:i<padCount?i:-1;
                b.cmd=Helm.Read(i,pad,b.cmd.jump);
                if(Input.GetKeyDown(i==0?KeyCode.V:KeyCode.J)||(pad>=0&&Input.GetKeyDown((KeyCode)((int)KeyCode.Joystick1Button8+pad*20))))b.lockCam=!b.lockCam;
                if(i==0&&!ballGame)for(int w=0;w<6;w++)if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+w)))b.Equip(w);
            }
            if(page==Page.Grid){
                countdown-=Min(.05f,Time.unscaledDeltaTime);int tick=CeilToInt(countdown);
                if(beat!=tick&&tick>0){beat=tick;fx.Pop("count",boats[0].p,0);}
                if(countdown<=0){fx.Pop("go",boats[0].p,0);SetPage(Page.Run);}
            }
        }
        void OnApplicationFocus(bool focused){
            if(!focused&&page==Page.Run&&!testDrive)SetPage(Page.Pause);
        }
        [System.NonSerialized] public bool testDrive;
        [System.NonSerialized] public Helm testInput;
        void FixedUpdate(){
            if(page!=Page.Run)return;
            float dt=Time.fixedDeltaTime;time+=dt;
            if(flux){if(testDrive){boats[0].cmd=testInput;testInput.jump=false;}
                for(int j=0;j<jets.Length;j++)if(jets[j].w>0)jets[j].w=Max(0,jets[j].w-dt/.85f);
                if(flux.Step(dt)){fx.Pop(winner==0?"win":"lose",boats[0].p,0);SetPage(Page.Results);}return;}
            if(!race&&!practice){left=Max(0,left-dt);if(left==0){Finish();return;}}
            if(!race){
                bite=Max(0,bite-dt*2.8f);move-=dt;
                if(move<=0){
                    zone=future;future=(zone+Random.Range(1,8))%8;move+=45;fx.Pop("move",goal);
                    foreach(var b in boats)b.Say("DELIVERY PORT RELOCATED",1.35f);
                }
            }
            if(testDrive){boats[0].cmd=testInput;testInput.jump=false;}
            for(int j=0;j<jets.Length;j++)if(jets[j].w>0)jets[j].w=Max(0,jets[j].w-dt/.85f);
            foreach(var b in boats)b.Drive(dt);
            foreach(var item in course.items){
                if(item.due>time)continue;
                if(!item.tr.gameObject.activeSelf)item.tr.gameObject.SetActive(true);
                foreach(var b in boats){
                    if(b.dead>0||b.p.y>5.3f||Dist(item.p,b.p)>3.3f)continue;
                    if(item.kind==-1){
                        if(b.cargo>=6)continue;
                        Collect(b,false);
                    }else{
                        b.rack|=1<<item.kind;b.Equip(item.kind);b.Say(Skiff.mounts[item.kind]+"!",1.3f);
                        fx.Pop("crate",item.p,b.id);item.kind=(item.kind+1)%5+1;
                    }
                    item.tr.gameObject.SetActive(false);item.due=time+(item.kind<0?10:12);break;
                }
            }
            Ordnance(dt);
            foreach(var b in boats){
                if(b.dead>0)continue;
                if(!race&&b.cargo>0&&Dist(goal,b.p)<range){
                    int value=b.cargo;b.score+=value;b.best=Max(b.best,value);b.bleed=b.cargo=0;
                    b.hp=Min(100,b.hp+value*4);bite=1;fx.Pop("bank",b.p+Vector3.up,b.id);b.Say("+"+value+"  DELIVERED",1.4f);
                    if(rush&&b.score>=25){Finish();return;}
                }else if(race&&AtGate(b)){
                    b.passed++;b.score=b.passed;fx.Pop("bank",b.p,b.id);
                    if(b.passed==18){winner=b.id;Finish();return;}
                    b.Say(b.passed==9?"Final lap!":"Gate "+((b.passed-1)%9+1)+" / 9",.8f);
                }
            }
        }
        static bool AtGate(Skiff b){
            var axis=GateDir(b.nextGate);
            var d=b.p-gates[b.nextGate];
            float z=Vector3.Dot(d,axis);
            // Require the bow to enter the actual opening, rather than banking
            // a checkpoint beside a post while sailing away from the course.
            return Abs(z)<1.22f&&Abs(Vector3.Dot(d,Vector3.Cross(Vector3.up,axis)))<6.74f
                &&d.y<6.55f&&Vector3.Dot(axis,b.rb.linearVelocity)>0;
        }
        void Finish(){
            if(!race){
                int top=-1;
                foreach(var b in boats)if(b.score>top){top=b.score;winner=b.id;}else if(b.score==top)winner=-1;
                if(rush&&top<25)winner=-2;
            }
            fx.Pop(winner>=0&&winner<humans?"win":"lose",boats[0].p,0);SetPage(Page.Results);
        }
        void Collect(Skiff b,bool theft){
            b.cargo++;b.bleed=0;
            if(theft){b.stolen++;b.Say("CARGO RECOVERED",.72f);}else if(b.cargo==6)b.Say("FULL PAYLOAD",1);
            fx.Pop("pie",b.p+Vector3.up,b.id);
        }
        void LateUpdate(){
            if(page==Page.Run||page==Page.Grid){
                float dt=Min(.045f,Time.unscaledDeltaTime);
                for(int i=0;i<8;i++){
                    if(i<boats.Length){
                        var b=boats[i];b.Paint();var pos=b.transform.position;
                        fleet[i]=new Vector4(pos.x,pos.z,b.dead>0||pos.y>1?-1:b.speed,Atan2(b.f.x,b.f.z));
                        if(i<humans)views[i].Follow(b,Target(b),dt);
                    }else fleet[i]=new Vector4(0,0,-1,0);
                }
                look.Jets(jets);look.Pilots(fleet);look.Goal(Target(boats[0]),flux?0:race?0:range);
                if(flux){ui.Paint();return;}
                if(!race){
                    course.fish.position=goal+Vector3.up*(.085f*Sin(time*2.8f));
                    course.fish.rotation=Yaw(time*8);
                    course.forecast.gameObject.SetActive(move<=6);course.forecast.position=next+Vector3.up*.16f;
                    course.forecast.localScale=Vector3.one*(1+.1f*Sin(time*7));
                }else for(int i=0;i<9;i++){
                    bool on=boats[0].nextGate==i;
                    course.lit[i].gameObject.SetActive(on);course.arches[i].gameObject.SetActive(!on);
                }
                int k=0;
                foreach(var it in course.items){
                    float phase=time*3.6f+k++*.92f;
                    if(it.due>time)continue;
                    it.tr.SetPositionAndRotation(it.p+Vector3.up*(.79f+.18f*Sin(phase)),Quaternion.Euler(0,time*59+k*51,Sin(phase)*7));
                }
            }
            ui.Paint();
        }
    }
}
