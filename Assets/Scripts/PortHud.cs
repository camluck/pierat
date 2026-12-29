using UnityEngine;
using static UnityEngine.Mathf;
using static Regatta.Course;

namespace Regatta
{
    public sealed partial class Deck
    {
        // Use the same world curves as the skiff springs. Remove the small
        // ammo dots in Broadside to make room for the two navigation lines.
        void RailChart(float x,float y,float unit){
            foreach(int id in RailLines.Ids){
                Vector3 a=Rail(0,id);
                for(int i=1;i<=5;i++){
                    var b=Rail(i*.2f,id);
                    var m=(a+b)*.5f;
                    var d=b-a;
                    Plate(x+m.x*unit,y-m.z*unit,Dist(a,b)*unit+1,1.85f,
                        id<=4?C(69,249,226,210):C(255,189,81,195),0,Atan2(d.z,d.x)*Rad2Deg);
                    a=b;
                }
            }
        }
        void PortChart(Skiff b,float x,float y,float unit){
            for(int i=0;i<4;i++){
                bool active=i==g.FeaturedCut;
                float px=x+SeaLanes.Cuts[i].x*unit,py=y-SeaLanes.Cuts[i].z*unit;
                bool ready=g.CutReady(b.id,i);
                float sz=active?14+Sin(g.time*7):10;
                Plate(px,py,sz+3,sz+3,navy,9);
                Plate(px,py,sz,sz,!ready?ghost:active?gold:aqua,9);
                Plate(px,py,sz-5,sz-5,navy,8);
            }
        }
        void PortGuide(Skiff b,Camera cam,float w,float h){
            if(b.dead>0)return;
            int slot=g.FeaturedCut;
            // Compact, camera-relative compass. No gate labels over combat.
            float x=split?w*.5f+212:136,y=split?53:303;
            bool ready=g.CutReady(b.id,slot);
            Vector3 to=SeaLanes.Cuts[slot]-b.p;
            Vector3 local=cam.transform.InverseTransformDirection(Flat(to));
            var color=ready?gold:dim;
            Plate(x,y,212,52,scan,6);
            Mark("vector",x-83,y,23,color,Atan2(local.z,local.x)*Rad2Deg);
            Left(SeaLanes.Names[slot],x-60,y-10,19,color,true);
            Right(ready?"+55":"",x+92,y-10,19,color,true);
            Left(ready?RoundToInt(Flat(to).magnitude)+" m":"RECHARGING",x-60,y+10,13,frost);
            Right(CeilToInt(g.ChangeIn)+" s",x+92,y+10,14,frost);
            Bar(x,y+23,200,3,g.ChangeIn/15,gold,1);
            float link=g.LinkTime(b.id);
            if(link>0){
                float lx=w*.5f,ly=h*.737f-49;
                Cut(lx,ly,216,32,smoke);
                Tag("RAIL LINK   +20"+(b.rail==0?"    "+link.ToString("0.0")+" s":""),lx,ly-1,15,gold);
                Bar(lx,ly+13,188,2,link/5,gold,1);
            }
            if(g.time<.65f)return;
            // Only identify the arch in the driver's line. Each local player
            // has independent availability, indicated on their own viewport.
            for(int i=0;i<4;i++){
                var gate=SeaLanes.Cuts[i];
                var offset=gate-b.p;
                float dist=Flat(offset).magnitude;
                if(dist>74||dist<12||Abs(Vector3.Dot(SeaLanes.Along(gate),offset.normalized))<.76f)continue;
                var q=cam.WorldToViewportPoint(gate+Vector3.up*10);
                if(q.z<0||q.x<.22f||q.x>.78f||q.y<.18f||q.y>.89f)continue;
                float left=g.CutWait(b.id,i);
                string line=left>0?"READY IN "+CeilToInt(left)+"s":(i==slot?"+55":"+20")+"   /   REPAIR";
                float px=q.x*w,py=Clamp(h*(1-q.y)-10,106,h*.43f);
                var v=g.volleys[b.id].rival;
                if(v&&Dist(v.p,b.p)>46&&Abs(cam.WorldToViewportPoint(v.p).x-q.x)*w<158)py=100;
                Cut(px,py,161,31,smoke);
                Tag(line,px,py,15,left>0?dim:i==slot?gold:aqua);
            }
        }
    }
}
