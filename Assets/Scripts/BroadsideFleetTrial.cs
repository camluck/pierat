#if UNITY_STANDALONE || UNITY_EDITOR
using System.Collections;
using UnityEngine;
using static Regatta.Course;

namespace Regatta
{
    public sealed partial class BroadsideTrial
    {
        IEnumerator FleetTrial(){
            var names=new[]{"Skipper","Piper","Rye"};
            g.HandlePacket("S{\"map\":2,\"rule\":1,\"bots\":5,\"viewer\":0,\"names\":[\"Skipper\",\"Piper\",\"Rye\"]}");
            Check("private kickoff has eight boats and a single human camera",g.online&&g.humans==1&&g.views.Length==1&&
                g.boats.Length==8&&g.boats[2].bot==null&&g.boats[3].bot!=null&&g.boats[1].nick=="Piper");
            string grid=g.World();
            g.SetPage(Page.Run);g.countdown=0;
            var a=g.boats[1];var target=g.boats[0];
            Place(a,V(-12,-5,.05f),Vector3.forward);Place(target,V(-1,-5,.05f),Vector3.forward);
            var aim=new RaceDirector.Aim{target=target,dir=Vector3.right,range=11};
            string input=RaceDirector.PackHelm(new Helm{pointing=true,shootDown=true,gas=1},aim,-1,1);
            g.HandlePacket("I1"+input);
            Check("remote drive-by keeps throttle and world bearing",a.cmd.gas==1&&a.cmd.pointing&&a.remoteAim.target==target&&a.remoteAim.dir.x>.99f);
            yield return new WaitForSeconds(.065f);
            string shot=g.World();
            yield return new WaitForSeconds(.35f);
            Check("host settles remote side shot",target.hp<100&&a.hits>0&&g.crownId==1);
            g.HandlePacket("D2");g.HandlePacket("I2"+input);
            Check("dropout yields slot to bot",g.boats[2].bot!=null&&g.boats[2].nick.Contains("CPU"));
            g.portOwner[2]=1;g.portPoints[1]=2;g.CutDue[1,2]=g.time+4;
            string live=g.World();
            int hp=target.hp,score=a.score;
            Check("compact full fleet frame",live.Length<6000);
            Record("WORLD 8 boats "+live.Length+" characters");
            g.left=.01f;
            yield return null;yield return null;yield return null;
            string result=g.World();
            g.HandlePacket("H");yield return null;
            g.BeginRound(2,1,5,1,names);
            g.HandlePacket(grid);g.HandlePacket(shot);yield return null;
            g.HandlePacket(live);yield return null;
            Check("guest receives owner, score, boat and world data",g.replica&&g.Viewer==1&&g.boats[1].score==score&&g.boats[0].hp==hp&&
                g.crownId==1&&g.portOwner[2]==1&&!g.CutReady(1,2)&&g.boats[2].bot!=null&&g.page==Page.Run&&g.boats[1].rb.isKinematic);
            g.HandlePacket(result);
            Check("guest ends on host horn",g.page==Page.Results&&g.winner==1);
            g.HandlePacket("X");yield return null;
            Check("leaving restores local session",!g.online&&!g.partyOpen&&g.Viewer==0&&g.rule==0&&g.page==Page.Home);
            for(int map=2;map<=3;map++){
                g.rule=map-1;StartRound(4,6,1,map);
                g.testInput=new Helm{gas=1,boost=true};
                yield return new WaitForSeconds(1.25f);
                Check("new stage "+map+" has a unique route set",Theme==map&&SeaLanes.Ramps.Length>=18&&g.boats[0].speed>15);
                yield return Frame(map==2?"Neon":"Cinder");
                g.Home();yield return null;
            }
            g.rule=0;g.testInput=default;
        }
    }
}
#endif
