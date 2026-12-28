using System;
using System.Collections.Generic;
using UnityEngine;

namespace Regatta
{
    // One clock, five faders. The keels alternate by arena. The other players
    // share a pentatonic palette with the pickup bells and the menu switches.
    public sealed class PilotBand : MonoBehaviour
    {
        const int Rate=24000, Tick=2880; // one sixteenth at 125 BPM
        const int Cay=0, Bath=1, Paddle=2, Rigging=3, Skips=4;
        readonly AudioSource[] line=new AudioSource[5], keys=new AudioSource[3];
        readonly AudioClip[] clicks=new AudioClip[6];
        bool ready;
        int voice, cursor;
        float energy, blend, lobby, bus;
        float nextMove;

        public void Init()
        {
            if(ready || Application.isBatchMode) return;
            try {
                var band=new Instruments();
                for(int i=0;i<line.Length;i++){
                    var s=line[i]=NewVoice(true);
                    s.clip=band.Part(i);
                    if(!s.clip) return;
                }
                for(int i=0;i<clicks.Length;i++){
                    clicks[i]=band.Button(i);
                    if(!clicks[i]) return;
                }
                for(int i=0;i<keys.Length;i++) keys[i]=NewVoice(false);
                ready=true;
                if(isActiveAndEnabled) Begin();
            }
            catch(Exception e){ready=false;Debug.LogWarning("Deck instruments unavailable. "+e.Message);}
        }

