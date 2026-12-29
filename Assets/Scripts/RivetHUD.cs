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
        readonly static string[][] catalogue={Pilots,Frames,Tools,Mods};
        readonly static string[] slots={"MOUSE","CHASSIS","WEAPON","UTILITY"};
        readonly static string[][] copy={
            new[]{"Aviator","Deckhand","Troublemaker","Speed freak","Sweet tooth","Spellcaster","Hothead","Wildcard"},
            new[]{"Lightweight  /  Fast turns","Heavyweight  /  Extra armor","Armored nose  /  Better rams"},
            new[]{"Wide cuts  /  Rapid hits","Slow windup  /  Heavy damage","Toss rivals into the pits","Long reach  /  Big knockback"},
            new[]{"Dash in your drive direction","Block hits for 1.1 seconds","Stun a nearby rival for 0.9 s"}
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
            Box(286,405,572,810,RGB(0x0a101a,251));
            Box(573,405,4,810,team);
            Stripe(57,46,team,3,17);L("FIGHT NIGHT     /     FIRST TO THREE",107,46,16,paper);
            L("RIVET",48,117,98,paper,true);L("RATS",292,117,98,team,true);
            bool versus=Zone(5,283,207,466,54,true);
            Box(283,207,466,54,versus?paper:metal);
            L(local?"LOCAL DUEL":"VS CPU",69,207,22,versus?black:paper,true);
            R(local?"Two players":levels[level],456,207,18,versus?black:paper);
            Mark(321,207,-1,versus?black:hint);Mark(492,207,1,versus?black:hint);
            L("BUILD   /   "+Who(n),50,271,21,team,true);Small(6,"Shuffle",459,269,114);
            for(int i=0;i<4;i++){
                int pick=p.Part(i);
                float y=331+i*79;
                bool on=Zone(1+i,283,y,466,75,true);
                Box(283,y,466,74,on?RGB(0x283546):RGB(0x141d2a));
                if(on)Box(52,y,4,74,team);
                L(slots[i],68,y,17,on?team:hint);
                L(catalogue[i][pick].ToUpperInvariant(),194,y-11,28,paper,true);
                L(copy[i][pick],194,y+15,14,hint);
                Mark(454,y,-1,paper);Mark(497,y,1,paper);
            }
            Button(0,local&&editing==0?"BUILD P2":round>1?"NEXT ROUND":"FIGHT",283,668,462,74,true);
            L("Arrows  Change parts",52,752,16,hint);R("Enter  Confirm",512,752,16,paper);
            Box(1011,47,807,2,RGB(0xfaf1ca,80));
            Cut(758,48,284,45,strip);Label("THE FOUNDRY    /    01",758,48,21,paper);
            Small(7,"Controls",1194,48,125);Small(8,muted?"Unmute":"Mute",1330,48,126);
            Box(1007,712,763,121,strip);
            Box(628,712,5,121,team);
            L("0"+(n+1)+"   /   "+Who(n),657,684,18,team,true);
            L(NameOf(n),654,727,53,paper,true);
            string[] k={"ARMOR","SPEED","DAMAGE","REACH"};
            string[] val={Hull[p.frame].ToString(),Pace[p.frame].ToString("0.0"),Damage[p.tool].ToString(),Reach[p.tool].ToString("0.0")+" m"};
            for(int j=0;j<4;j++){
                float x=927+j*127;
                Box(x-63,709,1,67,line);
                Label(k[j],x,692,15,hint,false);Label(val[j],x,729,34,paper);
            }
            Label("DRAG TO ROTATE",1007,623,15,paper,false);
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
                Label(a.hp+"",x+233*s,43,29,c);
                Score(i,x+77*s,42);
                void Meter(float ratio,Color col){
                    float w=538*ratio;Box(x+s*(w-538)*.5f,78,w,22,col);
                }
                Meter(1,line);Meter(ghost[i],paper);Meter(a.life,c);
                for(int j=1;j<10;j++)Box(x-269+j*53.8f,78,3,23,black);
                float side=i==0?229:1211;
                Cut(side,755,390,78,strip);
                string hit=i==0?"SPACE":"K",mod=i==0?"SHIFT":"L";
                if(i==1&&!local){hit="CPU";mod="CPU";}
                for(int j=0;j<2;j++){
                    float px=side-91+182*j;
                    float reload=j==0?a.reload:a.cool;
                    float max=j==0?Reload[a.tool]:Cooldown[a.mod];
                    float frac=1-Clamp01(reload/max);
                    L(j==0?hit:mod,px-78,734,14,hint);
                    R(reload<=0?"READY":reload.ToString("0.0")+"s",px+78,734,14,reload<=0?c:paper);
                    L((j==0?Tools[a.tool]:Mods[a.mod]).ToUpperInvariant(),px-78,758,22,paper,true);
                    Box(px,780,156,4,line);Box(px-78+78*frac,780,156*frac,4,c);
                }
                Vector3 q=eye.WorldToViewportPoint(a.point+Vector3.up*3.02f);
                float bx=Clamp(q.x*1440,77,1363),by=Clamp((1-q.y)*810,137,676);
                string tag=a.shield?"BLOCK":a.stun>.42f?"STUN":Who(i);
                Cut(bx,by,tag.Length>3?85:64,29,c);Label(tag,bx,by,19,black);
            }
            Cut(720,61,195,95,black);
            Label("ROUND  "+round,720,34,17,hint,false);
            Label("0:"+CeilToInt(sim.remaining).ToString("00"),720,72,51,sim.sudden?orange:paper);
            if(sim.warning>.12f&&!sim.done){
                Cut(720,754,315,41,black);
                Label(sim.pulse>.01f?"PISTONS   /   LIVE":"PISTONS   /   STAND CLEAR",720,754,22,gold);
            }else if(page==Scene.Fight&&sim.clock>=5&&sim.clock<7.3f){
                Cut(720,754,315,41,black);
                Label(sim.clock<6?"PITS OPENING":"PITS LIVE",720,754,22,gold);
            }else if(page==Scene.Fight&&sim.clock<5){
                Cut(720,754,445,40,strip);
                Label(local?"WASD   /   Arrow keys to drive":"WASD to drive     /     Hold Space to attack",720,754,17,paper,false);
            }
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
            if(page==Scene.Count||page==Scene.Fight&&age<.5f){
                string t=page==Scene.Count?(wait>1.4f?"3":wait>.7f?"2":"1"):"FIGHT!";
                Cut(720,368,365,98,gold);Label(t,720,367,76,black);
                Cut(720,443,482,42,black);Label("BREAK THEIR BOT OR PUSH IT INTO A PIT",720,444,23,paper);
            }
        }
        void Sheet(string brow,string title,Color c,float width=746){
            Box(720,405,1540,944,RGB(0x070b13,152));
            Box(720,405,width,558,RGB(0x0d1420,251));
            Box(720,128,width,5,c);Stripe(770-width/2,173,c,3,18);
            L(brow,820-width/2,173,17,c);Label(title,720,239,66,paper);
        }
        void Results(){
            bool draw=Winner==2;Color tint=draw?gold:teams[Winner];
            if(age<1.07f){
                if(age>.21f){
                    Cut(720,603,495,96,tint);Label(sim.reason,720,603,62,black);
                }
                return;
            }
            Sheet(IsChampion?"SERIES COMPLETE   /   FIRST TO THREE":"ROUND "+round+"   /   "+sim.reason,
                draw?"DRAW":NameOf(Winner)+(IsChampion?" TAKES IT":" WINS"),tint);
            for(int i=0;i<2;i++){
                float x=i==0?563:877;
                Box(x,374,300,157,metal);Label(Who(i)+"     "+NameOf(i),x,320,22,teams[i]);
                Label(""+wins[i],x,372,72,paper);
                Label(sim.rigs[i].hits+" hits    /    "+sim.rigs[i].damage+" damage",x,430,16,hint,false);
            }
            Label(draw?"No point awarded. Run it back.":IsChampion?"Three wins. That’s the series.":"Both bots get a full repair and one optional swap.",720,486,18,paper,false);
            Button(0,IsChampion?"REMATCH":"PIT STOP",720,558,590,69,true);
            Button(1,"BACK TO GARAGE",720,635,590,49);
        }
        void RefitMenu(){
            var b=parts[player];
            Sheet("ROUND "+(round+1)+"    /    "+Who(player)+"    /    "+NameOf(player),"PIT STOP",teams[player]);
            Label("Keep your build or swap one part. Armor refills either way.",720,300,18,hint,false);
            for(int i=0;i<4;i++){
                float y=365+82*i;
                bool on=Zone(i,720,y,632,72);
                Box(720,y,632,72,on?gold:metal);
                var col=on?black:paper;
                L(i==0?"KEEP BUILD":slots[i],427,y,24,col,true);
                if(i>0){
                    int next=NextPart(i,player);
                    R(catalogue[i][b.Part(i)]+"   /   "+catalogue[i][next].ToUpperInvariant(),1013,y-10,19,col);
                    R(copy[i][next],1013,y+13,14,on?black:hint);
                }else R("No changes",1013,y,18,col);
            }
        }
        void Guide(){
            Sheet("RIVET RATS    /    GARAGE MANUAL","HOW TO FIGHT",gold,874);
            string[] hints={"Drive","Attack  /  hold to repeat","Utility","Aim","Scoring","Pause   /   Sound   /   Music"};
            string[] keys={"P1   WASD               P2   Arrows","Space or left click        K","Shift or right click        L","Auto-face nearby rivals. Hit their rear for +32%.","KO, pit, or most armor % at 45s. Win 3 rounds.","P or Esc          M          T"};
            for(int i=0;i<6;i++){
                float y=313+i*45;
                L(hints[i],333,y,18,hint);
                L(keys[i],603,y,18,paper);Box(720,y+22,778,1,metal);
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
                case Scene.Fight:case Scene.Count:DuelHUD();break;
                case Scene.Guide:Guide();break;
                case Scene.Verdict:Results();break;
                case Scene.Refit:RefitMenu();break;
                case Scene.Paused:
                    Sheet("RIVET RATS    /    ROUND "+round,"TIME OUT",gold);
                    Button(0,"RESUME",720,349,552,73,true);
                    Button(1,"CONTROLS",720,444,552,62);
                    Button(2,"END SERIES",720,538,552,62);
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
            int dx=(Tap(KeyCode.RightArrow)||Tap(KeyCode.D)?1:0)-(Tap(KeyCode.LeftArrow)||Tap(KeyCode.A)?1:0);
            bool click=Input.GetMouseButtonDown(0)&&hot>=0;
            bool confirm=Tap(KeyCode.Return)||Tap(KeyCode.KeypadEnter);
            if(!click&&!confirm&&dx==0)return;
            int id=click?hot:cursorRow;
            if(confirm&&!click&&page==Scene.Garage&&id>=1&&id<=5)id=0;
            if(dx!=0&&!toggle[id])return;
            if(click&&toggle[id]){
                cursorRow=id;
                dx=mouse.x<(id==5?384:476)?-1:1;
            }
            if(!click)hot=-1;
            if(dx==0)dx=1;
            if(page==Scene.Garage){
                if(id==0)NextPilot();
                else if(id<=4){Edit(id-1,dx);return;}
                else if(id==5){
                    int mode=((local?3:level)+4+dx)%4;
                    local=mode==3;if(!local){level=mode;editing=0;}
                }else if(id==6)RollBuild();
                else if(id==7){beforeGuide=page;PageTo(Scene.Guide);}
                else{muted=!muted;AudioListener.pause=muted;if(!muted)PlayMusic();}
            }else if(page==Scene.Guide)PageTo(beforeGuide);
            else if(page==Scene.Paused){
                if(id==0)Pause();
                else if(id==1){beforeGuide=page;PageTo(Scene.Guide);}
                else NewSeries();
            }else if(page==Scene.Verdict){if(id==0)Between();else NewSeries();}
            else if(page==Scene.Refit)Refit(id);
            fx.Cue(1);
        }
    }
}
