using UnityEngine;
using static UnityEngine.Mathf;
namespace Regatta {
    public sealed partial class Deck {
        void Magazine(Skiff b,float x){
            float wait=g.volleys[b.id].reload-g.time;
            Plate(x,114,260,44,scan,6);
            Keycap(b.id==g.Viewer?"RMB":"K",x-95,114,48);
            Left("THROW",x-61,114,14,cream);
            for(int i=0;i<3;i++){
                float dx=x+15+i*39;
                if(i<b.cargo)Icon("pie",dx,113,37);
                else Plate(dx,114,20,10,ghost,5);
            }
            if(wait>0)Bar(x+54,133,114,3,1-wait/.82f,gold,1);
        }
        void Sight(Skiff b,Camera cam,float w,float h){
            if(b.dead>0||(!b.cmd.pointing&&b.cmd.rear))return;
            var aim=b.sight;
            var top=b.p+Vector3.up;
            var q=cam.WorldToViewportPoint(top+aim.dir*aim.range);
            bool manual=b.cmd.pointing,assisted=aim.target;
            if(!manual&&(q.z<=0||q.x<.08f||q.x>.92f||q.y<.24f||q.y>.84f))return;
            // Keep the pointer under the mouse even as the chase camera turns.
            // The hollow diamond shows the predicted interception separately.
            Vector2 point=manual?b.cmd.cursor:(Vector2)q;
            float x=point.x*w,y=(1-point.y)*h;
            float spread=(assisted?20:14)+7*Clamp01((b.ready[1]-g.time-.085f)/.15f);
            Color tint=assisted?gold:frost;
            if(manual){
                float dx=q.x*w,dy=(1-q.y)*h;
                if(assisted&&q.z>0&&dx>11&&dx<w-11&&dy>11&&dy<h-11&&
                    (dx-x)*(dx-x)+(dy-y)*(dy-y)>36*36){
                    Plate(dx,dy,15,15,navy,1,45);
                    Plate(dx,dy,11,11,gold,1,45);
                    Plate(dx,dy,6,6,navy,1,45);
                }
                // A short bearing off the deck distinguishes the gun line
                // from the drive line even when aiming behind the hull.
                for(int n=0;n<3;n++){
                    float dist=2.9f+n*.94f;
                    if(aim.range<dist+1)break;
                    var dot=cam.WorldToViewportPoint(top+aim.dir*dist);
                    float u=dot.x*w,v=(1-dot.y)*h;
                    if(dot.z<1||dot.y<.14f||dot.y>.88f||dot.x<.02f||dot.x>.98f||
                        (u-x)*(u-x)+(v-y)*(v-y)<42*42)continue;
                    Plate(u,v,9-n,9-n,shadow,5);
                    Plate(u,v,6-n,6-n,assisted?gold:aqua,3);
                }
            }
            Plate(x,y,8,8,navy,4);Plate(x,y,4,4,tint,2);
            for(int d=-1;d<=1;d+=2){
                float dx=x+d*spread;
                Plate(dx,y,15,7,navy,2);Plate(dx,y,12,4,tint,1);
                if(assisted||manual){
                    Plate(x,y+d*spread,7,15,navy,2);
                    Plate(x,y+d*spread,4,12,assisted?gold:aqua,1);
                }
            }
        }
        void Fight(Skiff b,Camera cam,float w,float h){
            var v=g.volleys[b.id];
            float age=g.time-v.last;
            if(age<.78f){
                // Anchor the first beat just above the collision. Keep a hit
                // still readable if the camera has swept past the victim.
                Vector3 q=cam.WorldToViewportPoint(v.impact);
                float x=q.z<1?w/2:Clamp(q.x*w,310,w-310);
                float y=q.z<1?h*.4f:Clamp((1-q.y)*h-65,164,h*.51f);
                float scale=1+.4f*Sin(PI*Clamp01(age/.18f));
                float fade=Clamp01((.78f-age)*9);
                Pop(v.points>0?v.call+"  +"+v.points:v.call,x,y-age*44,38*scale*fade,cream,5);
            }
            if(v.chain>1&&age<2.25f){
                float x=w-160;
                Cut(x,170,183,36,smoke);
                Label(v.chain+" HIT CHAIN",x,166,23,gold);
                Bar(x,185,145,3,1-age/2.25f,red,1);
            }
            if(g.blowIn<RaceDirector.BlowWarning&&Course.Flat(b.p).magnitude<32&&b.dead<=0){
                float mid=w/2;
                Cut(mid,107,241,36,smoke);
                Label("BLOWHOLE   "+g.blowIn.ToString("0.0"),mid,105,23,g.blowIn<.72f?alarm:gold);
            }
            if(!v.rival||b.dead>0||v.rival.dead>0)return;
            Vector3 p=cam.WorldToViewportPoint(v.rival.p);
            if(p.z>0&&p.x>.055f&&p.x<.945f){
                // A single long-range bearing keeps the opening water legible.
                // The normal hull tag takes over inside weapon range.
                float range=Course.Dist(b.p,v.rival.p);
                if(range>46 && p.y>.18f && p.y<.85f && g.time>.65f){
                    float x=Clamp(p.x*w,split?98:247,w-103);
                    float y=Clamp((1-p.y)*h-57,144,h*.55f);
                    Cut(x,y,g.online?204:150,30,scan);
                    Tag(v.rival.nick+"    "+RoundToInt(range)+" m",x,y,15,g.rule==1&&g.crownId==v.rival.id?gold:frost);
                    Mark("vector",x,y+22,15,gold,-90);
                }
                return;
            }
            bool right=cam.transform.InverseTransformPoint(v.rival.p).x>=0;
            float edge=right?w-55:55;
            Mark("vector",edge,h*.48f,34,navy,right?0:180);
            Mark("vector",edge,h*.48f,25,v.rival.color,right?0:180);
            Pop(v.rival.nick,edge,h*.48f+24,19,frost);
        }
    }
}
