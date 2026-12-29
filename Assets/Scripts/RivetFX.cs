using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Regatta
{
    // Two dynamic meshes for the entire ring. Hard debris uses the same painted
    // metal as the bots, the translucent batch carries smoke and hot graphics.
    public sealed class RivetFX : System.IDisposable
    {
        const float Tau = 2 * PI;
        const int Limit = 384;
        enum Form { Spark, Air, Flash, Bolt, Tire, Flake, Scar, Wave, Zap, Sweep }
        struct Part
        {
            public Form form;
            public Vector3 p, v;
            public Color color;
            public float age, life, width, spin, angle, gravity;
        }
        readonly Part[] parts = new Part[Limit];
        readonly Transform root;
        readonly Camera cam;
        readonly Material fog;
        readonly Batch lit, glow;
        Vector3 right, up, eye;
        int count, recycle;
        uint state = 19747263;
        static readonly Color Brass = Ink(0xffb020), Hot = Ink(0xfff7bd),
            Ember = Ink(0xff4918), Mint = Ink(0x2affdd), Arc = Ink(0xb0ffff),
            Iron = Ink(0x6f8295), Steel = Ink(0xd7e8ef), Coal = Ink(0x171927),
            Soot = Ink(0x363747), Dark = Ink(0x090c17);
        static Color Ink(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        static Color Fade(Color c,float a) { c.a = Clamp01(a); return c; }
        static float Noise(ref uint seed) {
            seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
            return (seed & 0xffffff) * (1f/16777216f);
        }
        float R(float lo,float hi) => lo + (hi-lo)*Noise(ref state);
        static Vector3 Rad(float a) => new Vector3(Cos(a),0,Sin(a));

        public RivetFX(Transform parent,Material solid,Camera camera)
        {
            cam = camera;
            root = new GameObject("Ringside effects").transform;
            root.SetParent(parent,false);
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            fog = new Material(Resources.Load<Shader>("Shaders/Plume")) {name="Blowtorch"};
            glow = new Batch(root, fog, false);
            lit = new Batch(root, solid, true);
            SetUpSound();
        }

        public void Dispose()
        {
            foreach(var clip in samples) if(clip) Object.Destroy(clip);
            Object.Destroy(glow.mesh);
            Object.Destroy(lit.mesh);
            Object.Destroy(fog);
            if(root) Object.Destroy(root.gameObject);
        }
        public void Reset()
        {
            count = recycle = 0;
            lit.Clear(); glow.Clear();
            lit.Flush(); glow.Flush();
            for(int n=0;n<voices.Length;n++) if(voices[n]) voices[n].Stop();
            if(motor) motor.Stop();
            rpm = 0;
            for(int i=0;i<cool.Length;i++) cool[i]=0;
        }

        void Spawn(Form form,Vector3 p,Vector3 v,Color color,float width,float life,
                   float gravity=0,float age=0)
        {
            int i = count < Limit ? count++ : recycle++ % Limit;
            parts[i] = new Part{form=form,p=p,v=v,color=color,width=width,age=age,life=life,
                                 gravity=gravity,angle=R(0,Tau),spin=R(-16,16)};
        }

        public void Hit(Vector3 world,Vector3 dir,Color paint,float power,int kind)
        {
            if((uint)kind>6) return;
            power = Clamp01(power);
            bool ko = kind==3, dash = kind==6, emp = kind==5, guard = kind==4;
            if(ko || emp) power=1;
            world.y=Max(.62f,world.y);
            dir.y=0;
            dir=dir.sqrMagnitude>.0001f?dir.normalized:Vector3.forward;
            var ground = new Vector3(world.x,.094f,world.z);
            var side = Vector3.Cross(Vector3.up,dir);
            var hot = emp || guard ? Arc : dash ? Color.Lerp(paint,Hot,.5f) : Hot;
            var edge = emp || guard ? Mint : dash ? paint : Brass;
            float energy = .41f+.59f*power;
            float now=Time.unscaledTime;
            if(!silent && now>=cool[kind]){
                cool[kind]=now+(kind==0?.079f:.045f);
                Vector3 screen=cam.WorldToViewportPoint(world);
                Play(kind,(ko?.95f:.41f+.39f*power),Clamp((screen.x-.5f)*1.3f,-.65f,.65f),
                     R(.92f,1.07f)*(1.04f-power*.1f));
            }

            if(dash){
                for(int sign=-1;sign<=1;sign+=2){
                    var tail = world+side*(.78f*sign)-dir*.84f;
                    for(int j=0;j<8;j++){
                        var v=-dir*R(7,17)+side*R(-1.8f,1.8f);
                        Spawn(Form.Spark,tail,v,j<3?hot:edge,R(.06f,.145f),R(.13f,.33f));
                    }
                    for(int j=0;j<4;j++)
                        Spawn(Form.Air,tail,-dir*R(2,9)+Vector3.up*R(.4f,2f),Iron,.78f,.44f,0,-.038f*j);
                }
                return;
            }

            float radius = emp ? 6 : guard ? 2.25f : ko ? 5.9f : (kind==2?3.55f:2.65f)*energy;
            Spawn(Form.Wave,ground,dir,edge,radius,emp?.58f:ko?.51f:.33f);
            if(emp || guard){
                int n = emp?12:7;
                for(int j=0;j<n;j++){
                    var d = Rad((j+R(-.24f,.24f))*Tau/n);
                    Spawn(Form.Zap,world,d,edge,radius*R(.79f,1),R(.19f,.35f),0,-R(0,.074f));
                }
            }else{
                if(kind==1 || ko)
                    Spawn(Form.Sweep,world,dir,edge,ko?3.45f:2.15f*energy,.23f);
                if(ko || kind==2 || power>.45f)
                    Spawn(Form.Scar,ground,Vector3.zero,Dark,ko?2.65f:1.47f*energy,ko?3.7f:1.58f);
                int n = ko ? 26 : kind==0?2:5+RoundToInt(4*power);
                for(int j=0;j<n;j++){
                    var d = Rad(R(0,Tau));
                    var v = (d*R(3,10)+dir*2f+Vector3.up*R(4,ko?16:10))*energy;
                    bool tire = ko && j<2;
                    Spawn(tire ? Form.Tire : j%3==0 ? Form.Bolt : Form.Flake,world+d*.35f,v,
                          j%3==0?Steel:j%3==1?paint:Iron,tire?.43f:R(.105f,.26f)*energy,
                          ko?R(1.2f,2.15f):R(.5f,.95f),31);
                }
                int smoke = ko ? 13 : kind==2?7:3;
                for(int j=0;j<smoke;j++){
                    var d=Rad(j*Tau/smoke+R(-.2f,.2f));
                    Spawn(Form.Air,world+d*.42f,d*R(1.7f,ko?5.2f:3.1f)+Vector3.up*R(1,ko?4:2),
                          kind==2?Steel:j%2==0?Soot:Coal,(ko?2.24f:1.1f)*R(.74f,1.15f)*energy,
                          ko?R(.74f,1.27f):R(.37f,.65f),0,-R(0,.11f));
                }
                if(ko)
                    for(int j=0;j<8;j++){
                        var d=Rad(j*Tau/8);
                        Spawn(Form.Flash,world+d*R(.6f,1.3f),d*R(1,3)+Vector3.up*R(1,5),Ember,
                              R(.68f,1.26f),R(.29f,.49f),0,-R(.03f,.24f));
                    }
            }
            int sparks = ko ? 57 : kind==0?6+RoundToInt(power*9):18+RoundToInt(power*11);
            for(int j=0;j<sparks;j++){
                var d=Rad(j*Tau/sparks+R(-.3f,.3f));
                var v=(d*R(4,ko?21:15)+Vector3.up*R(2,ko?15:8)+dir*R(-2,5))*energy;
                Spawn(Form.Spark,world+d*.21f,v,j%3==0?hot:edge,R(.053f,.132f)*energy,
                      R(.21f,ko?.88f:.52f),24);
            }
            Spawn(Form.Flash,world,Vector3.up*.7f,hot,ko?2.85f:1.64f*energy,ko?.32f:.185f);
        }

        public void Tick(float dt,float drive,float intensity,bool muted)
        {
            UpdateSound(dt,Clamp01(drive),Clamp01(intensity),muted);
            if(count==0) return;
            right=cam.transform.right;
            up=cam.transform.up;
            eye=-cam.transform.forward;
            glow.Clear(); lit.Clear();
            for(int i=count-1;i>=0;i--){
                ref Part b = ref parts[i];
                b.age+=dt;
                if(b.age>=b.life){
                    parts[i]=parts[--count];
                    continue;
                }
                if(b.age<0)continue;
                b.v.y-=b.gravity*dt;
                b.p+=b.v*dt;
                if(b.gravity>0 && b.p.y<b.width && b.v.y<0){
                    b.p.y=b.width;
                    b.v.y=-b.v.y*.47f;
                    b.v*=.72f;
                    b.spin*=.67f;
                }
                Render(b,b.age/b.life);
            }
            lit.Flush();glow.Flush();
        }

        void Render(Part b,float u)
        {
            var p=b.p;var col=b.color;
            float w=b.width, f=1-u, spin=b.angle+u*b.life*b.spin;
            switch(b.form){
            case Form.Spark:{
                var t=b.v*.062f;
                t-=eye*Vector3.Dot(t,eye);
                var s=Vector3.Cross(t,eye).normalized*w*f;
                var tail=p-t;
                glow.Quad(tail,p-s,p+t*.3f,p+s,Fade(col,1-u*u));
                glow.Quad(tail,p-s*.4f,p+t*.19f,p+s*.4f,Fade(Hot,f));
                break;
            }
            case Form.Air:
                glow.Cloud(p,right,up,w*(.55f+u)*SmoothStep(0,1,f*3),
                    Fade(col,Sin(u*PI)*.62f)); break;
            case Form.Flash:{
                float r=w*(.42f+.58f*SmoothStep(0,1,u*6))*f;
                glow.Cloud(p,right,up,r*1.9f,Fade(col,.63f*f));
                for(int i=0;i<9;i++){
                    float a=i*(Tau/9)+b.angle+u*.33f;
                    Vector3 d=right*Cos(a)+up*Sin(a), s=right*Sin(a)-up*Cos(a);
                    float l=i%2==0?1.47f:1;
                    glow.Quad(p,p+r*(d*.52f+s*.24f),p+r*d*l,p+r*(d*.52f-s*.24f),Fade(col,1-u*u));
                }
                glow.Cloud(p+eye*.025f,right,up,r,Fade(Hot,f));
                break;
            }
            case Form.Scar:
                glow.Cloud(p,Vector3.right,Vector3.forward,w*1.34f,Fade(col,.86f*(1-u*u)));
                for(int j=0;j<9;j++){
                    var s=Rad(j*Tau/9+b.angle);
                    var t=Vector3.Cross(s,Vector3.up);
                    var end=p+s*w*(j%2==0?1:.73f);
                    glow.Quad(p+w*s*.2f,p+w*(s*.5f+t*.1f),end,p+w*(s*.6f+t*.02f),Fade(col,.71f*f));
                }
                break;
            case Form.Wave:
            case Form.Sweep:{
                bool high = b.form==Form.Sweep;
                int n=high?20:40;
                float radius=w*(1-.87f*f*f*f),baseAngle=Atan2(b.v.z,b.v.x);
                float a=high?baseAngle-1.5f+.7f*u:b.angle+u*.49f;
                float step=(high?2.52f:Tau)/n;
                if(high)p+=Vector3.up*(u-.5f);
                for(int j=0;j<n;j++){
                    if(!high && j%10==0)continue;
                    var d=Rad(a+j*step);var e=Rad(a+(j+1)*step);
                    float size=(high?.31f:.165f)*f*(high?Sin(PI*(j+.5f)/n):1);
                    var x=p+d*radius;var y=p+e*radius;
                    glow.Quad(x,y,y-e*size,x-d*size,Fade(col,1-u*u));
                    if(high || w>3){
                        glow.Quad(x,y,y+e*size*.37f,x+d*size*.37f,Fade(Hot,f));
                        glow.Quad(x,y,y+Vector3.up*size*1.85f,x+Vector3.up*size*1.85f,Fade(col,.57f*f));
                    }
                }
                break;
            }
            case Form.Zap:{
                var start=p+b.v*1.06f;var side=Vector3.Cross(b.v,Vector3.up);
                for(int j=1;j<=7;j++){
                    float phase=j*21.73f+Floor(u*9)*8.5f+b.angle;
                    var end=p+b.v*Lerp(1,w,j/7f)+side*(.35f*Sin(phase))+Vector3.up*(.33f*Cos(phase*1.4f));
                    var s=Vector3.Cross(end-start,eye).normalized*.103f*f;
                    glow.Quad(start-s,start+s,end+s,end-s,Fade(col,.84f*f));
                    glow.Quad(start-s*.4f,start+s*.4f,end+s*.4f,end-s*.4f,Fade(Arc,1-u*u));
                    start=end;
                }
                break;
            }
            default:{
                float r=w*SmoothStep(0,1,f*3.1f);
                var q=Quaternion.Euler(spin*Rad2Deg,41*spin,77*b.angle);
                Vector3 x=q*Vector3.right*r,y=q*Vector3.up*r,z=q*Vector3.forward*r;
                var shade=new Vector3(p.x,.1f,p.z);
                glow.Cloud(shade,Vector3.right,Vector3.forward,r*1.48f,Fade(Dark,.87f/(1+p.y)));
                if(b.form==Form.Flake){
                    // Buckled metal with a bright exposed edge.
                    lit.Quad(p-x-z,p+x-z,p+x+z*.47f,p-x+z*.93f,col);
                    lit.Quad(p-x-z,p+x-z,p+x-z-y*.32f,p-x-z-y*.32f,Steel);
                }else{
                    bool wheel=b.form==Form.Tire;
                    var h=z*(wheel?.52f:.35f);
                    int n=wheel?12:6;
                    for(int j=0;j<n;j++){
                        float a=j*Tau/n, b1=(j+1)*Tau/n;
                        var d=x*Cos(a)+y*Sin(a);var e=x*Cos(b1)+y*Sin(b1);
                        var t=d*(wheel?.6f:.48f);var k=e*(wheel?.6f:.48f);
                        var rim=wheel?Coal:col;
                        lit.Quad(p+d-h,p+e-h,p+e+h,p+d+h,wheel?(j%2==0?Dark:Coal):Iron);
                        lit.Quad(p+d+h,p+e+h,p+k+h,p+t+h,rim);
                        lit.Quad(p+e-h,p+d-h,p+t-h,p+k-h,rim);
                        lit.Quad(p+k-h,p+t-h,p+t+h,p+k+h,wheel?Steel:Coal);
                        if(wheel){
                            lit.Quad(p+t,p+k,p+k*.43f,p+t*.43f,Iron);
                        }
                    }
                }
                break;
            }
            }
        }

        sealed class Batch
        {
            public readonly Mesh mesh;
            readonly bool lit;
            readonly List<Vector3> pos = new List<Vector3>(12000), normal;
            readonly List<Vector2> uv;
            readonly List<Color32> color = new List<Color32>(12000);
            readonly List<int> indices = new List<int>(18000);
            readonly MeshRenderer render;
            public Batch(Transform parent,Material m,bool lit)
            {
                this.lit=lit;
                var go = new GameObject(lit?"Flying chassis":"Ignition");
                go.transform.SetParent(parent,false);
                mesh = new Mesh{name=go.name};
                mesh.MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                render = go.AddComponent<MeshRenderer>();
                render.sharedMaterial=m;
                render.shadowCastingMode=ShadowCastingMode.Off;
                render.receiveShadows=false;
                render.enabled=false;
                if(lit)normal=new List<Vector3>(12000);
                else uv=new List<Vector2>(12000);
            }
            public void Clear()
            {
                pos.Clear(); indices.Clear(); color.Clear(); normal?.Clear(); uv?.Clear();
            }
            public void Cloud(Vector3 p,Vector3 x,Vector3 y,float size,Color c)
            {
                x*=size; y*=size;
                Quad(p-x-y,p+x-y,p+x+y,p-x+y,c,true);
            }
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 tint,bool soft=false)
            {
                int i=pos.Count;
                if(i>=30000) return;
                pos.Add(a); pos.Add(b); pos.Add(c); pos.Add(d);
                for(int j=0;j<4;j++) color.Add(tint);
                if(lit){
                    var n=Vector3.Cross(b-a,c-a).normalized;
                    for(int j=0;j<4;j++)normal.Add(n);
                }else if(soft){
                    uv.Add(Vector2.zero);uv.Add(Vector2.right);uv.Add(Vector2.one);uv.Add(Vector2.up);
                }else for(int j=0;j<4;j++) uv.Add(new Vector2(.5f,.5f));
                indices.Add(i);indices.Add(i+1);indices.Add(i+2);
                indices.Add(i);indices.Add(i+2);indices.Add(i+3);
            }
            public void Flush()
            {
                render.enabled=pos.Count!=0;
                if(pos.Count==0)return;
                mesh.Clear();
                mesh.SetVertices(pos); mesh.SetColors(color);
                if(lit) mesh.SetNormals(normal);
                else mesh.SetUVs(0,uv);
                mesh.SetTriangles(indices,0,true);
            }
        }

        // Fixed voices, short mono samples and one continuously variable motor.
        // No streaming audio callbacks on WebGL. Muting stops active sounds too.
        const int Hz=24000;
        const float Mix=.71f;
        readonly AudioClip[] samples=new AudioClip[14];
        readonly AudioSource[] voices=new AudioSource[12];
        readonly float[] cool=new float[13];
        AudioSource motor;
        bool silent=true;
        float rpm;
        int slot;
        void SetUpSound()
        {
            float[] duration={.43f,.56f,.53f,1.44f,.48f,.85f,.46f,.07f,.145f,.265f,1.2f,1.45f,1.07f,1f};
            for(int i=0;i<samples.Length;i++){
                var clip=AudioClip.Create("Rivet "+i,RoundToInt(Hz*duration[i]),1,Hz,false);
                if(!clip)continue;
                float[] pcm=Sound(i,clip.samples);
                if(clip.SetData(pcm,0))samples[i]=clip;
                else Object.Destroy(clip);
            }
            for(int j=0;j<=voices.Length;j++){
                var a=root.gameObject.AddComponent<AudioSource>();
                a.playOnAwake=false;a.spatialBlend=0;
                a.dopplerLevel=0;a.volume=0;
                if(j==voices.Length){motor=a;a.loop=true;a.clip=samples[13];}
                else voices[j]=a;
            }
        }

        void UpdateSound(float dt,float drive,float intensity,bool muted)
        {
            if(muted){
                if(!silent){
                    foreach(var v in voices)v.Stop();
                    motor.Stop();
                }
                silent=true;rpm=0;return;
            }
            silent=false;
            rpm=Lerp(rpm,drive,1-Exp(-dt*(drive>rpm?12:4.7f)));
            if(rpm<.01f || !motor.clip){
                if(motor.isPlaying) motor.Stop();
                return;
            }
            motor.volume=Mix*(.04f+.18f*rpm)*Clamp01(rpm*5)*(1-.23f*intensity);
            motor.pitch=.69f+1.17f*rpm+.13f*intensity;
            if(!motor.isPlaying)motor.Play();
        }
        void Play(int id,float gain,float pan,float speed)
        {
            if(silent || !samples[id])return;
            var a=voices[slot++];
            if(slot>=voices.Length)slot=0;
            if(a.isPlaying)a.Stop();
            a.clip=samples[id];
            a.pitch=speed;a.volume=gain*Mix;a.panStereo=pan;
            a.Play();
        }

        public void Cue(int id)
        {
            if(silent || (uint)id>5)return;
            int k=id+7;
            if(Time.unscaledTime<cool[k])return;
            cool[k]=Time.unscaledTime+(id==0?.07f:.037f);
            Play(k,id==0?.23f:id==1?.44f:.71f,0,id<=1?R(.967f,1.05f):1);
        }

        // Render percussive, deliberately inharmonic resonances offline. The
        // impact transient, shell, falling sub and delayed rattles have separate
        // decays. Frequencies are in Hz and times in seconds.
        static float Strike(float t,float hz,float decay)
            => t<0?0:Sin(Tau*hz*t)*Exp(-decay*t);
        static float Drop(float t,float hz,float bend,float rate,float tail)
            => t<0?0:Sin(Tau*(hz*t+bend*(1-Exp(-rate*t))))*Exp(-tail*t);
        static float Bell(float t,float hz)
            => Strike(t,hz,3.45f)+.58f*Strike(t,hz*1.037f,4.8f)+.37f*Strike(t,hz*2.54f,8.9f)
               +.31f*Strike(t,hz*4.34f,14.2f);
        static float Buzzer(float t,float baseHz)
            => t<0?0:(Sin(t*Tau*baseHz)+.45f*Sin(t*Tau*baseHz*2.03f)
                    +.21f*Sin(t*Tau*baseHz*3.06f))*Exp(-5*t);
        static float[] Sound(int id,int length)
        {
            var pcm=new float[length];
            uint seed=(uint)(49183+id*8117);
            float low=0,body=0,peak=.01f;
            for(int i=0;i<length;i++){
                float t=(float)i/Hz, white=Noise(ref seed)*2-1;
                low+=.31f*(white-low);
                body+=.071f*(low-body);
                float air=white-low, grit=low-body, x;
                switch(id){
                case 0: case 1:{
                    float r=id==0?1.22f:.86f;
                    x=1.43f*Drop(t,76*r,3.72f,86,19)+.63f*Drop(t,133*r,5.21f,62,18)
                        +1.13f*grit*Exp(-23*t)+.64f*air*Exp(-68*t)
                        +.41f*Strike(t,491*r,9)+.25f*Strike(t,782*r,13)
                        +.21f*Strike(t,1689*r,17)+.16f*Strike(t,2311*r,26)
                        +.35f*Drop(t-.063f,290*r,1.7f,33,38);
                    if(id==1)x+=.62f*Strike(t,105,10)+.42f*Drop(t-.085f,59,1.4f,40,11);
                    break;
                }
                case 2:
                    x=1.28f*Drop(t,95,4,38,19)+.5f*Strike(t,321,18)
                      +grit*Exp(-6*t)+.38f*air*Exp(-9*t)+.52f*Drop(t-.071f,121,2,30,17);
                    break;
                case 3:{
                    float blast=Max(0,t-.082f);
                    x=1.21f*Drop(t,54,5.1f,37,5.2f)+.62f*Drop(blast,43,8.8f,28,4.3f)
                        +2.74f*body*Exp(-3.6f*t)+1.64f*grit*Exp(-6*t)+.51f*air*Exp(-23*t)
                        +.45f*Bell(t,244)+.26f*Bell(t-.14f,407)
                        +.28f*Strike(t-.291f,728,18)+.21f*Strike(t-.466f,669,15)
                        +.15f*Strike(t-.707f,621,21);
                    break;
                }
                case 4:
                    x=.86f*Drop(t,343,3.3f,57,12)+.51f*Bell(t,881)+.68f*grit*Exp(-17*t);
                    break;
                case 5:
                    float zap=Sin(Tau*32*t+4*Sin(67*t));
                    x=(.47f*air+.54f*Sin(Tau*616*t+7*Sin(991*t)))*Max(0,zap)*Exp(-6.7f*t)
                        +.82f*Drop(t,82,37,19,6)+.58f*Drop(t,57,1.4f,41,7);
                    break;
                case 6:
                    float vent=Sin(PI*i/length);
                    x=vent*(.7f*grit+.25f*air+.15f*Sin(Tau*t*(175+622*t)))
                       +.5f*Drop(t,79,3.2f,35,11);
                    break;
                case 7:x=.67f*Strike(t,1462,78)+grit*Exp(-91*t);break;
                case 8:x=1.1f*Drop(t,293,4.4f,62,42)+grit*Exp(-56*t)+.31f*Strike(t-.051f,1307,44);break;
                case 9:x=.74f*Buzzer(t,385)+.31f*Strike(t,1551,14)+.42f*grit*Exp(-51*t);break;
                case 10:x=.86f*Bell(t,607)+.77f*Bell(t-.166f,609)+1.42f*Drop(t,84,3,36,9);break;
                case 11:
                    x=Bell(t,636)+.81f*Bell(t-.119f,646)+.63f*Bell(t-.239f,649)
                     +1.18f*Drop(t,85,3,34,10)+1.15f*grit*Sin(PI*i/length);
                    break;
                case 12:x=Buzzer(t,173)+Buzzer(t-.29f,133)+.63f*Drop(t,79,3,65,8);break;
                default:
                    float phase=Tau*t;
                    x=.72f*Sin(phase*73+Sin(phase*9))+.31f*Sin(phase*146)+.28f*Sin(phase*218)
                     +.19f*Sin(phase*442+.5f*Sin(phase*17))+.61f*grit+.84f*body;
                    break;
                }
                float gain=Clamp01(Min(i,length-1-i)/(Hz*.005f));
                pcm[i]=gain*x/(1+.47f*Abs(x));
                peak=Max(peak,Abs(pcm[i]));
            }
            for(int i=0;i<length;i++) pcm[i]*=.87f/peak;
            return pcm;
        }
    }
}
