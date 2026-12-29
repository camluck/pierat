#if UNITY_STANDALONE || UNITY_EDITOR
using System.Collections;
using UnityEngine;
using static Regatta.Course;
namespace Regatta
{
    public sealed partial class BroadsideTrial
    {
        IEnumerator PieRunTrial(){
            g.Home();g.rule=RaceDirector.PieRule;
            StartRound(4);
            var a=g.boats[0];var b=g.boats[1];
            Place(b,V(-125,-74),Vector3.forward);
            var start=g.goal;
            Check("Pie Run starts empty, crowned fish active",g.pieRun&&a.cargo==0&&b.cargo==0&&g.course.fish.gameObject.activeSelf&&g.left==90);
            g.testInput=new Helm{gas=1};
            while(g.time<.76f)yield return null;
            yield return Frame("PiePickup");
            while(g.time<1.65f&&a.cargo==0)yield return null;
            g.testInput=default;
            Check("opening drive collects a pie without scoring",a.cargo>0&&a.score==0);
            Check("fish swims and V tracks the bank",Dist(g.goal,start)>7&&g.Target(a)==g.goal&&Dist(g.next,g.SwimAt(g.time+3))<.01f);
            // Use the real pickup collection loop to fill and test the cap.
            foreach(var it in g.course.items){
                if(it.kind!=-1||it.due>g.time||Dist(it.p,g.goal)<40)continue;
                Place(a,it.p,Vector3.forward);
                yield return new WaitForSeconds(.05f);
                if(a.cargo==3)break;
            }
            Check("three pies loaded",a.cargo==3&&a.score==0);
            var approach=V(-.82f,-.57f).normalized;
            Place(a,g.goal+approach*26,-approach);
            a.lockCam=true;
            yield return new WaitForSeconds(.62f);
            yield return Frame("PieRun");
            Check("approaching from outside the ring pays nothing",a.score==0);
            // Isolate the delivery passes from other pickups on the route.
            foreach(var it in g.course.items)
                if(Dist(it.p,g.goal)<25||Dist(it.p,V(-12,0))<24)it.due=100;
            void Feed(Skiff boat,int count,float side=1){
                Place(boat,g.goal+approach*side*8,-approach*side);
                boat.cargo=count;
            }
            Feed(a,3);Feed(b,1,-1);
            yield return new WaitForSeconds(.12f);
            Check("simultaneous deliveries award full-tray bonus and solo pie",a.cargo==0&&b.cargo==0&&a.score==40&&b.score==10&&
                g.portPoints[0]==3&&g.portPoints[1]==1&&g.bite>0);
            yield return Frame("PieServed");
            yield return new WaitForSeconds(.28f);
            Check("empty pass cannot double-score",a.score==40&&b.score==10);
            Feed(a,2);yield return new WaitForSeconds(.06f);
            Check("two pies add twenty and increment served count",a.score==60&&g.portPoints[0]==5);
            Place(a,V(-12,-5,.05f),Vector3.forward);
            Place(b,V(-12,6,.05f),Vector3.back);b.cargo=2;
            g.Fling(a);
            Check("cannot fling an empty tray",a.cargo==0&&g.volleys[0].reload==0);
            a.cargo=1;g.Fling(a);
            yield return new WaitForSeconds(.38f);
            Check("weapon consumes cargo and spills a pie without combat points",a.cargo==0&&a.score==60&&b.cargo==1&&g.drops.Count==1);
            if(g.drops.Count>0){
                var p=g.drops[0].body.position;
                Place(a,p,Vector3.back);yield return new WaitForSeconds(.04f);
                Check("can steal a rival's dropped pie",a.stolen==1&&a.cargo==1);
            }
            a.Spawn();
            Check("reviving gives no free cargo",a.cargo==0);
            g.left=.015f;while(g.page==Page.Run)yield return null;
            Check("highest delivery points win",g.winner==0&&g.page==Page.Results);
            yield return Frame("PieResults");
            g.Home();yield return null;
            StartRound(4,2,2,1);
            Check("rematch clears deliveries and cargo",g.portPoints[0]==0&&g.boats[0].score==0&&g.boats[0].cargo==0);
            g.boats[1].cargo=2;
            yield return new WaitForSeconds(.9f);yield return Frame("PieSplit");
            g.Home();yield return null;

            var names=new[]{"Host","Guest"};
            g.BeginRound(2,RaceDirector.PieRule,0,0,names);
            g.SetPage(Page.Run);g.countdown=0;
            yield return new WaitForSeconds(.63f);
            Feed(g.boats[1],3);yield return new WaitForSeconds(.1f);
            string snapshot=g.World();
            float bite=g.bite;Vector3 bank=g.goal;
            g.HandlePacket("X");yield return null;
            g.BeginRound(2,RaceDirector.PieRule,0,1,names);
            g.HandlePacket(snapshot);yield return null;
            Check("guest sees the host fish, bite, delivery, HUD target and score",g.replica&&g.pieRun&&g.portPoints[1]==3&&
                g.boats[1].score==40&&g.boats[1].cargo==0&&bite>0&&g.bite==bite&&Dist(bank,g.goal)<.01f&&g.Target(g.boats[1])==g.goal);
            g.HandlePacket("X");yield return null;
            for(int stage=0;stage<4;stage++){
                StartRound(4,6,1,stage);
                float minGap=999;
                bool clear=true;
                for(float t=0;t<g.SwimPeriod;t+=.08f){
                    var p=g.SwimAt(t);
                    foreach(var rock in rocks)minGap=Mathf.Min(minGap,Dist(p,rock.p)-rock.r);
                    if(p.magnitude>radius-range||Physics.CheckSphere(p+Vector3.up,4.7f,1<<terrain,QueryTriggerInteraction.Ignore))clear=false;
                }
                Record("Fish minimum island clearance "+stage+" = "+minGap);
                Check("continuous open-water loop "+stage,clear&&minGap>range&&Dist(g.SwimAt(0),g.SwimAt(g.SwimPeriod))<.02f);
                Time.timeScale=4;
                int served=0;
                while(g.time<30&&served<6){
                    yield return null;
                    served=0;
                    for(int i=1;i<6;i++)served+=g.portPoints[i];
                }
                Time.timeScale=1;
                int points=0;for(int i=1;i<6;i++)points+=g.boats[i].score;
                Record("Pie Run "+stage+" AI delivered="+served+" earned="+points+" time="+g.time);
                Check("bots collect and feed the moving fish on stage "+stage,served>0&&points>=served*10);
                g.Home();yield return null;
            }
            g.rule=0;g.stage=0;
        }
    }
}
#endif
