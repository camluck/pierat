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
            Plate(x,y,34,34,glass,17);
            Mark("vector",x,y,23,ink,Atan2(local.z,local.x)*Rad2Deg);
        }
        void CrownGuide(Skiff b,Camera cam,float w){
            float x=split?w*.5f+222:132,y=split?51:301;
            Surface(x,y,216,60);
            var holder=g.crownId<0?null:g.boats[g.crownId];
            bool mine=holder==b;
            bool locked=holder&&g.time<g.crownUnlock;
            if(holder&&!mine)Bearing(cam,holder.p-b.p,x-83,y,amber);
            else{
                Plate(x-83,y+6,24,5,amber,1);
                for(int i=-1;i<=1;i++)Plate(x-83+i*9,y-2,7,i==0?17:13,gold,1,i*-13);
            }
            string name=!holder?"CLAIM THE CROWN":mine?"YOUR CROWN":holder.nick;
            Left(name,x-57,y-11,holder&&!mine?Min(20,176f/Max(1,name.Length)):20,amber,true);
            string hint=!holder?"Land the first hit":mine?"Stay clear":locked?"Locked":"Hit to steal";
            Left(hint,x-57,y+10,14,hudText);
            if(holder)Right(mine?"+10/s":RoundToInt(Dist(b.p,holder.p))+" m",x+92,y+10,16,frost,true);
            if(locked)Bar(x,y+25,190,3,Clamp01(g.crownUnlock-g.time),amber,1);
        }
        void CaptureGuide(Skiff b,Camera cam,float w,float h){
            float x=split?w*.5f+222:132,y=split?51:301;
            Surface(x,y,216,60);
            int held=0,slot=-1;
            float best=float.PositiveInfinity;
            Vector3 target=Vector3.zero;
            // Aim at a mouth until the bow lines up. A straight line from
            // midfield to the ring would steer into the island's broad face.
            for(int i=0;i<4;i++){
                int id=g.portOwner[i];
                var ink=id<0?ghost:g.boats[id].color;
                Plate(x-72+i*48,y+24,44,4,ink,1);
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
            Right("+"+held*5+"/s",x+92,y-11,18,spray,true);
            if(slot<0){
                Mark("flag",x-83,y,23,aqua);
                Left("ALL PORTS",x-57,y-11,20,aqua,true);
                Left("Defend your flags",x-57,y+9,14,frost);
                return;
            }
            var cut=SeaLanes.Cuts[slot];
            var wait=g.CutWait(b.id,slot);
            int owner=g.portOwner[slot];
            Bearing(cam,target-b.p,x-83,y,aqua);
            Left(SeaLanes.Names[slot],x-57,y-11,20,frost,true);
            Left(wait>0?"READY IN "+CeilToInt(wait)+"s":RoundToInt(Dist(b.p,cut))+" m",x-57,y+9,14,dim);
            Right(held+" / 4",x+92,y+9,14,frost);
            if(g.time<.65f||Dist(b.p,cut)<16)return;
            // Label only the suggested crossing. Keep the central reticle free.
            var q=cam.WorldToViewportPoint(cut+Vector3.up*16);
            if(q.z<0||q.x<.21f||q.x>.79f||q.y<.29f||q.y>.95f)return;
            float px=q.x*w,py=Clamp(h*(1-q.y)-12,115,h*.35f);
            if(!Claim(px,py+7,180,48)){
                py=112;
                if(!Claim(px,py+7,180,48))return;
            }
            Plate(px,py,168,31,scan,5);
            Tag(wait>0?"READY IN "+CeilToInt(wait)+"s":owner<0?"CAPTURE  +5/s":"STEAL  +5/s",px,py,15,wait>0?dim:owner<0?aqua:gold);
            Mark("vector",px,py+22,15,owner<0?aqua:g.boats[owner].color,-90);
        }
        void PortGuide(Skiff b,Camera cam,float w,float h){
            if(b.dead>0)return;
            if(g.rule==1){CrownGuide(b,cam,w);return;}
            if(g.rule==2){CaptureGuide(b,cam,w,h);return;}
            int slot=g.FeaturedCut;
            // Compact, camera-relative compass. No gate labels over combat.
            float x=split?w*.5f+222:132,y=split?51:301;
            bool ready=g.CutReady(b.id,slot);
            Vector3 to=SeaLanes.Cuts[slot]-b.p;
            var color=ready?amber:hudText;
            Surface(x,y,216,60);
            Bearing(cam,to,x-83,y,color);
            Left(SeaLanes.Names[slot],x-57,y-11,20,color,true);
            Right(ready?"+55":"",x+92,y-11,20,color,true);
            Left(ready?RoundToInt(Flat(to).magnitude)+" m":"RECHARGING",x-57,y+10,14,hudText);
            Right(CeilToInt(g.ChangeIn)+" s",x+92,y+10,14,frost);
            Bar(x,y+25,190,3,g.ChangeIn/15,amber,1);
            float link=g.LinkTime(b.id);
            if(link>0){
                float lx=w*.5f,ly=h*.78f-49;
                Plate(lx,ly,216,32,scan,5);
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
                if(!Claim(px,py,174,36)){
                    py=113;
                    if(!Claim(px,py,174,36))continue;
                }
                Plate(px,py,163,31,scan,5);
                Tag(line,px,py,15,left>0?dim:i==slot?gold:aqua);
            }
        }
    }
}
