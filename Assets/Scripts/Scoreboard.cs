using UnityEngine;
using static UnityEngine.Mathf;
using static Regatta.Course;
namespace Regatta {
    public sealed partial class Deck {
        static string Clock(float sec){int t=CeilToInt(sec);return t/60+":"+(t%60).ToString("00");}
        static Color scan=C(8,23,42,212),ghost=C(139,171,187,138),alarm=C(255,83,52);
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
            if(g.broadside)RailChart(x,y,unit);
            foreach(var o in Course.rocks){
                float r=Max(4,o.r*unit*2.17f);
                Plate(x+o.p.x*unit,y-o.p.z*unit,r,r,C(117,160,178,173),r*.48f);
            }
            if(!g.race){
                foreach(var it in g.course.items){
                    if(it.due>g.time || (g.broadside&&it.kind<0))continue;
                    if(it.kind<0)Plate(x+it.p.x*unit,y-it.p.z*unit,3,3,C(255,237,152,204),1.5f);
                    else Plate(x+it.p.x*unit,y-it.p.z*unit,4,4,C(225,150,255),1,45);
                }
                if(g.broadside)Plate(x,y,12,12,g.blowIn<2.25f?alarm:ice,6);
                else if(g.move<6)Plate(x+g.next.x*unit,y-g.next.z*unit,11,11,ice,6);
            }else foreach(var v in Course.gates)Plate(x+v.x*unit,y-v.z*unit,6,6,ice,1,45);
            foreach(var jet in g.jets)Mark("current",x+jet.x*unit,y-jet.y*unit,jet.w>0?14:9,aqua);
            if(g.broadside)PortChart(pilot,x,y,unit);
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
            Color tone=future?ice:g.race?acid:gold;
            float width=future?96:g.race?109:126;
            Cut(x,y,width,34,smoke);
            Tag(future?"NEXT":(g.race?"GATE   ":"FISH   ")+RoundToInt(gap)+" m",x,y,15,tone);
            if(edge)Mark("vector",x+side*(width*.5f+9),y,20,tone,side>0?0:180);
            else Mark("vector",x,y+24,17,tone,-90);
            tags[occupied++]=new Rect(x-width*.5f-4,y-19,width+8,51);
        }
        void HeadingBar(Skiff b,float w,float h,bool warning){
            float mid=w*.5f;
            Plate(144,56,228,62,scan,6);
            Left(split?b.nick+"    /    HULL":"HULL",47,45,15,dim);
            Right(""+b.hp,240,43,25,b.hp<30?alarm:frost,true);
            Bar(144,66,194,7,b.hp*.01f,b.hp<30?alarm:aqua,4);
            if(!split)Chart(b,118,185,168,warning);
            bool urgent=g.left<=10&&!g.race&&!g.practice;
            Cut(mid,44,166,69,smoke);
            string clock=g.race?Clock(g.time):g.practice?"FREE PLAY":Clock(g.left);
            Label(clock,mid,33,g.practice?28:39,urgent?alarm:frost);
            Tag(g.broadside?g.RuleName.ToUpperInvariant():g.race?"LAP  "+Min(2,1+b.passed/9)+" / 2":g.practice?"TRAINING":"FISH MOVES   "+CeilToInt(g.move)+"s",mid,62,14,g.move<=6?ice:aqua);
            int position=1,lead=0,peers=0;
            foreach(var o in g.boats){if(o.score>b.score)position++;if(o.score==b.score)peers++;lead=Max(lead,o.score);}
            float x=w-160;
            Plate(x,56,260,62,scan,6);
            Left(g.broadside?"PTS":g.race?"GATES":"SERVED",x-111,56,15,dim);
            Label(g.race?b.passed%9+" / 9":g.rush?b.score+" / 25":""+b.score,x-12,53,32,frost);
            Plate(x+33,56,1,32,thin,0);
            string stat=g.race?"P"+position+" / "+g.boats.Length:g.solo?"BEST  "+b.best:peers>1&&position==1?"TIED":position==1?"LEAD":"TOP  "+lead;
            Tag(stat,x+80,56,15,acid);
            if(g.broadside)Magazine(b,x);
            else if(!g.race){
                Plate(x,109,260,38,scan,6);
                Left("PIES   "+b.cargo+"/6",x-111,109,15,frost);
                for(int i=0;i<6;i++)Cut(x-18+i*23,109,19,13,i<b.cargo?gold:ghost);
            }
        }
        void Gear(Skiff b,float w,float h,int i){
            int n=b.weapon;float cool=Clamp01((b.ready[n]-g.time)/Skiff.cooldown[n]);
            float y=h-66;
            Plate(164,y,266,83,scan,7);
            Icon(""+n,75,y-3,74);
            Left(Skiff.mounts[n].ToUpperInvariant(),119,y-22,25,frost,true);
            Bar(196,y+1,154,5,1-cool,cool>0?alarm:aqua,1);
            if(g.broadside){
                Left(i==0?"F   Use       Q   Swap":"M   Use       N   Swap",119,y+20,15,dim);
                Plate(164,y-66,266,39,scan,6);
                Keycap(i==0?"LMB":"L",70,y-66,48);
                Left("SHOOT",107,y-66,15,frost);
                float load=1-Clamp01((b.ready[1]-g.time)/Skiff.cooldown[1]);
                Bar(228,y-66,92,5,load,load<1?gold:aqua,1);
            }else Left(i==0?"F   Fire       Q   Swap":"M   Fire       N   Swap",119,y+20,15,dim);
            float x=w-150;
            Plate(x,y,238,92,scan,7);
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
                if(g.broadside&&i==0)Hint("MOUSE","Aim",238,68);
                else Hint(i==0?"V":"J","Target",236,31);
            }else if(g.practice||g.time<11){
                string help=g.broadside?(g.rule==0?"Ride a rail into a ring for +20 extra":g.RuleHint):g.practice?"R   Reset      1–6   Weapons       H   Hide       ESC   Pause":b.cargo>0&&!g.race?"Cross the gold ring to deliver":"H   Hide hints       ESC   Pause";
                Plate(mid,y,g.practice?488:328,35,shadow,5);Tag(help,mid,y,16,frost);
            }
        }
        void Hud(){
            split=g.humans==2;
            S=split?.79f:1;
            float w=W/S,h=H/g.humans/S;
            for(int i=0;i<g.humans;i++){
                Y=i*H/g.humans;
                var b=g.boats[i+g.Viewer];var cam=g.views[i].cam;
                float center=w*.5f;
                Stamp("shade",center,h/2,w,h);
                float gap=Max(0,radius-Flat(b.p).magnitude-2);
                float closing=Vector3.Dot(Flat(b.p).normalized,Flat(b.velocity));
                bool warn=closing>4&&gap<closing*1.08f&&g.page==Page.Run&&b.rail==0;
                HeadingBar(b,w,h,warn);
                occupied=0;
                if(!g.broadside&&g.page!=Page.Grid&&g.time>.65f&&b.dead<=0){
                    Beacon(b,cam,g.Target(b),w,h,false);if(!g.race&&g.move<=6)Beacon(b,cam,g.next,w,h,true);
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
                    if(g.broadside){
                        bool crown=g.rule==1&&g.crownId==o.id;
                        Plate(x,y,g.online?122:98,29,shadow,4);
                        Tag(o.nick,x,y-3,o.nick.Length>10?12:14,crown?gold:o.guard>.22f?ice:frost);
                        Bar(x,y+9,84,3,o.hp*.01f,o.color,1);
                        continue;
                    }
                    Plate(x,y,99,27,shadow,4);Tag(o.nick,x-12,y,14,o.color);Tag(""+(g.race?o.passed:o.cargo),x+32,y,14,frost);
                }
                Gear(b,w,h,i);
                float ny=h*.737f;
                if(g.page==Page.Grid){
                    float y=split?h*.329f:h*.285f;
                    Pop(g.practice?"FREE PLAY":""+Max(1,CeilToInt(g.countdown)),center,y,g.practice?51:92,Color.white);
                    string objective=g.broadside?(g.rule==0?"Sink +25    /    Air +10    /    Gold ring +55":g.RuleBrief):g.rush?"Deliver 25 pies in 60 seconds":g.race?"Clear nine gates twice":g.practice?"R resets your boat":"Collect pies and feed the fish";
                    Cut(center,ny,g.broadside?460:385,47,smoke);Tag(objective,center,ny,19,frost);
                }else if(b.dead>0)Pop("BACK IN "+CeilToInt(b.dead),center,h*.318f,52,alarm);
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
                if(g.broadside&&g.page==Page.Run){Fight(b,cam,w,h);PortGuide(b,cam,w,h);}
                Hints(i,b,center,h);
                if(g.broadside&&g.page==Page.Run)Sight(b,cam,w,h);
                if(b.shock>0){
                    Plate(center,4,w,9,new Color(1,.12f,.1f,b.shock),0);Plate(center,h-4,w,9,new Color(1,.12f,.1f,b.shock),0);
                }
            }
            S=1;X=Y=0;if(split)Plate(W/2,H/2,W,4,navy,0);
        }
    }
}
