using UnityEngine;
using static UnityEngine.Mathf;
using static Regatta.Course;
namespace Regatta {
    public sealed partial class Deck {
        static string Clock(float sec){int t=CeilToInt(sec);return t/60+":"+(t%60).ToString("00");}
        static readonly Color scan=C(5,20,37,237),ghost=C(146,183,206,103),alarm=C(255,117,89);
        static readonly Color glass=C(17,44,64,243),spray=C(91,230,213),signal=C(218,250,51),amber=C(255,201,80);
        static readonly Color hudLine=C(209,241,255,72),hudText=C(189,215,229);
        // Let projected labels share the same keep-out zones as the fixed HUD.
        bool Claim(float x,float y,float width,float height){
            var frame=new Rect(x-width*.5f,y-height*.5f,width,height);
            for(int j=0;j<occupied;j++)if(frame.Overlaps(tags[j]))return false;
            if(occupied>=tags.Length)return false;
            tags[occupied++]=frame;return true;
        }
        void Surface(float x,float y,float width,float height){
            Plate(x,y+2,width+2,height+2,C(1,9,22,74),9);
            Plate(x,y,width,height,scan,8);
            Plate(x,y-height*.5f+1,width-14,1,hudLine,0);
        }
        void Control(string key,float x,float y,float width){
            Plate(x,y,width,24,glass,5);
            Tag(key,x,y,14,frost);
        }
        readonly Rect[] tags=new Rect[24];
        int occupied;
        void Bar(float x,float y,float width,float height,float amount,Color tint,int segments){
            Plate(x,y,width,height,ghost,1);
            float fill=width*Clamp01(amount),l=x-width*.5f;
            if(fill>.01f)Plate(l+fill*.5f,y,fill,height,tint,1);
            for(int i=1;i<segments;i++)Plate(l+width*i/segments,y,2,height,navy,0);
        }
        void Chart(Skiff pilot,float x,float y,float size,bool danger){
            float unit=size*.396f/radius;
            Plate(x,y,size+1,size+1,danger?alarm:C(180,223,237,115),size*.5f);
            Plate(x,y,size-4,size-4,C(3,23,39,207),size*.5f);
            Stamp("radar",x,y,size,size);
            if(g.broadside)RailChart(x,y,unit);
            foreach(var o in Course.rocks){
                float r=Max(4,o.r*unit*2.17f);
                Plate(x+o.p.x*unit,y-o.p.z*unit,r,r,C(117,160,178,173),r*.48f);
            }
            if(g.freeRide){
                foreach(var r in SeaLanes.Ramps)
                    Mark("angle",x+r.p.x*unit,y-r.p.z*unit,10,cream,90-r.yaw);
                Plate(x,y,10,10,g.blowIn<2.25f?alarm:ice,5);
            }else if(!g.race){
                foreach(var it in g.course.items){
                    if(it.due>g.time)continue;
                    if(g.pieRun&&it.kind<0){
                        // At this scale, show the local supply route instead of
                        // covering the chart with dots from the far shore.
                        if(pilot.cargo<3&&Dist(pilot.p,it.p)<94)
                            Plate(x+it.p.x*unit,y-it.p.z*unit,4.5f,4.5f,amber,2.25f);
                        continue;
                    }
                    if(g.broadside&&it.kind<0)continue;
                    if(it.kind<0)Plate(x+it.p.x*unit,y-it.p.z*unit,3,3,C(255,237,152,204),1.5f);
                    else Plate(x+it.p.x*unit,y-it.p.z*unit,4,4,C(225,150,255),1,45);
                }
                if(g.broadside)Plate(x,y,9,9,g.blowIn<2.25f?alarm:ice,5);
                else if(g.move<6)Plate(x+g.next.x*unit,y-g.next.z*unit,11,11,ice,6);
            }else foreach(var v in Course.gates)Plate(x+v.x*unit,y-v.z*unit,6,6,ice,1,45);
            foreach(var jet in g.jets)Mark("current",x+jet.x*unit,y-jet.y*unit,jet.w>0?12:8,spray);
            if(g.broadside)PortChart(pilot,x,y,unit);
            if(!g.pieRun&&!g.freeRide){
                var p=g.Target(pilot);float d=15+2*Sin(g.time*6);
                Plate(x+p.x*unit,y-p.z*unit,d,d,gold,d*.5f);Plate(x+p.x*unit,y-p.z*unit,8,8,navy,4);
            }
            foreach(var o in g.boats){
                if(o==pilot||o.dead>0)continue;
                if(g.teamRun){
                    bool friendly=g.Team(o.id)==g.Team(pilot.id);
                    float px=x+o.p.x*unit,py=y-o.p.z*unit;
                    Plate(px,py,12,12,navy,friendly?6:1,friendly?0:45);
                    Plate(px,py,8,8,RaceDirector.TeamColor(g.Team(o.id)),friendly?4:1,friendly?0:45);
                }else{
                    Plate(x+o.p.x*unit,y-o.p.z*unit,9,9,navy,5);
                    Plate(x+o.p.x*unit,y-o.p.z*unit,6,6,o.color,4);
                }
            }
            if(g.pieRun)FishChart(x,y,unit);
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
        // Keep Tide on the left and Ember on the right for every pilot,
        // including when two people share the same screen.
        void TeamTotals(float x,float y){
            Surface(x,y,240,60);
            Plate(x,y,1,41,hudLine,0);
            for(int team=0;team<2;team++){
                float side=x+team*120-60;
                Color inkColor=RaceDirector.TeamColor(team);
                Tag(RaceDirector.TeamName(team).ToUpperInvariant(),side,y-16,14,inkColor);
                Label(""+g.TeamScore(team),side,y+8,32,frost);
                Plate(side,y+28,96,3,inkColor,1);
            }
        }
        void HeadingBar(Skiff b,float w,float h,bool warning){
            float mid=w*.5f;
            Color hull=b.hp<30?alarm:spray;
            Surface(132,51,216,58);
            if(g.teamRun){
                int team=g.Team(b.id);
                hull=b.hp<30?alarm:RaceDirector.TeamColor(team);
                string who=split?"P"+(b.id+1):"HULL";
                Left(RaceDirector.TeamName(team).ToUpperInvariant()+"   /   "+who,40,41,15,RaceDirector.TeamColor(team));
            }else if(split)Left(b.nick+"   /   HULL",40,41,15,hudText);
            else{
                Plate(46,41,10,10,b.color,2,45);
                Left("HULL",61,41,15,hudText);
            }
            Right(""+b.hp,224,40,27,b.hp<30?alarm:frost,true);
            Bar(132,65,184,7,b.hp*.01f,hull,4);
            if(!split)Chart(b,112,177,164,warning);
            bool urgent=g.left<=10&&!g.race&&!g.practice;
            string clock=g.race?Clock(g.time):g.practice?"FREE PLAY":Clock(g.left);
            string mode=g.broadside?g.RuleName.ToUpperInvariant():g.race?"LAP  "+Min(2,1+b.passed/9)+" / 2":
                g.practice?"TRAINING":"FISH MOVES   "+CeilToInt(g.move)+"s";
            Surface(mid,51,184,72);
            Tag(mode,mid,33,14,urgent?alarm:spray);
            Label(clock,mid,60,g.practice?28:40,urgent?alarm:frost);
            if(!g.race&&!g.practice)Bar(mid,84,164,3,g.left/(g.broadside?90f:g.rush?60f:120f),urgent?alarm:spray,1);
            if(g.teamRun){TeamTotals(w-144,51);return;}

            int position=1,lead=0,peers=0;
            foreach(var o in g.boats){if(o.score>b.score)position++;if(o.score==b.score)peers++;lead=Max(lead,o.score);}
            float x=w-144;
            Surface(x,51,240,58);
            if(g.broadside){
                // Ties share rank. The gap is against the current leader.
                string standing=position==1?(peers>1?"TIED":"LEAD"):"P"+position;
                var accent=position==1?signal:hudText;
                Plate(x-80,51,62,40,position==1?signal:glass,5);
                Label(standing,x-80,50,22,position==1?navy:frost);
                Left(""+b.score,x-34,50,36,frost,true);
                Right("PTS",x+103,position==1?51:40,14,accent);
                if(position>1)Right("-"+(lead-b.score),x+103,61,20,amber,true);
            }else{
                Left(g.race?"GATES":"SERVED",x-106,51,14,hudText);
                Label(g.race?b.passed%9+" / 9":g.rush?b.score+" / 25":""+b.score,x-7,50,25,frost);
                string stat=g.race?"P"+position+" / "+g.boats.Length:g.solo?"BEST  "+b.best:peers>1&&position==1?"TIED":position==1?"LEAD":"TOP  "+lead;
                Right(stat,x+106,51,15,signal);
                if(!g.race){
                    Plate(x,105,240,38,scan,6);
                    Left("PIES   "+b.cargo+"/6",x-106,105,15,frost);
                    for(int i=0;i<6;i++)Cut(x-20+i*23,105,19,13,i<b.cargo?gold:ghost);
                }
            }
        }
        void Gear(Skiff b,float w,float h,int i){
            int n=b.weapon;
            float cool=Clamp01((b.ready[n]-g.time)/Skiff.cooldown[n]);
            float y=h-61;
            Surface(171,y,294,78);
            Plate(64,y,60,60,glass,6);
            Icon(""+n,64,y,55);
            Left(Skiff.mounts[n].ToUpperInvariant(),106,y-19,24,frost,true);
            Bar(204,y,196,4,1-cool,cool>0?amber:spray,1);
            Control(i==0?"F":"M",119,y+18,26);
            Left(g.broadside?"Use":"Fire",140,y+18,14,hudText);
            Control(i==0?"Q":"N",212,y+18,26);
            Left("Swap",233,y+18,14,hudText);
            if(g.broadside)Magazine(b,y-66);

            float x=w-144;
            Surface(x,y-6,240,90);
            Color fuel=b.fuel<20?alarm:b.boost?spray:signal;
            Left(""+RoundToInt(b.speed*3.6f),x-104,y-26,41,frost,true);
            Left("KM/H",x-36,y-20,14,hudText);
            Right(""+RoundToInt(b.fuel),x+104,y-24,30,fuel,true);
            Mark("current",x+43,y-24,22,fuel);
            Bar(x,y+2,208,9,b.fuel/100,fuel,10);
            Left("BOOST",x-104,y+21,14,hudText);
            if(b.slide||b.rail!=0||b.lockCam||b.boost||!b.wet||b.currentTime>0){
                string state=b.currentTime>0?"CURRENT":b.rail!=0?"GRIND":b.slide?(b.charge>.42f?"RELEASE":"SLIDING"):!b.wet?(b.canDodge?"DODGE READY":"AIRBORNE"):b.boost?"ACTIVE":"TARGET CAM";
                Right(state,x+104,y+21,14,b.charge>.42f?signal:spray);
            }
        }
        void Hints(int i,Skiff b,float mid,float h){
            if(!g.hints||g.page==Page.Grid||b.rail!=0||b.dead>0||split&&g.time>4)return;
            float y=h-42;
            if(g.time<4){
                // Do not repeat the keyboard legend across the whole view.
                Plate(mid,y,430,38,scan,5);
                Control(i==0?"WASD":"ARROWS",mid-164,y,76);
                Left("Drive",mid-116,y,15,frost);
                Control(i==0?"SHIFT":"/",mid-21,y,62);
                Left("Boost",mid+19,y,15,frost);
                Control(i==0?"SPACE":",",mid+110,y,68);
                Left("Jump",mid+151,y,15,frost);
            }else if(g.practice||g.time<8){
                string help=g.broadside?(g.rule==0?"Grind into a ring for 20 extra points":g.RuleHint):g.practice?"R   Reset      1–6   Weapons       H   Hide       ESC   Pause":b.cargo>0&&!g.race?"Cross the gold ring to deliver":"H   Hide hints       ESC   Pause";
                Plate(mid,y,g.practice?488:g.teamRun?436:348,35,scan,5);Tag(help,mid,y,16,frost);
            }
        }
        // A new boat starts a new session. Quick resets and pauses keep
        // the records, so a pilot can retry the same line from the start.
        Skiff rideBoat;
        float bestSpeed,bestAir,bestGrind;
        void RideHud(Skiff b,float w,float h,bool warn){
            if(rideBoat!=b){
                rideBoat=b;bestSpeed=bestAir=bestGrind=0;
            }
            float kph=b.speed*3.6f;
            bestSpeed=Max(bestSpeed,kph);
            bestGrind=Max(bestGrind,b.grindMetres);
            if(b.rail==0)bestAir=Max(bestAir,b.airTime);

            Chart(b,121,119,190,warn);
            float x=w-166,y=h-78,mid=w*.5f;
            Surface(x,y,280,102);
            Color tone=b.surge>0||b.currentTime>0?signal:b.boost?spray:frost;
            Right(""+RoundToInt(kph),x-39,y-17,55,tone,true);
            Left("KM/H",x-30,y-8,15,hudText);
            Right("PEAK",x+120,y-29,13,spray);
            Right(""+RoundToInt(bestSpeed),x+120,y-9,25,frost,true);
            Bar(x,y+15,240,6,b.speed/(g.tune.limit+7),tone,12);
            Left("FREE RIDE",x-120,y+32,14,spray);
            Right(b.currentTime>0?"CURRENT":b.surge>0?"SURGE":b.boost?"BOOSTING":"BOOST READY",x+120,y+32,14,tone);

            // Keep personal bests in the corner and reserve the center
            // of the water for the next jump or steering decision.
            Surface(149,y+12,246,78);
            Left("BEST AIR",43,y-5,14,hudText);
            Left("BEST GRIND",151,y-5,14,hudText);
            Left(bestAir.ToString("0.00")+" s",43,y+24,29,frost,true);
            Left(RoundToInt(bestGrind)+" m",151,y+24,29,frost,true);
            Plate(132,y+12,1,46,hudLine,0);

            string action=null;
            float charge=-1;
            var accent=spray;
            if(b.rail!=0){
                action="GRIND    "+RoundToInt(b.grindMetres)+" m";
            }else if(b.slide){
                bool ready=b.charge>.42f;
                charge=b.charge/.42f;
                action=ready?(b.cmd.gas>0?"RELEASE SLIDE":"ADD THROTTLE"):b.charge>0?"DRIFT":"STEER TO CHARGE";
                if(ready)accent=signal;
            }else if(!b.wet&&b.airTime>.12f){
                action="AIR    "+b.airTime.ToString("0.00")+" s";
            }else if(g.time<b.until){
                action=b.notice;accent=signal;
            }else if(warn){
                action="WALL    "+CeilToInt(Max(0,radius-Flat(b.p).magnitude-2))+" m";accent=amber;
            }else if(g.blowIn<RaceDirector.BlowWarning&&Flat(b.p).magnitude<32){
                action="BLOWHOLE    "+g.blowIn.ToString("0.0")+" s";accent=amber;
            }
            if(!string.IsNullOrEmpty(action)){
                float cy=h-120;
                Plate(mid,cy,Clamp(action.Length*12+52,216,476),44,scan,7);
                Label(action,mid,cy-(charge>=0?5:2),24,accent);
                if(charge>=0)Bar(mid,cy+13,172,4,charge,accent,1);
            }
            if(!g.hints)return;
            string hint=b.rail!=0?"Steer + Space to jump off the rail":
                !b.wet&&b.airTime>.2f?(b.canDodge?"Steer + Space to dodge":"Level out for a clean landing"):
                b.slide?"Hold W and release E when the bar fills":
                g.time<5?"WASD   Drive      Shift   Boost      Space   Jump":
                g.time<10?"Hold E through a turn, then release on the gas":
                g.time<15?"R   Reset boat      H   Hide hints      Esc   Pause":null;
            if(hint!=null){
                Plate(mid,h-45,Max(345,hint.Length*9+36),37,scan,6);
                Tag(hint,mid,h-45,16,frost);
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
                if(g.freeRide){RideHud(b,w,h,warn);continue;}
                HeadingBar(b,w,h,warn);
                occupied=0;
                float leftDepth=split?90:g.teamRun?374:g.broadside?340:264;
                Claim(132,leftDepth*.5f,248,leftDepth);
                Claim(center,45,198,90);
                Claim(w-144,g.broadside?42:62,284,g.broadside?84:124);
                if(g.broadside&&split)Claim(center+222,g.teamRun?69:52,230,g.teamRun?108:74);
                Skiff receiver=null;
                if(g.broadside&&g.page==Page.Run){
                    if(g.time>=.65f&&b.dead<=0){
                        Vector2 aim=b.cmd.pointing?b.cmd.cursor:(Vector2)cam.WorldToViewportPoint(b.p+Vector3.up+b.sight.dir*b.sight.range);
                        Claim(aim.x*w,(1-aim.y)*h,66,66);
                    }
                    if(g.teamRun&&b.dead<=0&&b.cargo>0){
                        receiver=g.Receiver(b);
                        if(receiver)PassGuide(b,receiver,cam,w,h);
                    }
                    Fight(b,cam,w,h);PortGuide(b,cam,w,h);
                }
                if(!g.broadside&&g.page!=Page.Grid&&g.time>.65f&&b.dead<=0){
                    Beacon(b,cam,g.Target(b),w,h,false);if(!g.race&&g.move<=6)Beacon(b,cam,g.next,w,h,true);
                }
                foreach(var o in g.boats){
                    if(o==b||o==receiver||o.dead>0)continue;
                    var q=cam.WorldToViewportPoint(o.transform.position+Vector3.up*4.1f);
                    bool ally=g.teamRun&&g.Team(o.id)==g.Team(b.id);
                    if(q.z<2||q.z>(ally?90:46)||q.x<.075f||q.x>.925f||q.y<.22f||q.y>.78f)continue;
                    float x=q.x*w,y=(1-q.y)*h;
                    if(y<153&&x>w-320||!split&&x<245&&y<290||Abs(x-center)<90&&y>h*.33f)continue;
                    float tagWidth=g.online?Max(112,18+o.nick.Length*11):98;
                    if(g.teamRun)tagWidth+=56;
                    if(x<tagWidth*.5f+7||x>w-tagWidth*.5f-7)continue;
                    if(y>h-166&&x<328+tagWidth*.5f||y>h-131&&x>w-278-tagWidth*.5f)continue;
                    if(Physics.Linecast(cam.transform.position,o.p+Vector3.up*3,1<<terrain)||!Claim(x,y,tagWidth+8,36))continue;
                    if(g.broadside){
                        if(g.teamRun){
                            Color tint=RaceDirector.TeamColor(g.Team(o.id));
                            Plate(x,y,tagWidth,33,scan,6);
                            Plate(x-tagWidth*.5f+15,y-3,10,10,tint,ally?5:1,ally?0:45);
                            Tag(o.nick,x-8,y-3,o.nick.Length>10?13:15,tint);
                            Icon("pie",x+tagWidth*.5f-31,y-3,21);
                            Label(""+o.cargo,x+tagWidth*.5f-13,y-4,18,frost);
                            Bar(x,y+10,tagWidth-24,3,o.hp*.01f,tint,1);
                            continue;
                        }
                        bool crown=g.rule==1&&g.crownId==o.id;
                        Plate(x,y,tagWidth,31,scan,5);
                        Tag(o.nick,x,y-3,o.nick.Length>10?13:15,crown?gold:o.guard>.22f?ice:frost);
                        Bar(x,y+9,84,3,o.hp*.01f,o.color,1);
                        continue;
                    }
                    Plate(x,y,99,27,shadow,4);Tag(o.nick,x-12,y,14,o.color);Tag(""+(g.race?o.passed:o.cargo),x+32,y,14,frost);
                }
                Gear(b,w,h,i);
                float ny=h*.78f;
                if(g.page==Page.Grid){
                    float y=split?h*.329f:h*.285f;
                    Pop(g.practice?"FREE PLAY":""+Max(1,CeilToInt(g.countdown)),center,y,g.practice?51:92,Color.white);
                    string objective=g.broadside?(g.rule==0?"Sink +25    /    Air +10    /    Gold ring +55":g.RuleBrief):g.rush?"Deliver 25 pies in 60 seconds":g.race?"Clear nine gates twice":g.practice?"R resets your boat":"Collect pies and feed the fish";
                    if(g.teamRun)objective=(i==0?"X":"U")+"   Pass a pie       /       Feed the fish within 6s for +5";
                    Plate(center,ny,g.teamRun?544:g.broadside?472:385,46,scan,7);Tag(objective,center,ny,18,frost);
                }else if(b.dead>0)Pop("BACK IN "+CeilToInt(b.dead),center,h*.318f,52,alarm);
                else if(g.time<.65f)Pop("GO",center,h*.31f,70,signal);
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
                if(g.broadside&&g.page==Page.Run&&g.time>=.65f)Sight(b,cam,w,h);
                if(b.shock>0){
                    Plate(center,4,w,9,new Color(1,.12f,.1f,b.shock),0);Plate(center,h-4,w,9,new Color(1,.12f,.1f,b.shock),0);
                }
            }
            S=1;X=Y=0;if(split)Plate(W/2,H/2,W,4,navy,0);
        }
    }
}
