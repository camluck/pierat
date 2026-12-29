using UnityEngine;
using static UnityEngine.Mathf;

namespace Regatta
{
    // Lives on the director, so the beat and mix survive loading a round.
    // All envelopes use real time. Pausing the simulation must not freeze a fade.
    public sealed class Soundtrack : MonoBehaviour
    {
        public static float EffectsGain {get; private set;} = 1;
        public int music {get;private set;}
        public int effects {get;private set;}
        RaceDirector g;
        PilotBand band;
        public RegattaRadio radio {get;private set;}
        bool focused=true;
        float intensity, pressure, duck, hold, master, lastHover=-5;
        int movementTimer, finishTimer;
        readonly int[] lastRing = new int[2];
        readonly float[] retrigger = new float[2];
        readonly AudioClip[] pings = new AudioClip[3];
        readonly AudioSource[] prompts = new AudioSource[3];
        readonly float[] promptLevels = new float[3];

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern void PieRat_UnlockOnKey();
#endif

        public void Init(RaceDirector game)
        {
            g=game;
            music=Clamp(PlayerPrefs.GetInt("Mix.Music",7),0,10);
            effects=Clamp(PlayerPrefs.GetInt("Mix.Effects",9),0,10);
            Apply();
            if(Application.isBatchMode)return;
#if UNITY_WEBGL && !UNITY_EDITOR
            PieRat_UnlockOnKey();
#endif
            band=gameObject.AddComponent<PilotBand>();
            band.Init();
            radio=new RegattaRadio(gameObject);
            for(int i=0;i<3;i++){
                pings[i]=Beacon(i-1);
                var source=prompts[i]=gameObject.AddComponent<AudioSource>();
                source.playOnAwake=false;source.loop=false;source.priority=48;
                source.dopplerLevel=0;source.spatialBlend=0;
            }
        }
        public void Change(bool score,int value)
        {
            if(score) music=Clamp(value,0,10);
            else effects=Clamp(value,0,10);
            PlayerPrefs.SetInt(score?"Mix.Music":"Mix.Effects",score?music:effects);
            // An explicit level change also wakes a globally muted mix.
            if(value>0)g.muted=false;
            g.Save();
        }
        public void Apply()
        {
            bool silence=!focused||g.muted;
            EffectsGain=silence ? 0 : Pow(effects*.1f,1.4f);
            if(g.fx)g.fx.Mix(g.page!=Page.Grid&&g.page!=Page.Run,silence);
            if(silence){master=0;radio?.Silence();}
            for(int i=0;i<prompts.Length;i++)
                if(prompts[i]) prompts[i].volume=promptLevels[i]*EffectsGain;
        }
        public void Navigate(int action)
        {
            if(!band||EffectsGain<=0)return;
            if(action==0&&Time.unscaledTime-lastHover<.055f)return;
            lastHover=Time.unscaledTime;
            band.Navigate(action);
        }
        public void Begin(Juice fx)
        {
            radio?.BeginMatch();
            fx.LocalCue+=Cue;
            pressure=hold=duck=intensity=0;
            for(int i=0;i<2;i++){lastRing[i]=0;retrigger[i]=0;}
            movementTimer=finishTimer=99;
            foreach(var s in prompts) if(s)s.Stop();
        }
        public void End(Juice fx)
        {
            if(fx)fx.LocalCue-=Cue;
            foreach(var s in prompts) if(s)s.Stop();
            pressure=hold=duck=intensity=0;
        }
        void Pocket(float depth,float duration)
        {
            duck=Max(duck,depth);hold=Max(hold,duration);
        }
        void Cue(string name,int pilot,float strength)
        {
            switch(name){
                case "win": case "lose": Pocket(.82f,.8f); break;
                case "bank": Pocket(.58f,.29f);pressure=.84f;break;
                case "gate": case "full": Pocket(.36f,.15f);pressure=Max(pressure,.62f);break;
                case "rail": case "swirl": case "dodge":
                    pressure=1;Pocket(.27f,.09f);break;
                case "hit":case "land":Pocket(.1f+.24f*strength,.07f);break;
                case "sink":Pocket(.55f,.32f);break;
                case "boost":case "slipstream":pressure=Max(pressure,.66f);break;
                case "go":Pocket(.12f,.055f);pressure=.72f;break;
                case "move":case "spill":Pocket(.37f,.14f);break;
            }
        }

