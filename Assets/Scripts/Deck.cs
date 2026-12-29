using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using static UnityEngine.Mathf;
using static Regatta.Course;

namespace Regatta
{
    // Native uGUI. A retained pool of labels, plates and illustrations is
    // repositioned as the viewport changes. Logical dimensions are 1440 x 810.
    public sealed partial class Deck:MonoBehaviour
    {
        RaceDirector g;
        RectTransform root;
        Canvas canvas;
        Font big,small;
        Texture2D title,cay,tub;
        readonly Dictionary<string,Texture2D> ink=new Dictionary<string,Texture2D>();
        readonly List<Graphic> pool=new List<Graphic>();
        readonly Dictionary<System.Type,Stack<Graphic>> idle=new Dictionary<System.Type,Stack<Graphic>>();
        readonly List<Rect> hits=new List<Rect>();
        int cursor,choice,adjust;
        float W,H,S,X,Y,enter;
        bool split;
        Vector2 mouse;
        Page prior;
        Sprite round;
        static Color C(byte r,byte g,byte b,byte a=255)=>new Color32(r,g,b,a);
        static readonly Color navy=C(13,24,53),panel=C(18,34,65,241),sea=C(34,65,101),gold=C(255,201,35),cream=C(255,246,210),red=C(252,70,57),ice=C(128,235,255),mint=C(126,250,169),shadow=C(8,14,37,196);
        public void Init(RaceDirector game){
            g=game;
            var go=new GameObject("Scoreboard",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            var scale=go.GetComponent<CanvasScaler>();scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1440,810);scale.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            root=(RectTransform)go.transform;
            small=Resources.Load<Font>("Inter");if(!small)small=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");big=Resources.Load<Font>("Barlow");if(!big)big=small;
            title=Resources.Load<Texture2D>("Title");cay=Resources.Load<Texture2D>("Cay");tub=Resources.Load<Texture2D>("Tub");
            foreach(var n in new[]{"0","1","2","3","4","5","rat","fish","flag","pie","boost","heart","crate","aero","vector","angle","radar","facade","veil","current","slice","mark","shade"})ink[n]=Resources.Load<Texture2D>("Ink/"+n);
            var tex=new Texture2D(48,48,TextureFormat.RGBA32,false);tex.wrapMode=TextureWrapMode.Clamp;
            for(int j=0;j<48;j++)for(int i=0;i<48;i++){
                float d=new Vector2(Max(0,Abs(i-23.5f)-3),Max(0,Abs(j-23.5f)-3)).magnitude;
                tex.SetPixel(i,j,new Color(1,1,1,Clamp01(20.9f-d)));
            }
            tex.Apply();round=Sprite.Create(tex,new Rect(0,0,48,48),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(22,22,22,22));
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
        void Plate(float x,float y,float w,float h,Color color,float r=15,float a=0){
            var image=Draw<Image>(x,y,Max(.01f,w),h,color,a);
            image.sprite=r>0?round:null;image.type=r>0?Image.Type.Sliced:Image.Type.Simple;
            if(r>0)image.pixelsPerUnitMultiplier=22/Max(1,r*S);
        }
        void Picture(Texture tex,float x,float y,float w,float h,float angle=0){
            var img=Draw<RawImage>(x,y,w,h,Color.white,angle);img.texture=tex;
        }
        void Icon(string name,float x,float y,float size,float a=0)=>Picture(ink[name],x,y,size,size,a);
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
        void Pop(string text,float x,float y,float size,Color tint,float a=0){
            Label(text,x+2,y+size*.083f,size,navy,true,a);
            Label(text,x,y,size,tint,true,a);
        }
        void Backdrop(Texture2D t){
            float s=Max(W/t.width,H/t.height);Picture(t,W/2,H/2,t.width*s,t.height*s);
        }
        static Color frost=C(244,250,255),dim=C(169,195,214),acid=C(218,250,51),aqua=C(91,230,213),smoke=C(4,16,32,219),thin=C(201,240,255,50);
        static readonly Color depth=C(6,20,36),deckTile=C(18,46,68,249),deckFocus=C(22,64,82);
        void Stamp(string name,float x,float y,float w,float h,float a=0)=>Picture(ink[name],x,y,w,h,a);
        void Mark(string name,float x,float y,float s,Color tint,float a=0){
            var img=Draw<RawImage>(x,y,s,s,tint,a);img.texture=ink[name];
        }
        void Cut(float x,float y,float w,float h,Color tint){
            Draw<RawImage>(x,y,w,h,tint).texture=ink["aero"];
        }
        void Tag(string text,float x,float y,float size,Color color)=>Label(text,x,y,size,color,false);
        void Left(string text,float x,float y,float size,Color tint,bool display=false)=>Label(text,x+175,y,size,tint,display,0,TextAnchor.MiddleLeft,350);
        void Right(string text,float x,float y,float size,Color tint,bool display=false)=>Label(text,x-175,y,size,tint,display,0,TextAnchor.MiddleRight,350);
        void Keycap(string key,float x,float y,float width=32){
            Plate(x,y,width,25,C(237,248,255,226),4);
            Tag(key,x,y,14,navy);
        }
        void Section(string text,float x,float y){
            Mark("current",x+14,y,29,acid);
            Left(text,x+41,y,17,aqua);
        }
        float T=>Time.unscaledTime;
        // Each menu glyph uses the same compact grid and stroke weight.
        void MenuGlyph(string glyph,float x,float y,Color color,Color fill){
            if(glyph=="play"){
                Mark("vector",x,y,25,color);
            }else if(glyph=="ride"){
                Mark("current",x,y,30,color);
            }else if(glyph=="crew"){
                Plate(x+5,y-6,11,11,color,6);Plate(x+6,y+7,18,10,color,5);
                Plate(x-5,y-5,17,17,fill,9);Plate(x-5,y-5,12,12,color,6);
                Plate(x-5,y+8,24,16,fill,8);Plate(x-5,y+8,20,11,color,6);
            }else if(glyph=="setup"){
                for(int i=-1;i<=1;i++){
                    float offset=i==0?-5:5;
                    Plate(x,y+9*i,26,2.5f,color,1);
                    Plate(x+offset,y+9*i,7,7,color,4);
                }
            }else if(glyph=="guide"){
                Plate(x,y,23,28,color,3);Plate(x,y,18,23,fill,1);
                Plate(x,y-5,12,2.5f,color,1);Plate(x,y,12,2.5f,color,1);Plate(x-2,y+5,8,2.5f,color,1);
            }
        }
        void Button(string name,float x,float y,float w,float h,string ico=null,float font=32){
            int n=hits.Count;hits.Add(new Rect(x-w*.5f,y-h*.5f,w,h));bool active=choice==n;
            var fill=active?acid:deckTile;
            float left=x-w*.5f,right=x+w*.5f;
            Plate(x,y,w,h,fill,7);
            if(ico!=null)MenuGlyph(ico,left+34,y,active?depth:aqua,fill);
            Left(name.ToUpperInvariant(),left+(ico==null?24:66),y-font*.045f,font,active?depth:frost,true);
            if(ico=="crew")Right("2–8 pilots",right-54,y,16,active?depth:dim);
            if(ico=="ride"&&!g.freeRide)Right("Solo",right-54,y,16,active?depth:dim);
            Mark("angle",right-26,y,22,active?depth:dim);
        }
        void Option(string name,string value,float x,float y,float w,bool locked=false){
            int n=hits.Count;hits.Add(new Rect(x-w*.5f,y-30,w,60));
            bool active=choice==n;
            var focus=active&&!locked;
            Plate(x,y,w,62,focus?deckFocus:locked?C(13,34,50,215):deckTile,6);
            if(focus)Plate(x-w*.5f+2,y,4,42,acid,2);
            Left(name,x-w*.5f+23,y,19,locked?dim:frost);
            Label(value.ToUpperInvariant(),x+w*.20f,y-1,27,focus?acid:locked?dim:frost);
            if(!locked){
                for(int i=-1;i<=1;i+=2){
                    float cx=x+w*.20f+(w*.30f-28)*i;
                    Plate(cx,y,35,35,depth,5);
                    Mark("angle",cx,y,19,focus?acid:aqua,i<0?180:0);
                }
            }
        }
        bool stick;
        void OnDestroy(){if(round){Destroy(round.texture);Destroy(round);}}

        public void Open(Page p){choice=0;enter=Time.unscaledTime;hits.Clear();mouse=Input.mousePosition;}
        bool Key(KeyCode k)=>Input.GetKeyDown(k);
        public void Navigate(){
            if(g.partyOpen||g.online||hits.Count<1)return;
            int before=choice;
            var pos=(Vector2)Input.mousePosition;bool click=Input.GetMouseButtonDown(0);
            float x=pos.x/canvas.scaleFactor,y=H-pos.y/canvas.scaleFactor;
            bool moved=(mouse-pos).sqrMagnitude>1;mouse=pos;
            int over=-1;
            for(int i=0;i<hits.Count;i++)if(hits[i].Contains(new Vector2(x,y)))over=i;
            if((click||moved)&&over>=0)choice=over;
            float ha=Input.GetAxisRaw("Pad1Axis0"),va=Input.GetAxisRaw("Pad1Axis1");
            bool flick=!stick&&Max(Abs(ha),Abs(va))>.64f;
            if(flick)stick=true;else if(Max(Abs(ha),Abs(va))<.35f)stick=false;
            bool vert=Abs(va)>Abs(ha);
            int lastChoice=choice;
            if(Key(KeyCode.DownArrow)||Key(KeyCode.S)||flick&&vert&&va<0)choice=(choice+1)%hits.Count;
            if(Key(KeyCode.UpArrow)||Key(KeyCode.W)||flick&&vert&&va>0)choice=(choice+hits.Count-1)%hits.Count;
            bool cancel=Key(KeyCode.Escape)||Key(KeyCode.JoystickButton1)||(g.page==Page.Pause&&Key(KeyCode.P));
            bool accept=Key(KeyCode.Return)||Key(KeyCode.KeypadEnter)||Key(KeyCode.Space)||Key(KeyCode.JoystickButton0)||(click&&over>=0);
            if(Key(KeyCode.M)){g.muted=!g.muted;g.Save();g.sound.Navigate(2);}
            adjust=Key(KeyCode.LeftArrow)||Key(KeyCode.A)?-1:Key(KeyCode.RightArrow)||Key(KeyCode.D)?1:0;
            if(flick&&!vert)adjust=ha<0?-1:1;
            if(g.page==Page.Setup&&g.solo&&(choice==2||choice==3)&&lastChoice!=choice)choice=lastChoice==1?4:1;
            if(g.page==Page.Results&&adjust!=0){choice=(choice+3+adjust)%3;g.sound.Navigate(0);return;}
            if(!accept&&!cancel&&adjust==0){if(choice!=before)g.sound.Navigate(0);return;}
            int d=adjust==0?click&&x<hits[choice].center.x? -1:1:adjust;
            if(g.page==Page.Audio){AdjustMix(x,click&&over>=0,d,accept,cancel);return;}
            g.sound.Navigate(cancel?-1:adjust!=0?2:1);
            if(g.page==Page.Home&&accept){
                if(choice==0)g.StartGame();
                else if(choice==1&&g.HasParty)g.OpenParty();
                else{
                    int item=choice-(g.HasParty?1:0);
                    if(item==1){
                        g.rule=g.freeRide?0:RaceDirector.FreeRule;
                        g.mode=4;g.StartGame();
                    }
                    else if(item==2)g.SetPage(Page.Setup);
                    else if(item==5)g.sound.radio.Next(1);
                    else{prior=Page.Home;g.SetPage(item==3?Page.Help:Page.Audio);}
                }
            }else if(g.page==Page.Help&&(accept||cancel))g.SetPage(prior);
            else if(g.page==Page.Setup){
                if(cancel||choice==6&&accept){g.SetPage(Page.Home);return;}
                switch(choice){
                    case 0:
                        int count=4+RaceDirector.RuleNames.Length;
                        int mode=((g.broadside?4+g.rule:g.mode)+count+d)%count;
                        g.mode=Min(4,mode);g.rule=Max(0,mode-4);
                        if(g.teamRun)g.size=Clamp((g.size+1)/2,2,4)*2;
                        if(!g.broadside)g.stage%=2;
                        break;
                    case 1:
                        int maps=g.broadside?RaceDirector.MapNames.Length:2;
                        g.stage=(g.stage+maps+d)%maps;
                        break;
                    case 2:
                        if(g.teamRun){
                            int seats=g.crewSize==1?0:g.together?2:1;
                            seats=(seats+3+d)%3;
                            g.crewSize=seats==0?1:2;g.together=seats==2;
                        }else if(!g.solo)g.crewSize=3-g.crewSize;
                        break;
                    case 3:
                        if(g.teamRun)g.size=4+2*((g.size/2-2+3+d)%3);
                        else if(!g.solo)g.size=2+(g.size-2+7+d)%7;
                        break;
                    case 4:g.handling=(g.handling+d+3)%3;g.Save();break;
                    case 5:if(accept)g.StartGame();break;
                }
            }else if(g.page==Page.Pause){
                if(cancel||choice==0&&accept)g.SetPage(g.countdown>0?Page.Grid:Page.Run);
                else if(choice==1){g.handling=(g.handling+d+3)%3;g.Save();}
                else if(choice==2&&accept){prior=Page.Pause;g.SetPage(Page.Audio);}
                else if(choice==3&&accept){prior=Page.Pause;g.SetPage(Page.Help);}
                else if(choice==4&&accept)g.StartGame();
                else if(choice==5&&accept)g.Home();
            }else if(g.page==Page.Results){
                if(cancel||choice==2&&accept)g.Home();
                else if(accept){if(choice==0)g.StartGame();else{g.Home();g.SetPage(Page.Setup);}}
            }
        }
        string Style=>g.handling==0?"Smooth":g.handling==1?"Sport":"Twitch";
        string Stage=>RaceDirector.MapNames[g.stage];
        string Mode=>g.broadside?g.RuleName:RaceDirector.modes[g.mode];
        string TeamSize=>(g.size/2)+" v "+(g.size/2);
        string LocalPilots=>g.solo?"Solo only":g.crewSize==1?"One":!g.teamRun?"Split screen":g.together?"Split co-op":"Split versus";
        void Home(){
            float x=W*.055f,y=H*.5f;
            float iw=Max(W,H*16/9),ih=iw*9/16;
            Picture(title,W-iw*.5f,y,iw,ih);
            Stamp("facade",W*.5f,y,W,H);
            float width=Min(W*.304f,500),mid=x+width*.5f;
            bool online=g.HasParty;
            Stamp("mark",mid,y-262,width*1.04f,width*.275f);
            Left("B R O A D S I D E",x+2,y-175,30,aqua,true);
            Plate(mid+97,y-173,width-195,2,thin,0);
            bool classic=!g.broadside;
            string intro=classic?(g.race?"Win two laps through the gates.":g.practice?"Try every weapon with unlimited boost.":g.rush?"Deliver 25 pies in a minute.":"Feed the fish before the other pilots."):
                g.freeRide?"Ride solo with unlimited boost.":g.teamRun?"Pass to a teammate and feed the fish.":g.pieRun?"Collect pies and feed the moving fish.":g.rule==0?"Sink rivals and chase the gold ring.":g.rule==1?"Steal the crown and hold it for points.":"Claim the four ports and defend them.";
            Left(intro,x+2,y-117,20,frost);
            Button(g.freeRide?"Free Ride":"Play "+Mode,mid,y-(online?58:52),width,online?64:70,"play",33);
            if(online)Button("Play online",mid,y+12,width,62,"crew",31);
            Button(g.freeRide?"Play Broadside":"Free Ride",mid,y+(online?82:28),width,online?62:70,"ride",31);
            Button("Match setup",mid,y+(online?152:108),width,online?62:68,"setup",31);
            Button("How to play",mid,y+(online?222:186),width,online?62:68,"guide",31);

            // Group the current local match details and leave room for the
            // quick sound controls outside the keyboard navigation stack.
            float line=y+(online?279:266);
            Left(Stage.ToUpperInvariant(),x+2,line,29,frost,true);
            Right(g.solo?"SOLO":g.crewSize==1?"LOCAL":LocalPilots.ToUpperInvariant(),x+width,line,15,aqua);
            string fleet=g.teamRun?TeamSize:g.size+" boats";
            Left(g.freeRide?"Open water    /    No time limit":g.solo?g.rush?"25 pies    /    60 seconds":"Free play    /    No time limit":fleet+"    /    "+(g.size-g.crewSize)+" bots    /    "+(g.broadside?"90 seconds":g.race?"2 laps":"2 minutes"),x+2,line+29,18,dim);
            Plate(mid,H-80,width,1.5f,thin,0);
            Keycap("M",x+16,H-41,31);Left(g.muted?"Unmute":"Mute",x+43,H-41,17,frost);
            hits.Add(new Rect(x+width-165,H-67,166,51));
            var tint=choice==hits.Count-1?acid:frost;
            for(int i=0;i<4;i++)Plate(x+width-141+i*5,H-41,3,i==1?17:i==2?10:i==0?6:13,tint,1);
            Left("Audio mix",x+width-108,H-41,17,tint);
            Mark("angle",x+width-8,H-41,17,tint);
            if(g.sound.radio!=null){
                hits.Add(new Rect(W-365,H-104,335,78));
                RecordBadge(W-198,H-65,choice==hits.Count-1);
            }
        }
        string Mission=>g.broadside?(g.rule==0?"Sink +25. Air hit +10. Gold passage +55.":g.RuleBrief):g.race?"Clear all nine gates twice. Finish first.":g.rush?"Deliver 25 pies in 60 seconds.":g.practice?"All weapons and endless boost. R resets.":"Feed the fish the most pies in two minutes.";
        void SettingBack(Texture2D picture){
            if(picture!=null)Backdrop(picture);
            Stamp("veil",W/2,H/2,W,H);
        }
        // Preview map data directly. Changing the setup menu must never swap
        // the active physics layout or leave stale rail geometry in a rematch.
        void ArenaPreview(float x,float y){
            bool neon=g.stage==2;
            var rim=neon?C(84,247,255):C(255,163,77);
            var obstacle=neon?C(251,85,207):C(252,80,45);
            Plate(W/2,H/2,W,H,neon?C(12,18,54):C(43,21,47),0);
            Stamp("veil",W/2,H/2,W,H);
            var ghost=new Color(rim.r,rim.g,rim.b,.13f);
            for(int i=-5;i<=5;i++){
                Plate(x+i*53,y,1,490,ghost,0);
                Plate(x,y+i*44,579,1,ghost,0);
            }
            Stamp("radar",x,y,519,519);
            for(int id=1;id<=8;id++){
                var from=RailLines.Point(0,id);
                for(int i=1;i<=6;i++){
                    var to=RailLines.Point(i/6f,id);
                    var mid=(to+from)*.5f;var d=to-from;
                    Plate(x+mid.x,y-mid.z,d.magnitude+1,2.8f,rim,0,Atan2(d.z,d.x)*Rad2Deg);
                    from=to;
                }
                var flare=RailLines.Point(Repeat(T*.34f+id*.25f,1),id);
                Plate(x+flare.x,y-flare.z,6,6,frost,3);
            }
            foreach(var rock in PreviewRocks(g.stage)){
                float r=rock.r;
                var tint=rock.art=="passage"?dim:obstacle;
                Plate(x+rock.p.x,y-rock.p.z,r*2,r*2,tint,neon?2:r,45);
                Plate(x+rock.p.x,y-rock.p.z,r*1.36f,r*1.36f,navy,neon?2:r,45);
            }
            foreach(var ramp in SeaLanes.For(g.stage))
                Mark("angle",x+ramp.p.x,y-ramp.p.z,14,cream,90-ramp.yaw);
            for(int i=0;i<4;i++){
                var port=SeaLanes.Cuts[i];
                bool rich=g.rule==0&&i==FloorToInt(T*.74f)%4;
                float size=rich?21:15;
                Plate(x+port.x,y-port.z,size,size,rich?gold:rim,12);
                Plate(x+port.x,y-port.z,size-6,size-6,navy,10);
            }
            Mark("current",x,y,27,obstacle,-T*65);
            for(int i=0;i<(g.solo?1:g.size);i++){
                var boat=RaceDirector.LaunchPoint(g.teamRun?g.TeamLane(i):i);
                if(g.teamRun&&i<g.crewSize){
                    Plate(x+boat.x,y-boat.z,24,24,frost,12);
                    Plate(x+boat.x,y-boat.z,20,20,depth,10);
                }
                Color pilot=g.teamRun?RaceDirector.TeamColor(g.Team(i)):i<g.crewSize?acid:frost;
                Mark("vector",x+boat.x,y-boat.z,17,pilot,boat.z<0?90:-90);
            }
            Left(neon?"NIGHT":"SUNSET",x-278,y-223,15,rim);
            Right("416 m",x+278,y-223,15,rim);
            Left(neon?"Slalom between towers or flank on the rails.":"Use the cross ramps to dive into the caldera.",x-261,y+250,17,frost);
        }
        void Setup(){
            if(g.stage>=2)ArenaPreview(W-363,H/2-135);
            else SettingBack(g.stage==0?cay:tub);
            float l=W*.055f,x=l+253,y=H/2;
            Plate(x,y,580,744,C(6,22,39,249),14);
            Section("LOCAL PLAY",l,y-323);
            Left("MATCH SETUP",l,y-266,65,frost,true);
            Plate(x,y-212,506,1.5f,thin,0);
            Option("Game mode",Mode,x,y-157,506);
            Option("Arena",Stage,x,y-84,506);
            Option("Local pilots",LocalPilots,x,y-11,506,g.solo);
            Option(g.teamRun?"Teams":"Fleet size",g.solo?"One":g.teamRun?TeamSize:g.size+" boats",x,y+62,506,g.solo);
            Option("Handling",Style,x,y+135,506);
            Button("Launch",x-95,y+244,316,69,"play",32);
            Button("Back",x+167,y+244,172,69,null,29);
            Left(!g.teamRun||g.crewSize==1?"Arrows to change     /     Enter to select":
                g.together?"Both pilots join Tide. Bots fill the other seats.":"Pilot 1 joins Tide. Pilot 2 joins Ember.",l,y+321,17,dim);
            float r=W-639;
            Plate(r+276,y+252,578,180,C(6,22,39,249),10);
            Section(Mode.ToUpperInvariant(),r+16,y+196);
            Right("ARENA   0"+(g.stage+1),r+536,y+196,16,dim);
            Left(Stage.ToUpperInvariant(),r+16,y+244,48,frost,true);
            Left(Mission,r+16,y+303,19,frost);
        }
        void Help(){
            if(prior==Page.Home)Backdrop(cay);
            Plate(W/2,H/2,W,H,C(3,16,31,250),0);
            float x=W/2,y=H/2,l=x-554;
            Section("PILOT GUIDE",l,y-341);
            Left(g.broadside?(g.rule==0?"HIT HARD. FLY HIGH.":g.RuleName.ToUpperInvariant()):g.race?"RACE THROUGH THE GATES":g.practice?"FREE PLAY":"COLLECT. STEAL. DELIVER.",l,y-284,57,frost,true);
            Left(g.broadside?(g.rule==0?"1 point per hull damage. +25 for a sink. +10 for a hit launched in the air.":g.RuleDetail):g.race?"Cross nine gates in order on each lap. Hit the mint rails for a fast route along the outside.":g.practice?Mission:"Carry up to six pies. Cross the gold ring to score. Every 10 damage spills a pie.",l,y-220,21,dim);
            if(g.freeRide)Left("R resets your boat. Pause with Esc to tune steering or restart your session.",l,y-184,19,frost);
            else if(g.broadside)Left("Aim with the mouse. Hold left click to fire. Gold leads a rival. G fires forward. Pilot two uses L.",l,y-184,19,frost);
            string[] controls={"ACTION","Throttle / reverse","Turn / air steer","Boost / slide","Jump / dodge",g.broadside?"Use tool / switch":"Fire / switch","Rear / target cam"};
            string[] one={"PILOT ONE","W   /   S","A   /   D","Shift   /   E","Space twice","F   /   Q","C   /   V"};
            string[] two={"PILOT TWO","Up   /   Down","Left   /   Right","Slash   /   Period","Comma twice","M   /   N","B   /   J"};
            string[] pad={"GAMEPAD","Left stick","Left stick","B   /   LB","Y twice","A   /   RB","X   /   LS"};
            if(g.freeRide){
                controls[5]="Air roll";one[5]="E + A or D";pad[5]="Right stick";
                controls[6]="Rear view";one[6]="C";pad[6]="X";
            }
            for(int i=0;i<controls.Length;i++){
                float h=y-148+48*i;float z=i==0?16:20;
                if(i%2==1)Plate(x,h,1148,47,deckTile,4);
                Left(controls[i],l,h,z,i==0?aqua:dim);
                Left(one[i],l+334,h,z,i==0?aqua:frost);
                if(!g.freeRide)Left(two[i],l+568,h,z,i==0?aqua:frost);
                Left(pad[i],l+894,h,z,i==0?aqua:frost);
            }
            if(g.teamRun){
                Left("Pass",l,y+184,19,aqua);Left("X   /   U   /   Select      Pass one pie to the highlighted teammate within 66 m.",l+120,y+184,19,frost);
                Left("Relay",l,y+218,19,aqua);Left("Catches are automatic. Feed the fish within six seconds for 5 extra points.",l+120,y+218,19,frost);
                Left("Steals",l,y+252,19,aqua);Left("Cut across a pass to steal it. Right click throws a pie at a rival. V tracks the fish.",l+120,y+252,19,frost);
            }else if(g.broadside&&!g.freeRide){
                Left("Pies",l,y+184,19,aqua);Left(g.pieRun?"Carry up to three. Right click throws one at rivals. V tracks the fish.":"Right click or R   /   K   /   Right stick click     Throw one pie. Carry up to three.",l+120,y+184,19,frost);
                Left("Rings",l,y+218,19,aqua);Left(g.rule==0?"Pass through for +20, repairs and ammo. Gold pays +55 and moves every 15s.":"Cross the center of a tunnel to repair your hull, restock pies and refuel.",l+120,y+218,19,frost);
                Left(g.pieRun?"Steals":g.rule==0?"Rail link":"Grind",l,y+252,19,aqua);Left(g.pieRun?"Every 20 damage spills a pie. Sink a rival to spill their whole tray.":g.rule==0?"Grind 32 m and reach a ring within 5s of leaving the rail for +20 more.":"Line up with a raised rail at speed. Steer and jump to break away.",l+120,y+252,19,frost);
            }else{
            Left("Boost",l,y+184,19,acid);Left("Drive through a mint swirl for a burst. Hold boost for manual thrust.",l+97,y+184,19,frost);
            Left("Grind",l,y+218,19,acid);Left("Line up with a raised rail at speed. Steer and jump to launch in that direction.",l+97,y+218,19,frost);
            Left("Slide",l,y+252,19,acid);Left("Hold through a turn, then release under throttle for a burst.",l+97,y+252,19,frost);
            }
            Button("Back",l+104,y+332,207,60,null,27);
        }
        void Pause(){
            SettingBack(null);
            float l=W*.065f,x=l+224,y=H/2;
            Plate(x,y,524,750,C(6,22,39,247),12);
            Section(Stage.ToUpperInvariant()+"    /    "+Mode.ToUpperInvariant(),l,y-332);
            Left("PAUSED",l,y-269,71,frost,true);
            Button("Resume",x,y-153,448,66,"play");
            Option("Handling",Style,x,y-68,448);
            Button(g.muted?"Audio mix  /  Muted":"Audio mix",x,y+2,448,61,null,28);
            Button("How to play",x,y+75,448,61,null,28);
            Plate(x,y+127,448,1,thin,0);
            Button("Restart",x,y+177,448,61,null,28);
            Button("Main menu",x,y+250,448,61,null,28);
            Keycap("ESC",l+25,y+330,49);Left("Resume",l+65,y+330,16,dim);
        }
        void VolumeRow(string name,int amount,float y){
            float x=W*.5f;
            bool active=choice==hits.Count;
            hits.Add(new Rect(x-298,y-38,596,76));
            Plate(x,y,596,76,active?deckFocus:deckTile,6);
            if(active)Plate(x-296,y,4,52,acid,2);
            Left(name,x-273,y,20,active?acid:frost);
            for(int i=0;i<10;i++)Plate(x-91+27*i,y,23,16,i>=amount?C(48,80,97):active?acid:aqua,1);
            Right(amount==0?"Off":(amount*10)+"%",x+244,y,19,active?acid:frost);
            Mark("angle",x-126,y,19,dim,180); Mark("angle",x+272,y,19,dim);
        }
        // The five bars pulse against the actual position on the record.
        // The HUD uses the same mark as the mixer, briefly and outside play.
        void Levels(float x,float y,float size,Color inkColor){
            var radio=g.sound.radio;
            float phase=(radio.IsAdaptive?T:radio.Position)*radio.Tempo/60f;
            for(int i=0;i<5;i++){
                float h=g.muted||g.sound.music==0?.1f:
                    .18f+.78f*Abs(Sin(PI*(phase*(1+(i%2)*.5f)+i*.37f)));
                Plate(x+(i-2)*size*.205f,y,size*.117f,size*h,inkColor,1.5f);
            }
        }
        void RecordBadge(float x,float y,bool active=false){
            var r=g.sound.radio;
            var inkColor=active?navy:frost;
            var accent=active?navy:aqua;
            Plate(x,y,335,78,active?acid:C(6,20,37,247),7);
            Levels(x-124,y,31,accent);
            Left(g.muted||g.sound.music==0?"MUTED":"NOW PLAYING",x-91,y-15,13,accent);
            Left(r.Title,x-92,y+9,28,inkColor,true);
            if(active)Plate(x+96,y,30,26,navy,4);
            if(active)Tag("T",x+96,y,15,acid);else Keycap("T",x+96,y,27);
            Mark("angle",x+128,y,21,inkColor);
            if(!r.IsAdaptive){
                Plate(x,y+34,310,3,thin,0);
                Plate(x-155+155*r.Progress,y+34,310*r.Progress,3,active?navy:aqua,0);
            }
        }
        void RecordSelector(float x,float y){
            var r=g.sound.radio;
            bool active=choice==hits.Count;
            hits.Add(new Rect(x-298,y-53,596,106));
            Color tint=active?acid:aqua;
            Plate(x,y,596,106,active?deckFocus:deckTile,6);
            if(active)Plate(x-296,y,4,76,acid,2);
            Mark("angle",x-268,y-2,24,tint,180);Mark("angle",x+268,y-2,24,tint);
            Levels(x-206,y-3,45,tint);
            Left(r.Title,x-161,y-13,37,active?acid:frost,true);
            Left(g.muted||g.sound.music==0?"Muted":r.IsAdaptive?"Live score":"Now playing",x-159,y+20,16,dim);
            Right(r.Tempo+" BPM",x+218,y-14,17,tint);
            Right(r.IsAdaptive?"Live":Clock(Floor(r.Position))+"  /  "+Clock(r.Length),x+218,y+20,16,frost);
            if(!r.IsAdaptive)Bar(x,y+50,596,4,r.Progress,tint,1);
        }
        void AudioPanel(){
            if(prior==Page.Home&&g.stage<2)Backdrop(g.stage==0?cay:tub);
            Plate(W/2,H/2,W,H,C(2,11,23,247),0);
            float x=W/2,y=H/2,l=x-298;
            Section("SOUND",l,y-333);
            Left("AUDIO MIX",l,y-276,62,frost,true);
            Keycap("T",x+157,y-269,27);Left("Next track",x+184,y-269,17,dim);
            Option("Master",g.muted?"Muted":"On",x,y-182,596);
            VolumeRow("Music",g.sound.music,y-102);
            VolumeRow("Effects",g.sound.effects,y-16);
            if(g.sound.radio!=null){
                RecordSelector(x,y+99);
                Option("Playback",g.sound.radio.Playback,x,y+194,596);
            }
            Button("Back",l+101,y+305,202,62,null,27);
            Keycap("M",x+168,y+305,27);
            Left(g.muted?"Unmute":"Mute all",x+197,y+305,17,dim);
        }
        void AdjustMix(float x,bool click,int dir,bool accept,bool cancel){
            if(cancel||choice==hits.Count-1&&accept){
                g.sound.Navigate(-1);g.SetPage(prior);choice=prior==Page.Pause?2:g.HasParty?5:4;return;
            }
            if(choice==3)g.sound.radio.Next(dir);
            if(choice==4)g.sound.radio.CycleMode(dir);
            if(choice==0){g.muted=!g.muted;g.Save();}
            else if(choice==1||choice==2){
                int old=choice==1?g.sound.music:g.sound.effects;
                float level=(x-W*.5f+104.5f)/27;
                int value=click&&level>=0&&level<=10?CeilToInt(level):old+dir;
                if(accept&&!click&&value>10)value=0;
                g.sound.Change(choice==1,Clamp(value,0,10));
            }
            g.sound.Navigate(2);
        }
        // Stable rows within a tie, shared places: 1, 1, 1, 4.
        internal static int PlaceFor(Skiff[] field,Skiff boat,out int row){
            int ahead=0,earlier=0;
            foreach(var other in field){
                if(other.score>boat.score)ahead++;
                else if(other.score==boat.score && other.id<boat.id)earlier++;
            }
            row=ahead+earlier;
            return ahead+1;
        }
        // A fixed-step clock can finish a few milliseconds over the horn.
        // Round elapsed seconds on results, leaving countdowns untouched.
        internal static string Elapsed(float seconds)=>Clock(RoundToInt(seconds));
        int TeamRow(Skiff pilot){
            int first=g.winner<0?0:g.winner;
            int team=g.Team(pilot.id),row=0;
            foreach(var other in g.boats){
                int side=g.Team(other.id);
                if(side!=team){
                    if(side==first)row++;
                }else if(other.score>pilot.score||other.score==pilot.score&&other.id<pilot.id)row++;
            }
            return row;
        }
        void Results(){
            // Wrap the table around its actual row count. A duel keeps the
            // podium and rematch controls together just like a full fleet.
            float x=W/2,y=H/2,l=x-548;
            int count=g.boats.Length;
            float top=y-159-count*25,baseY=top+201+count*50;
            Plate(x,y,W,H,C(2,11,23,199),0);
            Plate(x,y,1176,370+count*50,C(5,21,37,251),13);
            string result=g.teamRun?(g.winner<0?"DRAW":RaceDirector.TeamName(g.winner).ToUpperInvariant()+" WINS"):
                g.testDrive?"STANDINGS":g.winner==-2?"TIME'S UP":g.winner<0?"DRAW":
                g.winner==g.Viewer&&g.humans==1?"YOU WIN":g.boats[g.winner].nick.ToUpperInvariant()+" WINS";
            Section("MATCH RESULTS",l,top+19);
            Left(result,l,top+79,g.teamRun?56:Min(65,960f/Max(1,result.Length)),g.teamRun&&g.winner>=0?RaceDirector.TeamColor(g.winner):frost,true);
            if(g.teamRun)TeamTotals(x,top+74);
            Right(Stage.ToUpperInvariant(),x+548,top+56,32,frost,true);
            Right(Mode+"    /    "+Elapsed(g.time),x+548,top+92,18,dim);
            Plate(x,top+133,1096,1.5f,thin,0);
            float heading=top+164;
            float scoreX=x+(g.broadside?-143:-86);
            float hitX=x+(g.broadside?135:95);
            Left("PILOT",l+91,heading,16,dim);
            Tag(g.broadside?"POINTS":g.race?"GATES":"SERVED",scoreX,heading,16,aqua);
            if(g.broadside)Tag(g.RuleStat,x-4,heading,16,dim);
            Tag(g.teamRun?"PASSES":"HITS",hitX,heading,16,dim);
            Tag(g.teamRun?"ASSISTS":g.broadside&&!g.pieRun?"BEST CHAIN":"STEALS",x+304,heading,16,dim);
            Tag(g.teamRun?"STEALS":"SUNK",x+478,heading,16,dim);
            foreach(var boat in g.boats){
                int place=PlaceFor(g.boats,boat,out int n);
                if(g.teamRun)n=TeamRow(boat);
                bool mine=boat.id>=g.Viewer&&boat.id<g.Viewer+g.humans;
                float r=top+211+n*50;
                Plate(x,r,1096,46,mine?deckFocus:deckTile,5);
                if(g.teamRun){
                    int side=g.Team(boat.id);
                    Plate(l+44,r,70,30,RaceDirector.TeamColor(side),4);
                    Label(RaceDirector.TeamName(side).ToUpperInvariant(),l+44,r-1,19,depth);
                }else{
                    Plate(l+36,r,39,31,boat.color,4);
                    Label(""+place,l+36,r-1,24,depth);
                }
                Left(boat.nick,l+91,r,boat.nick.Length>11?17:20,mine?acid:frost);
                Label(""+boat.score,scoreX,r-1,30,mine?acid:frost,true);
                if(g.broadside)Tag(""+g.portPoints[boat.id],x-4,r,19,aqua);
                Tag(""+(g.teamRun?g.passes[boat.id]:boat.hits),hitX,r,19,frost);
                Tag(""+(g.teamRun?g.assists[boat.id]:g.broadside&&!g.pieRun?g.volleys[boat.id].best:boat.stolen),x+304,r,19,frost);
                Tag(""+(g.teamRun?boat.stolen:boat.sunk),x+478,r,19,frost);
            }
            if(g.online){
                float remaining=Max(0,5-(T-enter));
                Tag("Returning to the dock in "+CeilToInt(remaining)+"s",x,baseY+48,19,aqua);
                Bar(x,baseY+78,281,4,remaining/5,aqua,1);
                return;
            }
            Button("Rematch",l+145,baseY+56,290,66,"play");
            Button("Setup",l+413,baseY+56,214,66,null,29);
            Button("Home",l+643,baseY+56,214,66,null,29);
            if(count<6){
                var boat=g.boats[g.Viewer];
                Right(g.pieRun?"Pies fed     "+g.portPoints[boat.id]:g.broadside?"Longest chain     "+g.volleys[boat.id].best:g.race?"Completed "+boat.passed+" of 18 gates":g.rush?boat.score+" of 25 served":"Biggest delivery     "+boat.best+" / 6",x+548,baseY+56,19,dim);
            }
        }

        public void Paint(){
            if(!root)return;cursor=0;hits.Clear();W=root.rect.width;H=root.rect.height;if(W<=0||H<=0)return;
            S=1;X=Y=0;
            switch(g.page){
                case Page.Home:Home();break;
                case Page.Help:Help();break;
                case Page.Setup:Setup();break;
                case Page.Pause:Pause();break;
                case Page.Audio:AudioPanel();break;
                case Page.Results:Results();break;
                default:
                    Hud();
                    if(!split && !g.muted && g.sound.music>0 && g.sound.radio!=null){
                        float age=T-g.sound.radio.ShownAt;
                        if(age<3.2f){
                            float visible=SmoothStep(0,1,Min(age,3.2f-age)*5);
                            RecordBadge(W-198+(1-visible)*385,H-173);
                        }
                    }
                    break;
            }
            if(g.online&&g.partyQuit&&g.page!=Page.Results){
                float x=W*.5f,y=H*.5f;
                Plate(x,y,W,H,shadow,0);
                Plate(x,y,536,218,depth,11);
                Label("LEAVE THE MATCH?",x,y-52,41,frost);
                Tag("The match is still live.",x,y-6,18,dim);
                Plate(x,y+21,451,1.5f,thin,0);
                Keycap("ESC",x-178,y+52,48);
                Left("Keep playing",x-142,y+52,17,acid);
                Keycap("ENTER",x+73,y+52,74);
                Left("Leave",x+124,y+52,17,frost);
            }
            for(int i=cursor;i<pool.Count;i++)if(pool[i].gameObject.activeSelf)pool[i].gameObject.SetActive(false);
        }
    }
}
