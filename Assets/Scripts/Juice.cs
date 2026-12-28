using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Regatta
{
    // Palette: lagoon blue and meringue foam, mango sparks, shrimp-red accents.
    // The two mesh batches are world-space so trails read from both split views.
    // An independent RNG keeps every cosmetic choice out of the match seed.
    public sealed class Juice : MonoBehaviour
    {
        [Range(0f,1f)] public float sfx = .86f;
        [Range(0f,1f)] public float ambience = .82f;
        [Range(0f,1f)] public float engine = .78f;
        [Range(.25f,2f)] public float spray = 1f;
        const float Tau = 2f * Mathf.PI, Water = .125f;
        const int Boats = 8, Samples = 34;
        static readonly Color32 Snow = new Color32(228,255,250,255);
        static readonly Color32 Surf = new Color32(111,243,249,255);
        static readonly Color32 Arc = new Color32(26,219,255,255);
        static readonly Color32 Lagoon = new Color32(8,191,203,255);
        static readonly Color32 Butter = new Color32(255,241,156,255);
        static readonly Color32 Mango = new Color32(255,189,54,255);
        static readonly Color32 Punch = new Color32(245,68,57,255);
        static readonly Color32 Pink = new Color32(255,95,166,255);
        static readonly Color32[] Carnival = { Mango, Butter, Punch, Surf, Pink };

        enum Kind { Spray, Pearl, Flare, Star, Paper, Chip, Mist, Circle, Spark }
        struct Bit
        {
            public Kind kind;
            public Vector3 p, v;
            public Color32 color;
            public float age, life, radius, rotation, spin, gravity;
        }
        struct Point
        {
            public Vector3 p, right;
            public float time, energy, variation;
        }
        sealed class Hull
        {
            public Transform model;
            public bool boost, drift, air, alive, grinding;
            public float speed, rate, sparkRate;
            public int end, count;
            public readonly Point[] path = new Point[Samples];
        }
        readonly Hull[] hulls = new Hull[Boats];
        readonly Bit[] pool = new Bit[1200];
        int next;
        float clock;
        bool paused, muted, finale;
        uint rng = 1872481;
        Transform root;
        Draw lit, wash;

        float Random01()
        {
            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            return (rng & 0xffffff) * (1f / 16777216);
        }
        float Range(float a, float b) => a + (b-a)*Random01();
        static Vector3 Flat(Vector3 p) { p.y = Water; return p; }
        static Vector3 Horizontal(Vector3 v) { v.y = 0; return v.normalized; }
        static Vector3 Radial(float a) => new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
        static Color32 Fade(Color32 c, float f) { c.a = (byte)(255 * Mathf.Clamp01(f)); return c; }

        public void Initialize(Material solid, Material particles)
        {
            if (root) return;
            root = new GameObject("Wake, spray & sound").transform;
            root.SetParent(transform, false);
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            lit = new Draw("Spray & confetti", root, solid, 15600, 54000);
            wash = new Draw("Sea foam & spray rings", root, particles, 18000, 30000);
            for (int i=0;i<hulls.Length;i++) hulls[i] = new Hull();
            PrepareAudio();
        }

        public void Attach(int index, Transform visual)
        {
            if ((uint)index >= Boats || !root) return;
            Hull b = hulls[index];
            b.model = visual;
            b.count = b.end = 0;
            b.rate = b.speed = b.sparkRate = 0;
            b.alive = b.boost = b.drift = b.air = b.grinding = false;
        }

        public void Drive(int index, float speed, bool boost, bool drift, bool air, bool alive, bool grinding=false)
        {
            if ((uint)index >= Boats || !root) return;
            Hull b = hulls[index];
            b.speed = Mathf.Abs(speed);
            b.boost = boost;
            b.drift = drift;
            b.air = air;
            b.alive = alive;
            b.grinding = grinding && alive;
            if (!b.grinding) b.sparkRate=0;
        }

        public void Mix(bool paused, bool muted)
        {
            this.paused = paused;
            this.muted = muted;
            if (!paused) finale = false;
        }

        void LateUpdate()
        {
            if (!root) return;
            float dt = Mathf.Min(.075f, Time.unscaledDeltaTime);
            if (audioReady) UpdateAudio(dt);
            if (paused && !finale) return;
            clock += dt;
            lit.Clear(); wash.Clear();
            for (int i=0;i<hulls.Length;i++) if (hulls[i].model) DrawHull(hulls[i],dt,i);
            for (int i=0;i<pool.Length;i++)
                if (pool[i].life > 0) DrawBit(ref pool[i],dt);
            wash.Upload(); lit.Upload();
        }

        void DrawHull(Hull b, float dt, int index)
        {
            Transform t = b.model;
            Vector3 p = Flat(t.position), f = Horizontal(t.forward), right = new Vector3(f.z,0,-f.x);
            float speed = Mathf.Clamp01(b.speed/35f);
            float energy = Mathf.Clamp01((b.speed-1.3f)/16f);
            bool driving = b.alive && !paused && t.gameObject.activeInHierarchy;
            bool wet = driving && !b.air && !b.grinding && energy > 0 && t.position.y < .75f;
            if (driving && b.grinding) Grind(b,dt,speed);
            if (driving && b.boost)
            {
                for (int side=-1;side<=1;side+=2)
                {
                    // Centers and radius of the two copper exhaust rims on the boat.
                    Vector3 nozzle = t.TransformPoint(new Vector3(side*.502f, .447f,-2.133f));
                    Vector3 aft = -t.forward;
                    float pulse = .94f + .1f*Mathf.Sin(clock*46 + index*5 + side);
                    Vector3 basePoint = nozzle + aft*.15f;
                    lit.Diamond(basePoint, t.right*.174f, aft*(1.56f*pulse), t.up*.174f, Surf, .13f);
                    lit.Diamond(basePoint + t.up*.045f, t.right*.15f, aft*(1.07f*pulse), t.up*.15f, Butter, .11f);
                    wash.Cloud(basePoint, t.right*.54f, t.up*.54f, Fade(Surf,.55f));
                    if (Random01() < dt*41)
                        Emit(Kind.Flare,nozzle+aft*1.21f, aft*Range(4,9)+t.right*Range(-1.5f,1.5f),
                            .19f,Range(.04f,.1f),Random01()>.4f ? Butter : Surf,0);
                }
            }
            if (wet)
            {
                Vector3 stern = p-f*1.25f;
                Point last = b.path[b.end];
                float gap = clock-last.time;
                if (b.count == 0 || gap>.036f || (stern-last.p).sqrMagnitude > .72f)
                {
                    b.end = (b.end+1)%Samples;
                    b.path[b.end] = new Point { p=stern,right=right,time=clock,
                        energy=energy*(b.boost?1.3f:b.drift?1.16f:1f),variation=Range(.8f,1.2f) };
                    b.count = Mathf.Min(Samples,b.count+1);
                }
                // Foam curling off the two chines, a brighter patch near the bow.
                for (int side=-1;side<=1;side+=2)
                {
                    Vector3 outboard = right*side;
                    Vector3 bow = p+f*.83f+outboard*.82f;
                    Vector3 end = stern + outboard*(1.57f+speed*.22f);
                    wash.Ribbon(bow,end,right*.13f,right*.46f,Fade(Snow,energy*.74f),Fade(Snow,energy*.92f));
                    wash.Cloud(end+outboard*.06f,right*.65f,f*.98f,Fade(Snow,energy*.48f));
                }
                b.rate += (10+speed*34) * (b.drift?1.55f:1f) * energy * spray * dt;
                while (b.rate >= 1)
                {
                    b.rate--;
                    Vector3 outboard = right*(Random01()<.5f?-1:1);
                    float tail = Random01();
                    Vector3 pos = p + outboard*(1.05f+tail*.56f) + f*(.6f-tail*2.48f);
                    Vector3 velocity = outboard*Range(1.6f,4.6f)*(b.drift?1.65f:1f) +
                        Vector3.up*Range(1.4f,4.7f)*(.6f+speed*.6f) + f*(speed*Range(2,9));
                    Emit(Kind.Spray,pos,velocity,Range(.26f,.58f),Range(.046f,.145f),Random01()<.75f?Snow:Surf,20);
                    Emit(Kind.Mist,pos,outboard*2,.52f,Range(.24f,.69f),Snow,0);
                }
            }
            if (b.count == 0) return;
            if (clock-b.path[b.end].time > 1.08f) { b.count = 0; return; }
            // Keep separate world-space samples instead of pivoting a trail with
            // the hull. During a drift the fan retains the shape of the turn.
            Point prev = b.path[b.end];
            float a = (clock-prev.time)/1.08f;
            for (int j=1;j<b.count;j++)
            {
                Point q = b.path[(b.end+Samples-j)%Samples];
                float z = (clock-q.time)/1.08f;
                if (z>=1) break;
                if (prev.time-q.time < .11f && (q.p-prev.p).sqrMagnitude < 20)
                {
                    float alpha0 = Mathf.Pow(1-a,1.28f)*prev.energy;
                    float alpha1 = Mathf.Pow(1-z,1.28f)*q.energy;
                    float width0 = 1.38f+a*(2.1f+prev.energy), width1 = 1.38f+z*(2.1f+q.energy);
                    wash.Ribbon(prev.p, q.p, prev.right*width0, q.right*width1,
                        Fade(Surf,alpha0*.45f),Fade(Surf,alpha1*.45f));
                    for (int side=-1;side<=1;side+=2)
                    {
                        Vector3 edge0 = prev.p + prev.right*(width0+.28f*prev.variation)*side;
                        Vector3 edge1 = q.p + q.right*(width1+.28f*q.variation)*side;
                        wash.Ribbon(edge0,edge1,prev.right*(.63f*prev.variation),q.right*(.63f*q.variation),
                            Fade(Snow,alpha0*.92f),Fade(Snow,alpha1*.92f));
                        if (q.variation > 1.03f)
                            wash.Cloud(edge1+q.right*(side*.36f),q.right*.44f,
                                Vector3.Cross(q.right,Vector3.up)*.72f, Fade(Snow,alpha1*.72f));
                    }
                }
                a=z; prev=q;
            }
        }

        void Grind(Hull b, float dt, float speed)
        {
            // Follow the gold rail itself during the spring's settling frames.
            // A pitched or banked keel can be well clear of the contact patch.
            Vector3 p=b.model.position;
            int side=p.x<0 ? 1 : -1;
            float u=Mathf.Clamp01((side*p.z/Course.scale+30)/60f);
            Vector3 forward=Course.Tangent(u,side);
            if (Vector3.Dot(forward,b.model.forward)<0) forward=-forward;
            Vector3 across=Vector3.Cross(Vector3.up,forward).normalized;
            Vector3 normal=Vector3.Cross(forward,across);
            Vector3 contact=Course.Rail(u,side)+normal*.34f-forward*1.16f;
            float rate=(12+21*speed)*Mathf.Clamp(spray,.25f,2);
            b.sparkRate+=dt*rate;
            int pairs=(int)b.sparkRate;
            b.sparkRate-=pairs;
            for (int s=-1;s<=1;s+=2)
            {
                Vector3 outboard=across*s;
                Vector3 start=contact+outboard*.18f;
                Vector3 end=start-forward*(1.65f+speed)+outboard*.40f;
                wash.Cloud(start,across*.51f,normal*.39f,Fade(Snow,.84f));
                wash.Ribbon(start,end,across*.23f,across*.054f,Fade(Arc,.92f),Fade(Arc,0));
                for (int j=0;j<pairs;j++)
                {
                    // Stagger within the frame to avoid clumps at lower frame rates.
                    float lag=(j+b.sparkRate)/rate;
                    Vector3 v=outboard*Range(2.7f,8.4f)+normal*Range(.8f,4.5f)-forward*Range(4,12);
                    Emit(Kind.Spark,start-forward*(b.speed*lag),v,Range(.15f,.31f),
                        Range(.033f,.075f),Random01()<.56f?Snow:Surf,21);
                }
            }
        }

        void Emit(Kind kind, Vector3 p, Vector3 v, float life, float radius, Color32 color, float gravity)
        {
            pool[next] = new Bit { kind=kind,p=p,v=v,life=life,radius=radius,color=color,
                gravity=gravity,rotation=Random01()*Tau,spin=Range(-7f,7f) };
            next = (next+1)%pool.Length;
        }

        void DrawBit(ref Bit q, float dt)
        {
            q.age += dt;
            float u = q.age/q.life;
            if (u>=1) { q.life=0; return; }
            q.rotation += q.spin*dt;
            q.p += q.v*dt;
            q.v.y -= q.gravity*dt;
            bool wet = q.kind == Kind.Spray || q.kind == Kind.Pearl;
            if (q.p.y<Water && wet && q.v.y<0)
            {
                q.kind=Kind.Mist; q.age=0; q.life=.28f; q.radius*=2.65f;
                q.p=Flat(q.p); q.v=Vector3.zero; q.gravity=0; u=0;
            }
            float radius=q.radius*(1-u*u);
            if (q.kind == Kind.Mist)
            {
                float extent = q.radius*(.58f+u);
                wash.Cloud(q.p,Vector3.right*extent, Vector3.forward*extent, Fade(q.color,.88f*(1-u)));
                return;
            }
            if (q.kind == Kind.Circle)
            {
                float r = q.radius*(.18f+.82f*u*(2-u));
                Color32 c=Fade(q.color,1-u*u);
                float width = Mathf.Min(.68f,.18f+q.radius*.056f)*(1-u);
                Vector3 prev = Vector3.right;
                for (int i=1;i<=34;i++)
                {
                    Vector3 edge = Radial(i*Tau/34);
                    wash.Ribbon(q.p+prev*r,q.p+edge*r,prev*width,edge*width,c,c);
                    prev=edge;
                }
                return;
            }
            if (q.kind==Kind.Paper || q.kind==Kind.Chip)
            {
                Quaternion rot=Quaternion.Euler(q.rotation*98, q.rotation*51, q.rotation*127);
                q.v *= Mathf.Max(0,1-dt*(q.kind==Kind.Paper?1.7f:.8f));
                lit.Tile(q.p,rot*Vector3.up*radius*1.65f,rot*Vector3.right*radius*.63f,q.color);
                return;
            }
            if (q.kind==Kind.Star)
            {
                Vector3 right = Radial(q.rotation), forward=Vector3.Cross(right,Vector3.up);
                lit.Diamond(q.p,right*radius*.26f,Vector3.up*radius*1.3f,forward*radius*.26f,q.color);
                lit.Diamond(q.p,right*radius*.19f,forward*radius,Vector3.up*radius*.19f,q.color);
                lit.Diamond(q.p,Vector3.up*radius*.19f,right*radius,forward*radius*.19f,q.color);
                return;
            }
            Vector3 axis = q.v.sqrMagnitude > .001f ? q.v.normalized : Vector3.up;
            Vector3 xAxis=Vector3.Cross(axis,Mathf.Abs(axis.y)>.95f ? Vector3.forward:Vector3.up).normalized;
            if (q.kind==Kind.Spark)
            {
                Vector3 trail=axis*(radius*15);
                Vector3 cross=Vector3.Cross(xAxis,axis);
                lit.Diamond(q.p,xAxis*radius,trail*.47f,cross*radius,q.color,.24f);
                wash.Ribbon(q.p,q.p+trail,xAxis*radius*2.5f,xAxis*radius*.45f,Fade(Arc,1-u),Fade(Arc,0));
                return;
            }
            float len = q.kind==Kind.Flare ? 4.4f : q.kind==Kind.Pearl ? 1.07f : 1.62f;
            lit.Diamond(q.p, xAxis*radius, axis*radius*len, Vector3.Cross(xAxis,axis)*radius, q.color);
        }

        void Ring(Vector3 where, float r, Color32 c, float life=.56f)
        {
            Emit(Kind.Circle,Flat(where),Vector3.zero,life,r,c,0);
        }

        void Splash(Vector3 where, int count, float size)
        {
            Vector3 p=Flat(where);
            Ring(p,4.5f*size,Snow);
            Ring(p,3.7f*size,Surf,.73f);
            for (int i=0;i<count;i++)
            {
                Vector3 d=Radial((i+Random01())*Tau/count);
                Vector3 pos=p+d*Range(.43f,1.14f)*size;
                Emit(i%3==0?Kind.Pearl:Kind.Spray,pos,
                    (d*Range(2.4f,8.7f)+Vector3.up*Range(4.3f,11))*size,
                    Range(.41f,.83f),Range(.075f,.24f)*size, i%3==0?Surf:Snow,24);
                if (i%2==0)
                    Emit(Kind.Mist,pos,d*Range(1.7f,4.6f),.56f,Range(.43f,.96f)*size,Snow,0);
            }
        }

        void Burst(Vector3 p, int n, Kind kind, float scale)
        {
            for (int i=0;i<n;i++)
            {
                Vector3 radial=Radial((i+Random01())*Tau/n);
                bool paper=kind==Kind.Paper;
                bool star=kind==Kind.Star;
                bool chip=kind==Kind.Chip;
                Color32 color=paper ? Carnival[i%Carnival.Length] :
                    chip ? (i%2==0 ? Pink:Mango) : i%4==0 ? Punch : i%2==0 ? Mango:Butter;
                Vector3 velocity = radial*Range(2.4f,7.6f)+Vector3.up*Range(2.2f,paper?13:7);
                if (kind==Kind.Flare) velocity *= 1.67f;
                float duration = paper ? Range(.85f,1.36f) : kind==Kind.Flare ? Range(.17f,.34f) : Range(.36f,.69f);
                float radius = star ? Range(.16f,.34f) : chip ? Range(.12f,.26f) : Range(.069f,.145f);
                Emit(kind,p+radial*.46f*scale,velocity*scale,duration,radius*scale,color,paper?8:16);
            }
        }

        public void Pop(string cue, Vector3 where, int owner=-1)
        {
            if (!root || cue==null) return;
            Play(cue,where,owner);
            Vector3 center=where+Vector3.up*.81f;
            switch (cue)
            {
                case "pie":
                    Burst(center,9,Kind.Star,.92f); Ring(where,1.98f,Butter,.38f); break;
                case "bank":
                    Burst(center,37,Kind.Paper,1.22f); Burst(center,12,Kind.Star,1.25f);
                    Ring(where,6.8f,Mango,.68f); Splash(where,15,.72f); break;
                case "win":
                    finale=true; Burst(center,74,Kind.Paper,1.66f); Burst(center,20,Kind.Star,1.7f); break;
                case "lose":
                    finale=true; Splash(where,23,.85f); break;
                case "hit": case "slam":
                    Burst(center,16,Kind.Flare,1.28f); Burst(center,6,Kind.Star,1.28f);
                    Ring(where,3.5f,Butter,.36f); break;
                case "sink":
                    Splash(where,52,1.45f); Burst(center,22,Kind.Chip,1.25f); break;
                case "crate":
                    Burst(center,17,Kind.Chip,1); Burst(center,7,Kind.Star,.93f); break;
                case "land": Splash(where,31,1); break;
                case "jump": if (where.y<1) Splash(where,14,.68f); break;
                case "boost": if (where.y<1) Splash(where,10,.5f); break;
                case "move": Splash(where,25,1.1f); Ring(where,7.8f,Mango,.78f); break;
                case "danger": Ring(where,4.15f,Punch,.69f); break;
                case "rail": Burst(where,14,Kind.Flare,.91f); break;
                case "urchin": Burst(center,9,Kind.Flare,.9f); break;
                case "rotor": if (where.y<1) Splash(where,19,.83f); break;
                case "dodge": Burst(center,7,Kind.Flare,.64f); break;
            }
        }

        // One opaque and one alpha mesh for the whole fleet. No per-particle
        // game objects, shared-material copies, coroutines or per-frame lists.
        sealed class Draw
        {
            readonly Vector3[] vertices, normals;
            readonly Vector2[] uv;
            readonly Color32[] colors;
            readonly int[] indices;
            public readonly Mesh mesh;
            int v,k;

            public Draw(string title, Transform parent, Material material, int capacity, int triangles)
            {
                GameObject go = new GameObject(title,typeof(MeshFilter),typeof(MeshRenderer));
                go.transform.SetParent(parent,false);
                mesh=new Mesh { name=title };
                mesh.MarkDynamic();
                go.GetComponent<MeshFilter>().sharedMesh=mesh;
                MeshRenderer mr=go.GetComponent<MeshRenderer>();
                mr.sharedMaterial=material;
                mr.shadowCastingMode=ShadowCastingMode.Off;
                mr.lightProbeUsage=LightProbeUsage.Off;
                mr.reflectionProbeUsage=ReflectionProbeUsage.Off;
                mr.receiveShadows=false;
                vertices=new Vector3[capacity]; normals=new Vector3[capacity]; colors=new Color32[capacity];
                uv=new Vector2[capacity]; indices=new int[triangles];
            }
            public void Clear() { v=k=0; }
            void V(Vector3 p, Vector3 n, Color32 c, float x=.5f, float y=.5f)
            {
                vertices[v]=p; normals[v]=n; colors[v]=c; uv[v++]=new Vector2(x,y);
            }
            void T(int a, int b, int c) { indices[k++]=a; indices[k++]=b; indices[k++]=c; }
            public void Cloud(Vector3 p,Vector3 x, Vector3 y,Color32 c)
            {
                Strip(p-y,p+y,x,x,c,c,0,1,Vector3.up);
            }
            public void Tile(Vector3 p,Vector3 x, Vector3 y,Color32 c)
            {
                Strip(p-y,p+y,x,x,c,c,0,1,Vector3.Cross(y,x).normalized);
            }
            public void Ribbon(Vector3 a, Vector3 b, Vector3 x, Vector3 y,Color32 c,Color32 d)
            {
                Strip(a,b,x,y,c,d,.5f,.5f,Vector3.up);
            }
            void Strip(Vector3 a,Vector3 b, Vector3 x,Vector3 y, Color32 c, Color32 d, float u0,float u1, Vector3 n)
            {
                if (v+4>vertices.Length || k+6>indices.Length) return;
                int i=v;
                V(a-x,n,c,0,u0); V(a+x,n,c,1,u0); V(b-y,n,d,0,u1); V(b+y,n,d,1,u1);
                T(i,i+2,i+1); T(i+1,i+2,i+3);
            }
            public void Diamond(Vector3 p, Vector3 x,Vector3 y,Vector3 z,Color32 c,float tail=1f)
            {
                if (v+6>vertices.Length || k+24>indices.Length) return;
                int i=v;
                Vector3 nx=x.normalized,ny=y.normalized,nz=z.normalized;
                V(p+x,nx,c); V(p+z,nz,c); V(p-x,-nx,c); V(p-z,-nz,c);
                V(p+y,ny,c); V(p-y*tail,-ny,c);
                for (int j=0;j<4;j++) {
                    int m=i+((j+1)&3);
                    T(i+4,m,i+j); T(i+5,i+j,m);
                }
            }
            public void Upload()
            {
                if (v==0 && mesh.vertexCount==0) return;
                mesh.Clear();
                if (v==0) return;
                mesh.SetVertices(vertices,0,v);
                mesh.SetNormals(normals,0,v);
                mesh.SetColors(colors,0,v);
                mesh.SetUVs(0,uv,0,v);
                mesh.SetTriangles(indices,0,k,0,false);
                // The outer rails sit beyond the original, smaller arena bounds.
                mesh.bounds=new Bounds(Vector3.zero,Vector3.one*(2*Course.radius+24));
            }
        }

        // A small native voice pool keeps impacts in world space. Feedback for
        // the driver and menu stays local even during a split-screen match.
        static readonly string[] Cues = {
            "click","count","go","pie","bank","hit","sink","punch","urchin","cheese","crate",
            "boost","jump","dodge","land","rail","slam","move","win","lose","hook","rotor","danger"
        };
        struct Voice
        {
            public AudioSource source;
            public float gain;
            public bool ui;
        }
        const int VoiceCount=18, LoopCount=5;
        readonly Voice[] voices = new Voice[VoiceCount];
        readonly AudioClip[] clips = new AudioClip[Cues.Length+LoopCount];
        readonly AudioSource[] loops = new AudioSource[LoopCount];
        readonly float[] repeat = new float[Cues.Length*(Boats+1)];
        bool audioReady;
        float mixLevel,duck;

        AudioSource Source(string title)
        {
            GameObject g=new GameObject(title);
            g.transform.SetParent(root,false);
            AudioSource s=g.AddComponent<AudioSource>();
            s.playOnAwake=false;
            s.spatialBlend=0;
            s.volume=0;
            s.dopplerLevel=0;
            s.rolloffMode=AudioRolloffMode.Linear;
            s.minDistance=12;
            s.maxDistance=46;
            s.spread=24;
            return s;
        }

        void PrepareAudio()
        {
            // Dedicated servers and graphics-only build verification must not
            // require an output device. Gameplay and meshes never rely on sound.
            if (Application.isBatchMode) return;
            try
            {
#if !UNITY_WEBGL || UNITY_EDITOR
                if (AudioSettings.outputSampleRate <= 0 || AudioSettings.GetConfiguration().numRealVoices <= 0) return;
#endif
                var synth=new Synth();
                for (int i=0;i<Cues.Length;i++) clips[i]=synth.Cue(Cues[i]);
                for (int i=0;i<LoopCount;i++) clips[Cues.Length+i]=synth.Loop(i);
                for (int i=0;i<clips.Length;i++) if (!clips[i]) return;
                for (int i=0;i<VoiceCount;i++) voices[i].source = Source("World cue " + i);
                for (int i=0;i<LoopCount;i++)
                {
                    AudioClip c=clips[Cues.Length+i];
                    AudioSource s=loops[i]=Source(c.name);
                    s.clip=c; s.loop=true; s.priority=80;
                    if (s.isActiveAndEnabled) s.Play();
                }
                audioReady=true;
            }
            catch (Exception)
            {
                // Device initialization can fail if the output route goes away.
                // No source gets a nonzero volume until the whole pool is valid.
                audioReady=false;
            }
        }

        void Play(string cue, Vector3 where, int owner)
        {
            if (!audioReady || muted) return;
            int id=Array.IndexOf(Cues,cue);
            if (id<0) return;
            bool ui=cue=="click" || cue=="count" || cue=="go" || cue=="win" || cue=="lose";
            if (paused && !ui) return;
            bool world=!ui && owner!=0 && cue!="move";
            float distance=0;
            if (world && hulls[0].model)
            {
                distance=(where-hulls[0].model.position).magnitude;
                if (distance>44) return;
            }
            int ri=id*(Boats+1)+Mathf.Clamp(owner+1,0,Boats);
            if (repeat[ri] > Time.unscaledTime) return;
            repeat[ri]=Time.unscaledTime + (cue=="pie" ? .025f:cue=="slam" ? .18f:.065f);
            // Keep four sources in reserve for the player, UI and finish cues.
            int voice=-1;
            float lowest=float.MaxValue;
            for (int i=world?4:0;i<VoiceCount;i++)
            {
                AudioSource src=voices[i].source;
                if (!src.isPlaying) { voice=i; break; }
                float priority=voices[i].gain+(voices[i].ui?1:0);
                if (priority<lowest) { lowest=priority; voice=i; }
            }
            if (voice<0 || (world && lowest<1f && lowest>.17f)) return;
            AudioSource source=voices[voice].source;
            if (!source.isActiveAndEnabled) return;
            source.Stop();
            source.transform.position=where;
            source.spatialBlend=world?1f:0;
            source.priority=world?140:ui?32:60;
            source.pitch=ui?1:Range(.946f,1.054f);
            float gain=world ? Mathf.Lerp(.21f,.055f,distance/44) : .41f;
            if (cue=="click" || cue=="cheese") gain*=.66f;
            if (cue=="pie" || cue=="jump" || cue=="rail") gain*=.78f;
            if (cue=="bank" || cue=="win" || cue=="hit")
            {
                gain*=1.17f;
                if (!world) duck=.34f;
            }
            voices[voice].ui=ui;
            voices[voice].gain=gain;
            source.volume=sfx*gain;
            source.clip=clips[id];
            source.Play();
        }

        void UpdateAudio(float dt)
        {
            float fade = 1-Mathf.Exp(-dt*30);
            mixLevel = Mathf.Lerp(mixLevel,paused||muted?0f:1f,fade);
            duck=Mathf.Max(0,duck-dt);
            float live=mixLevel*(1-.43f*Mathf.Clamp01(duck*5));
            for (int i=0;i<VoiceCount;i++)
            {
                ref Voice v=ref voices[i];
                if (v.source.isPlaying)
                    v.source.volume=muted?0:sfx*v.gain*(v.ui?1:mixLevel);
            }
            Hull b=hulls[0];
            bool driving=b.alive && b.model && b.model.gameObject.activeInHierarchy;
            float power=driving?Mathf.Clamp01(b.speed/36f):0;
            float water=b.air?0:power;
            float rpm=.73f+.78f*Mathf.Sqrt(power)+(b.boost ? .17f:0)+(b.air ? .12f:0);
            float volume = driving ? engine*live : 0;
            SetLoop(0,.135f*ambience*live,1,dt);
            SetLoop(1,(.041f+.078f*power)*volume*(b.air ? .68f:1),rpm,dt);
            SetLoop(2,.215f*water*volume,.74f+.53f*power,dt);
            // The existing rail cue marks entry. Drift and grind are exclusive,
            // so the skid voice can supply a quiet, higher scrape until release.
            if (b.grinding) SetLoop(3,.105f*volume*power,1.32f+.46f*power,dt);
            else SetLoop(3,b.drift ? .185f*volume*Mathf.Sqrt(water):0,.92f+.33f*power,dt);
            SetLoop(4,b.boost ? .226f*volume:0,.78f+.59f*power,dt);
        }

        void SetLoop(int n,float volume,float pitch,float dt)
        {
            AudioSource s=loops[n];
            float smooth=1-Mathf.Exp(-dt*(n==1?11:17));
            s.volume=muted?0:Mathf.Lerp(s.volume,volume,smooth);
            s.pitch=Mathf.Lerp(s.pitch,pitch,smooth);
        }

        void OnEnable()
        {
            if (audioReady)
                for (int i=0;i<LoopCount;i++)
                    if (loops[i] && !loops[i].isPlaying && loops[i].isActiveAndEnabled) loops[i].Play();
        }
        void OnDisable()
        {
            if (!audioReady) return;
            for (int i=0;i<LoopCount;i++) if (loops[i]) loops[i].Stop();
            for (int i=0;i<voices.Length;i++) if (voices[i].source) voices[i].source.Stop();
        }
        void OnDestroy()
        {
            if (lit!=null && lit.mesh) Destroy(lit.mesh);
            if (wash!=null && wash.mesh) Destroy(wash.mesh);
            if (root) Destroy(root.gameObject);
            for (int i=0;i<clips.Length;i++) if (clips[i]) Destroy(clips[i]);
        }

        // Bake short mono PCM clips once. No synthesis in Update, no audio-thread
        // callbacks and no audio assets to load. Each cue is a layered transient.
        sealed class Synth
        {
            const int Hz=24000;
            readonly float[] pcm=new float[Hz*2];
            readonly float[] table=new float[4096];
            uint seed=29953;
            int frames;
            public Synth()
            {
                for (int i=0;i<table.Length;i++) table[i]=Mathf.Sin(i*Tau/table.Length);
            }
            float Sin(float phase) => table[((int)(phase*4096))&4095];
            float Noise()
            {
                seed ^= seed<<13; seed ^= seed>>17; seed ^= seed<<5;
                return (seed & 0xffff) * (2f/65536f)-1;
            }
            static AudioClip Make(string name,float[] data,int channels)
            {
                AudioClip clip=AudioClip.Create(name, data.Length/channels,channels,Hz,false);
                if (!clip) return null;
                if (clip.SetData(data,0)) return clip;
                UnityEngine.Object.Destroy(clip);
                return null;
            }

            // Each sweep uses a curved pitch envelope. A two-stage filter brings
            // out the woody attack of an impact and the high air in the spray.
            void Layer(float from,float to,float length,float amplitude,float offset,float attack,bool noisy)
            {
                int n=(int)(Hz*length), at=(int)(Hz*offset);
                frames=Math.Max(frames,at+n);
                float step=from/Hz, change=Mathf.Pow(to/from,1.52f/n);
                float phase=0,low=0,slow=0;
                float inv=1f/n, rise=1f/(Hz*Mathf.Max(.005f,attack));
                for (int i=0;i<n;i++)
                {
                    float t=i*inv;
                    if (t<.66f) step*=change;
                    float pulse;
                    if (noisy)
                    {
                        float k=Mathf.Min(step*5.2f,.91f);
                        low+=k*(Noise()-low);
                        slow+=(k*.36f)*(low-slow);
                        pulse=(low-slow)*2.1f;
                    }
                    else
                    {
                        phase+=step;
                        pulse=Sin(phase)+.14f*Sin(phase*2+.09f);
                    }
                    float envelope=Mathf.Min(1,i*rise)*(1-t)*(1-t);
                    pcm[at+i]+=pulse*envelope*amplitude;
                }
            }
            void Tone(float a,float b,float d,float amp,float delay=0,float attack=.005f)
                => Layer(a,b,d,amp,delay,attack,false);
            void Hiss(float a,float b,float d,float amp,float delay=0,float attack=.005f)
                => Layer(a,b,d,amp,delay,attack,true);
            void Thump(float strength,float delay=0)
                => Tone(194,48,.245f,strength,delay);
            void Glug(int count,float delay,float pitch,float span)
            {
                for (int i=0;i<count;i++)
                {
                    float f=pitch*(1+.39f*Noise());
                    Tone(f,f*1.66f,.107f+Noise()*.032f,.28f+Noise()*.057f,delay+(i+.2f+.19f*Noise())*span/count);
                }
            }
            public AudioClip Cue(string name)
            {
                Array.Clear(pcm,0,pcm.Length); frames=0;
                switch (name)
                {
                    case "click":
                        Tone(625,235,.068f,.67f); Hiss(4200,2150,.042f,.72f); break;
                    case "count":
                        Tone(591,490,.205f,.77f); Hiss(1540,500,.086f,.69f); break;
                    case "go":
                        Tone(254,427,.53f,.86f,0,.023f); Tone(513,860,.42f,.39f,0,.02f);
                        Hiss(575,2700,.45f,.77f,0,.054f); break;
                    case "pie":
                        Tone(535,1370,.158f,.73f); Tone(1850,2130,.18f,.24f,.016f);
                        Hiss(2700,1110,.086f,.58f); break;
                    case "bank":
                        Hiss(1300,240,.195f,1.12f); Tone(325,74,.228f,.89f);
                        Tone(617,1680,.27f,.61f,.096f); Tone(2290,2580,.43f,.19f,.135f);
                        Glug(4,.16f,663,.21f); break;
                    case "hit":
                        Thump(1.23f); Hiss(2940,390,.19f,1.39f); Tone(495,149,.15f,.54f,.012f); break;
                    case "sink":
                        Tone(298,50,.73f,.75f,0,.028f); Hiss(1860,179,.92f,1.24f,.046f,.113f);
                        Glug(8,.12f,345,.56f); break;
                    case "punch":
                        Hiss(760,2430,.119f,1.1f,0,.03f); Thump(.94f,.045f);
                        Tone(360,92,.174f,.65f,.042f); Hiss(3400,790,.117f,1.22f,.04f); break;
                    case "urchin":
                        Hiss(633,4190,.32f,.98f,0,.051f);
                        for (int i=0;i<4;i++) Tone(873+Noise()*260,205,.1f,.42f,i*.037f); break;
                    case "cheese":
                        Tone(546,129,.114f,.76f); Hiss(1340,341,.131f,.89f); break;
                    case "crate":
                        Thump(.82f);
                        for (int i=0;i<4;i++)
                        {
                            float time=i*(.033f+.007f*Noise());
                            Hiss(2740+940*Noise(),475,.132f,.93f,time);
                            Tone(377+143*Noise(),119,.116f,.39f,time);
                        }
                        break;
                    case "boost":
                        Thump(.72f); Hiss(390,2300,.56f,1.39f,0,.087f);
                        Tone(97,280,.41f,.42f,0,.062f); break;
                    case "jump":
                        Tone(183,643,.26f,.48f,0,.01f); Hiss(1970,443,.31f,1.17f,0,.015f); break;
                    case "dodge":
                        Hiss(2570,307,.264f,1.52f,0,.04f); Tone(342,114,.17f,.52f,.04f); break;
                    case "land":
                        Thump(.77f); Hiss(590,2330,.36f,1.6f,0,.018f); Hiss(2820,511,.49f,.76f,.09f,.037f);
                        Glug(3,.066f,414,.147f); break;
                    case "rail":
                        Hiss(880,3680,.43f,.94f,0,.033f); Tone(590,1490,.3f,.23f,0,.028f);
                        for (int i=0;i<4;i++) Hiss(3280,997,.064f,.83f,.063f*i); break;
                    case "slam":
                        Tone(151,43,.48f,1.37f); Hiss(716,140,.52f,1.76f);
                        Hiss(1690,3420,.49f,1.4f,.014f,.069f); Glug(4,.13f,300,.32f); break;
                    case "move":
                        Hiss(559,1740,.61f,1.2f,0,.1f); Tone(270,974,.38f,.58f,.03f,.05f);
                        Glug(4,.2f,565,.245f); break;
                    case "win":
                        Thump(.79f); Hiss(432,2950,1.05f,1.33f,.019f,.11f);
                        Tone(372,1610,.69f,.59f,.052f,.11f); Glug(10,.23f,951,.65f); break;
                    case "lose":
                        Tone(305,80,.8f,.61f,0,.076f); Hiss(1580,197,.86f,1.07f,.029f,.1f);
                        Glug(3,.45f,246,.38f); break;
                    case "hook":
                        Tone(218,1215,.184f,.72f); Hiss(3290,500,.312f,.64f);
                        Tone(570,142,.247f,.48f,.129f); break;
                    case "rotor":
                        for (int i=0;i<7;i++) Hiss(480,1720,.115f,.89f,.08f*i-.004f*i*i,.014f);
                        Tone(118,362,.638f,.36f,0,.087f); break;
                    case "danger":
                        Tone(380,214,.37f,.63f,0,.033f); Hiss(317,1190,.45f,1.02f,0,.067f); break;
                }
                float peak=.62f;
                for (int i=0;i<frames;i++) peak=Mathf.Max(peak,Mathf.Abs(pcm[i]));
                var data=new float[frames];
                for (int i=0;i<frames;i++) data[i]=pcm[i]*(.87f/peak)*Mathf.Min(1,(frames-1-i)/(Hz*.005f));
                return Make(name,data,1);
            }

            public AudioClip Loop(int layer)
            {
                if (layer==1)
                {
                    // Integer cycles over two seconds keep phase continuous.
                    var motor=new float[Hz*2];
                    for (int i=0;i<motor.Length;i++)
                    {
                        float t=i/(float)Hz;
                        float phase=t*84+.073f*Sin(t*5)+.018f*Sin(t*11.5f);
                        float pulse=.84f+.14f*Sin(t*18)+.02f*Sin(t*4.5f);
                        motor[i]=pulse*(.55f*Sin(phase)+.17f*Sin(phase*2.0f+.04f)+
                            .128f*Sin(phase*3f+.1f)+.1f*Sin(phase*.5f));
                    }
                    return Make("Two-stroke",motor,1);
                }
                int channels=layer==0 ? 2:1;
                int length=layer==0?Hz*6:Hz*2, overlap=Hz/10;
                var data=new float[channels*length];
                float filter=layer==0 ? .095f:layer==2 ? .34f:layer==3 ? .61f:.209f;
                for (int ch=0;ch<channels;ch++)
                {
                    float low=0,slow=0;
                    for (int i=0;i<length+overlap;i++)
                    {
                        float t=i/(float)Hz;
                        float swell=.74f+.17f*Sin(t*(ch==0 ? .31f:.49f)+ch*.24f)+.09f*Sin(t*1.91f);
                        low+=filter*(Noise()-low);
                        slow+=filter*(layer==0 ? .12f:.33f)*(low-slow);
                        float signal=Mathf.Clamp((low-slow)*swell*(layer==0?1.47f:1.12f),-.95f,.95f);
                        if (i<length) data[i*channels+ch]=signal;
                        else
                        {
                            int j=(i-length)*channels+ch;
                            data[j]=Mathf.Lerp(signal,data[j],(i-length)/(float)overlap);
                        }
                    }
                }
                string name = layer==0 ? "Lagoon ambience" : layer==2 ? "Bow spray" : layer==3 ? "Skid" : "Jet wash";
                return Make(name,data,channels);
            }
        }
    }
}

