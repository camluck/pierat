using UnityEngine;
using static UnityEngine.Mathf;
namespace Regatta {
    public sealed partial class Deck {
        // Both mouse buttons share one strip above the equipped gadget.
        void Magazine(Skiff b,float y){
            bool primary=b.id==g.Viewer;
            float wait=g.volleys[b.id].reload-g.time;
            float load=1-Clamp01((b.ready[1]-g.time)/Skiff.cooldown[1]);
            Plate(171,y,294,42,scan,6);
            if(g.teamRun){
                Control(primary?"LMB":"L",55,y,42);
                Left("Shoot",82,y-3,14,frost);
                Bar(103,y+11,44,3,load,load<1?amber:spray,1);
                Control(primary?"RMB":"K",153,y,42);
                Left("Throw",180,y-3,14,b.cargo>0?frost:hudText);
                Bar(202,y+11,44,3,b.cargo>0?1-wait/.82f:0,amber,1);
                Control(primary?"X":"U",250,y,27);
                Left("Pass",270,y,14,b.cargo>0?RaceDirector.TeamColor(g.Team(b.id)):hudText);
                return;
            }
            Control(primary?"LMB":"L",58,y,48);
            Left("Shoot",92,y-3,15,frost);
            Bar(115,y+11,46,3,load,load<1?amber:spray,1);
            Plate(154,y,1,26,hudLine,0);
            Control(primary?"RMB":"K",190,y,48);
            if(g.pieRun){
                Left("Throw",225,y-2,15,b.cargo>0?frost:hudText);
                Bar(250,y+11,50,3,b.cargo>0?1-wait/.82f:0,amber,1);
                return;
            }
            for(int i=0;i<3;i++){
                float dx=235+i*29;
                if(i<b.cargo)Icon("pie",dx,y-1,27);
                else Plate(dx,y,17,7,ghost,3);
            }
            if(wait>0)Bar(264,y+16,80,3,1-wait/.82f,amber,1);
        }
        // Preserve the pass target even while a pilot is looking at the fish.
        // Move the prompt to a camera-relative bearing when the receiver is off
        // screen or close to the reticle. Keep the steering line unobstructed.
        void PassGuide(Skiff b,Skiff to,Camera cam,float w,float h){
            float width=Max(202,138+12*to.nick.Length),half=width*.5f;
            var tint=RaceDirector.TeamColor(g.Team(to.id));
            var p=cam.WorldToViewportPoint(to.p+Vector3.up*5.25f);
            float x=p.x*w,y=(1-p.y)*h-18;
            bool onScreen=p.z>2&&x>half+18&&x<w-half-18&&y>94&&y<h*.64f
                &&!(Abs(x-w*.5f)<half+38&&y>h*.33f)
                &&Claim(x,y+6,width+14,58);
            if(!onScreen){
                x=w-24-half;y=115;
                if(!Claim(x,y,width+14,48)){y+=54;Claim(x,y,width+14,48);}
            }
            Plate(x,y,width,38,tint,7);
            Plate(x,y,width-4,34,scan,6);
            float l=x-half;
            Plate(l+20,y,24,24,tint,4);
            Tag(b.id==g.Viewer?"X":"U",l+20,y,15,navy);
            Left("PASS",l+39,y-1,17,tint,true);
            Left(to.nick,l+82,y,to.nick.Length>10?13:15,frost);
            if(onScreen){
                Right(RoundToInt(Course.Dist(b.p,to.p))+" m",x+half-12,y,16,tint,true);
                Mark("vector",x,y+27,19,tint,-90);
            }else{
                Vector3 local=cam.transform.InverseTransformDirection(Course.Flat(to.p-b.p));
                Mark("vector",x+half-21,y,21,tint,Atan2(local.z,local.x)*Rad2Deg);
            }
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
            float spread=(assisted?17:13)+6*Clamp01((b.ready[1]-g.time-.085f)/.15f);
            Color tint=assisted?amber:frost;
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
                Plate(dx,y,13,6,navy,2);Plate(dx,y,10,3,tint,1);
                float dy=y+d*spread;
                if((assisted||manual)&&dy>7&&dy<h-7){
                    Plate(x,dy,6,13,navy,2);
                    Plate(x,dy,3,10,assisted?amber:spray,1);
                }
            }
        }
        void Fight(Skiff b,Camera cam,float w,float h){
            var v=g.volleys[b.id];
            float age=g.time-v.last;
            if(g.blowIn<RaceDirector.BlowWarning&&Course.Flat(b.p).magnitude<32&&b.dead<=0){
                float mid=w/2;
                Claim(mid,117,234,42);
                Plate(mid,117,218,38,scan,6);
                Label("BLOWHOLE   "+g.blowIn.ToString("0.0"),mid,116,23,g.blowIn<.72f?alarm:amber);
            }
            if(age>=0&&age<.78f&&!string.IsNullOrEmpty(v.call)){
                // Anchor the first beat just above the collision. Keep a hit
                // still readable if the camera has swept past the victim.
                Vector3 q=cam.WorldToViewportPoint(v.impact);
                float x=q.z<1?w/2:Clamp(q.x*w,350,w-350);
                float y=q.z<1?h*.4f:Clamp((1-q.y)*h-65,166,h*.50f);
                float scale=1+.2f*Sin(PI*Clamp01(age/.18f));
                float fade=Clamp01((.78f-age)*6);
                // A score pip remains crisp while the opacity fades away.
                string call=v.points>0?v.call+"   +"+v.points:v.call;
                float width=Max(92,call.Length*14+26);
                if(Abs(x-w*.5f)<width*.5f+48)x=w*.5f+(x<w*.5f?-1:1)*(width*.5f+48);
                y=Max(126,y-age*39);
                bool clear=Claim(x,y,width,48);
                if(!clear){y+=43;clear=Claim(x,y,width,48);}
                if(clear){
                    Plate(x,y,width,38,new Color(scan.r,scan.g,scan.b,.92f*fade),6);
                    var tint=v.points>0?signal:amber;
                    Label(call,x,y-1,25*scale,new Color(tint.r,tint.g,tint.b,fade));
                }
            }
            if(v.chain>1&&age<2.25f){
                float x=w-114;
                if(Claim(x,106,186,42)){
                    Plate(x,106,180,38,scan,6);
                    Label(v.chain+" HIT CHAIN",x,102,22,amber);
                    Bar(x,120,154,3,1-age/2.25f,amber,1);
                }
            }
            if(g.pieRun||!v.rival||b.dead>0||v.rival.dead>0||g.time<.65f)return;
            var target=v.rival;
            bool crown=g.rule==1&&g.crownId==target.id;
            var color=crown?amber:target.color;
            Vector3 p=cam.WorldToViewportPoint(target.p);
            if(p.z>0&&p.x>.055f&&p.x<.945f){
                // Switch to the local hull tag inside weapon range.
                float range=Course.Dist(b.p,target.p);
                if(range>46&&p.y>.18f&&p.y<.85f){
                    float width=Max(142,95+target.nick.Length*11);
                    float x=Clamp(p.x*w,width*.5f+12,w-width*.5f-12);
                    float y=Clamp((1-p.y)*h-57,135,h*.55f);
                    if(!split&&x-width*.5f<254&&y<361)y=365;
                    if(!Claim(x,y+6,width+8,46))return;
                    Plate(x,y,width,31,scan,5);
                    Plate(x-width*.5f+15,y,9,9,color,2,45);
                    Left(target.nick,x-width*.5f+27,y,target.nick.Length>10?13:15,crown?amber:frost);
                    Right(RoundToInt(range)+" m",x+width*.5f-12,y,14,hudText);
                    Mark("vector",x,y+22,16,color,-90);
                }
                return;
            }
            bool right=cam.transform.InverseTransformPoint(target.p).x>=0;
            float span=Max(84,47+target.nick.Length*11);
            float edge=right?w-span*.5f-20:span*.5f+20;
            float lane=h*.48f;
            if(!Claim(edge,lane,span+8,42))return;
            Plate(edge,lane,span,34,scan,6);
            Mark("vector",edge+(right?1:-1)*(span*.5f-17),lane,18,color,right?0:180);
            Tag(target.nick,edge+(right?-11:11),lane,target.nick.Length>10?13:15,frost);
        }
    }
}
