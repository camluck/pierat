using System;
using UnityEngine;
using static UnityEngine.Mathf;
using static Regatta.RivetFight;

namespace Regatta
{
    // A tabletop garage show. Charcoal presses and embossed cream type.
    // Orange and mint are the two crews. Amber means imminent danger.
    // Built-in rendering reuses the painted pilot materials from the harbor.
    public sealed partial class RivetDirector : MonoBehaviour
    {
        internal enum Scene {Garage, Count, Fight, Refit, Verdict, Paused, Guide, Parts, Collection, Drill}
        internal Scene page;
        Scene beforePause, beforeGuide;
        internal readonly RivetFight sim = new RivetFight();
        internal Build[] parts = {new Build(0,0,0,0), new Build(5,1,1,1)};
        internal readonly int[] wins={0,0};
        internal readonly Color[] teams={RGB(0xff641d),RGB(0x24f5c6)};
        internal int round=1,editing,level=1;
        internal bool local,muted,test,practice;
        int track;
        internal float age,wait,freeze,shake;
        float elapsed,bank,angle;
        bool[] modQueue=new bool[2],hitQueue=new bool[2];
        float[] ghost={1,1};
        Vector3 focus;
        float lens;
        internal Camera eye;
        AudioSource music;
        Material steel;
        RivetRing bowl;
        RivetFX fx;
        readonly Transform[] bodies=new Transform[2];
        readonly RivetBotArt[] art=new RivetBotArt[2];
        bool Inspect=>page==Scene.Drill||Browsing||page==Scene.Collection||page==Scene.Garage||page==Scene.Guide&&beforeGuide==Scene.Garage;
        internal bool IsChampion=>wins[0]>=3||wins[1]>=3;
        internal int Winner=>sim.winner;
        internal int player=>local?editing:0;
        static Color RGB(int rgb,int alpha=255)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,(byte)alpha);
        internal string Who(int i)=>i==0?"P1":local?"P2":"CPU";
        internal string NameOf(int i)=>Pilots[parts[i].mouse].ToUpperInvariant();
        public static readonly string[] Tracks={"LowTide","Highwater","NightFerry"};

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void PieRat_UnlockOnKey();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int Rivet_ReadButtons();
#endif
        void Awake(){
            test=Array.IndexOf(Environment.GetCommandLineArgs(),"-rivet-test")>=0;
            muted=test||Array.IndexOf((Application.absoluteURL??"").Split('?','&','#'),"mute=1")>=0;
            ReadBook();
            AudioListener.pause=muted;
            QualitySettings.vSyncCount=1;
            Application.targetFrameRate=-1;
            Application.runInBackground=true;
#if UNITY_WEBGL && !UNITY_EDITOR
            PieRat_UnlockOnKey();
            WebGLInput.captureAllKeyboardInput=false;
#endif
            var c=new GameObject("Broadcast");
            eye=c.AddComponent<Camera>();c.AddComponent<AudioListener>();
            eye.clearFlags=CameraClearFlags.SolidColor;eye.backgroundColor=RGB(0x10162b);
            eye.nearClipPlane=.11f;eye.farClipPlane=110;eye.allowHDR=false;
            eye.renderingPath=RenderingPath.Forward;
            QualitySettings.antiAliasing=2;
            QualitySettings.shadows=ShadowQuality.All;
            QualitySettings.shadowDistance=65;
            QualitySettings.shadowCascades=2;
            var lamp=new GameObject("Workshop key").AddComponent<Light>();
            lamp.type=LightType.Directional;
            lamp.transform.rotation=Quaternion.LookRotation(new Vector3(.34f,-.87f,.44f));
            lamp.shadows=LightShadows.Hard;lamp.shadowStrength=.86f;
            lamp.shadowBias=.028f;lamp.shadowNormalBias=.18f;lamp.color=new Color(1,.945f,.85f);
            lamp.intensity=1.2f;
            RenderSettings.ambientLight=new Color(.28f,.34f,.55f);
            RenderSettings.fog=false;RenderSettings.skybox=null;
            steel=new Material(Resources.Load<Shader>("Shaders/Hull")){name="Powder coat"};
            Shader.SetGlobalFloat("_ArenaTheme",2);
            bowl=new RivetRing(transform,steel);
            music=gameObject.AddComponent<AudioSource>();music.loop=true;music.playOnAwake=false;
            fx=new RivetFX(transform,steel,eye);
            sim.impact=Impact;
            CreateHUD();
            NewSeries();
            if(Array.IndexOf((Application.absoluteURL??"").Split('?','&','#'),"practice=1")>=0){
                parts[0].mouse=8;Rebuild(0);PageTo(Scene.Drill);
            }
            Present(0);
            if(!muted)PlayMusic();
        }
        void PlayMusic(){
            if(test||muted)return;
            var clip=Resources.Load<AudioClip>("Music/"+Tracks[track]);
            if(!clip)return;
            if(music.clip!=clip){music.clip=clip;music.volume=.17f;}
            if(!music.isPlaying)music.Play();
        }
        void OnDestroy(){
            for(int i=0;i<2;i++)art[i]?.Dispose();
            bowl?.Dispose();fx?.Dispose();
            if(steel)Destroy(steel);
        }
        void Rebuild(int i,Build? display=null){
            art[i]?.Dispose();
            if(bodies[i]){bodies[i].gameObject.SetActive(false);Destroy(bodies[i].gameObject);}
            var p=display??parts[i];
            var t=bodies[i]=new GameObject(Pilots[p.mouse]+" / "+Tools[p.tool]).transform;
            t.SetParent(transform,false);
            art[i]=new RivetBotArt(t,steel,p.mouse,p.frame,p.tool,p.mod,teams[i],i+1,p.core);
        }
        void PageTo(Scene next){
            page=next;age=0;buttonCount=0;cursorRow=0;hot=-1;
            for(int i=0;i<2;i++)hitQueue[i]=modQueue[i]=false;
            Cursor.visible=next!=Scene.Fight&&next!=Scene.Count;
        }
        internal void NewSeries(){
            practice=false;round=1;wins[0]=wins[1]=0;editing=0;
            angle=0;shake=freeze=bank=0;wait=0;
            fromPit=false;preview=shownPreview=-1;
            ClearCalls();fx.Reset();
            sim.Start(parts[0],parts[1]);
            for(int i=0;i<2;i++)Rebuild(i);
            PageTo(Scene.Garage);
        }
        internal void Round(){
            if(IsChampion)return;
            awards=0;
            fx.Reset();ClearCalls();sim.Start(parts[0],parts[1]);
            for(int i=0;i<2;i++){
                ghost[i]=1;
                Rebuild(i);bodies[i].gameObject.SetActive(true);
            }
            shake=bank=freeze=0;wait=2.05f;
            PageTo(Scene.Count);fx.Cue(2);
        }
        internal void StartPractice(){
            local=false;editing=0;practice=true;
            wins[0]=wins[1]=0;round=1;
            Round();
            sim.Drill();
            focus=Vector3.up;lens=15;
            PageTo(Scene.Fight);
        }
        internal void Replay(){
            wins[0]=wins[1]=0;round=1;editing=0;Round();
        }
        internal void Pause(){
            if(page==Scene.Paused){PageTo(beforePause);return;}
            if(page!=Scene.Count&&page!=Scene.Fight)return;
            beforePause=page;PageTo(Scene.Paused);
        }
        void OnApplicationFocus(bool focused){if(!focused&&!test&&(page==Scene.Fight||page==Scene.Count))Pause();}
        internal void Edit(int row,int step){
            int i=player;
            parts[i].Set(row,Cycle(row,parts[i].Part(row),step));
            Rebuild(i);angle=0;fx.Cue(0);
        }
        internal void RollBuild(){
            int i=player;
            parts[i]=new Build(Roll(0),Roll(1),Roll(2),Roll(3),Roll(4));
            angle=0;Rebuild(i);fx.Cue(1);
        }
        internal void NextPilot(){
            if(local&&editing==0){editing=1;angle=0;PageTo(Scene.Garage);}
            else Round();
        }
        internal void Finish(){
            if(page!=Scene.Fight||!sim.done)return;
            if(!practice){
                if(Winner<2)wins[Winner]++;
                Earn();
            }
            for(int i=0;i<2;i++){
                var a=sim.rigs[i];
                if(a.hp<=0&&!a.onFoot)fx.Hit(a.point+Vector3.up*.6f,World(-a.nose),teams[i],1,3);
            }
            shake=Max(shake,.69f);freeze=0;editing=0;
            fx.Cue(Winner==1&&!local?5:4);
            PageTo(Scene.Verdict);
        }