        AudioSource NewVoice(bool loop)
        {
            AudioSource s=gameObject.AddComponent<AudioSource>();
            s.playOnAwake=false; s.loop=loop; s.volume=0;
            s.spatialBlend=0; s.dopplerLevel=0; s.priority=loop?55:35;
            return s;
        }
        void Begin(){
            double start=AudioSettings.dspTime+.12;
            foreach(var s in line) s.PlayScheduled(start);
        }
        void OnEnable(){if(ready)Begin();}
        void OnDisable(){
            foreach(var s in line) if(s) s.Stop();
            foreach(var s in keys) if(s) s.Stop();
        }
        void OnDestroy(){
            foreach(var s in line) if(s && s.clip) Destroy(s.clip);
            foreach(var clip in clicks) if(clip) Destroy(clip);
        }
        // No DSP callbacks, restarts, pitch changes or per-frame allocations.
        public void Mix(float intensity,float master,bool bath,bool menu,float dt)
        {
            if(!ready)return;
            if(Soundtrack.EffectsGain<=0) foreach(var k in keys) k.volume=0;
            float goal=menu?0:Mathf.Clamp01(intensity);
            energy=Mathf.Lerp(energy,goal,1-Mathf.Exp(-dt*(goal>energy?8f:1.9f)));
            blend=Mathf.MoveTowards(blend,bath?1:0,dt*2.8f);
            lobby=Mathf.MoveTowards(lobby,menu?1:0,dt*3f);
            bus=master<=0?0:Mathf.Lerp(bus,Mathf.Clamp01(master),1-Mathf.Exp(-dt*(master<bus?24:7)));
            float ride=1-lobby;
            float low=bus*(.31f-.09f*energy);
            line[Cay].volume=low*(1-blend);
            line[Bath].volume=low*blend;
            line[Paddle].volume=bus*(.049f+ride*(.09f+.155f*energy));
            line[Rigging].volume=bus*ride*.29f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.13f,.68f,energy));
            line[Skips].volume=bus*(.09f+.059f*lobby+.175f*ride*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.42f,.92f,energy)));
        }

        public void Navigate(int step)
        {
            if(!ready || !isActiveAndEnabled || Soundtrack.EffectsGain<=0)return;
            if(step==0 && Time.unscaledTime<nextMove)return;
            nextMove=Time.unscaledTime+.049f;
            int i=step<0 ? 4 : step==1 ? 3 : step==2 ? 5 : cursor++%3;
            AudioSource key=keys[voice++%keys.Length];
            key.Stop();
            key.clip=clicks[i];
            key.volume=Mathf.Clamp01(Soundtrack.EffectsGain)*(i<3?.27f:.34f);
            key.Play();
        }

        // Precompute the individual pitched strikes once, then stamp them
        // onto a circular buffer. Any ringing tail wraps across the loop seam.
        sealed class Instruments
        {
            enum Kind { Felt, String, Bowl, Kick, Rim, Seeds }
            readonly Dictionary<int,float[]> samples=new Dictionary<int,float[]>();
            readonly float[] table=new float[4096];
            uint seed=0x157cab;
            float[] track;
            public Instruments(){for(int i=0;i<table.Length;i++) table[i]=Mathf.Sin(2*Mathf.PI*i/table.Length);}
            float Sin(float p)=>table[(int)(4096*p)&4095];
            float Noise(){seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;return (seed&65535)/32768f-1;}

            float[] Strike(Kind type,int note)
            {
                int key=(int)type*128+note;
                if(samples.TryGetValue(key,out var hit))return hit;
                bool kick=type==Kind.Kick, rim=type==Kind.Rim, seeds=type==Kind.Seeds;
                bool low=type==Kind.Felt, bell=type==Kind.Bowl;
                float length=kick?.29f:rim?.148f:seeds?.085f:low?.58f:bell?.74f:.31f;
                hit=new float[(int)(Rate*length)];
                float freq=440f*Mathf.Pow(2,(note-69)/12f);
                float start=1f/(Rate*(low?.006f:bell?.004f:.0016f));
                float env=1,drop=Mathf.Exp(-5.4f/hit.Length);
                float x=0,y=0,phase=0,extra=.8f,stroke=0;
                for(int i=0;i<hit.Length;i++){
                    float n=Noise();x+=.62f*(n-x);y+=.24f*(x-y);
                    float v=0;
                    if(kick){
                        phase+=(64+extra*158)/Rate;
                        v=.81f*Sin(phase)+extra*.38f*y;
                    } else if(seeds) v=(x-y)*1.5f;
                    else if(rim){
                        phase+=390f/Rate;
                        v=(x-y)*1.12f+.36f*Sin(phase)+.23f*Sin(phase*2.52f);
                    } else {
                        phase+=freq/Rate;
                        float a=Sin(phase);
                        if(low)v=.56f*a+.22f*Sin(phase*2)*env+.1f*Sin(phase*3)*env;
                        else if(bell)v=.47f*a+.21f*Sin(phase*1.003f)+.22f*env*Sin(phase*3.04f);
                        else v=.47f*a+.23f*Sin(phase*2.004f)+env*.17f*Sin(phase*3.001f)+.12f*env*Sin(phase*4)*env;
                        v+=extra*y*.23f;
                    }
                    stroke+=.66f*(v-stroke);
                    hit[i]=stroke*env*Mathf.Min(1,i*start)*Mathf.Min(1,(hit.Length-i-1)/120f);
                    extra*=.995f;env*=drop;
                }
                samples.Add(key,hit);return hit;
            }
            void Put(Kind type,int note,float tick,float gain)
            {
                var s=Strike(type,note);
                int at=(int)(tick*Tick);
                for(int j=0;j<s.Length;j++){
                    if(at>=track.Length)at-=track.Length;
                    track[at++]+=s[j]*gain;
                }
            }
            AudioClip Bake(string name)
            {
                var clip=AudioClip.Create(name,track.Length,1,Rate,false);
                if(clip && clip.SetData(track,0))return clip;
                if(clip)UnityEngine.Object.Destroy(clip);
                return null;
            }
            public AudioClip Button(int i)
            {
                track=new float[Rate/2];
                int note=new[]{59,62,64,59,62,67}[i];
                Put(Kind.String,note,0,.64f);
                Put(Kind.Rim,0,0,.13f);
                if(i>=3)Put(Kind.String,i==3?67:i==4?55:64,i==5?.28f:.52f,.54f);
                return Bake("Deck key "+i);
            }

            public AudioClip Part(int p)
            {
                // The three-bar percussion and twelve-bar top voice change
                // partners over an eight-bar response, meeting every 24 bars.
                int bars=p==Rigging?3:p==Paddle?4:p==Skips?12:8;
                track=new float[bars*16*Tick];
                int[] roots=p==Bath?new[]{40,43,45,47,40,45,43,38}:new[]{43,47,40,38,43,45,40,38};
                int[] third=p==Bath?new[]{55,59,55,57,55,60-1,59,57}:new[]{59,57,55,57,59,55,55,57};
                for(int bar=0;bar<bars;bar++){
                    int t=bar*16;
                    if(p==Cay || p==Bath){
                        int b=roots[bar],h=third[bar];
                        Put(Kind.Felt,b,t,.85f);
                        Put(Kind.Felt,b+12,t+3.06f,.28f);
                        Put(Kind.Felt,b,t+(bar%2==0?6:7.06f),.64f);
                        Put(Kind.Felt,b+12,t+10,.45f);
                        Put(Kind.Felt,roots[(bar+1)%8],t+14,.42f);
                        for(int k=0;k<3;k++){
                            float at=t+(k==0?2:k==1?5.08f:12);
                            float gain=k==1?.25f:.45f;
                            Put(Kind.String,h,at,gain);
                            Put(Kind.String,b+24,at+.085f,gain*.62f);
                            Put(Kind.String,h,at+3,.09f);
                        }
                    } else if(p==Paddle){
                        Put(Kind.Kick,0,t,.83f);
                        Put(Kind.Kick,0,t+(bar%2==0?6:7),.56f);
                        Put(Kind.Kick,0,t+(bar==3?9:10),.64f);
                        Put(Kind.Rim,0,t+4.05f,.65f);
                        Put(Kind.Rim,0,t+12.05f,.76f);
                        Put(Kind.Rim,0,t+(bar==3?14:11.1f),.23f);
                    } else if(p==Rigging){
                        for(int s=0;s<16;s++){
                            if((s+bar*2)%7==0)continue;
                            Put(Kind.Seeds,0,t+s+(s%2==0?0:.085f),s%4==2?.57f:s%2==0?.31f:.19f);
                        }
                        Put(Kind.String,bar==2?59:64,t+3.08f,.31f);
                        Put(Kind.String,62,t+9.08f,.24f);
                        Put(Kind.Rim,0,t+15.1f,.31f);
                    } else {
                        int[] phrase={
                            71,69,67,62, 0,64,67,0, 69,67,64,62, 59,0,62,0,
                            0,62,64,67, 71,0,69,67, 0,0,64,0, 62,59,57,0,
                            67,0,71,74, 71,69,67,64, 62,64,0,59, 0,62,59,0};
                        for(int k=0;k<4;k++){
                            int n=phrase[bar*4+k];if(n==0)continue;
                            float at=t+(k==0?0:k==1?3.06f:k==2?6:10);
                            Put(Kind.Bowl,n,at,k==1?.33f:.49f);
                            Put(Kind.Bowl,n,at+3,.105f);
                            Put(Kind.String,n-12,at+6,.075f);
                        }
                    }
                }
                return Bake(new[]{"Cay keel","Tub keel","Paddle","Rigging","Water skips"}[p]);
            }
        }
    }
}
