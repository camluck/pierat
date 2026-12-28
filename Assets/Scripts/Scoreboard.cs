using UnityEngine;
using static UnityEngine.Mathf;
using static Regatta.Course;
namespace Regatta {
    public sealed partial class Deck {
        static string Clock(float sec){int t=CeilToInt(sec);return t/60+":"+(t%60).ToString("00");}
        static Color scan=C(10,14,24,236),ghost=C(139,171,187,138),alarm=C(255,88,89);
        readonly Rect[] tags=new Rect[12];
        int occupied;
        void Bar(float x,float y,float width,float height,float amount,Color tint,int segments){
            Plate(x,y,width,height,ghost,1);
            float fill=width*Clamp01(amount),l=x-width*.5f;
            if(fill>.01f)Plate(l+fill*.5f,y,fill,height,tint,1);
            for(int i=1;i<segments;i++)Plate(l+width*i/segments,y,2,height,navy,0);
        }
        void Chart(Skiff pilot,float x,float y,float size,bool danger){
            float unit=size*.396f/radius;
            if(danger)Plate(x,y,size+1,size+1,C(255,66,34,152),size*.5f);
            Stamp("radar",x,y,size,size);
            if(!g.ballGame)foreach(var o in Course.rocks){
                float r=Max(4,o.r*unit*2.17f);
                Plate(x+o.p.x*unit,y-o.p.z*unit,r,r,C(117,160,178,173),r*.48f);
            }
            if(!g.ballGame){
                foreach(var it in g.course.items){
                    if(it.due>g.time)continue;
                    if(it.kind<0)Plate(x+it.p.x*unit,y-it.p.z*unit,3,3,C(255,237,152,204),1.5f);
                    else Plate(x+it.p.x*unit,y-it.p.z*unit,4,4,C(225,150,255),1,45);
                }
                if(g.move<6)Plate(x+g.next.x*unit,y-g.next.z*unit,11,11,ice,6);
                foreach(var drop in g.drops)Plate(x+drop.tr.position.x*unit,y-drop.tr.position.z*unit,5,5,mint,2.5f);
            }else {Plate(x,y+Flux.GoalZ*unit,Flux.HalfWidth*unit*2,5,ice,1);Plate(x,y-Flux.GoalZ*unit,Flux.HalfWidth*unit*2,5,alarm,1);}
            foreach(var jet in g.jets)Mark("current",x+jet.x*unit,y-jet.y*unit,jet.w>0?14:9,aqua);
            var p=g.Target(pilot);float d=15+2*Sin(g.time*6);
            Plate(x+p.x*unit,y-p.z*unit,d,d,gold,d*.5f);Plate(x+p.x*unit,y-p.z*unit,8,8,navy,4);
            foreach(var o in g.boats){
                if(o==pilot||o.dead>0)continue;
                Plate(x+o.p.x*unit,y-o.p.z*unit,9,9,navy,5);
                Plate(x+o.p.x*unit,y-o.p.z*unit,6,6,o.color,4);
            }
            float angle=Atan2(pilot.f.z,pilot.f.x)*Rad2Deg;
            Mark("vector",x+pilot.p.x*unit,y-pilot.p.z*unit,24,navy,angle);
            Mark("vector",x+pilot.p.x*unit,y-pilot.p.z*unit,18,Color.white,angle);
        }
        void Beacon(Skiff b,Camera cam,Vector3 pos,float w,float h,bool future){
            float gap=Dist(b.p,pos);
            if(gap<11&&!future)return;
            var q=cam.WorldToViewportPoint(pos+Vector3.up*(g.race?7:10));
            Vector3 local=cam.transform.InverseTransformPoint(pos);
            float side=Sign(local.x);bool edge=q.z<0||q.x<.074f||q.x>.926f;
            float x=edge?(side>0?w-100:100):Clamp(q.x*w,101,w-101);
            float y=edge?h*.45f:Clamp(h-q.y*h,118,h*.40f);
            if(x<254)y=Max(y,split?144:291);
            if(x>w-331)y=Max(y,149);
            if(future)y=Min(y+55,h-154);
            Color tone=future?ice:g.ballGame?frost:g.race?acid:gold;
            float width=future?96:g.race?109:126;
            Cut(x,y,width,34,smoke);
            Tag(future?"NEXT":(g.ballGame?"ORB   ":"PORT   ")+RoundToInt(gap)+" m",x,y,15,tone);
            if(edge)Mark("vector",x+side*(width*.5f+9),y,20,tone,side>0?0:180);
            else Mark("vector",x,y+24,17,tone,-90);
            tags[occupied++]=new Rect(x-width*.5f-4,y-19,width+8,51);
        }
        void HeadingBar(Skiff b,float w,float h,bool warning){
            float mid=w*.5f;
            Plate(139,56,220,61,scan,4);
            if(g.ballGame){Left("YOUR SIDE",43,43,13,dim);Left(Flux.Team(b.id)==0?"CYAN":"CORAL",43,66,22,RaceDirector.TeamColor(b.id),true);Right("#"+(b.id+1).ToString("00"),235,55,25,frost,true);}
            else{Left(split?b.nick+" / INTEGRITY":"INTEGRITY",43,45,14,dim);Right(""+b.hp,235,43,25,b.hp<30?alarm:frost,true);Bar(139,68,188,7,b.hp*.01f,b.hp<30?alarm:aqua,4);}
            if(!split)Chart(b,118,185,168,warning);
            bool urgent=g.left<=10&&!g.practice;
            Cut(mid,45,166,69,smoke);
            string clock=g.practice?"TRAINING":g.ballGame&&g.flux.Overtime?"OT":Clock(g.left);
            Label(clock,mid,31,g.practice?27:39,urgent?alarm:frost);
            Tag(g.ballGame?"VELOCITY / MATCH":g.practice?"FREE SESSION":"PORT MOVES  "+CeilToInt(g.move)+"s",mid,61,14,aqua);
            if(g.ballGame){
                Plate(mid-165,45,148,69,C(16,35,52,242),3);Plate(mid-165,11,148,4,ice,0);Tag("CYAN",mid-165,24,13,ice);Label(""+g.flux.Score[0],mid-165,51,42,frost);
                Plate(mid+165,45,148,69,C(55,24,35,242),3);Plate(mid+165,11,148,4,alarm,0);Tag("CORAL",mid+165,24,13,alarm);Label(""+g.flux.Score[1],mid+165,51,42,frost);
            }else{
                int position=1,lead=0;foreach(var o in g.boats){if(o.score>b.score)position++;lead=Max(lead,o.score);}
                float x=w-160;
                Plate(x,56,260,62,scan,4);
                Left("DELIVERED",x-111,55,15,dim);
                Label(g.rush?b.score+" / 25":""+b.score,x-4,53,32,frost);
                Plate(x+38,56,1,32,thin,0);Tag("P"+position,x+83,56,16,acid);
                Plate(x,109,260,38,scan,4);
                Left("CARGO  "+b.cargo+"/6",x-111,109,15,frost);
                for(int i=0;i<6;i++)Cut(x-18+i*23,109,19,13,i<b.cargo?mint:ghost);
            }
        }
        void Gear(Skiff b,float w,float h,int i){
            float y=h-66;
            if(!g.ballGame){
                int n=b.weapon;float cool=Clamp01((b.ready[n]-g.time)/Skiff.cooldown[n]);
                Plate(166,y,270,83,scan,4);
                Mark("current",65,y,42,powerFor(n));
                Left(Skiff.mounts[n],105,y-22,23,frost,true);
                Bar(194,y+1,155,5,1-cool,cool>0?alarm:aqua,1);
                Left(i==0?"F Fire    Q Switch":"M Fire    N Switch",105,y+20,15,dim);
            }
            float x=w-150;
            Plate(x,y,238,92,scan,4);
            Left(""+RoundToInt(b.speed*3.6f),x-101,y-24,41,frost,true);
            Left("KM/H",x-30,y-16,14,dim);
            Right(""+RoundToInt(b.fuel),x+99,y-22,28,b.boost?aqua:acid,true);
            Mark("current",x+39,y-19,20,b.boost?aqua:acid);
            Bar(x,y+8,201,10,b.fuel/100,b.fuel<20?alarm:b.boost?aqua:acid,10);
            Left("BOOST",x-101,y+28,13,dim);
            if(b.slide||b.rail!=0||b.lockCam||b.boost||!b.wet){
                string state=b.currentTime>0?"CURRENT":b.rail!=0?"GRIND":b.slide?(b.charge>.42f?"RELEASE":"SLIDING"):!b.wet?(b.canDodge?"DODGE READY":"AIRBORNE"):b.boost?"ACTIVE":"TARGET CAM";
                Right(state,x+101,y+28,13,b.charge>.42f?acid:aqua);
            }
        }
        static Color powerFor(int n)=>n==0?acid:C(192,130,250);
        void Hints(int i,Skiff b,float mid,float h){
            if(!g.hints||g.page==Page.Grid||b.rail!=0||split&&g.time>4)return;
            float y=h-37;
            if(g.time<6){
                Plate(mid,y,665,41,shadow,6);
                void Hint(string k,string text,float dx,float width){
                    Keycap(k,mid+dx,y,width);
                    Left(text,mid+dx+width*.5f+9,y,15,frost);
                }
                Hint(i==0?"WASD":"ARROWS","Drive",-279,72);
                Hint(i==0?"SHIFT":"/","Boost",-138,66);
                Hint(i==0?"E":".","Slide",-13,31);
                Hint(i==0?"SPACE":",","Jump",107,75);
                Hint(i==0?"V":"J","Target",236,31);
            }else if(g.practice||g.time<11){
                string help=g.practice?"R   Reset      1–6   Weapons       H   Hide       ESC   Pause":b.cargo>0&&!g.ballGame?"Cross the port ring to deliver":"H   Hide hints       ESC   Pause";
                Plate(mid,y,g.practice?488:328,35,shadow,5);Tag(help,mid,y,16,frost);
            }
        }
        void Hud(){
            split=g.humans==2;
            S=split?.79f:1;
            float w=W/S,h=H/g.humans/S;
            for(int i=0;i<g.humans;i++){
                Y=i*H/g.humans;
                var b=g.boats[i];var cam=g.views[i].cam;
                float center=w*.5f;
                Stamp("shade",center,h/2,w,h);
                float gap=Max(0,radius-Flat(b.p).magnitude-2);
                float closing=Vector3.Dot(Flat(b.p).normalized,Flat(b.rb.linearVelocity));
                bool warn=closing>4&&gap<closing*1.08f&&g.page==Page.Run&&b.rail==0;
                HeadingBar(b,w,h,warn);
                occupied=0;
                if(g.page!=Page.Grid&&g.time>.65f&&b.dead<=0){
                    Beacon(b,cam,g.Target(b),w,h,false);if(!g.ballGame&&g.move<=6)Beacon(b,cam,g.next,w,h,true);
                }
                foreach(var o in g.boats){
                    if(o==b||o.dead>0)continue;
                    var q=cam.WorldToViewportPoint(o.transform.position+Vector3.up*4.1f);
                    if(q.z<2||q.z>46||q.x<.075f||q.x>.925f||q.y<.22f||q.y>.78f)continue;
                    float x=q.x*w,y=(1-q.y)*h;
                    if(y<153&&x>w-320||!split&&x<245&&y<290||Abs(x-center)<90&&y>h*.33f)continue;
                    var box=new Rect(x-53,y-15,106,30);
                    bool hide=false;for(int j=0;j<occupied;j++)if(box.Overlaps(tags[j])){hide=true;break;}
                    if(hide||Physics.Linecast(cam.transform.position,o.p+Vector3.up*3,1<<terrain))continue;
                    tags[occupied++]=box;
                    Plate(x,y,99,27,shadow,4);Tag(o.nick,x-12,y,14,o.color);Tag(""+(g.ballGame?o.score:o.cargo),x+32,y,14,frost);
                }
                Gear(b,w,h,i);
                float ny=h*.737f;
                if(g.page==Page.Grid){
                    float y=split?h*.329f:h*.285f;
                    Pop(g.practice?"FREE PLAY":""+Max(1,CeilToInt(g.countdown)),center,y,g.practice?51:92,Color.white);
                    string objective=g.rush?"Deliver 25 cells in 60 seconds":g.ballGame?"Strike the orb into the rival goal":g.practice?"R resets your craft":"Collect cargo. Contest. Deliver.";
                    Cut(center,ny,385,47,smoke);Tag(objective,center,ny,19,frost);
                }else if(g.ballGame&&g.flux.GoalTime>0)Pop(g.flux.Scored==0?"CYAN SCORES":"CORAL SCORES",center,h*.318f,51,g.flux.Scored==0?ice:alarm);
                else if(g.ballGame&&g.flux.Kickoff>0)Pop(""+CeilToInt(g.flux.Kickoff),center,h*.318f,75,frost);
                else if(b.dead>0)Pop("BACK IN "+CeilToInt(b.dead),center,h*.318f,52,alarm);
                else if(g.time<.65f)Pop("GO",center,h*.31f,78,acid);
                else if(warn){
                    Cut(center,ny,188,42,smoke);
                    Label("WALL   "+CeilToInt(gap)+" m",center,ny-1,25,frost);
                    Mark("angle",center-71,ny,27,alarm,180);Mark("angle",center+71,ny,27,alarm);
                }else if(b.currentTime>0){
                    Cut(center,ny,180,41,smoke);
                    Mark("current",center-63,ny-2,21,aqua);
                    Label("SURGE",center+4,ny-3,24,frost);
                    Mark("current",center+62,ny-2,21,aqua);
                    Bar(center,ny+14,144,3,b.currentTime/.85f,aqua,1);
                }else if(b.rail!=0){
                    Cut(center,ny,291,45,smoke);
                    Left("GRIND    "+RoundToInt(b.grindMetres)+" m",center-122,ny-1,23,aqua,true);
                    Right(i==0?"SPACE   Jump":",    Jump",center+119,ny,15,frost);
                }else if(g.time<b.until){
                    Cut(center,ny,Clamp(b.notice.Length*11+57,191,383),42,smoke);
                    Tag(b.notice,center,ny,19,b.shock>.1f?alarm:acid);
                }
                Hints(i,b,center,h);
                if(b.shock>0){
                    Plate(center,4,w,9,new Color(1,.12f,.1f,b.shock),0);Plate(center,h-4,w,9,new Color(1,.12f,.1f,b.shock),0);
                }
            }
            S=1;X=Y=0;if(split)Plate(W/2,H/2,W,4,navy,0);
        }
    }
}