        internal void Between(){
            if(practice){StartPractice();return;}
            if(IsChampion){Replay();return;}
            editing=0;PageTo(Scene.Refit);
        }
        internal void Refit(int choice,int part=-1){
            // One counter-pick per corner. Holding a winning build is valid.
            int id=player;
            if(choice>0){
                int pick=part<0?Cycle(choice,parts[id].Part(choice),1):part;
                if(!Owned(choice,pick))return;
                parts[id].Set(choice,pick);
            }
            if(local&&editing==0){editing=1;PageTo(Scene.Refit);return;}
            if(!local){
                int row=1+round%4;
                parts[1].Set(row,Roll(row,parts[1].Part(row)));
            }
            editing=0;round++;Round();
        }
        void Impact(int victim,Vector3 p,Vector3 n,float force,int kind,int damage){
            fx.Hit(p,n,teams[victim],force,kind);
            if(kind==6)return;
            if(kind==3){shake=.77f;freeze=.055f;return;}
            shake=Max(shake,force*(kind==4?.3f:.72f));
            if(damage>0){freeze=Max(freeze,Min(.067f,force*.065f));Call(p,damage,kind,victim);}
        }
        int mouseEdges;
        static bool Held(KeyCode k)=>Input.GetKey(k);
        static bool Tap(KeyCode k)=>Input.GetKeyDown(k);
        Stick Read(int i,bool edges){
            bool one=i==0;
            float Axis(KeyCode a,KeyCode b)=>(Held(a)?1:0)-(Held(b)?1:0);
            var move=one?new Vector2(Axis(KeyCode.D,KeyCode.A),Axis(KeyCode.W,KeyCode.S)):
                new Vector2(Axis(KeyCode.RightArrow,KeyCode.LeftArrow),Axis(KeyCode.UpArrow,KeyCode.DownArrow));
            bool attack=one?Held(KeyCode.Space)||Input.GetMouseButton(0):Held(KeyCode.K);
            if(edges){
                hitQueue[i]|=one?Tap(KeyCode.Space)||(mouseEdges&1)!=0:Tap(KeyCode.K);
                modQueue[i]|=one?Tap(KeyCode.LeftShift)||Tap(KeyCode.RightShift)||(mouseEdges&2)!=0:Tap(KeyCode.L);
            }
            var result=new Stick(move,attack||hitQueue[i],modQueue[i]);
            if(!edges)hitQueue[i]=modQueue[i]=false;
            return result;
        }
        internal void Step(float dt){
            age+=dt;if(page!=Scene.Paused&&page!=Scene.Guide)elapsed+=dt;
            if(page==Scene.Count){
                int last=CeilToInt(wait/.7f);wait-=dt;
                if(wait<=0){
                    PageTo(Scene.Fight);
                    if(!test){Read(0,true);if(local)Read(1,true);}
                    fx.Cue(3);
                }
                else if(CeilToInt(wait/.7f)<last)fx.Cue(2);
            }else if(page==Scene.Fight){
                if(!test){Read(0,true);if(local)Read(1,true);}
                float held=Min(dt,freeze);freeze-=held;bank+=dt-held;
                const float tick=1f/120;
                while(bank>=tick&&!sim.done){
                    Stick p=test?default:Read(0,false);
                    Stick q=!local?sim.Robot(practice?0:level):test?default:Read(1,false);
                    sim.Tick(tick,p,q);
                    bank-=tick;
                }
                if(sim.done)Finish();
            }
        }
        void Update(){
            if(test)return;
            float dt=Min(.1f,Time.unscaledDeltaTime);
            // Read and drain click edges even in menus. A click on Fight must
            // never spend the utility or fire as the countdown ends.
#if UNITY_WEBGL && !UNITY_EDITOR
            mouseEdges=Rivet_ReadButtons();
#else
            mouseEdges=(Input.GetMouseButtonDown(0)?1:0)|(Input.GetMouseButtonDown(1)?2:0);
#endif
            if(!muted&&!music.isPlaying&&Input.anyKeyDown)PlayMusic();
            if(Tap(KeyCode.M)){
                muted=!muted;AudioListener.pause=muted;
                if(!muted)PlayMusic();
            }
            if(Tap(KeyCode.T)){track=(track+1)%3;PlayMusic();}
            if(Tap(KeyCode.Escape)||Tap(KeyCode.P)){
                if(page==Scene.Guide)PageTo(beforeGuide);
                else if(Browsing)BackToBuild();
                else if(page==Scene.Collection||page==Scene.Drill)PageTo(Scene.Garage);
                else if(page==Scene.Garage&&editing==1)editing=0;
                else Pause();
            }else if(page!=Scene.Fight&&page!=Scene.Count)MenuInput();
            Step(dt);Present(dt);
        }
        internal void Present(float dt){
            bool pause=page==Scene.Paused||page==Scene.Guide;
            float t=pause?0:dt;
            bool finished=sim.done&&!Inspect;
            bool explosion=page==Scene.Verdict&&age<1.02f;
            float rate=page==Scene.Fight&&freeze>0?.06f:explosion?.44f:1;
            if(Inspect){
                if(!test&&(page==Scene.Garage||Browsing)&&mouse.x>586&&mouse.x<1394&&mouse.y>110&&mouse.y<642&&Input.GetMouseButton(0)&&!Input.GetMouseButtonDown(0)){
                    angle-=(mouse.x-previous.x)*.38f;
                }

                for(int i=0;i<2;i++){
                    bodies[i].gameObject.SetActive(i==player);
                    if(i!=player)continue;
                    bodies[i].SetPositionAndRotation(new Vector3(0,0,-1),Quaternion.Euler(0,143+angle+Sin(elapsed*.77f)*6,0));
                    art[i].Pose(t,0,Sin(elapsed*1.3f)*.38f,Max(0,Sin(elapsed*2.2f)-.84f)*3.4f,0,1,false,false);
                }
                eye.fieldOfView=36;
                eye.transform.rotation=Quaternion.Euler(17,0,0);
                var offset=eye.transform.right*(.192f*2*eye.aspect*Tan(18*Deg2Rad)*9.45f);
                eye.transform.position=new Vector3(.17f,1.12f,-1.15f)-eye.transform.forward*9.45f-offset;
                focus=new Vector3(0,1,0);lens=24;
            }else{
                var a=sim.rigs[0];var b=sim.rigs[1];
                for(int i=0;i<2;i++){
                    var r=sim.rigs[i];var body=bodies[i];
                    float fall=finished&&r.outside?Min(age*age*15,5):0;
                    body.gameObject.SetActive(fall<4);
                    var pos=r.onFoot?World(sim.wreck):r.point-Vector3.up*fall;
                    float flip=r.flip>0?360*SmoothStep(0,1,r.flip)*r.roll:0;
                    body.SetPositionAndRotation(pos,Quaternion.Euler(0,r.onFoot?sim.wreckYaw:r.yaw,0)*Quaternion.Euler(0,0,flip)*(r.outside&&!r.onFoot?Quaternion.Euler(0,0,age*280):Quaternion.identity));
                    bool idle=finished||r.onFoot;
                    art[i].Pose(t*rate,idle?0:Vector2.Dot(r.v,r.nose),idle?0:r.turn,r.onFoot?0:r.attackPose,r.hurt*(finished?Clamp01(1-age*3):1),r.life,r.active>0&&!finished,r.hp<=0);
                    art[i].LastStand(r.onFoot,sim.lastStand&&!r.onFoot,r.point-Vector3.up*fall,r.yaw,
                        finished?0:r.v.magnitude,r.striking?1-r.wind/SwingTime:0,
                        r.dodge>0?1-r.dodge/DodgeTime:0,r.height,t*rate);
                    ghost[i]=MoveTowards(ghost[i],r.life,t*.48f);
                }
                Vector3 center=(a.point+b.point)*.5f;
                center.y=1.04f+Max(a.height,b.height)*.54f;
                center+=World((a.v+b.v)*.037f);
                float dx=Abs(a.p.x-b.p.x),dz=Abs(a.p.y-b.p.y);
                float factor=Min(1,eye.aspect/1.73f);
                float want=Max(13.7f,Max((dx+8)*.815f/factor,(dz+9)*1.19f));
                float pitch=49+SmoothStep(0,1,InverseLerp(12,27,want))*13;
                if(sim.lastStand)want=Max(11.8f,Max((dx+8)*.815f/factor,(dz+9)*1.19f));
                if(page==Scene.Count)want+=Max(0,wait)*1.7f;
                if(finished&&Winner<2){
                    float pan=SmoothStep(0,1,InverseLerp(.24f,1.27f,age));
                    center=Vector3.Lerp(center,sim.rigs[Winner].point+Vector3.up*1.2f,pan);
                    want=Lerp(want,11,pan);pitch=Lerp(pitch,27,pan);
                }
                bool snap=page==Scene.Count&&age<.16f;
                focus=snap?center:Vector3.Lerp(focus,center,1-Exp(-t*10));
                lens=snap?want:Lerp(lens,want,1-Exp(-t*(lens<want?12:4.3f)));
                shake=Max(0,shake-t*3.1f);
                eye.fieldOfView=46;
                eye.transform.rotation=Quaternion.Euler(pitch,0,0);
                var jolt=new Vector3(Sin(149*elapsed),Cos(165*elapsed),0)*(.28f*shake*shake);
                eye.transform.position=focus+jolt-eye.transform.forward*lens;
            }
            bowl.Tick(elapsed,Inspect?0:sim.warning,Inspect?0:sim.pulse,round,finished&&Winner<2?Winner:-1,wins[0],wins[1],Inspect?0:sim.clock);
            fx.Tick(t*rate,page==Scene.Fight?sim.rigs[sim.runner==0?1:0].v.magnitude/17:0,shake,muted||pause);
            music.volume=MoveTowards(music.volume,pause?.055f:page==Scene.Fight?.27f:.16f,dt*.56f);
            DrawPage();
        }
    }
}
