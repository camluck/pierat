using UnityEngine;
using static UnityEngine.Mathf;

namespace Regatta
{
    public sealed partial class RaceDirector
    {
        // These variants share Broadside's controls, hull damage and 90-second
        // clock. Only the host settles hits, gate crossings and possession.
        public const int FreeRule=5;
        public bool freeRide=>broadside&&rule==FreeRule;
        public int rule;
        public static readonly string[] RuleNames={"Broadside","Crown Chase","Port Royale","Pie Run","Team Pie Run","Free Ride"};
        public string RuleName=>RuleNames[rule];
        public string RuleBrief=>teamRun?"Pass with X. Feed within 6s for +5.":freeRide?"Unlimited boost. Drift, jump and ride the rails.":pieRun?"Feed the fish +10 per pie. Three pay +40.":rule==1?"Hit the crown holder. Keep it for +10/s.":
            rule==2?"Claim the four tunnels. Each pays +5/s.":"Deal damage, sink rivals and run the gold ring.";
        public string RuleHint=>teamRun?"X passes one pie to the marked teammate":freeRide?"Release a slide on throttle to launch":pieRun?"Carry pies through the fish’s gold ring":rule==1?(crownId<0?"First hit wins the crown":"Hold the crown for +10/s"):
            rule==2?"Cross a ring to take its port":"Gold passage   +55    /    Repair";
        public string RuleStat=>pieRun?"PIES FED":rule==1?"CLAIMS":rule==2?"CAPTURES":"RING PTS";
        public string RuleDetail=>teamRun?"X passes a pie. Cross a pass to steal it. Feed within 6 seconds of a catch for +5.":freeRide?"No rivals or timer. Hold a turn with E, release to boost, then jump and dodge.":pieRun?"Sail through the fish’s gold ring. Each pie pays 10 points. Bring three at once for 40.":rule==1?"First hit claims the crown. Hit the holder to steal it after 1s. Hold for +10/s.":
            rule==2?"Cross a ring to fly your flag. Each port pays +5/s until stolen. Revisit after 6s.":
            "Score hull damage. Sinks add 25, air hits add 10. Take gold rings for 55 or blue for 20.";

        public int crownId=-1;
        public float crownUnlock;
        public readonly int[] portOwner={-1,-1,-1,-1};
        public float[,] CutDue=>due;
        readonly float[] earnings=new float[8];

        void BeginParty(){
            crownId=-1;crownUnlock=0;
            for(int i=0;i<portOwner.Length;i++)portOwner[i]=-1;
            System.Array.Clear(earnings,0,earnings.Length);
            if(pieRun)BeginFeeding();
            else if(rule==1||rule==2)ports.BeginParty(this);
        }
        bool ClaimCrown(Skiff a,Skiff b,bool sink){
            if(a.dead>0||a.hp<=0||a==b)return false;
            if(crownId>=0&&(b.id!=crownId||(!sink&&time<crownUnlock)))return false;
            crownId=a.id;crownUnlock=time+1;
            portPoints[a.id]++;
            fx.Pop("bank",a.p,a.id);
            a.Say("Crown secured    +10/s",1.1f);
            return true;
        }
        void Capture(Skiff b,int slot){
            int old=portOwner[slot];
            if(old==b.id){b.Say("Port held    /    Repair",1.1f);return;}
            if(old>=0)boats[old].Say("Lost "+SeaLanes.Names[slot],1.15f);
            portOwner[slot]=b.id;
            portPoints[b.id]++;
            b.Say(SeaLanes.Names[slot]+"    +5/s",1.15f);
        }
        void Credit(int id,float value){
            // Retain fractions across turnovers, including a last-frame steal.
            earnings[id]+=value;
            int whole=FloorToInt(earnings[id]+.00001f);
            earnings[id]-=whole;
            boats[id].score+=whole;
        }
        void TickParty(float dt){
            if(rule==1&&crownId>=0){
                var holder=boats[crownId];
                if(holder.dead>0||holder.hp<=0){crownId=-1;crownUnlock=0;}
                else Credit(crownId,dt*10);
            }
            if(rule==2)foreach(int id in portOwner)if(id>=0)Credit(id,dt*5);
        }
        void PaintParty(){
            if(rule==1||rule==2)ports.PaintParty(this);
        }
    }
}
