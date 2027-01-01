using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using static UnityEngine.Mathf;
using static Regatta.RivetFight;
namespace Regatta
{
    public sealed partial class RivetDirector
    {
        Canvas canvas;
        RectTransform root;
        Font big,small;
        readonly List<Graphic> pool=new List<Graphic>();
        readonly Dictionary<System.Type,Stack<Graphic>> idle=new Dictionary<System.Type,Stack<Graphic>>();
        int cursor,cursorRow,hot=-1,buttonCount;
        float S=1,X,Y;
        Vector2 mouse,previous;
        readonly Rect[] buttons=new Rect[14];
        readonly bool[] enabledButton=new bool[14];
        readonly bool[] toggle=new bool[14];
        readonly static Color black=RGB(0x0c101a),metal=RGB(0x222c3b),paper=RGB(0xfff4d9),hint=RGB(0xaab7c9),gold=RGB(0xffc33e),orange=RGB(0xff6423),strip=RGB(0x0a101d,230),line=RGB(0x49556a);
        readonly static string[][] catalogue={Pilots,Frames,Tools,Mods,Cores};
        readonly static string[] slots={"MOUSE","CHASSIS","WEAPON","UTILITY","CORE"};
        readonly static string[][] copy={
            new[]{"Aviator","Deckhand","Troublemaker","Speed freak","Sweet tooth","Spellcaster","Hothead","Wildcard","Mathematician  /  3.14159…"},
            new[]{"Lightweight  /  Fast turns","Heavyweight  /  Extra armor","Armored nose  /  Strong rams","Top speed  /  Light armor","Heavy blade  /  +7 ram damage"},
            new[]{"Wide cuts  /  Rapid hits","Slow windup  /  Heavy damage","Toss rivals into the pits","Long reach  /  Big knockback",
                "Pierces front armor","360° sweep  /  Covers rear","Pull a rival toward you","Slow bite  /  Crushing damage"},
            new[]{"Dash in your drive direction","Block hits for 1.1 seconds","Stun nearby rivals for 0.9 s",
                "Push rivals within 5.5 m","2 s of speed and fast reload","Restore up to 36 armor"},
            new[]{"Factory settings","+20% damage  /  -20 armor","+36 armor  /  -10% speed","+13% speed  /  -24 armor","-30% knockback  /  -8% speed"}
        };
        readonly static string[] levels={"Rookie","Scrapper","Ace"};
        struct Pop {public float until;public Vector3 at;public string msg;public int side;}
        readonly Pop[] pops=new Pop[12];int popIndex;
        void Call(Vector3 p,int damage,int kind,int victim){
            pops[popIndex++%pops.Length]=new Pop{at=p,until=elapsed+.68f,msg=(kind==5?"EMP  ":kind==2?"LAUNCH  ":"")+"-"+damage,side=victim};
        }
        void ClearCalls(){System.Array.Clear(pops,0,pops.Length);popIndex=0;}
        void CreateHUD(){
            var go=new GameObject("Scoreboard",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            var scale=go.GetComponent<CanvasScaler>();scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1440,810);scale.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            root=(RectTransform)go.transform;
            small=Resources.Load<Font>("Inter");if(!small)small=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");big=Resources.Load<Font>("Barlow");if(!big)big=small;
        }
        T Draw<T>(float x,float y,float w,float h,Color color,float angle=0) where T:Graphic{
            T graphic=cursor<pool.Count?pool[cursor] as T:null;
            if(graphic==null){
                if(idle.TryGetValue(typeof(T),out var live)&&live.Count>0)graphic=(T)live.Pop();
                else{
                    var go=new GameObject(typeof(T).Name,typeof(RectTransform),typeof(CanvasRenderer),typeof(T));
                    graphic=go.GetComponent<T>();graphic.raycastTarget=false;
                    var rect=graphic.rectTransform;rect.SetParent(root,false);rect.anchorMax=rect.anchorMin=Vector2.up;
                }
                if(cursor==pool.Count)pool.Add(graphic);
                else{
                    var old=pool[cursor];old.gameObject.SetActive(false);
                    if(!idle.TryGetValue(old.GetType(),out var cache))idle.Add(old.GetType(),cache=new Stack<Graphic>());
                    cache.Push(old);pool[cursor]=graphic;
                }
            }
            // Keep the visual order identical to the draw order, even after a page swap.
            if(graphic.transform.GetSiblingIndex()!=cursor)graphic.transform.SetSiblingIndex(cursor);
            cursor++;if(!graphic.gameObject.activeSelf)graphic.gameObject.SetActive(true);
            graphic.color=color;var r=graphic.rectTransform;r.sizeDelta=new Vector2(w*S,h*S);
            r.anchoredPosition=new Vector2(X+x*S,-Y-y*S);r.localRotation=angle==0?Quaternion.identity:Quaternion.Euler(0,0,angle);
            return graphic;
        }

