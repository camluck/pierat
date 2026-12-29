#if UNITY_STANDALONE || UNITY_EDITOR
using System.Collections;
using UnityEngine;
using static Regatta.Course;
namespace Regatta
{
    public sealed partial class BroadsideTrial
    {
        IEnumerator TeamPieTrial(){
            g.Home();g.rule=RaceDirector.TeamRule;g.together=true;
            StartRound(4,3,2);yield return null;
            Check("split crews share one bank with even sides",g.teamRun&&g.pieRun&&g.boats.Length==4&&g.Allies(g.boats[0],g.boats[1])&&
                !g.Allies(g.boats[1],g.boats[2])&&Dist(g.boats[0].p,g.boats[1].p)>50&&g.boats[0].f==g.boats[1].f);
            g.boats[0].cargo=2;yield return new WaitForSeconds(.77f);
            yield return Frame("TeamSplit");
            g.Home();g.together=false;yield return null;
            StartRound(4,4);
            void Isolate(){
                foreach(var it in g.course.items){it.due=90;it.tr.gameObject.SetActive(false);}
                Place(g.boats[0],V(27,-130),Vector3.forward);
                Place(g.boats[1],V(9,-82),Vector3.back);
                Place(g.boats[2],V(33,-92),Vector3.forward);
                Place(g.boats[3],V(47,-80),Vector3.back);
            }
            Isolate();
            var a=g.boats[0];var b=g.boats[1];var c=g.boats[2];var d=g.boats[3];
            a.cargo=1;c.cargo=2;
            Place(a,V(0,-130),Vector3.forward);Place(c,V(0,-92),Vector3.forward);
            Check("the south reef blocks a pass",g.Receiver(a)==null);
            Isolate();
            yield return new WaitForSeconds(1.12f);
            Check("downfield receiver chosen",g.Receiver(a)==c&&g.TeamLane(2)==2);
            yield return Frame("Team");
            g.testInput=new Helm{pass=true};
            yield return new WaitForSeconds(.19f);
            Check("pass spends one pie and creates one flight",a.cargo==0&&g.relays.Count==1);
            yield return Frame("Relay");
            yield return new WaitForSeconds(.46f);
            Check("catch fills tray and credits pass",g.passes[0]==1&&c.cargo==3&&g.assistUntil[2]>g.time&&g.relays.Count==0);
            a.cargo=1;g.PassPie(a);
            Check("full receiver cannot waste a pie",a.cargo==1&&g.relays.Count==0);
            Place(c,g.goal,Vector3.forward);yield return new WaitForSeconds(.08f);
            Check("assisted three pie bank pays 45 once",g.TeamScore(0)==45&&c.score==45&&g.assists[0]==1&&g.assistUntil[2]==0&&g.portPoints[2]==3);
            c.cargo=1;yield return new WaitForSeconds(.08f);
            Check("a fresh tray cannot re-use relay credit",g.TeamScore(0)==55&&g.assists[0]==1);
            Isolate();
            Place(b,V(30,-111),Vector3.right);
            g.PassPie(a);yield return new WaitForSeconds(.58f);
            Check("defender intercepts in flight",b.cargo==1&&b.stolen==1&&a.cargo==0&&c.cargo==0&&g.passes[0]==1&&g.assistUntil[1]==0);
            Isolate();a.cargo=1;
            g.PassPie(a);yield return new WaitForSeconds(.09f);
            Place(c,V(60,-92),Vector3.right);yield return new WaitForSeconds(.59f);
            Check("missed catch spills recoverable cargo",c.cargo==0&&g.drops.Count==1);
            if(g.drops.Count==1){Place(b,g.drops[0].body.position,Vector3.back);yield return new WaitForSeconds(.05f);}
            Check("opponents can recover a dropped pass",b.cargo==2&&g.drops.Count==0);
            Isolate();Place(c,V(27,-117),Vector3.forward);Place(b,V(27,-103),Vector3.back);
            a.cargo=1;g.Fling(a);yield return new WaitForSeconds(.61f);
            Check("offensive throw passes teammate without friendly fire",c.hp==100&&b.hp<100);
            Isolate();a.cargo=1;g.PassPie(a);
            yield return new WaitForSeconds(.68f);
            bool caught=c.cargo==1;g.time+=6.2f;Place(c,g.SwimAt(g.time),Vector3.back);
            yield return new WaitForSeconds(.07f);
            Check("expired relay pays base delivery only",caught&&c.score==65&&g.assists[0]==1);
            a.score=35;b.score=75;d.score=10;g.left=.015f;
            while(g.page==Page.Run)yield return null;
            Check("combined score beats top individual",g.winner==0&&g.TeamScore(0)==100&&g.TeamScore(1)==85);
            yield return Frame("TeamResults");
            g.Home();yield return null;
            string[] names={"Deck","Stern"};
            var sides=new[]{1,1,0,0};
            bool refused=false;
            try{g.BeginRound(0,4,2,0,names,teams:new[]{0,0,0,1});}catch(System.IO.InvalidDataException){refused=true;}
            Check("unbalanced room cannot start",refused);
            g.BeginRound(0,4,2,0,names,teams:sides);g.SetPage(Page.Run);g.countdown=0;
            Isolate();Place(g.boats[1],V(27,-89),Vector3.back);Place(g.boats[2],V(10,-91),Vector3.right);
            g.boats[1].cargo=1;
            g.HandlePacket("I1"+RaceDirector.PackHelm(new Helm{pass=true},default,-1,1));
            yield return new WaitForSeconds(.17f);
            string mid=g.World();
            yield return new WaitForSeconds(.55f);
            Check("remote pass input delivers to host",g.passes[1]==1&&g.boats[0].cargo==1&&g.boats[1].cargo==0);
            Place(g.boats[0],g.goal,Vector3.forward);
            yield return new WaitForSeconds(.06f);
            g.left=.015f;while(g.page==Page.Run)yield return null;
            string last=g.World();
            g.HandlePacket("X");yield return null;
            g.BeginRound(0,4,2,1,names,teams:sides);g.HandlePacket(mid);yield return null;
            Check("guest receives mid-pass state",g.replica&&g.Team(g.Viewer)==1&&g.page==Page.Run&&g.boats[1].cargo==0);
            g.HandlePacket(last);yield return null;
            Check("both peers see team result and assist",g.TeamScore(1)==15&&g.passes[1]==1&&g.assists[1]==1&&g.page==Page.Results&&g.winner==1);
            g.HandlePacket("X");yield return null;
            for(int stage=0;stage<4;stage++){
                StartRound(4,stage==0?4:stage==1?6:8,1,stage);
                Check("fresh team round "+stage,g.passes[1]==0&&g.assists[1]==0&&g.TeamScore(0)+g.TeamScore(1)==0);
                Time.timeScale=4;
                while(g.time<22)yield return null;
                Time.timeScale=1;
                int passed=0,assisted=0;
                for(int j=0;j<g.boats.Length;j++){passed+=g.passes[j];assisted+=g.assists[j];}
                Record($"TEAM stage={stage} boats={g.boats.Length} points={g.TeamScore(0)}-{g.TeamScore(1)} passes={passed} assists={assisted}");
                Check("team bots feed on stage "+stage,g.TeamScore(0)+g.TeamScore(1)>0);
                if(stage==3)yield return Frame("TeamFleet");
                g.Home();yield return null;
            }
            g.rule=0;g.stage=0;
        }
    }
}
#endif
