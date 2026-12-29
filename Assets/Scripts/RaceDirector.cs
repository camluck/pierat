using UnityEngine;
using System.Collections.Generic;
using static Regatta.Course;
using static UnityEngine.Mathf;

namespace Regatta
{
    public enum Page {Home,Setup,Help,Grid,Run,Pause,Results,Audio}
    public sealed partial class RaceDirector : MonoBehaviour
    {
        public Handling tune;
        public static string[] crew={"You","Skiff","Pickle","Scamp","Jelly","Miso","Blitz","Toast"};
        public static Color[] livery={new Color32(255,196,25,255),new Color32(74,203,255,255),new Color32(79,235,145,255),new Color32(255,106,57,255),new Color32(250,99,177,255),new Color32(191,151,255,255),new Color32(251,56,70,255),new Color32(255,233,144,255)};
        public static string[] modes={"Bot Brawl","Solo Rush","Circuit","Free Play","Broadside"};
        public Page page;
        public Skiff[] boats;
        public TideLook look;
        public Glasshouse glass;
        // A shared set of water coordinates drives the shader, map, spray
        // and physics. Activation is visual, so a following boat can chain too.
        [System.NonSerialized] public Vector4[] jets;
        readonly Vector4[] classicJets={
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
        public int mode,size=4,humans=1,crewSize=1,stage,handling=1;
        public bool broadside=>mode==4;
        public bool race=>mode==2;
        public bool rush=>mode==1;
        public bool practice=>mode==3;
        public bool solo=>rush||practice||freeRide;
        public bool muted,hints=true;
        bool sessionMute;
        public float sensitivity=>handling==0?.79f:handling==1?1:1.19f;
        public Vector3 goal=>pieRun?shoal:zones[zone];
        public Vector3 next=>pieRun?lead:zones[future];
        public Vector3 Target(Skiff b)=>freeRide?b.p+b.f*20:pieRun?goal:broadside?Rival(b):race?gates[b.nextGate]:goal;
        public float time,left,move,bite,countdown;
        float dive;
        public int winner=-1;
        int zone,future,padCount,beat;
        float poll;
        Vector4[] fleet=new Vector4[8];
        GameObject match,foyer;
        Deck ui;

        void Awake(){
            mode=4;size=6;
            if(!tune)tune=ScriptableObject.CreateInstance<Handling>();
            Time.fixedDeltaTime=1f/120;Time.maximumDeltaTime=.09f;
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLInput.captureAllKeyboardInput=false;
            QualitySettings.vSyncCount=1;Application.targetFrameRate=-1;Application.runInBackground=true;
            QualitySettings.antiAliasing=2;
#else
            QualitySettings.vSyncCount=1;Application.targetFrameRate=120;Application.runInBackground=true;
            QualitySettings.antiAliasing=4;
#endif
            // A quiet preview must not overwrite this device's audio preferences.
#if UNITY_WEBGL && !UNITY_EDITOR
            string source=(Application.absoluteURL??"").Split('#')[0];
            int mark=source.IndexOf('?');
            if(mark>=0)foreach(var option in source.Substring(mark+1).Split('&')){
                if(option=="mute=1")sessionMute=true;
                if(option=="mode=free-ride")rule=FreeRule;
                if(option=="mode=team-pie-run")rule=TeamRule;
                if(option=="mode=pie-run")rule=PieRule;
            }
#endif
            muted=sessionMute||PlayerPrefs.GetInt("Mute",0)==1;handling=PlayerPrefs.GetInt("Rudder",1);
            hints=PlayerPrefs.GetInt("Coach",1)!=0;
            foyer=new GameObject("Front desk");var c=foyer.AddComponent<Camera>();c.clearFlags=CameraClearFlags.SolidColor;c.cullingMask=0;c.backgroundColor=new Color(.028f,.06f,.14f);foyer.AddComponent<AudioListener>();
            sound=gameObject.AddComponent<Soundtrack>();sound.Init(this);
            ui=gameObject.AddComponent<Deck>();ui.Init(this);SetPage(Page.Home);TryParty(false);
        }
        public void Save(){
            sound.Apply();
            if(!sessionMute)PlayerPrefs.SetInt("Mute",muted?1:0);
            PlayerPrefs.SetInt("Rudder",handling);PlayerPrefs.SetInt("Coach",hints?1:0);PlayerPrefs.Save();
        }
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern void PieRat_ShowControls(int combat,int page,int onlineRoom);
#endif
        bool menuClick;
        public void SetPage(Page p){
#if UNITY_WEBGL && !UNITY_EDITOR
            PieRat_ShowControls(teamRun?3:freeRide?2:broadside?1:0,(int)p,online?1:0);
#endif
            if(p==Page.Grid||p==Page.Run&&page==Page.Pause)menuClick=Input.GetMouseButton(0);
            if(p!=Page.Run||page==Page.Pause)ResetPointer();
            if(broadside&&p!=Page.Run&&boats!=null)
                foreach(var b in boats)if(b)b.ClearInput();
            page=p;Time.timeScale=p==Page.Run?1:0;
            Cursor.visible=p!=Page.Run&&p!=Page.Grid;
            sound.Apply();
            ui.Open(p);
        }
        void OnDestroy(){Time.timeScale=1;Cursor.visible=true;}
        void Release(){
            if(match){sound.End(fx);match.SetActive(false);course.Dispose();Destroy(match);fx=null;}
            feeding=null;relays.Clear();drops.Clear();shots.Clear();flights.Clear();System.Array.Clear(ramAgain,0,64);System.Array.Clear(pressures,0,64);foyer.SetActive(true);
        }
        public void Home(){Release();SetPage(Page.Home);}
        public void StartGame(){
            Release();foyer.SetActive(false);
            if(teamRun){size=Clamp((size+1)/2,2,4)*2;ResetTeams();}
            Course.SelectLayout(broadside,stage);
            jets=broadside?battleJets:classicJets;
            time=dive=0;zone=0;future=Random.Range(1,8);move=45;bite=0;winner=-1;
            left=broadside?90:rush?60:120;countdown=freeRide?0:practice?.62f:2.75f;beat=4;
            humans=solo?1:crewSize;
            match=new GameObject(MapNames[stage]);
            look=match.AddComponent<TideLook>();look.Initialize(stage==1);
            fx=match.AddComponent<Juice>();fx.viewer=Viewer;fx.Initialize(look.Solid,look.Foam);
            if(broadside)fx.tracers=shots;
            sound.Begin(fx);
            course=new Course(match.transform,look,stage==1,race,tune);
            glass=null;
            if(stage==0){glass=match.AddComponent<Glasshouse>();glass.Initialize();match.AddComponent<Festival>().Initialize(look.Solid);}
            else if(stage==1)Porcelain.Build(match.transform,look.Solid);
            BreakerTrim.Build(match.transform,look.Solid);
            for(int j=0;j<jets.Length;j++)jets[j].w=0;
            look.Jets(jets);
            match.AddComponent<JetSpray>().Initialize(look.Solid,look.Foam,jets);
            match.AddComponent<RailArt>().Initialize(look.Solid);
            match.AddComponent<Seabreeze>().Initialize(look.Solid,stage==1);
            boats=new Skiff[solo?1:size];views=new Chase[humans];
            for(int i=0;i<boats.Length;i++){
                var go=new GameObject();go.transform.SetParent(match.transform,false);
                var b=boats[i]=go.AddComponent<Skiff>();b.Init(this,i);
                if(i<humans)views[i]=new Chase(match.transform,i,humans);
            }
            if(broadside)StartBroadside();
            if(teamRun)PaintTeams();
            if(online)PrepareFleet();
            views[0].cam.gameObject.AddComponent<AudioListener>();
            Physics.SyncTransforms();
            SetPage(Page.Grid);
        }
        void Update(){
            if(Time.unscaledTime>poll){padCount=0;foreach(var n in Input.GetJoystickNames())if(!string.IsNullOrEmpty(n))padCount++;poll=Time.unscaledTime+1;}
#if !UNITY_WEBGL || UNITY_EDITOR
            if(JetCheck()||RailCheck()||BoundaryCheck()||ImpactCheck()||TrialUpdate())return;
#endif
            if(PumpParty())return;
            if(page!=Page.Grid&&page!=Page.Run){ui.Navigate();return;}
            if(Input.GetKeyDown(KeyCode.Escape)||Input.GetKeyDown(KeyCode.P)||Input.GetKeyDown(KeyCode.JoystickButton7)){
                if(online){
                    partyQuit=!partyQuit;
                    boats[Viewer].ClearInput();ResetPointer();
                }else {SetPage(Page.Pause);sound.Navigate(-1);return;}
            }
            if(partyQuit&&Input.GetKeyDown(KeyCode.Return)){
                Publish("L");return;
            }
            if(Input.GetKeyDown(KeyCode.H)){hints=!hints;Save();}
            if(humans==1&&Input.GetKeyDown(KeyCode.M)){muted=!muted;Save();sound.Navigate(2);}
            if(practice&&Input.GetKeyDown(KeyCode.R))boats[0].Spawn();
            if(freeRide&&Input.GetKeyDown(KeyCode.R)){boats[0].Spawn(false);OpenDrive();}
            if(!Input.GetMouseButton(0)||Input.GetMouseButtonDown(0))menuClick=false;
            for(int i=0;i<humans;i++){
                var b=boats[i+Viewer];int pad=padCount==1&&humans==2?i-1:i<padCount?i:-1;
                if(i==0&&testDrive&&page==Page.Run)continue;
                var input=Helm.Read(i,pad,!replica&&b.cmd.jump,broadside);
                if(freeRide){input.shoot=input.shootDown=input.pie=input.fire=input.fireDown=false;input.change=0;}
                else if(i==0&&broadside)ReadPointer(b,ref input);
                if(online&&(partyQuit||!Application.isFocused))input=default;
                if(!replica&&broadside&&page==Page.Run)b.ApplyInput(input);
                else b.cmd=input;
                if(Input.GetKeyDown(i==0?KeyCode.V:KeyCode.J)||(pad>=0&&Input.GetKeyDown((KeyCode)((int)KeyCode.Joystick1Button8+pad*20))))b.lockCam=!freeRide&&!b.lockCam;
                int equip=-1;
                if(i==0&&!partyQuit&&!freeRide)for(int w=0;w<6;w++)if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+w)))equip=w;
                if(replica){if(page==Page.Run)SendHelm(b,equip);return;}
                if(equip>=0)b.Equip(equip);
            }
            if(page==Page.Grid){
                countdown-=Min(.05f,Time.unscaledDeltaTime);int tick=CeilToInt(countdown);
                if(beat!=tick&&tick>0){beat=tick;fx.Pop("count",boats[0].p,0);}
                if(countdown<=0){fx.Pop("go",boats[0].p,0);SetPage(Page.Run);}
            }
        }
        void OnApplicationFocus(bool focused){
            if(!focused&&online&&boats!=null)boats[Viewer].ClearInput();
            if(!online&&!focused&&page==Page.Run&&!testDrive)SetPage(Page.Pause);
        }
        [System.NonSerialized] public bool testDrive;
        [System.NonSerialized] public Helm testInput;
        void FixedUpdate(){
            if(replica||page!=Page.Run)return;
            float dt=Time.fixedDeltaTime;time+=dt;
            if(!race&&!practice&&!freeRide){left=Max(0,left-dt);if(left==0){Finish();return;}}
            if(pieRun){Swim();bite=Max(0,bite-dt/.6f);}
            else if(!race&&!broadside){
                bite=Max(0,bite-dt*2.8f);move-=dt;
                if(move<=0){
                    zone=future;future=(zone+Random.Range(1,8))%8;move+=45;fx.Pop("move",goal);
                    foreach(var b in boats)b.Say("Fish moved!",1.35f);
                }
            }
            if(testDrive){boats[0].cmd=testInput;testInput.jump=testInput.pass=false;}
            for(int j=0;j<jets.Length;j++)if(jets[j].w>0)jets[j].w=Max(0,jets[j].w-dt/.85f);
            foreach(var b in boats)b.Drive(dt);
            if(broadside){TickUndertow(dt);TickFling(dt);TickPorts();TickParty(dt);}
            if(freeRide)return;
            foreach(var item in course.items){
                if(item.due>time)continue;
                if(!item.tr.gameObject.activeSelf)item.tr.gameObject.SetActive(true);
                foreach(var b in boats){
                    if(b.dead>0||b.p.y>5.3f||Dist(item.p,b.p)>3.3f)continue;
                    if(item.kind==-1){
                        if(b.cargo>=(broadside?3:6))continue;
                        Collect(b,false);
                    }else{
                        b.rack|=1<<item.kind;b.Equip(item.kind);b.Say(Skiff.mounts[item.kind]+"!",1.3f);
                        fx.Pop("crate",item.p,b.id);item.kind=(item.kind+1)%5+1;
                    }
                    item.tr.gameObject.SetActive(false);item.due=time+(broadside?6:item.kind<0?10:12);break;
                }
            }
            Ordnance(dt);
            if(teamRun)TickRelays();
            if(pieRun)BankPies();
            if(broadside)return;
            foreach(var b in boats){
                if(b.dead>0)continue;
                if(!race&&b.cargo>0&&Dist(goal,b.p)<range){
                    int value=b.cargo;b.score+=value;b.best=Max(b.best,value);b.bleed=b.cargo=0;
                    b.hp=Min(100,b.hp+value*4);bite=1;fx.Pop("bank",b.p+Vector3.up,b.id);b.Say("+"+value+"  Served!",1.4f);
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
            if(teamRun){
                int delta=TeamScore(0)-TeamScore(1);
                winner=delta==0?-1:delta>0?0:1;
            }else if(!race){
                int top=-1;
                foreach(var b in boats)if(b.score>top){top=b.score;winner=b.id;}else if(b.score==top)winner=-1;
                if(rush&&top<25)winner=-2;
            }
            fx.Pop((teamRun?winner==Team(0):winner>=0&&winner<humans)?"win":"lose",boats[0].p,0);SetPage(Page.Results);
            if(online)SendResults();
        }
        void Collect(Skiff b,bool theft){
            b.cargo++;b.bleed=0;
            if(pieRun){
                if(theft)b.stolen++;
                b.Say(b.cargo==3?"Full tray!   Feed the fish":(theft?"Stolen!   ":"")+b.cargo+" / 3 pies",.8f);
            }else if(broadside){if(theft)b.stolen++;if(b.cargo==3)b.Say("Pies loaded",.55f);}
            else if(theft){b.stolen++;b.Say("Pie stolen!",.72f);}else if(b.cargo==6)b.Say("Full load!",1);
            fx.Pop("pie",b.p+Vector3.up,b.id);
        }
        void LateUpdate(){
            if(partyOpen)return;
            if(online)UpdateFleet();
            if(page==Page.Run||page==Page.Grid){
                float dt=Min(.045f,Time.unscaledDeltaTime);
                for(int i=0;i<8;i++){
                    if(i<boats.Length){
                        var b=boats[i];var pos=b.transform.position;
                        fleet[i]=new Vector4(pos.x,pos.z,b.dead>0||pos.y>1?-1:b.speed,Atan2(b.f.x,b.f.z));
                        if(i>=Viewer&&i<Viewer+humans){
                            views[i-Viewer].Follow(b,Target(b),dt);
                            if(broadside&&!freeRide&&page==Page.Run&&b.dead<=0)b.sight=ResolveAim(b,Pointer(b));
                        }
                        b.Paint();
                    }else fleet[i]=new Vector4(0,0,-1,0);
                }
                if(broadside){ports.Paint(this);PaintParty();}
                look.Jets(jets);look.Pilots(fleet);look.Goal(Target(boats[Viewer]),race||broadside&&!pieRun?0:range);
                if(pieRun)PaintFeeding(dt);
                else if(!race&&!broadside){
                    float close=999;
                    for(int i=0;i<humans;i++)close=Min(close,Dist(goal,boats[i].p));
                    // Dive under a scoring pass until the lens clears the crown. The
                    // chase rig keeps its normal path as the boat exits the ring.
                    float submerge=1-SmoothStep(0,1,(close-3.5f)/6.5f);
                    for(int i=0;i<humans;i++){
                        Vector3 origin=boats[i].p;
                        Vector3 sight=Course.Flat(views[i].cam.transform.position-origin);
                        float along=Vector3.Dot(goal-origin,sight)/Max(.01f,sight.sqrMagnitude);
                        if(along>0){
                            float d=Dist(goal,origin+sight*Clamp01(along));
                            submerge=Max(submerge,1-SmoothStep(0,1,(d-3.8f)/4.3f));
                        }
                    }
                    dive=MoveTowards(dive,submerge,dt*7f);
                    course.fish.position=goal+Vector3.up*(-8*dive+.18f*Sin(time*3.6f)-Min(1,Max(0,.46f-move)*2.3f)*7-Max(0,move-44.48f)*12*(time>1?1:0));
                    course.fish.rotation=Yaw(180+Sin(time*.71f)*23);
                    RegattaArt.PoseFish(course.fish.gameObject,time,bite);
                    course.forecast.gameObject.SetActive(move<=6);course.forecast.position=next+Vector3.up*.16f;
                    course.forecast.localScale=Vector3.one*(1+.1f*Sin(time*7));
                }else if(race)for(int i=0;i<9;i++){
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
