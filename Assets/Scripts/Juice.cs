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
            public Skiff skiff;
            public bool armed, boostQueued;
            public int weapon, currents, lost;
            public float crateUntil;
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
            AttachSound(index,b);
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
            ReadSound(index,b);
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

        // Local cues also drive the score dynamics. Rival
        // sounds are mixed independently and cannot trigger these accents.
        public event Action<string,int,float> LocalCue;
        static readonly string[] Cues = {
            "click","count","go","pie","bank","hit","sink","punch","urchin","cheese","crate",
            "boost","jump","dodge","land","rail","slam","move","win","lose","hook","rotor","danger",
            "swirl","gate","full","charge","slipstream","claws","swap","spill"
        };
        struct Voice
        {
            public AudioSource source;
            public float gain, until;
            public bool ui, world;
        }
        const int VoiceCount=13, LoopCount=7, Harbor=LoopCount*2;
        static readonly float[] PiePitch={1f,1f,1.122462f,1.259921f,1.498307f,1.681793f};
        readonly Voice[] voices = new Voice[VoiceCount];
        readonly AudioClip[] clips = new AudioClip[Cues.Length+LoopCount+1];
        readonly AudioSource[] loops = new AudioSource[Harbor+1];
        readonly float[] repeat = new float[Cues.Length*(Boats+1)];
        int pilots;
        bool audioReady;
        float mixLevel, duck, headroom=1;
        uint soundSeed=755223;
        float ScatterPitch()
        {
            // Muting sound must not affect the random choices used by the spray.
            soundSeed=unchecked(soundSeed*1664525u+1013904223u);
            return ((soundSeed>>16)/32768f-1);
        }
        AudioSource Source(string title)
        {
            GameObject g=new GameObject(title);
            g.transform.SetParent(root,false);
            AudioSource s=g.AddComponent<AudioSource>();
            s.playOnAwake=false;
            s.volume=0;
            s.dopplerLevel=0;
            s.rolloffMode=AudioRolloffMode.Linear;
            s.minDistance=18;
            s.maxDistance=62;
            s.spread=20;
            return s;
        }

        void PrepareAudio()
        {
            if (Application.isBatchMode) return;
            try
            {
#if !UNITY_WEBGL || UNITY_EDITOR
                if (AudioSettings.outputSampleRate <= 0 || AudioSettings.GetConfiguration().numRealVoices <= 0) return;
#endif
                var synth=new Synth();
                for (int i=0;i<Cues.Length;i++) clips[i]=synth.Cue(Cues[i]);
                for (int i=0;i<=LoopCount;i++) clips[Cues.Length+i]=synth.Loop(i);
                for (int i=0;i<clips.Length;i++) if (!clips[i]) return;
                for (int i=0;i<VoiceCount;i++) voices[i].source = Source("Transient " + i);
                var surf=loops[Harbor]=Source("Harbor");
                surf.clip=clips[Cues.Length+LoopCount];surf.loop=true;surf.priority=140;
                if (surf.isActiveAndEnabled) surf.Play();
                audioReady=true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Could not initialize skiff sounds. "+error.Message);
                audioReady=false;
            }
        }

        void AttachSound(int id, Hull b)
        {
            b.skiff=b.model.GetComponent<Skiff>();
            if (!audioReady || !b.skiff || b.skiff.bot!=null || id>1) return;
            pilots=Mathf.Max(pilots,id+1);
            for (int i=0;i<LoopCount;i++)
            {
                int slot=id*LoopCount+i;
                if (loops[slot]) continue;
                AudioClip c=clips[Cues.Length+i];
                AudioSource s=loops[slot]=Source(c.name+" P"+(id+1));
                s.clip=c; s.loop=true; s.priority=90+i;
                // Avoid phase reinforcement from two identical idle motors.
                s.pitch=id==0?1:1.038f;
                if (s.isActiveAndEnabled) s.Play();
            }
        }

        void ReadSound(int id,Hull b)
        {
            Skiff k=b.skiff;
            if (!audioReady || !k) return;
            // Surf can trigger its burst mid-boost, just before the physics
            // step increments the counter. Resolve it at the end of the step.
            if (k.currents>b.currents) Play("swirl",k.p,id);
            else if (b.boostQueued) Play("boost",k.p,id,true);
            b.boostQueued=false;
            b.currents=k.currents;
            if (id>=pilots) return;
            bool armed=b.drift && k.charge>.42f;
            if (armed && !b.armed) Play("charge",k.p,id);
            b.armed=armed;
            if (k.lost>b.lost && b.alive) Play("spill",k.p,id);
            b.lost=k.lost;
            if (k.weapon!=b.weapon && b.alive && Time.unscaledTime>b.crateUntil)
                Play("swap",k.p,id);
            b.weapon=k.weapon;
        }

        void Play(string cue, Vector3 where, int owner,bool resolved=false)
        {
            if (!audioReady || muted) return;
            bool ui=cue=="click" || cue=="count" || cue=="go" || cue=="win" || cue=="lose";
            if (paused && !ui) return;
            Hull hull=(uint)owner<Boats ? hulls[owner] : null;
            Skiff boat=hull?.skiff;
            float strength=1;
            if (boat)
            {
                if (cue=="boost" && !resolved)
                {
                    if (boat.slide && boat.charge>.42f && !boat.cmd.slide) cue="slipstream";
                    else {hull.boostQueued=true;return;}
                }
                if (cue=="punch" && boat.weapon==3) cue="claws";
                if (cue=="bank" && boat.passed>0) cue="gate";
                if (cue=="crate") hull.crateUntil=Time.unscaledTime+.12f;
                if (cue=="pie" && boat.cargo==6) cue="full";
                if (cue=="land"||cue=="hit")
                    strength=.35f+.65f*Mathf.Clamp01(Mathf.Max(boat.impact,boat.jolt));
            }
            int id=Array.IndexOf(Cues,cue);
            if (id<0) return;
            bool world=!ui && cue!="move" && (owner<0 || owner>=pilots);
            float distance=0;
            if (world)
            {
                distance=48;
                for(int i=0;i<pilots;i++)
                    if(hulls[i].model) distance=Mathf.Min(distance,Vector3.Distance(where,hulls[i].model.position));
                if (distance>=48) return;
            }
            float now=Time.unscaledTime;
            int ri=id*(Boats+1)+Mathf.Clamp(owner+1,0,Boats);
            if (repeat[ri]>now) return;
            repeat[ri]=now+(cue=="pie" ? .035f : cue=="slam"||cue=="boost"||cue=="swirl" ? .18f : .077f);
            float pitch=ui ? 1f : 1+.035f*ScatterPitch();
            float gain=.31f;
            switch(cue)
            {
                case "pie":
                    // A brighter, tighter pop as the stack fills.
                    pitch=PiePitch[boat?Mathf.Clamp(boat.cargo,1,5):1];gain=.245f;break;
                case "bank": case "gate": pitch=1; gain=.40f; break;
                case "full": pitch=1; gain=.30f; break;
                case "click": case "swap": gain=.17f; break;
                case "charge": case "spill": gain=.21f; break;
                case "cheese": gain=.215f; pitch+=.067f*ScatterPitch(); break;
                case "win": case "go": gain=.42f; break;
                case "count": case "rail": case "jump": gain=.26f; break;
                case "swirl": case "sink": case "boost": gain=.36f; break;
                case "land": case "hit":
                    gain=.39f*strength;
                    pitch+=.28f*(.66f-strength)+.045f*ScatterPitch(); break;
            }
            if (world)
            {
                gain*=Mathf.Lerp(.53f,.055f,distance/48);
                // Keep other players' pickup sounds out of the pilot's feedback.
                if (cue=="pie"||cue=="full"||cue=="bank"||cue=="gate"||cue=="crate") gain*=.33f;
            }
            else if (!ui && pilots>1) gain*=.84f;

            // Keep four sources for local actions. A small projected peak
            // budget protects the mix during eight-way collisions.
            int voice=-1;
            float lowest=float.MaxValue;
            float energy=0;
            for (int i=0;i<VoiceCount;i++)
            {
                ref Voice v=ref voices[i];
                bool busy=v.until>now;
                if (busy) energy+=v.gain*v.gain;
                if (world && i<4) continue;
                if (!busy) { if (lowest>0){voice=i;lowest=0;} continue; }
                float rank=v.gain+(v.ui?1:v.world?0:.32f);
                if (rank<lowest) { lowest=rank; voice=i; }
            }
            if (voice<0 || (world && (lowest>=gain || energy>.39f))) return;
            var source=voices[voice].source;
            if (!source.isActiveAndEnabled) return;
            source.Stop();
            source.transform.position=where;
            // Split screen has only one physical listener. Mix by distance to
            // the nearer pilot instead of losing sounds near the other skiff.
            source.spatialBlend=world && pilots==1 ? .7f:0;
            source.priority=world?145:ui?32:58;
            if (!world && !ui && pilots>1 && cue!="pie" && cue!="full" && cue!="bank" && cue!="gate") pitch*=owner==1?.952f:1.026f;
            source.pitch=pitch;
            source.clip=clips[id];
            voices[voice].ui=ui;
            voices[voice].world=world;
            voices[voice].gain=gain;
            voices[voice].until=now+clips[id].length/pitch;
            if (!world && (cue=="hit"||cue=="bank"||cue=="win"||cue=="sink"||cue=="swirl"))
                duck=Mathf.Max(duck,.38f*strength);
            headroom=Mathf.Min(headroom,.57f/Mathf.Sqrt(energy+gain*gain));
            source.volume=sfx*gain*headroom*Soundtrack.EffectsGain;
            source.Play();
            if (!world) LocalCue?.Invoke(cue,Mathf.Max(0,owner),strength);
        }

        void UpdateAudio(float dt)
        {
            float master=muted?0:Soundtrack.EffectsGain;
            mixLevel=Mathf.Lerp(mixLevel,paused||muted?0f:1f,1-Mathf.Exp(-dt*23));
            headroom=Mathf.Lerp(headroom,1,1-Mathf.Exp(-dt*3.8f));
            duck=Mathf.Max(0,duck-dt);
            float live=mixLevel*(1-.43f*Mathf.Clamp01(duck*4));
            float now=Time.unscaledTime;
            for(int i=0;i<VoiceCount;i++)
            {
                ref Voice v=ref voices[i];
                if(v.until<=now) continue;
                v.source.volume=master*sfx*headroom*v.gain*(v.ui?1:mixLevel)*(v.world?1-duck:1);
            }
            SetLoop(Harbor,.107f*ambience*live,1,dt);
            for(int i=0;i<pilots;i++) Motion(i,live,dt);
        }

        void Motion(int id,float live,float dt)
        {
            Hull b=hulls[id];
            Skiff k=b.skiff;
            if (!k) return;
            int first=id*LoopCount;
            float speed=Mathf.Clamp01(b.speed/42f);
            float plane=Mathf.Sqrt(speed);
            float throttle=Mathf.Abs(k.cmd.gas);
            float pressure=b.boost ? 1 : throttle;
            float slip=Mathf.Clamp01(Mathf.Abs(Vector3.Dot(k.incoming,Vector3.Cross(Vector3.up,k.f)))/17f);
            float wet=b.air||b.grinding?0:1;
            float volume=(b.alive?engine*live:0)*(pilots==2?.68f:1);
            // The prop free-revs clear of the water. The heavier exhaust
            // responds to throttle first, then speed, and falls away on lift.
            float rpm=.68f+.64f*plane+.21f*pressure+(b.air?.19f:0)+(b.boost?.12f:0);
            rpm*=id==1?1.038f:1;
            if (b.grinding) rpm=.87f+.17f*speed;
            float growl=.064f+.035f*plane+.082f*pressure;
            SetLoop(first,volume*growl*(b.grinding?.23f:b.air?.66f:1),rpm,dt);
            SetLoop(first+1,volume*wet*(.04f+.124f*pressure)*plane,rpm*1.02f,dt);
            SetLoop(first+2,ambience*volume*wet*speed*(.23f+.135f*slip),.79f+.45f*speed,dt);
            SetLoop(first+3,volume*wet*plane*(b.drift?.153f:.042f)*(.34f+slip),.82f+.42f*slip+.27f*k.charge,dt);
            SetLoop(first+4,volume*(b.boost?.215f:0),.7f+.56f*speed+(k.currentTime>0?.12f:0),dt);
            SetLoop(first+5,volume*(b.grinding?.24f:0),.52f+.64f*speed,dt);
            SetLoop(first+6,ambience*volume*speed*speed*(b.air?.245f:.088f),.76f+.39f*speed,dt);
        }

        void SetLoop(int n,float volume,float pitch,float dt)
        {
            AudioSource s=loops[n];
            float smooth=1-Mathf.Exp(-dt*(n%LoopCount==0?11:19));
            s.volume=muted?0:Mathf.Lerp(s.volume,volume*Soundtrack.EffectsGain,smooth);
            if (Mathf.Abs(s.pitch-pitch)>.001f) s.pitch=Mathf.Lerp(s.pitch,pitch,smooth);
        }

        void OnEnable()
        {
            if (audioReady)
                for (int i=0;i<loops.Length;i++)
                    if (loops[i] && !loops[i].isPlaying && loops[i].isActiveAndEnabled) loops[i].Play();
        }
        void OnDisable()
        {
            if (!audioReady) return;
            for (int i=0;i<loops.Length;i++) if (loops[i]) loops[i].Stop();
            for (int i=0;i<voices.Length;i++) if (voices[i].source) voices[i].source.Stop();
        }
        void OnDestroy()
        {
            if (lit!=null && lit.mesh) Destroy(lit.mesh);
            if (wash!=null && wash.mesh) Destroy(wash.mesh);
            if (root) Destroy(root.gameObject);
            for (int i=0;i<clips.Length;i++) if (clips[i]) Destroy(clips[i]);
            LocalCue=null;
        }

        // Bake PCM clips once per round. No synthesis in Update or audio thread
        // callbacks. Each cue is a layered transient.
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
                float inv=1f/n, rise=1f/(Hz*Mathf.Max(.0008f,attack));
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
            // Stiff resonances and the softer decaying body have different
            // envelopes. Tiny offsets keep the crack in front of the bass.
            void Knock(float hz,float level,float at=0)
            {
                Hiss(4390,710,.045f,.69f*level,at,.0012f);
                Tone(hz*1.14f,hz,.069f,.79f*level,at+.001f,.0018f);
                Tone(hz*2.68f,hz*2.39f,.042f,.34f*level,at+.003f,.001f);
            }
            void Chime(float hz,float level,float at=0,float length=.3f)
            {
                Tone(hz,hz*.999f,length,level,at,.0025f);
                Tone(hz*2.021f,hz*2.002f,length*.42f,.21f*level,at,.0017f);
                Tone(hz*2.84f,hz*2.79f,length*.22f,.11f*level,at,.0012f);
            }
            void Clack(float at,float level)
            {
                Knock(325,level,at);
                Hiss(4400,1360,.095f,.92f*level,at+.006f,.002f);
                Tone(1830,1430,.124f,.17f*level,at+.009f,.001f);
                Tone(2540,2170,.059f,.11f*level,at+.01f,.0012f);
            }
            public AudioClip Cue(string name)
            {
                Array.Clear(pcm,0,pcm.Length); frames=0;
                switch (name)
                {
                    case "click":
                        Knock(510,.8f); break;
                    case "count":
                        Knock(280,.61f); Chime(392,.83f,.005f,.156f);
                        Hiss(3100,1340,.073f,.47f); break;
                    case "go":
                        // A short two-reed harbor horn with a breathy attack.
                        Tone(178,196,.58f,.87f,0,.024f);
                        Tone(283,294,.5f,.53f,.006f,.019f);
                        Tone(370,392,.45f,.39f,0,.02f);
                        Hiss(870,2760,.31f,.71f,0,.061f); Thump(.46f); break;
                    case "pie":
                        Tone(306,618,.071f,.46f,0,.0022f);
                        Chime(784,.70f,.013f,.198f);
                        Hiss(2690,910,.066f,.49f); break;
                    case "full":
                        Knock(379,.65f);
                        Chime(1568,.57f,.008f,.39f);
                        Chime(784,.36f,.013f,.3f);
                        Hiss(3850,1290,.285f,.49f,.017f,.028f);
                        Glug(2,.054f,530,.094f); break;
                    case "bank":
                        // Fish swallowing the cargo, followed by the bell.
                        Tone(386,88,.146f,.7f,0,.002f);
                        Hiss(1420,210,.169f,1.14f); Thump(.69f,.018f);
                        Glug(4,.048f,358,.164f);
                        Chime(587.33f,.52f,.103f,.42f); Chime(1174.66f,.2f,.118f,.56f);
                        Hiss(3910,1240,.61f,.46f,.097f,.042f); break;
                    case "gate":
                        Hiss(680,3420,.26f,.81f,0,.025f);
                        Knock(360,.45f); Chime(987.77f,.59f,.022f,.29f);
                        Chime(493.88f,.32f,.022f,.43f); break;
                    case "hit":
                        // Rail of a hollow hull snapping against another.
                        Knock(223,1.11f); Thump(.91f,.007f);
                        Hiss(3240,370,.172f,1.13f,0,.0012f);
                        Hiss(475,212,.28f,1.33f,.014f);
                        Knock(361,.55f,.028f); Knock(523,.28f,.079f);
                        Tone(151,93,.23f,.48f,.036f); break;
                    case "spill":
                        for (int i=0;i<4;i++) Knock(625-i*108,.8f-.11f*i,i*.042f);
                        Hiss(4140,750,.22f,.44f,.049f); Glug(3,.12f,453,.24f); break;
                    case "sink":
                        Thump(.87f); Clack(.018f,.55f);
                        Tone(258,52,.7f,.54f,.067f,.036f);
                        Hiss(2380,218,.85f,1.24f,.044f,.061f);
                        Hiss(610,109,1.06f,1.8f,.07f,.14f);
                        Glug(13,.11f,274,.73f); break;
                    case "punch":
                        Knock(272,.52f); Hiss(760,2960,.124f,1.11f,0,.041f);
                        Thump(.88f,.054f); Tone(413,92,.148f,.66f,.043f);
                        Hiss(3460,790,.116f,1.26f,.053f,.002f); break;
                    case "claws":
                        Hiss(1640,3120,.164f,.84f,0,.041f);
                        Clack(.028f,.76f); Clack(.133f,.97f);
                        Tone(713,341,.136f,.29f,.133f,.002f);
                        Thump(.61f,.144f); break;
                    case "urchin":
                        Hiss(680,4130,.33f,.91f,0,.046f);
                        for (int i=0;i<6;i++)
                        {
                            float at=i*.033f;
                            Tone(890+Noise()*264,213,.092f,.43f,at,.002f);
                            Hiss(3810,2540,.053f,.59f,at+.008f,.0018f);
                        }
                        Glug(4,.158f,270,.27f); break;
                    case "cheese":
                        // Short pneumatic splat with a mechanical return.
                        Tone(600,116,.099f,.82f,0,.002f);
                        Hiss(3280,670,.089f,.93f,0,.001f);
                        Tone(147,67,.119f,.59f,.005f);
                        Knock(370,.32f,.081f); break;
                    case "crate":
                        Thump(.69f); Clack(.007f,.88f);
                        Knock(416,.85f,.052f); Knock(237,.65f,.09f);
                        Hiss(2720,487,.218f,.78f,.06f);
                        Tone(402,714,.151f,.31f,.085f); break;
                    case "swap":
                        Clack(0,.59f); Knock(498,.83f,.047f); break;
                    case "boost":
                        Thump(.74f); Hiss(544,2980,.49f,1.19f,0,.043f);
                        Hiss(374,121,.31f,1.37f,0,.012f);
                        Tone(112,274,.326f,.29f,0,.037f); break;
                    case "swirl":
                        // Water cavitation before the second, wider jet bloom.
                        Tone(271,73,.17f,.65f,0,.002f);
                        Glug(7,.004f,324,.147f);
                        Hiss(542,3730,.46f,1.04f,0,.077f);
                        Thump(.9f,.054f); Hiss(431,240,.63f,1.56f,.071f,.06f);
                        Tone(158,496,.53f,.25f,.042f,.076f);
                        Hiss(3110,539,.612f,.77f,.124f,.073f); break;
                    case "charge":
                        Hiss(1420,3800,.159f,.58f,0,.041f); Chime(880,.39f,.013f,.205f); break;
                    case "slipstream":
                        Hiss(2940,518,.279f,1.14f,0,.034f);
                        Hiss(605,2080,.25f,.77f,.033f,.026f);
                        Tone(87,236,.244f,.42f,.011f,.025f); Thump(.7f,.031f); break;
                    case "jump":
                        Hiss(2030,443,.294f,1.11f,0,.008f);
                        Tone(182,618,.22f,.32f,0,.009f);
                        Glug(3,.023f,364,.106f); Thump(.76f); break;
                    case "dodge":
                        Hiss(2440,297,.262f,1.36f,0,.036f);
                        Hiss(377,2890,.176f,.81f,.091f,.052f);
                        Tone(358,92,.182f,.54f,.032f); break;
                    case "land":
                        Thump(.85f); Hiss(580,2570,.34f,1.27f,0,.013f);
                        Hiss(2820,535,.53f,.72f,.07f,.032f);
                        Glug(5,.063f,389,.162f); break;
                    case "rail":
                        Clack(0,.74f); Thump(.51f,.009f);
                        Hiss(890,3630,.38f,.98f,0,.028f);
                        Tone(611,874,.30f,.23f,.016f,.003f);
                        Tone(1675,1544,.204f,.12f,.014f,.002f); break;
                    case "slam":
                        Tone(151,43,.48f,1.33f); Hiss(716,140,.54f,1.76f);
                        Hiss(1690,3420,.49f,1.34f,.014f,.053f); Glug(7,.13f,300,.41f); break;
                    case "move":
                        Hiss(559,1740,.61f,1.17f,0,.1f); Tone(270,974,.37f,.53f,.03f,.05f);
                        Glug(5,.20f,565,.27f); break;
                    case "win":
                        Thump(.82f); Hiss(446,3460,.88f,1.28f,.015f,.107f);
                        Chime(784,.45f,.055f,.65f); Glug(10,.213f,762,.61f); break;
                    case "lose":
                        Tone(275,82,.72f,.52f,0,.068f); Hiss(1820,202,.83f,1.08f,.029f,.1f);
                        Glug(4,.36f,246,.39f); break;
                    case "hook":
                        Tone(207,1270,.151f,.62f); Hiss(3290,500,.268f,.76f);
                        Tone(564,132,.182f,.46f,.141f);
                        for(int i=0;i<6;i++) Knock(462-i*43,.33f,.097f+i*.032f);
                        break;
                    case "rotor":
                        for (int i=0;i<11;i++) Hiss(480,2120,.125f,.84f,.088f*i-.003f*i*i,.014f);
                        Tone(118,354,.69f,.32f,0,.091f); break;
                    case "danger":
                        Tone(386,196,.37f,.6f,0,.027f); Hiss(317,1230,.45f,1.04f,0,.064f); break;
                }
                float peak=.62f;
                for (int i=0;i<frames;i++) peak=Mathf.Max(peak,Mathf.Abs(pcm[i]));
                var data=new float[frames];
                for (int i=0;i<frames;i++)
                    data[i]=pcm[i]*(.84f/peak)*Mathf.Min(1,(frames-1-i)/(Hz*.005f));
                return Make(name,data,1);
            }

            static readonly string[] Names={
                "Exhaust","Prop cavitation","Bow wake","Carve","Turbine","Grinding","Air","Harbor"
            };
            // Asymmetric valve pulses and amplitude modulation introduce a
            // little DC. Remove the mean without changing the wrap point.
            static AudioClip MotorLoop(string name,float[] samples)
            {
                double total=0;
                for(int i=0;i<samples.Length;i++) total+=samples[i];
                float offset=(float)(total/samples.Length);
                for(int i=0;i<samples.Length;i++) samples[i]=(samples[i]-offset)*.97f;
                return Make(name,samples,1);
            }
            public AudioClip Loop(int layer)
            {
                // Two pressure pulses per crank turn. The asymmetric second
                // pulse leaves some low-end torque audible on small speakers.
                if (layer==0)
                {
                    var data=new float[Hz*2];
                    float air=0;
                    for (int i=0;i<data.Length;i++)
                    {
                        float t=i/(float)Hz;
                        float crank=t*48+.048f*Sin(t*4)+.023f*Sin(t*11.5f);
                        float ignition=crank*2+.038f*Sin(crank);
                        float gate=.81f+.13f*Sin(crank+.025f)+.06f*Sin(t*6.5f);
                        float body=.41f*Sin(ignition)+.20f*Sin(ignition*2+.09f)
                            +.14f*Sin(ignition*3+.13f)+.11f*Sin(crank);
                        air+=.25f*(Noise()-air);
                        float rasp=(.13f*Sin(ignition*5)+.06f*Sin(ignition*7)+air*.54f)
                            *(.5f+.5f*Sin(ignition+.049f));
                        data[i]=Mathf.Clamp(gate*(body+rasp),-.86f,.86f);
                    }
                    return MotorLoop(Names[layer],data);
                }
                int channels=layer==7||layer==2||layer==6 ? 2:1;
                int length=layer==7 ? Hz*6:Hz*2, overlap=Hz/8;
                var samples=new float[channels*length];
                for (int ch=0;ch<channels;ch++)
                {
                    float low=0,slow=0,deep=0,swell=0;
                    for (int i=0;i<length+overlap;i++)
                    {
                        float t=i/(float)Hz;
                        float n=Noise();
                        low+=.49f*(n-low);
                        slow+=.149f*(low-slow);
                        deep+=.061f*(slow-deep);
                        swell+=.014f*(deep-swell);
                        float breeze=.71f+.18f*Sin(t*(ch==0?.646f:.47f)+ch*.24f)+.11f*Sin(t*1.57f);
                        float bass=deep-swell, mid=slow-deep, top=low-slow;
                        float signal;
                        switch(layer)
                        {
                            case 1:
                                float blade=t*143+.069f*Sin(t*13);
                                float chop=.53f+.33f*Sin(blade)+.14f*Sin(blade*2);
                                signal=(1.39f*mid+.43f*top+.22f*Sin(blade*2+.039f*Sin(t*17)))*chop;
                                break;
                            case 2:
                                float foam=.74f+.19f*Sin(t*10.44f+ch*.37f)+.07f*Sin(t*18.8f);
                                signal=(bass*1.43f+mid*1.24f+top*.37f)*foam*breeze;
                                break;
                            case 3:
                                signal=(.86f*top+.72f*mid+.46f*bass)*(.78f+.22f*Sin(t*21+.16f*Sin(t*4)));
                                break;
                            case 4:
                                float spool=t*268+.23f*Sin(t*5.4f);
                                signal=(1.68f*bass+1.13f*mid+.26f*top)*(.86f+.14f*Sin(t*47))
                                    +.10f*Sin(spool)+.055f*Sin(spool*2.017f);
                                break;
                            case 5:
                                // Wheel buzz, metallic squeal, then a soft
                                // clunk at every rail joint, all speed-linked.
                                float train=t*12;
                                float joint=Mathf.Max(0,1-(train-(int)train)*7);
                                float rattle=.65f+.19f*Sin(t*96)+.16f*Sin(t*23);
                                signal=(.52f*top+.77f*mid+.14f*Sin(t*392+.044f*Sin(t*37))
                                    +.067f*Sin(t*1016+.1f*Sin(t*8)))*rattle
                                    +joint*joint*(.43f*Sin(t*180)+.70f*top);
                                break;
                            case 6: signal=(2.14f*bass+.43f*mid+.104f*top)*breeze; break;
                            default:
                                float surf=Mathf.Max(0,Sin(t*.31f+ch*.093f));
                                signal=(1.74f*bass+(.47f+.52f*surf)*mid+.16f*surf*top)*breeze;
                                break;
                        }
                        signal=Mathf.Clamp(signal,-.84f,.84f);
                        if (i<length) samples[i*channels+ch]=signal;
                        else
                        {
                            int j=(i-length)*channels+ch;
                            samples[j]=Mathf.Lerp(signal,samples[j],(i-length)/(float)overlap);
                        }
                    }
                }
                return channels==1 ? MotorLoop(Names[layer],samples) : Make(Names[layer],samples,channels);
            }
        }
    }
}