        void Label(string text,float x,float y,float size,Color tint,bool display=true,float a=0,TextAnchor align=TextAnchor.MiddleCenter,float width=260){
            // Keep small lettering legible in an embedded player. Request
            // larger glyphs on low-density canvases, preserving layout units.
            float density=canvas.scaleFactor<1.12f&&size*S<=38?2:1;
            var l=Draw<Text>(x,y,width*density,size*1.48f*density,tint,a);
            l.rectTransform.localScale=Vector3.one/density;
            l.font=display?big:small;l.fontSize=RoundToInt(size*S*density);l.fontStyle=FontStyle.Normal;
            l.alignment=align;l.horizontalOverflow=HorizontalWrapMode.Overflow;l.verticalOverflow=VerticalWrapMode.Overflow;l.supportRichText=false;
            l.text=text;
        }

        void Box(float x,float y,float w,float h,Color c,float angle=0){
            if(w<=0||h<=0)return;
            Draw<Image>(x,y,w,h,c,angle);
        }
        void L(string s,float x,float y,int size,Color c,bool heavy=false)=>Label(s,x+250,y,size,c,heavy,0,TextAnchor.MiddleLeft,500);
        void R(string s,float x,float y,int size,Color c,bool heavy=false)=>Label(s,x-250,y,size,c,heavy,0,TextAnchor.MiddleRight,500);
        void Stripe(float x,float y,Color c,int count=3,int h=22){
            for(int i=0;i<count;i++)Box(x+i*11,y,6,h,c,-21);
        }
        void Cut(float x,float y,float width,float height,Color c){
            float k=height*.16f;
            Box(x,y,width-2*k,height,c);
            for(int i=0;i<2;i++){
                float side=i==0?-1:1;
                Box(x+side*(width*.5f-k),y,2*k,height*.986f,c,-9);
            }
        }
        void Mark(float x,float y,float side,Color c){
            Box(x-3*side,y-4,12,3,c,-43*side);Box(x-3*side,y+4,12,3,c,43*side);
        }
        bool Zone(int id,float x,float y,float w,float h,bool arrows=false){
            buttons[id]=new Rect(x-w*.5f,y-h*.5f,w,h);
            enabledButton[id]=true;toggle[id]=arrows;buttonCount=Max(buttonCount,id+1);
            return (hot<0?cursorRow:hot)==id;
        }
        void Button(int id,string str,float x,float y,float w,float h,bool prime=false){
            bool on=Zone(id,x,y,w,h);
            Color fill=prime?(on?paper:gold):on?paper:metal;
            Cut(x,y,w,h,fill);
            Label(str,x,y,prime?34:23,on||prime?black:paper);
            if(prime){Stripe(x-w*.5f+26,y,black,3,21);Mark(x+w*.5f-25,y,1,black);}
        }
        void Small(int id,string txt,float x,float y,float w){
            bool on=Zone(id,x,y,w,44);
            Box(x,y,w,44,on?paper:strip);Label(txt,x,y,18,on?black:paper,false);
        }
        void Garage(){
            int n=player;var p=parts[n];Color team=teams[n];
            SidePanel(team);
            Stripe(56,39,team,3,16);L("FIGHT NIGHT     /     FIRST TO THREE",108,39,16,paper);
            L("RIVET",46,101,92,paper,true);L("RATS",269,101,92,team,true);
            bool versus=Zone(6,283,187,470,50,true);
            Box(283,187,470,50,versus?paper:metal);
            L(local?"LOCAL DUEL":"VS CPU",68,187,22,versus?black:paper,true);
            R(local?"Two players":levels[level],460,187,18,versus?black:paper);
            Mark(322,187,-1,versus?black:hint);Mark(496,187,1,versus?black:hint);
            L("BUILD    /    "+Who(n),49,250,22,team,true);
            Small(7,"Shuffle",456,248,122);
            for(int i=0;i<catalogue.Length;i++){
                int pick=p.Part(i);
                float y=311+i*68;
                bool on=Zone(1+i,283,y,470,65,true);
                Box(283,y,470,64,on?RGB(0x283546):RGB(0x141d2a));
                if(on)Box(50,y,4,64,team);
                L(slots[i],66,y-9,15,on?team:hint);
                int total=catalogue[i].Length;
                L(i==0?total+" pilots":CountOwned(i)+" / "+total,66,y+12,14,hint);
                L(catalogue[i][pick].ToUpperInvariant(),178,y-11,25,paper,true);
                L(copy[i][pick],178,y+13,14,hint);
                Mark(452,y,-1,paper);Mark(494,y,1,paper);
            }
            Button(0,local&&editing==0?"BUILD P2":"FIGHT",283,683,463,72,true);
            L("Click a row to see parts",51,757,16,hint);R("Enter   Fight",514,757,16,paper);
            Box(1008,47,800,2,RGB(0xfaf1ca,80));
            Small(8,"Unlocks    "+Available+" / "+TotalParts,723,48,213);
            if(!local)Small(11,"Practice last stand",973,48,235);
            Small(9,"Controls",1194,48,125);Small(10,muted?"Unmute":"Mute",1330,48,126);
            StatLine(p);
        }
        static int TotalParts=>Frames.Length+Tools.Length+Mods.Length+Cores.Length;
        void SidePanel(Color team){
            Box(286,405,572,810,RGB(0x0a101a,251));
            Box(573,405,4,810,team);
        }
        void StatLine(Build p){
            var team=teams[player];
            Box(1007,718,763,117,strip);
            Box(628,718,5,117,team);
            L("0"+(player+1)+"   /   "+Who(player),654,688,18,team,true);
            L(Pilots[p.mouse].ToUpperInvariant(),651,730,47,paper,true);
            string[] k={"ARMOR","SPEED","DAMAGE","REACH","RELOAD"};
            string[] val={MaxHP(p).ToString(),TopSpeed(p).ToString("0.0"),Power(p).ToString(),
                Reach[p.tool].ToString("0.0")+" m",ToolDelay(p).ToString("0.00")+" s"};
            for(int j=0;j<5;j++){
                float x=923+j*103;
                Box(x-52,717,1,66,line);
                Label(k[j],x,695,14,hint,false);Label(val[j],x,731,30,paper);
            }
            if(!Browsing)Label("DRAG TO ROTATE",1007,634,14,paper,false);
        }
        void PartShelf(){
            Color team=teams[player];
            var b=parts[player];
            int current=b.Part(shelf);
            int pick=preview>=0?preview:current;
            SidePanel(team);
            Stripe(55,43,team,3,16);
            L(Who(player)+(fromPit?"    /    PIT STOP     /     ONE SWAP":"    /    GARAGE"),105,43,17,paper);
            L(slots[shelf],45,109,67,paper,true);
            R(CountOwned(shelf)+" / "+catalogue[shelf].Length+" owned",511,114,17,hint);
            for(int i=0;i<catalogue[shelf].Length;i++){
                float y=shelf==0?188+i*55:195+i*63;
                float rowHeight=shelf==0?51:58;
                bool over=Zone(1+i,282,y,478,rowHeight+2);
                bool got=Owned(shelf,i);
                bool selected=i==pick;
                Color tone=selected?team:got?paper:hint;
                Box(282,y,478,rowHeight,selected?RGB(0x2a394b):RGB(0x141d2a));
                if(selected)Box(46,y,5,rowHeight,team);
                L(catalogue[shelf][i].ToUpperInvariant(),64,y-10,24,tone,true);
                L(copy[shelf][i],64,y+13,15,hint);
                string state=current==i?"FITTED":!got?"LOCKED":Fresh(shelf,i)?"NEW":fromPit?"SWAP":"EQUIP";
                R(state,501,y,18,current==i?team:!got||Fresh(shelf,i)?gold:over?paper:hint,true);
            }
            int goal=Award(shelf,pick);
            Cut(783,48,335,45,strip);
            Label("PREVIEW    /    "+catalogue[shelf][pick].ToUpperInvariant(),783,48,22,team);
            if(!Owned(shelf,pick)){
                Cut(1007,611,700,68,black);
                L(tasks[goal],697,604,20,gold);
                R(book.progress[goal]+" / "+goals[goal],1319,604,20,paper);
                Box(1007,630,618,5,line);
                float w=618f*book.progress[goal]/goals[goal];
                Box(698+w*.5f,630,w,5,gold);
            }else Label("DRAG TO ROTATE",1007,634,14,paper,false);
            StatLine(PreviewBuild());
            Button(0,fromPit?"BACK TO PIT STOP":"BACK TO GARAGE",282,735,472,58);
            L("Select a part to fit it",52,684,16,hint);
            R("Esc   Back",515,684,16,paper);
        }
        void TrophyShelf(){
            Box(720,405,1530,956,RGB(0x060b14,195));
            Box(720,405,930,752,RGB(0x0c1421,253));
            Box(720,31,930,4,gold);
            L("PART UNLOCKS",302,96,59,paper,true);
            R(UnlockedBuilds.ToString("N0")+" builds available",1132,96,22,gold);
            L(sessionOnly?"Progress is available for this session only.":"Both local drivers earn parts. Progress saves here after each round.",305,151,18,hint);
            for(int i=0;i<goals.Length;i++){
                float y=208+68*i;
                bool on=Zone(i+1,720,y,838,64);
                bool got=book.progress[i]>=goals[i];Color c=got?teams[1]:gold;
                Box(720,y,838,63,on?RGB(0x2a394b):RGB(0x151f30));
                Box(304,y,5,63,c);
                L(slots[awardRow[i]],326,y-12,13,hint);
                L(AwardName(i).ToUpperInvariant(),325,y+10,24,paper,true);
                L(tasks[i],535,y-7,18,paper);
                Box(741,y+15,410,4,line);
                float w=410f*book.progress[i]/goals[i];
                Box(536+w*.5f,y+15,w,4,c);
                R(got?"EARNED":book.progress[i]+" / "+goals[i],1083,y,20,c,true);
                Mark(1112,y,1,paper);
            }
            Button(0,"BACK TO GARAGE",720,716,835,60,true);
        }
        void Score(int i,float x,float y){
            for(int k=0;k<3;k++)Box(x+(i==0?1:-1)*k*37,y,29,11,wins[i]>k?teams[i]:line,-6);
        }
        void DuelHUD(){
            for(int i=0;i<2;i++){
                int s=i==0?1:-1;
                var a=sim.rigs[i];float x=720-396*s;var c=teams[i];
                Cut(x,61,582,94,strip);
                Box(x-270*s,40,5,25,c);
                if(i==0)L(Who(i)+"   /   "+NameOf(i),x-254,40,27,paper,true);
                else R(NameOf(i)+"   /   "+Who(i),x+254,40,27,paper,true);
                Label(a.onFoot?"ON FOOT":a.hp+"",x+(a.onFoot?221:233)*s,43,a.onFoot?21:29,a.onFoot?gold:c);
                Score(i,x+77*s,42);
                void Meter(float ratio,Color col){
                    float w=538*ratio;Box(x+s*(w-538)*.5f,78,w,22,col);
                }
                Meter(1,line);
                if(a.onFoot)Meter(sim.standTime/StandDuration,gold);
                else{Meter(ghost[i],paper);Meter(a.life,c);}
                for(int j=1;j<10;j++)Box(x-269+j*53.8f,78,3,23,black);
                float side=i==0?229:1211;
                Cut(side,755,390,78,strip);
                string hit=i==0?"LMB / SPACE":"K",mod=i==0?"RMB / SHIFT":"L";
                if(i==1&&!local){hit="CPU";mod="CPU";}
                for(int j=0;j<2;j++){
                    float px=side-91+182*j;
                    float reload=j==0?a.reload:a.cool;
                    float max=a.onFoot?(j==0?WrenchReload:DodgeReload):j==0?ToolDelay(a.build):Cooldown[a.mod];
                    float frac=1-Clamp01(reload/max);
                    L(j==0?hit:mod,px-78,734,14,hint,true);
                    bool full=!a.onFoot&&j==1&&a.mod==5&&a.life>=1;
                    R(full?"FULL":reload<=0?"READY":(Ceil(reload*10)*.1f).ToString("0.0")+"s",px+78,734,14,reload<=0?c:paper,true);
                    L(a.onFoot?(j==0?"WRENCH":"DODGE"):(j==0?Tools[a.tool]:Mods[a.mod]).ToUpperInvariant(),px-78,758,22,paper,true);
                    Box(px,780,156,4,line);Box(px-78+78*frac,780,156*frac,4,c);
                }
                Vector3 q=eye.WorldToViewportPoint(a.point+Vector3.up*3.02f);
                float bx=Clamp(q.x*1440,77,1363),by=Clamp((1-q.y)*810,137,676);
                string tag=a.onFoot?(a.dodge>0?"DODGE":Who(i)):a.shield?"BLOCK":a.stun>.42f?"STUN":a.overdrive?"BOOST":a.mod==5&&a.active>0?"HEAL":Who(i);
                Cut(bx,by,tag.Length>3?85:64,29,c);Label(tag,bx,by,19,black);
            }
            Cut(720,61,195,95,black);
            if(sim.lastStand){
                Label("LAST STAND",720,34,22,gold);
                Label((Ceil(10*sim.standTime)*.1f).ToString("0.0")+"s",720,72,48,sim.standTime<2?orange:paper);
                bool hunt=sim.runner==1&&!local;
                Cut(720,754,554,76,black);
                Stripe(466,754,gold,2,41);
                L(hunt?"PROTECT THE BATTERY":NameOf(sim.runner)+"   /   BREAK THE BATTERY",501,739,25,gold,true);
                L(hunt?"Tag the pilot or survive until time runs out.":local?"Dodge through and hit the gold pack. One tag ends it.":"Dodge through the bot. Hit the gold pack on its back.",501,767,16,paper);
                if(sim.launch>0){
                    Cut(720,166,440,58,gold);
                    Label(NameOf(sim.runner)+" EJECTED",720,166,40,black);
                }
            }else{
                Label("ROUND  "+round,720,34,17,hint,false);
                Label("0:"+CeilToInt(sim.remaining).ToString("00"),720,72,51,sim.sudden?orange:paper);
            }
            if(!sim.lastStand)ArenaHint();
            foreach(var pop in pops){
                if(pop.until<=elapsed)continue;
                float t=(pop.until-elapsed)/.68f;
                var q=eye.WorldToViewportPoint(pop.at);
                float x=Clamp(q.x*1440+(pop.side==0?-58:58),94,1346);
                float y=Clamp((1-q.y)*810-72-64*(1-t),120,710);
                int size=RoundToInt(42*Min(1,t*5));
                if(size<9)continue;
                Label(pop.msg,x+2,y+3,size,black);Label(pop.msg,x,y,size,gold);
            }
            if(page==Scene.Count||page==Scene.Fight&&age<.5f&&!sim.lastStand){
                string t=page==Scene.Count?(wait>1.4f?"3":wait>.7f?"2":"1"):"FIGHT!";
                Cut(720,368,365,98,gold);Label(t,720,367,76,black);
                Cut(720,443,482,42,black);Label("WRECK THE BOT, THEN TAG THE PILOT",720,444,23,paper);
            }
        }
        void ArenaHint(){
            if(sim.warning>.12f&&!sim.done){
                Cut(720,754,315,41,black);
                Label(sim.pulse>.01f?"PISTONS   /   LIVE":"PISTONS   /   STAND CLEAR",720,754,22,gold);
            }else if(page==Scene.Fight&&sim.clock>=5&&sim.clock<7.3f){
                Cut(720,754,315,41,black);
                Label(sim.clock<6?"PITS OPENING":"PITS LIVE",720,754,22,gold);
            }else if(page==Scene.Fight&&sim.clock<5){
                Cut(720,754,528,40,strip);
                Label(local?"WASD   /   Arrow keys to drive":"WASD drive    /    Left click attack    /    Right click utility",720,754,17,paper,false);
            }
        }
        void Sheet(string brow,string title,Color c,float width=746){
            Box(720,405,1540,944,RGB(0x070b13,152));
            Box(720,405,width,558,RGB(0x0d1420,251));
            Box(720,128,width,5,c);Stripe(770-width/2,173,c,3,18);
            L(brow,820-width/2,173,17,c);Label(title,720,239,66,paper);
        }
        void DrillMenu(bool result){
            bool won=result&&Winner==0;
            string title=!result?"LAST STAND":won?"ROUND STOLEN":sim.reason;
            Sheet("PRACTICE    /    "+NameOf(0)+"    /    SIX SECONDS",title,gold,805);
            string[] hints={"Run toward the bot with WASD.","Right-click to roll through it just before contact.","Hold left click to smash the gold battery on its back."};
            for(int i=0;i<3;i++){
                int y=310+i*47;
                Label("0"+(i+1),389,y,20,gold);
                L(hints[i],423,y,19,paper);
            }
            Label("One tag ends the chase. Practice keeps your unlocks unchanged.",720,465,16,hint,false);
            Button(0,result?"TRY AGAIN":"START PRACTICE",720,545,610,65,true);
            Button(1,"BACK TO GARAGE",720,620,610,51);
        }
        void Results(){
            bool draw=Winner==2;Color tint=draw?gold:teams[Winner];
            if(age<1.07f){
                if(age>.21f){
                    Cut(720,603,Max(495,sim.reason.Length*34+80),96,tint);Label(sim.reason,720,603,62,black);
                }
                return;
            }
            if(practice){DrillMenu(true);return;}
            Sheet(IsChampion?"SERIES COMPLETE   /   FIRST TO THREE":"ROUND "+round+"   /   "+sim.reason,
                draw?"DRAW":NameOf(Winner)+(IsChampion?" TAKES IT":" WINS"),tint);
            for(int i=0;i<2;i++){
                float x=i==0?563:877;
                Box(x,374,300,157,metal);Label(Who(i)+"     "+NameOf(i),x,320,22,teams[i]);
                Label(""+wins[i],x,372,72,paper);
                Label(sim.rigs[i].hits+(sim.rigs[i].hits==1?" hit":" hits")+"    /    "+sim.rigs[i].damage+" damage",x,430,16,hint,false);
            }
            if(awards!=0){
                float reveal=SmoothStep(0,1,(age-1.07f)*5);
                float y=88-(1-reveal)*108;
                string names=AwardNames();
                Cut(720,y,Mathf.Clamp(names.Length*13+210,490,1080),54,gold);
                Label("UNLOCKED    /    "+names,720,y,names.Length>48?21:25,black);
            }
            int nearest=Closest();
            if(nearest>=0){
                string task=tasks[nearest];
                Cut(720,724,744,52,strip);
                L(AwardName(nearest).ToUpperInvariant(),380,724,21,gold,true);
                L(task,542,724,17,paper);R(book.progress[nearest]+" / "+goals[nearest],1055,724,18,paper,true);
            }
            Label(draw?"No point awarded. Run it back.":IsChampion?"Three wins. That’s the series.":"Both bots get a full repair and one optional swap.",720,486,18,paper,false);
            Button(0,IsChampion?"REMATCH":"PIT STOP",720,558,590,69,true);
            Button(1,"BACK TO GARAGE",720,635,590,49);
        }
        void RefitMenu(){
            var b=parts[player];
            Sheet("ROUND "+(round+1)+"    /    "+Who(player)+"    /    "+NameOf(player),"PIT STOP",teams[player]);
            Label("Armor restored. Pick a category to swap one part.",720,289,18,hint,false);
            for(int i=1;i<=4;i++){
                float y=350+65*(i-1);
                bool on=Zone(i,720,y,632,61);
                Box(720,y,632,59,on?paper:metal);
                var col=on?black:paper;
                L(slots[i],428,y,20,col,true);
                L(catalogue[i][b.Part(i)].ToUpperInvariant(),592,y,25,col,true);
                var fresh=Opener(i);
                R(Fresh(i,fresh)?"NEW   "+catalogue[i][fresh].ToUpperInvariant():CountOwned(i)+" OWNED",
                    978,y,17,on?black:Fresh(i,fresh)?gold:hint,true);
                Mark(1008,y,1,col);
            }
            Button(0,"KEEP BUILD",720,628,632,62,true);
        }
        void Guide(){
            Sheet("RIVET RATS    /    GARAGE MANUAL","HOW TO FIGHT",gold,874);
            string[] hints={"Drive","Attack  /  hold to repeat","Utility","Aim","Last stand","On foot","Scoring","Pause   /   Sound   /   Music"};
            string[] keys={"P1   WASD               P2   Arrows","Left click or Space      P2   K","Right click or Shift      P2   L","Auto-face nearby rivals. Rear hits gain 32%.","Wrecked? You get 6s to hit the rear battery.","Attack  /  Wrench           Utility  /  Dodge roll","Tag, pit or most armor at 45s. First to 3.","P or Esc          M          T"};
            for(int i=0;i<hints.Length;i++){
                float y=295+i*37;
                L(hints[i],333,y,18,hint);
                L(keys[i],603,y,18,paper);Box(720,y+18,778,1,metal);
            }
            Button(0,"BACK",720,615,585,65,true);
        }
        void DrawPage(){
            if(!root)return;
            S=Min(root.rect.width/1440,root.rect.height/810);
            if(S<=0)return;
            X=(root.rect.width-1440*S)/2;Y=(root.rect.height-810*S)/2;
            cursor=buttonCount=0;System.Array.Clear(enabledButton,0,enabledButton.Length);
            switch(page){
                case Scene.Garage:Garage();break;
                case Scene.Parts:PartShelf();break;
                case Scene.Collection:TrophyShelf();break;
                case Scene.Drill:DrillMenu(false);break;
                case Scene.Fight:case Scene.Count:DuelHUD();break;
                case Scene.Guide:Guide();break;
                case Scene.Verdict:Results();break;
                case Scene.Refit:RefitMenu();break;
                case Scene.Paused:
                    Sheet("RIVET RATS    /    ROUND "+round,"TIME OUT",gold);
                    Button(0,"RESUME",720,349,552,73,true);
                    Button(1,"CONTROLS",720,444,552,62);
                    Button(2,practice?"END PRACTICE":"END SERIES",720,538,552,62);
                    Label("P or Esc to return",720,629,16,hint,false);
                    break;
            }
            for(int i=cursor;i<pool.Count;i++)if(pool[i].gameObject.activeSelf)pool[i].gameObject.SetActive(false);
        }
        void MenuInput(){
            previous=mouse;
            var pointer=Input.mousePosition;
            float scale=Max(.001f,canvas.scaleFactor*S);
            mouse=new Vector2((pointer.x-X*canvas.scaleFactor)/scale,(Screen.height-pointer.y-Y*canvas.scaleFactor)/scale);
            if(page==Scene.Verdict&&age<1.08f)return;
            if(buttonCount==0)return;
            if((mouse-previous).sqrMagnitude>1||Input.GetMouseButtonDown(0)){
                hot=-1;for(int i=0;i<buttonCount;i++)if(enabledButton[i]&&buttons[i].Contains(mouse))hot=i;
            }
            int step=(Tap(KeyCode.DownArrow)||Tap(KeyCode.S)?1:0)-(Tap(KeyCode.UpArrow)||Tap(KeyCode.W)?1:0);
            if(step!=0){
                hot=-1;
                cursorRow=(cursorRow+buttonCount+step)%buttonCount;
                fx.Cue(0);
            }
            if(page==Scene.Garage&&Tap(KeyCode.R)){RollBuild();return;}
            if(page==Scene.Garage&&Tap(KeyCode.Tab)&&local){editing=1-editing;angle=0;return;}
            if(Browsing){
                int idPreview=hot<0?cursorRow:hot;
                if(idPreview>0)TryPreview(idPreview-1);
            }
            int dx=(Tap(KeyCode.RightArrow)||Tap(KeyCode.D)?1:0)-(Tap(KeyCode.LeftArrow)||Tap(KeyCode.A)?1:0);
            bool click=Input.GetMouseButtonDown(0)&&hot>=0;
            bool confirm=Tap(KeyCode.Return)||Tap(KeyCode.KeypadEnter);
            if(!click&&!confirm&&dx==0)return;
            int id=click?hot:cursorRow;
            if(confirm&&!click&&page==Scene.Garage&&id>=1&&id<=6)id=0;
            if(dx!=0&&!toggle[id])return;
            if(click&&toggle[id]){
                cursorRow=id;
                if(id<=5&&mouse.x<429){Browse(id-1,false);fx.Cue(0);return;}
                dx=mouse.x<(id==6?384:473)?-1:1;
            }
            if(!click)hot=-1;
            if(dx==0)dx=1;
            if(page==Scene.Garage){
                if(id==0)NextPilot();
                else if(id<=5){Edit(id-1,dx);return;}
                else if(id==6){
                    int mode=((local?3:level)+4+dx)%4;
                    local=mode==3;if(!local){level=mode;editing=0;}
                }else if(id==7)RollBuild();
                else if(id==8)PageTo(Scene.Collection);
                else if(id==11){PageTo(Scene.Drill);}
                else if(id==9){beforeGuide=page;PageTo(Scene.Guide);}
                else{muted=!muted;AudioListener.pause=muted;if(!muted)PlayMusic();}
            }else if(page==Scene.Drill){
                if(id==0)StartPractice();else PageTo(Scene.Garage);
            }else if(page==Scene.Collection){
                if(id==0)PageTo(Scene.Garage);
                else{
                    Browse(awardRow[id-1],false);
                    cursorRow=awardPart[id-1]+1;
                    TryPreview(cursorRow-1);
                }
            }else if(Browsing){
                if(id==0)BackToBuild();
                else FitPart(id-1);
            }else if(page==Scene.Guide)PageTo(beforeGuide);
            else if(page==Scene.Paused){
                if(id==0)Pause();
                else if(id==1){beforeGuide=page;PageTo(Scene.Guide);}
                else NewSeries();
            }else if(page==Scene.Verdict){if(id==0)Between();else NewSeries();}
            else if(page==Scene.Refit){
                if(id==0)Refit(0);
                else{
                    Browse(id,true);
                    cursorRow=1+Opener(id);TryPreview(cursorRow-1);
                }
            }
            fx.Cue(1);
        }
    }
}