        // Soft wooden ping from the direction of the objective. Bake its bearing
        // into stereo PCM for browsers where AudioSource.panStereo is unavailable.
        static AudioClip Beacon(int side)
        {
            const int rate=24000, frames=7200;
            var samples=new float[frames*2];
            for(int i=0;i<frames;i++){
                float t=i/(float)rate,u=2*PI*392*t;
                float v=Min(1,t*500)*Min(1,(frames-i)/340f)*(
                    .67f*Sin(u)*Exp(-16*t)+.25f*Sin(u*2.01f)*Exp(-25*t)
                    +.125f*Sin(u*4.4f)*Exp(-60*t));
                samples[2*i]=v*(.77f-.23f*side);
                samples[2*i+1]=v*(.77f+.23f*side);
            }
            var clip=AudioClip.Create("Bearing "+side,frames,2,rate,false);
            clip.SetData(samples,0);return clip;
        }
        void Ping(int slot, int side,float pitch,float volume)
        {
            if(!prompts[slot]||EffectsGain<=0)return;
            var source=prompts[slot];
            source.Stop();source.clip=pings[side+1];source.pitch=pitch;
            promptLevels[slot]=volume;source.volume=EffectsGain*volume;source.Play();
        }
        void Approach(Skiff b,int i)
        {
            // Two thresholds with hysteresis prevent chatter while circling.
            if(g.race||b.cargo==0||b.dead>0){lastRing[i]=0;return;}
            Vector3 to=Course.Flat(g.goal-b.p);
            float d=to.magnitude;
            int ring=lastRing[i];
            if(d>43)ring=0;
            else if(d>24&&ring==2)ring=1;
            int next=d<19?2:d<37?1:0;
            if(next>ring && g.time>retrigger[i] && d>Course.range+.5f){
                float dir=Vector3.Dot(g.views[i].cam.transform.right,to.normalized);
                int side=dir<-.25f?-1:dir>.25f?1:0;
                Ping(i,side,next==1?1.125f:1.50f,g.humans==1?.19f:.13f);
                retrigger[i]=g.time+.3f;
            }
            lastRing[i]=Max(next,ring);
        }
        float Action()
        {
            float peak=.16f;
            for(int i=0;i<g.humans;i++){
                var b=g.boats[i+g.Viewer];Approach(b,i);
                if(b.dead>0)continue;
                float load=g.race?.25f*b.passed/18f:b.cargo*.045f;
                float pace=.49f*Clamp01(b.speed/32f);
                float push=b.rail!=0||b.currentTime>0?.4f:b.boost?.24f:b.slide?.12f:0;
                peak=Max(peak,.16f+pace+load+push);
            }
            int sec=CeilToInt(g.left),move=CeilToInt(g.move);
            if(!g.race&&!g.practice&&sec<=10&&sec>0&&sec!=finishTimer){
                Ping(2,0,sec>3?.75f:1f,sec>3?.13f:.22f);
            }else if(!g.race&&move==6&&movementTimer>6){
                Ping(2,0,2f,.18f);
            }
            finishTimer=sec;movementTimer=move;
            float final=g.race||g.practice?0:InverseLerp(24,6,g.left);
            return Clamp01(Max(peak,Max(pressure,final)));
        }
        void Update()
        {
            if(!band||!g)return;
            if(Input.GetKeyDown(KeyCode.T))radio.Next(1);
            float dt=Min(.1f,Time.unscaledDeltaTime);
            bool run=g.page==Page.Run, grid=g.page==Page.Grid,results=g.page==Page.Results;
            bool menu=!run&&!grid&&!results;
            float target=run?Action():results?(g.winner>=g.Viewer&&g.winner<g.Viewer+g.humans?.66f:.2f):0;
            pressure=MoveTowards(pressure,0,dt*.37f);
            intensity=Lerp(intensity,target,1-Exp(-dt*(target>intensity?6f:1.7f)));
            hold-=dt;
            if(hold<=0) duck=MoveTowards(duck,0,dt*1.55f);
            float scale=grid?Lerp(.45f,1,InverseLerp(1.2f,0,g.countdown)):
                g.page==Page.Pause?.38f:g.page==Page.Help?.59f:1;
            float desired=!focused||g.muted?0:Pow(music*.1f,1.3f)*scale*(1-duck);
            master=Lerp(master,desired,1-Exp(-dt*(desired<master?34f:8f)));
            if(desired==0&&master<.001f)master=0;
            // Keep the three layers of the mix distinct. Motor and wake inform
            // speed, the records carry the pulse, and events open brief gaps.
            float trim=run?Lerp(.365f,.455f,intensity):grid?.455f:.495f;
            radio.Tick(g.page,g.countdown,master*trim,dt);
            band.Mix(intensity,master*radio.BandLevel,g.stage==1,menu,dt);
        }
        void OnApplicationFocus(bool active){
            focused=active;
            if(!g)return;
            Apply();
            if(!active&&band)band.Mix(0,0,g.stage==1,true,.1f);
        }
        void OnDestroy(){
            foreach(var c in pings)if(c)Destroy(c);
            EffectsGain=1;
        }
    }
}
