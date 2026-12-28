using UnityEngine;
using static UnityEngine.Mathf;

namespace Regatta
{
    // Two independently seekable decks. Gameplay time is never used as a
    // playback clock. In particular, a pause or menu can last for hours.
    public sealed class RegattaRadio
    {
        struct Record
        {
            public readonly string title, asset;
            public readonly int bpm;
            public readonly float firstDrop;
            public Record(string title,string asset,int bpm,int introBars)
            {
                this.title=title; this.asset=asset; this.bpm=bpm;
                firstDrop=introBars*240f/bpm;
            }
        }
        static readonly Record[] songs={
            new Record("HIGHWATER","Highwater",144,8),
            new Record("NIGHT FERRY","NightFerry",172,8),
            new Record("LOW TIDE","LowTide",96,4)
        };
        const int Shuffle=0, Repeat=1, Adaptive=2;
        readonly AudioSource[] decks=new AudioSource[2];
        readonly AudioClip[] clips=new AudioClip[songs.Length];
        int track, mode, front;
        int linkedOpener=-1;
        readonly System.Random shuffle=new System.Random();
        float blend=1, fadeLength, previousLevel, adaptiveLevel;
        bool pending, failed, wasGrid, sampled;
        float entry, fade;
        public bool IsAdaptive => mode==Adaptive || failed;
        public string Title => IsAdaptive?"PILOT BAND":songs[track].title;
        public string Playback => IsAdaptive?"Adaptive":mode==Repeat?"Repeat one":"Shuffle";
        public int Tempo => IsAdaptive?125:songs[track].bpm;
        public float ShownAt {get;private set;} = -10;
        public float Position => !IsAdaptive && decks[front].clip?decks[front].time:0;
        public float Length => !IsAdaptive && decks[front].clip?decks[front].clip.length:0;
        public float Progress => Length>.1f?Clamp01(Position/Length):0;
        public float BandLevel => adaptiveLevel;
        public RegattaRadio(GameObject host)
        {
            for(int i=0;i<decks.Length;i++){
                var s=decks[i]=host.AddComponent<AudioSource>();
                s.playOnAwake=false; s.spatialBlend=0; s.dopplerLevel=0;
                s.volume=0; s.priority=28;
            }
            track=Clamp(PlayerPrefs.GetInt("Radio.Track",songs.Length-1),0,songs.Length-1);
            mode=Clamp(PlayerPrefs.GetInt("Radio.Mode",0),0,Adaptive);
            // A listening link picks the opening record for this session only.
            // Keep saved volume and mute settings, and never load an arbitrary URL.
            var url=Application.absoluteURL;
            if(!string.IsNullOrEmpty(url) && url.Contains("?")){
                var query=url.Substring(url.IndexOf('?')+1).Split('#')[0];
                foreach(string arg in query.Split('&'))
                    for(int i=0;i<songs.Length;i++)
                        if(string.Equals(arg,"track="+songs[i].asset,System.StringComparison.OrdinalIgnoreCase)){
                            track=linkedOpener=i;
                            if(mode==Adaptive)mode=Shuffle;
                        }
            }
            for(int i=0;i<songs.Length;i++){
                var clip=clips[i]=Resources.Load<AudioClip>("Music/"+songs[i].asset);
                if(clip && clip.loadState==AudioDataLoadState.Unloaded)clip.LoadAudioData();
                if(!clip)Fail(songs[i].title);
            }
            if(!IsAdaptive)Request(0,.28f);
        }
        // Draw once per start, never when resuming a paused countdown. Each
        // bit is a song still owed a launch, independent of mid-round fades.
        public void BeginMatch()
        {
            int forced=linkedOpener;
            linkedOpener=-1;
            if(IsAdaptive || mode!=Shuffle)return;
            int all=(1<<songs.Length)-1;
            int remaining=PlayerPrefs.GetInt("Radio.Remaining",all)&all;
            int last=PlayerPrefs.GetInt("Radio.LastOpener",-1);
            if(remaining==0 || forced>=0)remaining=all;
            int choices=remaining;
            if(last>=0 && last<songs.Length)choices&=~(1<<last);
            if(choices==0)choices=remaining;
            int count=0;
            for(int i=0;i<songs.Length;i++)
                if((choices & (1<<i))!=0 && shuffle.Next(++count)==0)track=i;
            if(forced>=0)track=forced;
            PlayerPrefs.SetInt("Radio.Remaining",remaining & ~(1<<track));
            PlayerPrefs.SetInt("Radio.LastOpener",track);
            PlayerPrefs.Save();
        }
        void Fail(string title)
        {
            Debug.LogWarning("Cannot load "+title+". Using the adaptive score.");
            failed=true; pending=false; Silence();
        }
        public void Next(int direction)
        {
            if(failed)return;
            linkedOpener=-1;
            // A manual skip from the live band returns to the playlist.
            if(IsAdaptive)mode=Shuffle;
            else track=(track+songs.Length+direction)%songs.Length;
            Request(0,.36f);
            Store();
        }
        public void CycleMode(int direction)
        {
            if(failed)return;
            bool old=IsAdaptive;
            mode=(mode+3+direction)%3;
            if(IsAdaptive){pending=false;ShownAt=Time.unscaledTime;}
            else if(old)Request(0,.26f);
            else decks[front].loop=mode==Repeat;
            Store();
        }
        void Store()
        {
            PlayerPrefs.SetInt("Radio.Track",track);
            PlayerPrefs.SetInt("Radio.Mode",mode);
            PlayerPrefs.Save();
        }
        void Request(float offset,float duration)
        {
            entry=Max(0,offset);fade=duration;pending=true;
            ShownAt=Time.unscaledTime;
        }
        void StartCue()
        {
            var clip=clips[track];
            if(clip.loadState==AudioDataLoadState.Failed){Fail(songs[track].title);return;}
            if(clip.loadState!=AudioDataLoadState.Loaded)return;
            pending=false;
            var s=decks[1-front];
            s.Stop();s.clip=clip;
            s.loop=mode==Repeat;
            s.volume=0;
            s.time=Min(entry,Max(0,clip.length-.25f));
            s.Play();
            previousLevel=Sin(blend*PI*.5f);
            front=1-front;
            blend=0;fadeLength=fade;sampled=false;
        }
        public void Silence(){foreach(var s in decks)s.volume=0;}
        public void Tick(Page page,float countdown,float level,float dt)
        {
            bool grid=page==Page.Grid;
            // Cue the end of the buildup after the level has loaded, so the
            // first downbeat lands on GO, even on an instant rematch.
            if(!IsAdaptive && grid && !wasGrid)
                Request(songs[track].firstDrop-countdown,.23f);
            wasGrid=grid;
            if(pending)StartCue();
            adaptiveLevel=MoveTowards(adaptiveLevel,IsAdaptive?1:0,dt*4);
            if(IsAdaptive && adaptiveLevel>=1){
                foreach(var s in decks)if(s.clip){s.Stop();s.clip=null;}
                return;
            }
            var a=decks[front];var b=decks[1-front];
            if(!a.clip)return;
            blend=MoveTowards(blend,1,dt/Max(.02f,fadeLength));
            float gain=level*(1-adaptiveLevel);
            a.volume=gain*Sin(blend*PI*.5f);
            b.volume=gain*previousLevel*Cos(blend*PI*.5f);
            if(blend>=1 && b.clip){b.Stop();b.clip=null;}
            if(pending || IsAdaptive)return;
            float pos=a.time;
            if(!sampled && a.isPlaying && pos>entry+.12f){
                sampled=true;
                Debug.Log("Radio playing "+Title+" / "+Tempo+" BPM / "+a.clip.channels+" ch");
            }
            if(mode!=Shuffle)return;
            // Let the ending fill play, then overlap the next pickup briefly.
            if(pos>=a.clip.length-.48f || (sampled && !a.isPlaying)){
                track=(track+1)%songs.Length;
                Request(0,.44f);
            }
        }
    }
}
