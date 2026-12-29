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
                bool active=g.rule==0&&i==g.FeaturedCut;
                int owner=g.rule==2?g.portOwner[i]:-1;
                float px=x+SeaLanes.Cuts[i].x*unit,py=y-SeaLanes.Cuts[i].z*unit;
                bool ready=g.CutReady(b.id,i);
                float sz=active?14+Sin(g.time*7):g.rule==2?14:10;
                Plate(px,py,sz+3,sz+3,navy,9);
                Plate(px,py,sz,sz,owner>=0?g.boats[owner].color:!ready?ghost:active?gold:aqua,9);
                Plate(px,py,sz-5,sz-5,owner==b.id?frost:navy,8);
            }
        }
        void Bearing(Camera cam,Vector3 to,float x,float y,Color ink){
            var local=cam.transform.InverseTransformDirection(Flat(to));
            Mark("vector",x,y,23,ink,Atan2(local.z,local.x)*Rad2Deg);
        }
        void CrownGuide(Skiff b,Camera cam,float w){
            float x=split?w*.5f+212:136,y=split?53:303;
            Plate(x,y,212,52,scan,6);
            var holder=g.crownId<0?null:g.boats[g.crownId];
            bool mine=holder==b;
            bool locked=holder&&g.time<g.crownUnlock;
            if(holder&&!mine)Bearing(cam,holder.p-b.p,x-83,y,gold);
            else{
                Plate(x-83,y+6,24,5,gold,1);
                for(int i=-1;i<=1;i++)Plate(x-83+i*9,y-2,7,i==0?17:13,gold,1,i*-13);
            }
            string name=!holder?"CLAIM THE CROWN":mine?"YOUR CROWN":holder.nick;
            Left(name,x-60,y-10,!holder?18:mine?19:Min(19,169f/Max(1,name.Length)),gold,true);
            if(holder)Right(mine?"+10/s":RoundToInt(Dist(b.p,holder.p))+" m",x+92,y-10,17,frost,true);
            string hint=!holder?"Land the first hit":mine?"Evade incoming fire":locked?"Steal on unlock":"Hit to steal";
            Left(hint,x-60,y+10,13,frost);
            if(locked)Bar(x,y+23,200,3,Clamp01(g.crownUnlock-g.time),gold,1);
        }
        void CaptureGuide(Skiff b,Camera cam,float w,float h){
            float x=split?w*.5f+212:136,y=split?53:303;
            Plate(x,y,212,52,scan,6);
            int held=0,slot=-1;
            float best=float.PositiveInfinity;
            Vector3 target=Vector3.zero;
            // Aim at a mouth until the bow lines up. A straight line from
            // midfield to the ring would steer into the island's broad face.
            for(int i=0;i<4;i++){
                int id=g.portOwner[i];
                var ink=id<0?ghost:g.boats[id].color;
                Plate(x-75+i*50,y+22,46,4,ink,1);
                if(id==b.id){held++;continue;}
                var gate=SeaLanes.Cuts[i];
                var axis=SeaLanes.Along(gate);
                var offset=Flat(b.p-gate);
                float along=Vector3.Dot(offset,axis);
                var approach=Abs(Vector3.Dot(offset,gate.normalized))<8?gate:gate+axis*Sign(along)*27;
                float cost=Dist(approach,b.p)+g.CutWait(b.id,i)*24;
                if(cost>=best)continue;
                best=cost;target=approach;slot=i;
            }
            Right("+"+held*5+"/s",x+92,y-10,17,aqua,true);
            if(slot<0){
                Mark("flag",x-83,y,23,aqua);
                Left("ALL PORTS",x-60,y-10,19,aqua,true);
                Left("Defend your flags",x-60,y+9,13,frost);
                return;
            }
            var cut=SeaLanes.Cuts[slot];
            var wait=g.CutWait(b.id,slot);
            int owner=g.portOwner[slot];
            Bearing(cam,target-b.p,x-83,y,aqua);
            Left(SeaLanes.Names[slot],x-60,y-10,19,frost,true);
            Left(wait>0?"READY IN "+CeilToInt(wait)+"s":RoundToInt(Dist(b.p,cut))+" m",x-60,y+9,13,dim);
            Right(held+" / 4",x+92,y+9,13,frost);
            if(g.time<.65f||Dist(b.p,cut)<16)return;
            // Label only the suggested crossing. Keep the central reticle free.
            var q=cam.WorldToViewportPoint(cut+Vector3.up*16);
            if(q.z<0||q.x<.21f||q.x>.79f||q.y<.29f||q.y>.95f)return;
            float px=q.x*w,py=Clamp(h*(1-q.y)-12,112,h*.35f);
            var rival=g.volleys[b.id].rival;
            if(rival&&Abs(cam.WorldToViewportPoint(rival.p).x-q.x)*w<164)py=108;
            if(Abs(px-w/2)<170&&g.blowIn<RaceDirector.BlowWarning&&Flat(b.p).magnitude<32)return;
            Cut(px,py,171,31,smoke);
            Tag(wait>0?"READY IN "+CeilToInt(wait)+"s":owner<0?"CAPTURE  +5/s":"STEAL  +5/s",px,py,15,wait>0?dim:owner<0?aqua:gold);
            Mark("vector",px,py+22,15,owner<0?aqua:g.boats[owner].color,-90);
        }
        void PortGuide(Skiff b,Camera cam,float w,float h){
            if(b.dead>0)return;
            if(g.rule==1){CrownGuide(b,cam,w);return;}
            if(g.rule==2){CaptureGuide(b,cam,w,h);return;}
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
