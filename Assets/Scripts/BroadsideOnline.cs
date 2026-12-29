using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static Regatta.Course;
using static UnityEngine.Mathf;

namespace Regatta
{
    public sealed partial class RaceDirector
    {
        public static readonly string[] MapNames={"Sunstroke Cay","Tub Trouble","Neon Narrows","Cinder Cove"};
        public bool HasParty=>Application.platform==RuntimePlatform.WebGLPlayer;
        public bool online {get;private set;}
        public int Viewer {get;private set;}
        public bool partyOpen {get;private set;}
        public bool partyQuit {get;private set;}
        internal bool replica=>online&&Viewer!=0;
        internal int PilotCount=>online?lineup.Length:humans;
        internal float Steering(int id)=>online&&id!=Viewer?rudder[id]:sensitivity;
        readonly float[] rudder=new float[8],received=new float[8];
        (int mode,int stage,int rule,int size,int crew) local;
        string[] lineup;
        float nextWorld,nextInput,arrival;
        bool firstFrame;
        [Serializable] sealed class StartOrder { public int map,rule,bots,viewer;public string[] names;public int[] rats,paints,kits,teams; }
        [Serializable] sealed class Result { public int[] scores;public int winner;public string final; }
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int PieRat_OpenRoom(int manual);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern string PieRat_Poll();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void PieRat_Send(string data);
#endif
        static void Publish(string msg){
#if UNITY_WEBGL && !UNITY_EDITOR
            PieRat_Send(msg);
#endif
        }
        public void OpenParty()=>TryParty(true);
        void TryParty(bool manual){
#if UNITY_WEBGL && !UNITY_EDITOR
            partyOpen=PieRat_OpenRoom(manual?1:0)!=0;
#endif
        }
        bool PumpParty(){
            if(!partyOpen&&!online)return false;
#if UNITY_WEBGL && !UNITY_EDITOR
            for(int n=0;n<200;n++){
                string msg=PieRat_Poll();
                if(string.IsNullOrEmpty(msg))break;
                try{
                    HandlePacket(msg);
                }catch(Exception ex){
                    Debug.LogWarning("Unexpected party data: "+ex.Message);
                    Publish("!");EndRound(true);return true;
                }
                if(!partyOpen&&!online)return true;
            }
            if(replica&&page!=Page.Results&&Time.realtimeSinceStartup-arrival>15f){
                Publish("L");return true;
            }
#endif
            if(online&&!replica&&page==Page.Run){
                for(int i=1;i<PilotCount;i++)
                    if(boats[i].bot==null&&Time.realtimeSinceStartup-received[i]>.45f)boats[i].ClearInput();
            }
            return partyOpen||page==Page.Results;
        }
        internal void HandlePacket(string msg){
            switch(msg[0]){
                case 'X':EndRound(false);break;
                case 'H':EndRound(true);break;
                case 'P':Preview(JsonUtility.FromJson<StartOrder>(msg.Substring(1)));break;
                case 'S':
                    if(online)break;
                    var s=JsonUtility.FromJson<StartOrder>(msg.Substring(1));
                    BeginRound(s.map,s.rule,s.bots,s.viewer,s.names,s.rats,s.paints,s.kits,s.teams);break;
                case 'W':if(replica)ReadWorld(msg);break;
                case 'D':case 'I':
                    if(!online||replica||msg.Length<2)break;
                    int i=msg[1]-'0';
                    if(i<=0||i>=PilotCount||boats[i].bot!=null)break;
                    if(msg[0]=='D'){
                        boats[i].ClearInput();boats[i].bot=new Bot();
                        boats[i].nick=lineup[i].Substring(0,Min(9,lineup[i].Length))+" CPU";
                        boats[0].Say(lineup[i]+" left  /  CPU in",2f);
                    }else if(page==Page.Run)ReadHelm(i,msg.Substring(2));
                    break;
            }
        }
        internal void BeginRound(int map,int variant,int fill,int viewer,string[] names,int[] rats=null,int[] paints=null,int[] kits=null,int[] teams=null){
            if((uint)map>=4||(uint)variant>=FreeRule||fill<0||names.Length+fill<2||names.Length+fill>8||
               (uint)viewer>=names.Length)throw new InvalidDataException();
            if(variant==TeamRule)ValidateTeams(teams,names.Length+fill);
            onlineTeams=teams;
            outfits=Styles(names.Length,rats,paints,kits);
            CloseDock();
            local=(mode,stage,rule,size,crewSize);
            mode=4;stage=map;rule=variant;size=names.Length+fill;crewSize=1;
            Viewer=viewer;lineup=names;online=true;partyOpen=partyQuit=false;
            StartGame();
        }
        void EndRound(bool lobby){
            CloseDock();outfits=null;
            if(online){
                (mode,stage,rule,size,crewSize)=local;
                online=partyQuit=false;Viewer=0;lineup=null;onlineTeams=null;
                props.Clear();events.Clear();Home();
            }
            partyOpen=lobby;
        }
        void PrepareFleet(){
            nextWorld=nextInput=0;firstFrame=true;arrival=Time.realtimeSinceStartup;
            events.Clear();props.Clear();
            if(!replica)fx.relay=Relay;
            foreach(var b in boats){
                rudder[b.id]=1;received[b.id]=arrival;
                if(b.id<PilotCount)b.nick=lineup[b.id];
                if(!replica)continue;
                b.rb.interpolation=RigidbodyInterpolation.None;
                b.rb.collisionDetectionMode=CollisionDetectionMode.Discrete;
                b.rb.detectCollisions=false;b.rb.isKinematic=true;
                destinations[b.id]=b.p;rotations[b.id]=b.rb.rotation;
            }
        }
        void SendResults(){
            var result=new Result{scores=new int[boats.Length],winner=winner,final=World()};
            foreach(var b in boats)result.scores[b.id]=b.score;
            Publish("E"+JsonUtility.ToJson(result));
        }
        void SendHelm(Skiff b,int equip){
            var h=b.cmd;
            bool tap=h.jump||h.fireDown||h.shootDown||h.pie||h.pass||h.change!=0||equip!=-1;
            if(!tap&&Time.realtimeSinceStartup<nextInput)return;
            nextInput=Time.realtimeSinceStartup+.024f;
            var aim=h.pointing?ResolveAim(b,h.cursor):new Aim{dir=b.f,range=38};
            Publish("I"+PackHelm(h,aim,equip,handling));
        }
        // Inputs have fixed size and carry no position, inventory, damage or score.
        internal static string PackHelm(Helm h,Aim aim,int equip,int handling){
            byte Axis(float n)=>(byte)(127+RoundToInt(Clamp(n,-1,1)*127));
            byte flags=(byte)((h.jump?1:0)|(h.shoot?2:0)|(h.shootDown?4:0)|(h.pie?8:0)|
                (h.slide?16:0)|(h.boost?32:0)|(h.fire?64:0)|(h.fireDown?128:0));
            return Convert.ToBase64String(new byte[]{flags,Axis(h.turn),Axis(h.gas),Axis(h.pitch),Axis(h.roll),
                (byte)(h.change+1),(byte)(equip+1),(byte)handling,(byte)((h.pointing?1:0)|(h.pass?2:0)),
                Axis(aim.dir.x),Axis(aim.dir.y),Axis(aim.dir.z),(byte)Clamp(RoundToInt(aim.range*4),0,255),
                (byte)(aim.target?aim.target.id+1:0)});
        }
        void ReadHelm(int i,string payload){
            if(payload.Length!=20)return;
            byte[] d;
            try{d=Convert.FromBase64String(payload);}catch(FormatException){return;}
            if(d.Length!=14||d[5]>2||d[6]>6||d[7]>2)return;
            float Axis(int j)=>Min(1,(d[j]-127)/127f);
            bool Key(int bit)=>(d[0]&bit)!=0;
            var b=boats[i];
            received[i]=Time.realtimeSinceStartup;rudder[i]=d[7]==0?.79f:d[7]==1?1:1.19f;
            if(b.dead>0)return;
            if(d[6]>0)b.Equip(d[6]-1);
            var input=new Helm{jump=b.cmd.jump||Key(1),shoot=Key(2),shootDown=Key(4),pie=Key(8),slide=Key(16),
                boost=Key(32),fire=Key(64),fireDown=Key(128),turn=Axis(1),gas=Axis(2),pitch=Axis(3),roll=Axis(4),
                change=d[5]-1,pointing=(d[8]&1)!=0,pass=teamRun&&(d[8]&2)!=0};
            if(input.pointing){
                var dir=new Vector3(Axis(9),Axis(10),Axis(11)).normalized;
                if(dir.sqrMagnitude<.9f)return;
                var aim=new Aim{dir=dir,range=Clamp(d[12]*.25f,3,60)};
                int target=d[13]-1;
                if((uint)target<boats.Length&&target!=i){
                    var other=boats[target];var v=other.p-b.p;
                    if(!Allies(b,other)&&other.dead<=0&&other.guard<=.22f&&v.sqrMagnitude<=46*46&&Vector3.Dot(dir,v.normalized)>.55f&&
                        !Physics.Linecast(b.p+Vector3.up,other.p+Vector3.up,1<<terrain))aim.target=other;
                }
                b.remoteAim=b.sight=aim;
            }
            b.ApplyInput(input);
        }
    }
}
