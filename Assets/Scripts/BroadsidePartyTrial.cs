#if UNITY_STANDALONE || UNITY_EDITOR
using System.Collections;
using UnityEngine;
using static Regatta.Course;

namespace Regatta
{
    public sealed partial class BroadsideTrial
    {
        IEnumerator PartyRulesTrial(){
            g.rule=1;
            StartRound(4);
            var a=g.boats[0];var b=g.boats[1];
            var p=V(-12,-5,.05f);
            // Use real projectiles from stationary boats. A shot fired back
            // immediately still does hull damage during the turnover grace.
            void Lineup(){
                Place(a,p,Vector3.forward);
                Place(b,p+V(0,11),Vector3.back);
            }
            Lineup();
            a.ApplyInput(new Helm{shootDown=true});a.ApplyInput(default);
            yield return new WaitForSeconds(.36f);
            Check("first hit takes the crown without damage points",g.crownId==0&&g.portPoints[0]==1&&a.score<6);
            Lineup();
            b.ApplyInput(new Helm{shootDown=true});b.ApplyInput(default);
            yield return new WaitForSeconds(.35f);
            Check("turnover grace protects ownership only",g.crownId==0&&a.hp<100);
            yield return new WaitForSeconds(.75f);
            int points=a.score;
            Check("crown pays ten points per second",points>=10&&points<=17);
            Lineup();
            b.ApplyInput(new Helm{shootDown=true});b.ApplyInput(default);
            yield return new WaitForSeconds(.57f);
            Check("clean hit steals the crown",g.crownId==1&&b.score>0&&b.score<9&&g.portPoints[1]==1);
            yield return Frame("CrownChase");
            int end=a.score;
            yield return new WaitForSeconds(.4f);
            Check("former holder stops scoring",end==a.score);

            g.rule=2;
            var gate=SeaLanes.Cuts[0];var axis=SeaLanes.Along(gate);
            a=Alone(gate-axis*37,axis);b=g.boats[1];
            Time.timeScale=1;
            Check("new round clears ownership",g.crownId==-1&&g.portOwner[0]==-1&&g.portPoints[0]==0);
            yield return new WaitForSeconds(.45f);
            yield return Frame("PortRoyale");
            while(g.time<2.55f)yield return null;
            Check("capture pays for time and sets personal lockout",g.portOwner[0]==0&&g.portPoints[0]==1&&
                a.score>0&&a.score<14&&!g.CutReady(0,0)&&g.CutReady(1,0)&&g.CutWait(0,0)<=6);
            g.testInput=default;
            Place(a,V(-176,7),Vector3.forward);
            Place(b,gate-axis*8,axis);
            b.rb.linearVelocity=axis*24;
            yield return new WaitForSeconds(1.1f);
            Check("rival can steal a port immediately",g.portOwner[0]==1&&g.portPoints[1]==1&&b.score>0);
            end=a.score;
            yield return new WaitForSeconds(.45f);
            Check("stolen port no longer pays previous owner",a.score==end);
            // Leave the human at the starting line. The five CPU pilots
            // need to discover, claim and score the objectives independently.
            for(int mode=1;mode<=2;mode++){
                g.Home();
                g.rule=mode;g.stage=mode+1;g.size=6;g.crewSize=1;
                StartRound(4,6,1,mode+1);
                Time.timeScale=4;
                while(g.time<18)yield return null;
                Time.timeScale=1;
                int claims=0,earned=0;
                foreach(var pilot in g.boats){
                    if(pilot.bot==null)continue;
                    claims+=g.portPoints[pilot.id];
                    earned+=pilot.score;
                }
                Record($"{g.RuleName} AI claims={claims} earned={earned}");
                Check(g.RuleName+" bots can score unaided",claims>0&&earned>0);
            }
            g.rule=0;g.stage=0;
            g.Home();
            yield return null;
        }
    }
}
#endif
