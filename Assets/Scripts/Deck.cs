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
        CraftPreview preview;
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
        static readonly Color navy=C(16,20,31),panel=C(26,32,46,242),sea=C(47,57,72),gold=C(255,201,35),cream=C(255,246,210),red=C(255,88,89),ice=C(54,217,255),mint=C(126,250,169),shadow=C(8,14,37,196);
        public void Init(RaceDirector game){
            g=game;
            var go=new GameObject("Scoreboard",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            var scale=go.GetComponent<CanvasScaler>();scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1440,810);scale.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            root=(RectTransform)go.transform;
            small=Resources.Load<Font>("Inter");if(!small)small=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");big=Resources.Load<Font>("Barlow");if(!big)big=small;
            preview=gameObject.AddComponent<CraftPreview>();preview.Initialize();
            foreach(var n in new[]{"aero","vector","angle","radar","current","shade"})ink[n]=Resources.Load<Texture2D>("Ink/"+n);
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
            var l=Draw<Text>(x,y,width,size*1.48f,tint,a);
            l.font=display?big:small;l.fontSize=RoundToInt(size*S);l.fontStyle=FontStyle.Normal;
            l.alignment=align;l.horizontalOverflow=HorizontalWrapMode.Overflow;l.verticalOverflow=VerticalWrapMode.Overflow;l.supportRichText=false;
            l.text=text;
        }
        void Pop(string text,float x,float y,float size,Color tint,float a=0){
            Label(text,x+2,y+size*.083f,size,navy,true,a);
            Label(text,x,y,size,tint,true,a);
        }
        void Backdrop(Texture2D t){
            Plate(W/2,H/2,W,H,C(10,13,22),0);
            for(int i=0;i<8;i++)Plate(W*.63f+i*94,H*.51f,W*.6f,2,C(105,112,143,18),0,-28);
        }
        static Color frost=C(238,249,255),dim=C(164,193,211),acid=C(246,246,252),aqua=C(66,217,255),smoke=C(4,16,32,219),thin=C(201,240,255,50);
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
            Mark("current",x+15,y,31,acid);
            Left(text,x+43,y,17,aqua);
        }
        float T=>Time.unscaledTime;
        void Button(string name,float x,float y,float w,float h,string ico=null,float font=32){
            int n=hits.Count;hits.Add(new Rect(x-w*.5f,y-h*.5f,w,h));bool active=choice==n;
            float shift=active?4:0;
            Cut(x+shift,y,w,h,active?acid:C(25,49,69,250));
            Left(name.ToUpperInvariant(),x-w*.5f+30+shift,y-font*.05f,font,active?navy:frost,true);
            Mark("angle",x+w*.5f-30+(active?Sin(T*5)*2:0),y,24,active?navy:dim);
        }
        void Option(string name,string value,float x,float y,float w,bool locked=false){
            int n=hits.Count;hits.Add(new Rect(x-w*.5f,y-30,w,60));
            bool active=choice==n;
            Plate(x,y,w,61,active?C(29,65,78):C(10,32,50,195),3);
            if(active)Plate(x-w*.5f+2,y,4,61,acid,0);
            Left(name,x-w*.5f+23,y,19,locked?dim:frost);
            Label(value.ToUpperInvariant(),x+105,y-2,26,active?acid:locked?dim:frost);
            if(!locked){Mark("angle",x-39,y,21,active?acid:dim,180);Mark("angle",x+w*.5f-22,y,21,active?acid:dim);}
        }
        bool stick;
        void OnDestroy(){if(round){Destroy(round.texture);Destroy(round);}}

        public void Open(Page p){choice=0;enter=Time.unscaledTime;hits.Clear();mouse=Input.mousePosition;}
        bool Key(KeyCode k)=>Input.GetKeyDown(k);
        public void Navigate(){
            if(hits.Count<1)return;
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
            if(g.page==Page.Setup&&g.solo&&(choice==1||choice==2)&&lastChoice!=choice)choice=lastChoice==0?3:0;
            if(g.page==Page.Results&&adjust!=0){choice=(choice+3+adjust)%3;g.sound.Navigate(0);return;}
            if(!accept&&!cancel&&adjust==0){if(choice!=before)g.sound.Navigate(0);return;}
            int d=adjust==0?click&&x<hits[choice].center.x? -1:1:adjust;
            if(g.page==Page.Audio){AdjustMix(x,click&&over>=0,d,accept,cancel);return;}
            g.sound.Navigate(cancel?-1:adjust!=0?2:1);
            if(g.page==Page.Home&&accept){
                if(choice==0){g.mode=2;g.StartGame();}
                else if(choice==1)g.SetPage(Page.Setup);
                else if(choice==2)g.SetPage(Page.Garage);
                else if(choice==5)g.sound.radio.Next(1);
                else{prior=Page.Home;g.SetPage(choice==3?Page.Help:Page.Audio);}
            }else if(g.page==Page.Help&&(accept||cancel))g.SetPage(prior);
            else if(g.page==Page.Setup){
                if(cancel||choice==5&&accept){g.SetPage(Page.Home);return;}
                switch(choice){
                    case 0:g.mode=2;break;
                    case 1:if(!g.solo)g.crewSize=3-g.crewSize;break;
                    case 2:if(!g.solo)g.size=g.ballGame?2+2*((g.size/2-1+4+d)%4):2+(g.size-2+7+d)%7;break;
                    case 3:g.handling=(g.handling+d+3)%3;g.Save();break;
                    case 4:if(accept)g.StartGame();break;
                }
            }else if(g.page==Page.Garage){
                if(cancel||choice==4&&accept){g.Save();g.SetPage(Page.Home);return;}
                switch(choice){
                    case 0:g.model=(g.model+d+3)%3;break;
                    case 1:g.paint=(g.paint+d+RaceDirector.finishes.Length)%RaceDirector.finishes.Length;break;
                    case 2:g.stripe=(g.stripe+d+3)%3;break;
                    case 3:g.number=(g.number+d+100)%100;break;
                }
                g.Save();
            }else if(g.page==Page.Pause){
                if(cancel||choice==0&&accept)g.SetPage(g.countdown>0?Page.Grid:Page.Run);
                else if(choice==1){g.handling=(g.handling+d+3)%3;g.Save();}
                else if(choice==2&&accept){prior=Page.Pause;g.SetPage(Page.Audio);}
                else if(choice==3&&accept){prior=Page.Pause;g.SetPage(Page.Help);}
                else if(choice==4&&accept)g.StartGame();
                else if(choice==5&&accept)g.Home();
            }else if(g.page==Page.Results){
                if(cancel||choice==2&&accept)g.Home();
                else if(accept){if(choice==0){g.mode=2;g.StartGame();}else{g.Home();g.SetPage(Page.Setup);}}
            }
        }
        string Style=>g.handling==0?"Smooth":g.handling==1?"Sport":"Twitch";
        string Stage=>g.ballGame?"Meridian Arena":"Cargo Test Circuit";
        string Mode=>RaceDirector.modes[g.mode];
        void FrameLine(float x,float y,float w){Plate(x+w*.5f,y,w,1,C(131,209,232,70),0);}
        void Home(){
            Backdrop(null);
            float l=W*.055f,y=H*.5f,w=Min(440,W*.34f),mid=l+w*.5f;
            Left("V E L O C I T Y   /   W A T E R   A R E N A",l,44,16,aqua);
            Left("VELOCITY",l,y-284,91,frost,true);
            Left("WATER ARENA",l+3,y-204,30,aqua,true);
            FrameLine(l,y-166,w);
            Button("Quick match",mid,y-94,w,70,null,28);
            Button("Match setup",mid,y-15,w,66,null,29);
            Button("Garage",mid,y+62,w,66,null,30);
            Button("Pilot guide",mid,y+139,w,66,null,28);
            Button("Audio",mid,y+216,w,58,null,27);
            float px=W*.72f;
            Section("HYDROCRAFT / 0"+(g.model+1),W*.48f,y-290);
            Picture(preview.Art(g),px,y-32,W*.55f,H*.55f);
            Plate(px,y+203,W*.43f,1,thin,0);
            Left(Hydrocraft.Names[g.model]+"  /  "+RaceDirector.finishNames[g.paint],W*.50f,y+230,33,frost,true);
            Left("#"+g.number.ToString("00")+"    /    "+Hydrocraft.Stripes[g.stripe]+"    /    SPEC CLASS",W*.50f,y+266,17,aqua);
            if(g.sound.radio!=null){hits.Add(new Rect(W-365,H-104,335,78));RecordBadge(W-198,H-65,choice==5);}
            Left("01 / MERIDIAN ARENA    •    120 HZ PHYSICS",l,H-48,14,dim);
            Plate(W*.52f,H-48,2,25,aqua,0);Left("LOCAL ARENA SPORT",W*.52f+12,H-48,14,dim);
        }
        string Mission=>g.ballGame?"Drive the orb through the opposing goal. Two teams, two minutes.":g.rush?"Deliver 25 energy cells in 60 seconds.":g.practice?"Unlimited boost and all power modules. R resets.":"Secure cargo, knock loose rival payloads, and deliver to the active port.";
        void SettingBack(Texture2D picture){Backdrop(picture);}
        void Setup(){
            SettingBack(null);
            float l=W*.055f,x=l+253,y=H/2;
            Section("LOCAL COMPETITION",l,y-332);
            Left("MATCH SETUP",l,y-271,68,frost,true);
            Option("Arena", "MERIDIAN",x,y-150,506,true);
            Option("Local pilots",g.solo?"Solo only":g.crewSize==1?"One":"Split screen",x,y-76,506,g.solo);
            Option("Team size",g.solo?"One":g.ballGame?(g.size/2)+" v "+(g.size/2):g.size+" boats",x,y-2,506,g.solo);
            Option("Handling",Style,x,y+72,506);
            Button("Launch",x-101,y+200,305,72,null,33);Button("Back",x+163,y+200,180,72,null,29);
            Left("Arrows to change     /     Enter to select",l,y+290,16,dim);
            float r=W*.53f,rx=W*.73f;
            Picture(preview.Art(g),rx,y-40,W*.45f,H*.44f);
            Left(Stage.ToUpperInvariant(),r,y+150,40,frost,true);
            Left(g.ballGame?"TEAM SPORT / GOALS":"CARGO CONTROL / DELIVERY",r,y+192,16,aqua);
            var line=g.ballGame?"Strike the orb. Defend your side.": "Bank energy cells at the moving port.";
            var line2=g.ballGame?"A tied match enters sudden death.":"Impact spills cargo. Anyone can recover it.";
            Left(line,r,y+232,18,dim);Left(line2,r,y+260,18,dim);
        }
        void Garage(){
            Backdrop(null);float l=W*.055f,x=l+253,y=H*.5f;
            Section("HYDROCRAFT / GARAGE",l,y-332);
            Left("YOUR CRAFT",l,y-270,70,frost,true);
            Option("Hull",Hydrocraft.Names[g.model],x,y-150,506);
            Option("Paint",RaceDirector.finishNames[g.paint],x,y-76,506);
            Option("Stripe",Hydrocraft.Stripes[g.stripe],x,y-2,506);
            Option("Race number",g.number.ToString("00"),x,y+72,506);
            Button("Done",x-82,y+202,342,72,null,33);
            Left("Spec-class handling. Match liveries carry team tint.",l,y+278,18,dim);
            Picture(preview.Art(g),W*.73f,y-28,W*.49f,H*.58f);
            Left(Hydrocraft.Names[g.model],W*.52f,y+222,43,acid,true);
            Left("SPEC CLASS / COMPETITION READY",W*.52f,y+265,16,aqua);
        }
        void Help(){
            if(prior==Page.Home)Backdrop(cay);
            Plate(W/2,H/2,W,H,C(3,16,31,238),0);
            float x=W/2,y=H/2,l=x-554;
            Section("PILOT GUIDE",l,y-341);
            Left(g.ballGame?"SCORE. DEFEND. WIN.":g.practice?"TRAINING":"COLLECT. CONTEST. DELIVER.",l,y-284,53,frost,true);
            Left(g.ballGame?"Strike the orb into the rival goal. Teams share points.":g.practice?Mission:"Carry six cells. Bank at the active port. Hard contact drops cargo.",l,y-220,21,dim);
            string[] controls={"ACTION","Throttle / reverse","Turn / air steer","Boost / slide","Jump / dodge","Powerup / switch","Rear / target cam"};
            string[] one={"PILOT ONE","W   /   S","A   /   D","Shift   /   E","Space twice","F   /   Q","C   /   V"};
            string[] two={"PILOT TWO","Up   /   Down","Left   /   Right","Slash   /   Period","Comma twice","M   /   N","B   /   J"};
            string[] pad={"GAMEPAD","Left stick","Left stick","B   /   LB","Y twice","A   /   RB","X   /   LS"};
            for(int i=0;i<controls.Length;i++){
                float h=y-148+48*i;float z=i==0?16:20;
                Plate(x,h+23,1108,1.2f,thin,0);
                Left(controls[i],l,h,z,i==0?aqua:dim);
                Left(one[i],l+334,h,z,i==0?aqua:frost);
                Left(two[i],l+568,h,z,i==0?aqua:frost);
                Left(pad[i],l+894,h,z,i==0?aqua:frost);
            }
            Left("Boost",l,y+184,19,acid);Left("Cross a lit current for a burst. Hold boost for manual thrust.",l+97,y+184,19,frost);
            Left("Grind",l,y+218,19,acid);Left("Line up with a raised rail at speed. Steer and jump to launch in that direction.",l+97,y+218,19,frost);
            Left("Slide",l,y+252,19,acid);Left("Hold through a turn, then release under throttle for a burst.",l+97,y+252,19,frost);
            Button("Back",l+104,y+332,207,60,null,27);
        }
        void Pause(){
            SettingBack(null);
            float l=W*.065f,x=l+224,y=H/2;
            Section(Stage.ToUpperInvariant()+"    /    "+Mode.ToUpperInvariant(),l,y-332);
            Left("PAUSED",l,y-269,71,frost,true);
            Button("Resume",x,y-153,448,66);
            Option("Handling",Style,x,y-68,448);
            Button(g.muted?"Audio mix  /  Muted":"Audio mix",x,y+2,448,61,null,28);
            Button("How to play",x,y+83,448,61,null,28);Button("Restart",x,y+159,448,61,null,28);
            Button("Main menu",x,y+235,448,61,null,28);
            Keycap("ESC",l+25,y+330,49);Left("Resume",l+65,y+330,16,dim);
        }
        void VolumeRow(string name,int amount,float y){
            float x=W*.5f;
            bool active=choice==hits.Count;
            hits.Add(new Rect(x-298,y-38,596,76));
            Plate(x,y,596,76,active?C(29,65,78):C(12,34,54,246),3);
            if(active)Plate(x-296,y,4,76,acid,0);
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
            var accent=active?navy:acid;
            Cut(x,y,335,78,active?acid:C(6,20,37,240));
            Levels(x-124,y,31,accent);
            Left(g.muted||g.sound.music==0?"MUTED":"NOW PLAYING",x-91,y-15,13,accent);
            Left(r.Title,x-92,y+9,28,inkColor,true);
            if(active)Plate(x+96,y,30,26,navy,4);
            if(active)Tag("T",x+96,y,15,acid);else Keycap("T",x+96,y,27);
            Mark("angle",x+128,y,21,inkColor);
            if(!r.IsAdaptive)Plate(x-96+102*r.Progress,y+37,204*r.Progress,2,active?navy:aqua,0);
        }
        void RecordSelector(float x,float y){
            var r=g.sound.radio;
            bool active=choice==hits.Count;
            hits.Add(new Rect(x-298,y-53,596,106));
            Color tint=active?acid:aqua;
            Plate(x,y,596,106,active?C(29,65,78):C(12,34,54,246),3);
            if(active)Plate(x-296,y,4,106,acid,0);
            Mark("angle",x-268,y-2,24,tint,180);Mark("angle",x+268,y-2,24,tint);
            Levels(x-206,y-3,45,tint);
            Left(r.Title,x-161,y-13,37,active?acid:frost,true);
            Left(r.IsAdaptive?"Live score":"Now playing",x-159,y+20,16,dim);
            Right(r.Tempo+" BPM",x+218,y-14,17,tint);
            Right(r.IsAdaptive?"Live":Clock(Floor(r.Position))+"  /  "+Clock(r.Length),x+218,y+20,16,frost);
            if(!r.IsAdaptive)Bar(x,y+50,596,4,r.Progress,tint,1);
        }
        void AudioPanel(){
            if(prior==Page.Home)Backdrop(null);
            Plate(W/2,H/2,W,H,C(2,11,23,228),0);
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
                g.sound.Navigate(-1);g.SetPage(prior);choice=prior==Page.Pause?2:4;return;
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
        void Results(){
            float x=W/2,y=H/2,l=x-536;
            Plate(x,y,W,H,C(4,16,30,231),0);
            string result=g.ballGame?(g.winner==0?"CYAN WINS":"CORAL WINS"):g.testDrive?"STANDINGS":g.winner==-2?"TIME'S UP":g.winner<0?"DRAW":g.winner==0&&g.humans==1?"YOU WIN":g.boats[g.winner].nick.ToUpperInvariant()+" WINS";
            Section("MATCH RESULTS",l,y-337);
            Left(result,l,y-275,65,frost,true);
            Right(Stage+"    /    "+Mode+"    /    "+Clock(g.time),x+530,y-259,19,dim);
            string[] names={"PILOT",g.ballGame?"GOALS":"DELIVERED",g.ballGame?"TOUCHES":"HITS",g.ballGame?"TEAM":"RECOVERED",g.ballGame?"CLASS":"DISABLED"};
            float[] pos={-410,-128,68,270,465};
            for(int i=0;i<5;i++)Tag(names[i],x+pos[i],y-183,16,aqua);
            foreach(var boat in g.boats){
                int n=0;foreach(var o in g.boats)if(o.score>boat.score||o.score==boat.score&&o.id<boat.id)n++;
                float r=y-135+n*47;Plate(x,r,1070,43,boat.id<g.humans?C(32,69,86):C(9,30,47,230),2);
                Plate(l+4,r,5,42,boat.color,0);
                Label(""+(n+1),l+41,r-1,24,dim);
                Left(boat.nick,l+97,r,20,frost);
                Tag(""+boat.score,x+pos[1],r,21,acid);Tag(""+(g.ballGame?g.flux.Touches[boat.id]:boat.hits),x+pos[2],r,20,frost);Tag(g.ballGame?(Flux.Team(boat.id)==0?"CYAN":"CORAL"):""+boat.stolen,x+pos[3],r,20,g.ballGame?RaceDirector.TeamColor(boat.id):frost);Tag(g.ballGame?"SPEC":""+boat.sunk,x+pos[4],r,20,frost);
            }
            if(g.boats.Length<6){
                var boat=g.boats[0];
                Left(g.ballGame?"CYAN "+g.flux.Score[0]+"   –   "+g.flux.Score[1]+" CORAL":g.rush?boat.score+" of 25 delivered":"Biggest payload     "+boat.best+" / 6",l,y+178,22,dim);
            }
            Button("Rematch",l+149,y+302,295,66);Button("Setup",l+435,y+302,232,66);Button("Home",l+693,y+302,232,66);
        }

        public void Paint(){
            if(preview)preview.Visible(g.page==Page.Home||g.page==Page.Setup||g.page==Page.Garage);
            if(!root)return;cursor=0;hits.Clear();W=root.rect.width;H=root.rect.height;if(W<=0||H<=0)return;
            S=1;X=Y=0;
            switch(g.page){
                case Page.Home:Home();break;
                case Page.Garage:Garage();break;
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
            for(int i=cursor;i<pool.Count;i++)if(pool[i].gameObject.activeSelf)pool[i].gameObject.SetActive(false);
        }
    }
}
