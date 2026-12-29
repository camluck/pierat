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
        internal System.Collections.Generic.List<RaceDirector.Shot> tracers;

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
            if(tracers!=null)foreach(var shot in tracers){
                var tip=shot.rb.position;
                var tail=tip-shot.rb.linearVelocity*.085f;
                var side=Vector3.Cross(Vector3.up,shot.rb.linearVelocity).normalized;
                wash.Ribbon(tip,tail,side*.33f,side*.04f,Butter,Fade(Mango,0));
                wash.Ribbon(tip,tail,Vector3.up*.24f,Vector3.up*.035f,Butter,Fade(Mango,0));
            }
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
            int side=b.skiff.rail;
            if(side==0)return;
            float u=Mathf.Clamp01(RailLines.Parameter(p,side));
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
            relay?.Invoke(cue,where,owner);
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
                case "cheese": if(tracers!=null)Burst(where,6,Kind.Flare,.65f); break;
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
        internal int viewer;
        internal Action<string,Vector3,int> relay;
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
        static readonly float[] PiePitch={1f,.94f,1.012f,1.103f,1.191f,1.294f};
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
            id-=viewer;
            if (!audioReady || !b.skiff || b.skiff.bot!=null || id<0 || id>1 || id>=b.skiff.LocalSeats) return;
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
            if (id<viewer||id>=viewer+pilots) return;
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
            bool world=!ui && cue!="move" && (owner<viewer || owner>=viewer+pilots);
            float distance=0;
            if (world)
            {
                distance=48;
                for(int i=0;i<pilots;i++)
                    if(hulls[i+viewer].model) distance=Mathf.Min(distance,Vector3.Distance(where,hulls[i+viewer].model.position));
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
            headroom=Mathf.Min(headroom,.54f/Mathf.Sqrt(energy+gain*gain));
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
            Hull b=hulls[id+viewer];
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
            SetLoop(first+2,ambience*volume*wet*speed*(.29f+.154f*slip),.79f+.45f*speed,dt);
            SetLoop(first+3,volume*wet*plane*(b.drift?.153f:.042f)*(.34f+slip),.82f+.42f*slip+.27f*k.charge,dt);
            SetLoop(first+4,volume*(b.boost?.24f:0),.7f+.56f*speed+(k.currentTime>0?.12f:0),dt);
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
            // Excite a resonator with turbulent air. The body of a sound can
            // follow the jet or hull without pinning the mix to a musical key.
            void Rush(float from,float to,float seconds,float amount,float at,float rise,float damping=.38f)
            {
                int n=(int)(Hz*seconds), start=(int)(at*Hz);
                frames=Math.Max(frames,start+n);
                float key=Tau*from/Hz, delta=Tau*(to-from)/(n*Hz);
                float band=0, low=0, inverse=1f/n, attack=1/(Hz*rise);
                // k stays below one for all chosen frequencies at 24 kHz.
                for(int i=0;i<n;i++,key+=delta)
                {
                    float u=1-i*inverse;
                    low+=key*band;
                    band+=key*(Noise()-low-damping*band);
                    pcm[start+i]+=band*(u*(2-u))*Mathf.Min(1,i*attack)*amount;
                }
            }

            // Numerous independent, very short pressure releases. Large
            // pockets collapse first, leaving finer, higher splashes behind.
            void Foam(float at,float span,int count,float level)
            {
                for(int j=0;j<count;j++)
                {
                    float u=(.5f+.5f*Noise());
                    float scatter=.5f+.5f*Noise();
                    float size=.13f+scatter*scatter*(.45f+.42f*u);
                    float hz=280+size*2910;
                    float time=at+span*u*u;
                    float amp=(1.15f-.58f*u)*level;
                    float d=.009f+.041f*(1-size);
                    Tone(hz,hz*(1.09f+.25f*size),d,.106f*amp,time,.00085f);
                    Hiss(890+hz,370+hz*.6f,d*.83f,.163f*amp,time,.001f);
                }
            }
            // Soft transom rumble behind a very short resonant front.
            void Thump(float strength,float delay=0)
            {
                Tone(167,58,.086f,.87f*strength,delay,.0014f);
                Tone(84,49,.241f,.62f*strength,delay+.008f,.011f);
                Rush(228,86,.229f,1.56f*strength,delay,.003f,.48f);
            }
            // A distant stand of shouts blended into the splash. Three
            // independent formant bands and scattered handclaps, no speech.
            void Roar(float at,float amount)
            {
                Rush(367,691,.86f,.79f*amount,at,.112f,.16f);
                Rush(762,1135,.79f,.62f*amount,at+.023f,.16f,.23f);
                Rush(1612,1457,.73f,.29f*amount,at+.041f,.154f,.32f);
                Hiss(2300,741,.97f,.55f*amount,at+.05f,.13f);
                for(int j=0;j<36;j++)
                {
                    float d=.5f+.5f*Noise();
                    Hiss(3610,1380,.043f,.158f*(1.3f-d)*amount,at+.15f+d*.77f,.0012f);
                }
            }
            void Crack(float at,float level)
            {
                Rush(640,470,.083f,level,at,.001f,.29f);
                Rush(1460,370,.129f,.51f*level,at+.004f,.0014f,.22f);
                for (int i=0;i<10;i++)
                {
                    float d=(i+.48f*Noise()+.51f)*.0082f;
                    Hiss(4200,740,.026f,.49f*level*(1-d*9),at+d,.0009f);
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
                        Knock(510,.8f);
                        break;
                    case "count":
                        Knock(288,.94f); Chime(423,.58f,.004f,.112f);
                        Hiss(3100,1340,.056f,.41f);
                        break;
                    case "go":
                        // The starting horn breaks up as its air pressure falls.
                        Thump(.59f); Rush(656,418,.47f,.61f,0,.039f);
                        Tone(180,205,.432f,.51f,0,.018f);
                        Tone(287,309,.349f,.29f,.009f,.023f);
                        Rush(1220,619,.37f,.42f,.017f,.024f,.14f);
                        Hiss(2800,1300,.24f,.46f,.008f,.036f);
                        break;
                    case "pie":
                        // A short shell pop gets progressively smaller as the tray fills.
                        Knock(478,.73f); Chime(939,.44f,.006f,.096f);
                        Tone(588,1376,.047f,.34f,.002f,.001f);
                        Foam(.008f,.073f,11,.77f);
                        break;
                    case "full":
                        Knock(452,.82f); Clack(.054f,.49f);
                        Chime(1459,.39f,.006f,.19f);
                        Chime(2117,.23f,.059f,.134f);
                        Rush(1490,3000,.179f,.29f,.024f,.04f);
                        Foam(.018f,.14f,24,.67f);
                        break;
                    case "bank":
                        // The deep gulp and crowd bloom leave room for the score cue.
                        Tone(341,97,.095f,.46f,0,.0018f);
                        Thump(.88f,.008f); Rush(284,433,.185f,1.53f,.006f,.012f);
                        Foam(.02f,.272f,95,1.06f); Knock(422,.49f,.071f);
                        Chime(1322,.32f,.099f,.25f);
                        Roar(.067f,.93f);
                        break;
                    case "gate":
                        Rush(421,2256,.233f,.67f,0,.058f);
                        Knock(317,.55f); Chime(1167,.39f,.014f,.155f);
                        Clack(.082f,.39f);
                        break;
                    case "hit":
                        // One hard contact, two hulls flexing, then debris in the wake.
                        Crack(0,.76f); Thump(1.39f,.002f);
                        Knock(215,.66f,.005f); Clack(.021f,.43f);
                        Rush(180,87,.305f,1.74f,.016f,.011f);
                        Rush(802,329,.17f,.65f,.021f,.003f,.17f);
                        Knock(329,.35f,.072f); Knock(473,.16f,.125f);
                        Foam(.047f,.27f,36,.73f);
                        break;
                    case "spill":
                        for (int i=0;i<4;i++) Knock(541-i*104,.8f-.09f*i,i*.048f);
                        Hiss(3990,750,.185f,.33f,.049f); Foam(.074f,.366f,56,.98f);
                        break;
                    case "sink":
                        Thump(1.2f); Crack(.011f,.83f);
                        Rush(490,138,.74f,1.76f,.057f,.061f);
                        Rush(1420,275,.84f,.94f,.074f,.062f);
                        Hiss(3200,220,.81f,.77f,.05f,.034f);
                        Foam(.047f,.564f,138,1.17f);
                        for (int i=0;i<9;i++)
                        {
                            float f=143+86*(1+Noise());
                            Tone(f,f*1.52f,.115f,.28f,.313f+i*.078f+Noise()*.031f);
                        }
                        break;
                    case "punch":
                        // A spring-loaded glove with a leather snap.
                        Knock(272,.68f); Rush(437,2298,.093f,.76f,0,.029f);
                        Thump(1.18f,.049f); Crack(.048f,.79f);
                        Rush(312,174,.17f,1.22f,.059f,.002f);
                        Clack(.146f,.21f);
                        break;
                    case "claws":
                        Hiss(1640,3120,.132f,.46f,0,.026f);
                        Clack(.018f,.91f); Clack(.135f,1.12f);
                        Rush(2060,1820,.174f,.39f,.024f,.002f,.12f);
                        Rush(1360,1210,.247f,.43f,.143f,.002f,.092f);
                        Thump(.86f,.145f); Knock(320,.39f,.19f);
                        break;
                    case "urchin":
                        Rush(560,2140,.47f,.64f,0,.043f);
                        Thump(.63f,.027f);
                        for (int i=0;i<8;i++)
                        {
                            float a=i*.029f+((i&1)==0?.003f:-.006f);
                            Rush(1190+Noise()*525,601,.118f,.33f,a,.0016f,.11f);
                            Hiss(3970,1490,.049f,.62f,a+.008f,.0013f);
                        }
                        Foam(.148f,.278f,42,.91f);
                        break;
                    case "cheese":
                        // Pressure valve, wet shot, mechanical return.
                        Hiss(4130,704,.065f,.88f,0,.00085f);
                        Tone(311,142,.066f,.57f,.002f,.0015f);
                        Thump(.68f,.002f); Rush(898,321,.118f,.84f,.004f,.003f);
                        Foam(.008f,.067f,26,.96f); Knock(369,.43f,.091f);
                        break;
                    case "crate":
                        Thump(.63f); Crack(.001f,.71f); Clack(.021f,.72f);
                        Knock(416,.63f,.062f); Knock(237,.54f,.099f);
                        Hiss(2720,487,.218f,.74f,.06f);
                        Chime(1243,.18f,.111f,.155f);
                        break;
                    case "swap":
                        Clack(0,.57f); Knock(498,.83f,.047f);
                        Rush(1314,611,.129f,.44f,.022f,.015f);
                        break;
                    case "boost":
                        // Pneumatic valve followed by the jet catching.
                        Clack(.002f,.44f); Rush(2420,897,.137f,.66f,.002f,.012f);
                        Thump(1.01f,.019f); Rush(187,72,.39f,2.31f,.03f,.022f);
                        Rush(284,1820,.46f,.69f,.021f,.059f);
                        Hiss(1070,3760,.353f,.81f,.016f,.081f);
                        break;
                    case "swirl":
                        // Inward suction, a pressure front, then spreading spray.
                        Rush(2141,220,.135f,.7f,0,.031f);
                        Tone(190,81,.121f,.59f,0,.003f);
                        Foam(.011f,.179f,52,.79f);
                        Thump(1.26f,.052f); Rush(168,88,.592f,2.62f,.051f,.022f);
                        Rush(576,1930,.54f,.74f,.058f,.073f);
                        Hiss(3830,990,.713f,.79f,.068f,.074f);
                        Foam(.13f,.53f,108,.83f);
                        break;
                    case "charge":
                        Rush(1106,3119,.169f,.46f,0,.037f,.21f);
                        Clack(.062f,.37f); Chime(1368,.22f,.063f,.12f);
                        break;
                    case "slipstream":
                        Rush(1700,305,.223f,.91f,0,.04f);
                        Hiss(434,2890,.22f,.68f,.033f,.04f);
                        Thump(.89f,.034f); Foam(.04f,.238f,41,.93f);
                        break;
                    case "jump":
                        Thump(.78f); Rush(810,258,.23f,1.15f,.005f,.006f);
                        Hiss(2040,717,.32f,.75f,0,.012f);
                        Foam(.004f,.257f,61,.91f);
                        break;
                    case "dodge":
                        Rush(214,1694,.189f,.78f,.002f,.051f);
                        Rush(1278,184,.26f,.97f,.071f,.008f);
                        Hiss(2490,611,.25f,.69f,0,.036f);
                        Thump(.66f,.053f);
                        break;
                    case "land":
                        Thump(1.02f); Rush(185,111,.34f,1.74f,.004f,.011f);
                        Rush(379,1113,.282f,1.12f,.009f,.012f);
                        Rush(1970,459,.47f,.58f,.061f,.054f);
                        Hiss(3800,1960,.49f,.59f,.047f,.033f);
                        Foam(.007f,.248f,133,1.03f); Foam(.168f,.498f,104,.83f);
                        break;
                    case "rail":
                        Clack(0,.77f); Thump(.71f,.007f);
                        Hiss(890,3630,.32f,.78f,0,.017f);
                        Rush(1520,1463,.24f,.29f,.006f,.002f,.073f);
                        Rush(724,882,.23f,.38f,.011f,.003f,.12f);
                        Knock(316,.46f,.042f);
                        break;
                    case "slam":
                        Thump(1.29f); Crack(.009f,.64f);
                        Rush(273,79,.64f,2.33f,.011f,.022f);
                        Rush(1062,333,.59f,1.31f,.04f,.066f);
                        Hiss(1690,3420,.49f,.87f,.014f,.053f);
                        Foam(.014f,.73f,181,1.21f);
                        break;
                    case "move":
                        Rush(482,1670,.43f,.65f,0,.083f);
                        Knock(381,.57f,.042f); Chime(917,.38f,.15f,.26f);
                        Foam(.172f,.277f,47,.88f);
                        break;
                    case "win":
                        Thump(.95f); Chime(1344,.34f,.047f,.277f);
                        Foam(.044f,.39f,91,.93f); Roar(.023f,.97f);
                        break;
                    case "lose":
                        Tone(192,67,.32f,.53f,0,.023f);
                        Rush(518,137,.68f,1.16f,.042f,.079f);
                        Foam(.103f,.48f,59,.66f);
                        break;
                    case "hook":
                        // Rubber pop, tether ratchet, vacuum cup.
                        Knock(214,.74f); Rush(695,1910,.147f,.71f,.004f,.006f);
                        for(int i=0;i<6;i++) Knock(521-i*46,.27f,.042f+i*.031f);
                        Tone(407,181,.077f,.59f,.171f,.001f);
                        Rush(1410,443,.123f,.83f,.173f,.004f);
                        Thump(.54f,.179f);
                        break;
                    case "rotor":
                        Knock(242,.71f);
                        for (int i=0;i<19;i++)
                        {
                            float a=.106f*i-.0027f*i*i;
                            Rush(540,1380,.088f,.64f,a,.008f);
                            Hiss(2340,781,.081f,.42f,a+.014f,.018f);
                        }
                        Rush(175,311,1.23f,1.26f,.011f,.095f,.22f);
                        break;
                    case "danger":
                        Tone(351,204,.292f,.4f,0,.043f);
                        Rush(317,1190,.45f,1.03f,0,.065f);
                        break;
                }
                // Retain transient detail while softening the highest peaks.
                float peak=.62f, dc=0;
                for(int i=0;i<frames;i++)
                {
                    float value=RoundOff(pcm[i]);
                    dc+=.006f*(value-dc);
                    pcm[i]=value-dc;
                    peak=Mathf.Max(peak,Mathf.Abs(pcm[i]));
                }
                bool spread=name=="bank" || name=="swirl" || name=="boost" || name=="land" || name=="sink" || name=="win" || name=="slam";
                int channels=spread?2:1;
                var data=new float[frames*channels];
                for(int i=0;i<frames;i++)
                {
                    float env=Mathf.Min(1,(frames-1-i)/(Hz*.008f))/peak;
                    if(!spread){data[i]=pcm[i]*env*.81f;continue;}
                    // Short reflections in the side channel disappear in mono.
                    float side=i>=413?.11f*(pcm[i-271]-pcm[i-413]):0;
                    data[i*2]=Mathf.Clamp((pcm[i]+side)*env*.77f,-.84f,.84f);
                    data[i*2+1]=Mathf.Clamp((pcm[i]-side)*env*.77f,-.84f,.84f);
                }
                return Make(name,data,channels);
            }
            static float RoundOff(float v)
            {
                float x=Mathf.Abs(v);
                return x<=.51f?v:(v<0?-1:1)*(.51f+.32f*(x-.51f)/(.32f+x-.51f));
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
                // Build one crossfaded cycle per layer. Wide layers use
                // independent turbulence on each side and a common pulse.
                int channels=layer==2||layer==4||layer==5||layer==6||layer==7 ? 2:1;
                int length=layer==7?Hz*6:Hz*2, overlap=Hz/8;
                var samples=new float[channels*length];
                for (int ch=0;ch<channels;ch++)
                {
                    float low=0,slow=0,deep=0,swell=0,rumble=0;
                    float shell=0,ring=0,droplet=0,grain=0,pop=0,rate=0;
                    float piston=0, stroke=1, jitter=0, pulse=0;
                    for (int i=0;i<length+overlap;i++)
                    {
                        float t=i/(float)Hz;
                        float n=Noise();
                        low+=.49f*(n-low);
                        slow+=.149f*(low-slow);
                        deep+=.061f*(slow-deep);
                        swell+=.014f*(deep-swell);
                        rumble+=.0037f*(swell-rumble);
                        float breeze=.71f+.18f*Sin(t*(ch==0?.646f:.47f)+ch*.24f)+.11f*Sin(t*1.57f);
                        float bass=deep-swell, mid=slow-deep, top=low-slow;
                        float sub=swell-rumble;
                        float signal;
                        switch(layer)
                        {
                            case 0:
                            {
                                // Uneven firing intervals and load scatter.
                                // Each exhaust pulse falls in pitch as the
                                // cylinder empties into the resonance chamber.
                                piston+=(78f/Hz)*(1+.025f*Sin(t*9.5f)+.012f*Sin(t*2.61f));
                                if(piston>=1)
                                {
                                    piston-=1;
                                    stroke=-stroke;
                                    jitter=Noise()*.036f+stroke*.065f;
                                    pulse=.87f+stroke*.085f+Noise()*.13f;
                                }
                                float u=piston+jitter;
                                float valve=Mathf.Max(0,1-piston*2.23f);
                                float front=valve*valve*pulse;
                                float pistonNote=Sin(u+.093f*Sin(u));
                                float pipe=.205f*pistonNote+.087f*Sin(u*2+.123f)+.068f*Sin(u*3+.29f);
                                float crackle=(1.63f*mid+.77f*top+.27f*Sin(u*6+.18f))*front;
                                float exhaust=(1.02f*bass+2.32f*sub)*(.57f+.68f*front);
                                signal=(pipe*pulse+crackle+exhaust)*1.35f;
                                break;
                            }
                            case 1:
                            {
                                // A loaded turbine draws air in uneven cuts.
                                float blade=t*126+.091f*Sin(t*9.85f)+.035f*Sin(t*13);
                                float chop=.62f+.34f*Sin(blade)+.14f*Sin(blade*2+.17f);
                                signal=(1.47f*mid+.45f*top+1.12f*bass+.083f*Sin(blade*2))*chop;
                                break;
                            }
                            case 2:
                            case 3:
                            case 7:
                            {
                                // Droplets on the hull and air pockets in the
                                // wash. Size and time vary across channels.
                                if(n>(layer==7?.9989f:.9938f))
                                {
                                    grain=.72f+.28f*Noise();
                                    rate=.017f+.085f*(.5f+.5f*Noise());
                                    pop=0;
                                }
                                pop+=rate;
                                droplet=grain*(.28f*Sin(pop)+.55f*top+.61f*mid);
                                grain*=layer==7?.995f:.989f;
                                rate=Mathf.Min(.157f,rate*1.00031f);
                                if(layer==7)
                                {
                                    float surf=Mathf.Max(0,Sin(t*.31f+ch*.093f));
                                    signal=(1.61f*bass+(.47f+.52f*surf)*mid+.16f*surf*top+2.05f*sub)*breeze+.25f*droplet;
                                }
                                else if(layer==2)
                                {
                                    float foam=.69f+.21f*Sin(t*7.44f+ch*.21f)+.11f*Sin(t*18.67f);
                                    signal=(bass*1.61f+mid*1.13f+top*.43f+1.32f*sub)*foam*breeze+.68f*droplet;
                                }
                                else
                                {
                                    signal=(.66f*top+.71f*mid+1.05f*bass)*(.7f+.23f*Sin(t*18+.19f*Sin(t*4)))+.68f*droplet;
                                }
                                break;
                            }
                            case 4:
                            {
                                float spool=t*277+.23f*Sin(t*5.4f);
                                float flutter=.87f+.11f*Sin(t*44)+.085f*Sin(t*6.42f);
                                signal=(3.36f*sub+1.59f*bass+.91f*mid+.25f*top)*flutter
                                    +.064f*Sin(spool)+.027f*Sin(spool*2.017f);
                                break;
                            }
                            case 5:
                            {
                                // Every rail joint drives the wheel and excites
                                // a narrow steel resonance. No continuous note.
                                float train=t*9.5f;
                                float u=train-(int)train;
                                float joint=Mathf.Max(0,1-u*5.6f);
                                float nip=Mathf.Max(0,1-Mathf.Abs(u-.27f)*22);
                                float rattle=.66f+.21f*Sin(t*68)+.12f*Sin(t*20);
                                float k=.31f+.107f*Sin(t*2.32f+ch*.071f);
                                shell+=k*ring;
                                ring+=k*(.092f*n-shell-.073f*ring);
                                signal=(.54f*top+.72f*mid+ring+.48f*bass)*rattle
                                    +joint*joint*(.52f*Sin(t*171)+.66f*top+.76f*mid)
                                    +nip*(.5f*ring+.38f*top);
                                break;
                            }
                            default:
                                signal=(3.01f*sub+1.81f*bass+.44f*mid+.144f*top)*breeze;
                                break;
                        }
                        signal=RoundOff(signal);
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
