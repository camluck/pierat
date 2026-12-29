using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Regatta
{
    // Hot Pie's articulated body lives under a cosmetic joint. The physical
    // capsule, spring points, aim direction and camera never inherit its pose.
    sealed class ElasticSkiff
    {
        readonly Skiff boat;
        readonly Transform puppet, head, rotor, sparks, stars;
        readonly Transform[,] hand=new Transform[4,2], arm=new Transform[4,2];
        readonly MeshRenderer[] skin;
        readonly MaterialPropertyBlock ink=new MaterialPropertyBlock();
        static readonly int keel=Shader.PropertyToID("_PRKeelPlane"), bend=Shader.PropertyToID("_PRBend");
        static readonly int tint=Shader.PropertyToID("_Tint");
        static Mesh rays, twinkles;
        readonly Oven oven;
        float last, lean, thrust, born, power, roll, pitch;
        int hit;

        public ElasticSkiff(Skiff b, GameObject[] tools, GameObject[] trays, Material solid)
        {
            boat=b;
            puppet=new GameObject("Rubber keel").transform;
            puppet.SetParent(b.transform,false);
            b.rig.transform.SetParent(puppet,false);
            head=b.rig.transform.Find("Head");
            skin=b.rig.GetComponentsInChildren<MeshRenderer>();
            foreach(var t in tools)t.transform.SetParent(puppet,false);
            foreach(var t in trays)t.transform.SetParent(puppet,false);
            for(int w=0;w<4;w++)
                for(int i=0;i<2;i++){
                    hand[w,i]=tools[w].transform.Find(i==0?"Left":"Right");
                    arm[w,i]=tools[w].transform.Find(i==0?"ForeL":"ForeR");
                }
            rotor=tools[4].transform.Find("Rotor");
            if(!rays)rays=Build(false);
            if(!twinkles)twinkles=Build(true);
            sparks=Effect(rays,solid);
            oven=new Oven(boat,puppet,solid);
            stars=Effect(twinkles,solid);
        }

        Transform Effect(Mesh mesh, Material solid)
        {
            var go=new GameObject(mesh.name);
            go.transform.SetParent(boat.transform.parent,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterial=solid;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
            go.SetActive(false);
            return go.transform;
        }

        public void Reset()
        {
            oven.Stop();
            last=born=-100;
            lean=thrust=0;
            stars.gameObject.SetActive(false);
            sparks.gameObject.SetActive(false);
        }

        public void Hit(int kind,Vector3 kick,float time)
        {
            hit=kind;
            born=time;
            var axis=boat.transform.InverseTransformDirection(kick.normalized);
            roll=axis.x;
            pitch=axis.z;
            power=kind==1||kind==4?.57f:kind==5?.76f:1;
            if(boat.hp<=0)power=1.42f;
            // Leave the impact spikes at the contact, even when the hull
            // flies away. Stars follow the pilot who took the blow.
            sparks.position=boat.p+Vector3.up*.68f-Course.Flat(kick).normalized*.6f;
            sparks.rotation=Course.Yaw(time*181);
            sparks.gameObject.SetActive(true);
            stars.gameObject.SetActive(power>.6f);
        }

        public void Cool()=>oven.Stop();
        public void Dispose()=>oven.Dispose();
        public void Burst(float time)
        {
            float age=time-born;
            if(sparks.gameObject.activeSelf){
                float t=Clamp01(age/.25f);
                float spread=power*(.68f+.51f*(1-(1-t)*(1-t)));
                float height=power*(1-t*t);
                sparks.localScale=new Vector3(spread,height,spread);
                if(t>=1)sparks.gameObject.SetActive(false);
            }
            if(stars.gameObject.activeSelf){
                float t=Clamp01(age/.59f);
                stars.position=boat.transform.position+Vector3.up*(2.05f+1.42f*Sin(t*2.2f));
                stars.rotation=Quaternion.Euler(9f,time*245,-8f);
                stars.localScale=Vector3.one*(power*(.58f+.57f*Sin(t*3.3f))*(1-SmoothStep(0,1,(t-.78f)/.22f)));
                if(t>=1)stars.gameObject.SetActive(false);
            }
        }

        public void Pose(float time,float strike,float hotLeft)
        {
            float dt=Clamp(time-last,0,.1f);
            last=time;
            float steer=Clamp(boat.cmd.turn,-1,1)*Clamp01(boat.speed/13f);
            lean=Lerp(lean,boat.wet?steer:0,1-Exp(-dt*14));
            thrust=Lerp(thrust,boat.boost?1:0,1-Exp(-dt*10));
            float age=time-born;
            float pulse=age<.5f?power*Exp(-7.6f*age)*Cos(22*Max(0,age-.04f)):0;
            float squash=hit==7?.68f:hit==0?.50f:hit==5?-.30f:.31f;
            float pinch=hit==3?.55f:hit==5?.15f:-squash*.45f;
            float spin=hit==2||hit==4?39:hit==6?21:10;
            float drag=boat.slide?1.15f:.86f;

            puppet.localScale=new Vector3(1-pinch*pulse-.04f*thrust,1-squash*pulse-.07f*thrust,
                1+.105f*thrust+pulse*(hit==6?-.32f:hit==5?.4f:.13f));
            puppet.localRotation=Quaternion.Euler(11*pitch*pulse-2.4f*thrust,
                5*lean+spin*pulse*(roll<0?-1:1),-7*lean*drag-16*roll*pulse);
            // PoseBoat reestablishes this joint's rest pose every frame.
            head.localPosition+=new Vector3(.13f*lean-.23f*roll*pulse,.135f*pulse,-.16f*pitch*pulse);
            head.localRotation*=Quaternion.Euler(-19*pitch*pulse,7*lean,-11*lean+21*roll*pulse);
            var forward=puppet.forward;
            var curve=puppet.right*(lean*drag*.116f);
            ink.SetVector(keel,new Vector4(forward.x,forward.y,forward.z,-Vector3.Dot(puppet.position,forward)));
            ink.SetVector(bend,new Vector4(curve.x,curve.y,curve.z,Abs(lean)>.01f?1:0));
            // Briefly cool the silhouette while the respawn shield is up.
            Color paint=Color.white;
            if(boat.guard>.31f){
                float shield=SmoothStep(0,1,(boat.guard-.31f)/.22f)*(.72f+.28f*Sin(time*19));
                paint=Color.Lerp(paint,new Color(.38f,1.4f,2.6f),shield);
            }else if(age<.13f){
                paint=Color.Lerp(paint,new Color(2.4f,.71f,.53f),1-age/.13f);
            }
            ink.SetColor(tint,paint);
            foreach(var renderer in skin)renderer.SetPropertyBlock(ink);

            oven.Paint(time,hotLeft);
            int w=boat.weapon;
            if(w==4){rotor.localScale=Vector3.one*(1+.48f*strike);return;}
            if(w>=4)return;
            for(int i=0;i<2;i++){
                int sign=i==0?-1:1;
                var tip=hand[w,i];
                if(w==0||w==2){
                    // Swing through the same sector tested by Ordnance. Keep
                    // the spring link attached at both ends during recoil.
                    var link=arm[w,i];
                    var from=link.localPosition;
                    float extension=SmoothStep(0,1,strike);
                    float sweep=Clamp01(boat.active/.2f);
                    float angle=w==0?sign*(58-51*extension+37*sweep*sweep)
                        :sign*90+720*Clamp01(1-boat.active/1.24f);
                    var direction=Course.Dir(angle);
                    var rest=from+new Vector3(sign*.73f,.14f,w==0?.56f:0);
                    var goal=direction*(w==0?5.74f:3.66f)+Vector3.up*((w==0?1.22f:.91f)+.18f*Sin(time*17+i));
                    var end=Vector3.Lerp(rest,goal,extension);
                    var d=end-from;
                    link.localRotation=Quaternion.LookRotation(d);
                    link.localScale=new Vector3(1+.28f*extension,1+.28f*extension,d.magnitude);
                    tip.localPosition=end;
                    tip.localScale=Vector3.one*(1+(w==0?1.15f:.77f)*extension);
                }else if(w==1){
                    tip.localScale=new Vector3(1+.22f*strike,1+.22f*strike,1-.16f*strike);
                }else tip.localScale=Vector3.one*(1+.34f*strike);
            }
        }

        // One dynamic draw per hot stack. Flames follow the tray through
        // flips, while embers drift from previous world-space positions.
        sealed class Oven
        {
            const int Tongues=5, Rings=6, Sides=8, Ash=25;
            const int Plume=Rings*Sides, StarStart=Tongues*Plume+Ash*6, Stars=7, Count=StarStart+Stars*9;
            readonly Mesh mesh=new Mesh{name="Double serve"};
            readonly Transform rack;
            readonly Skiff pilot;
            readonly MeshRenderer glow;
            readonly Vector3[] points=new Vector3[Count];
            readonly Vector3[] history=new Vector3[16];
            readonly Vector2[] circle=new Vector2[Sides];
            static readonly Color ember=new Color(1.7f,.21f,.035f);
            static readonly Color mango=new Color(1.65f,.73f,.04f);
            static readonly Color core=new Color(1.68f,1.38f,.58f);
            static readonly Color white=new Color(1.58f,1.45f,1.16f);
            static readonly float[] widths={.33f,.98f,1,.69f,.34f,.014f};
            float sample, lit;
            int cursor;

            public Oven(Skiff boat,Transform puppet,Material solid)
            {
                rack=puppet;
                pilot=boat;
                var go=new GameObject("Hot cargo");
                go.transform.SetParent(boat.transform.parent,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                glow=go.AddComponent<MeshRenderer>();
                glow.sharedMaterial=solid;
                glow.receiveShadows=false;
                glow.shadowCastingMode=ShadowCastingMode.Off;
                glow.enabled=false;
                var colors=new Color[Count];
                var normal=new Vector3[Count];
                var tris=new List<int>();
                // Painted facets stay bright from the cold side of the island.
                for(int j=0;j<Count;j++)normal[j]=Vector3.up;
                for(int i=0;i<Sides;i++){
                    float a=2*PI*i/Sides;
                    circle[i]=new Vector2(Cos(a),Sin(a));
                }
                for(int n=0;n<Tongues;n++){
                    for(int row=0;row<Rings;row++){
                        for(int j=0;j<Sides;j++){
                            int k=n*Plume+row*Sides+j;
                            bool edge=j%4==0;
                            colors[k]=row==0?ember:row>=4?(edge?ember:mango):
                                edge?ember:j%2==1?mango:row<3?white:core;
                            if(row==0)continue;
                            int b=n*Plume+row*Sides+(j+1)%Sides;
                            tris.Add(k-Sides);tris.Add(k);tris.Add(b);
                            tris.Add(b);tris.Add(b-Sides);tris.Add(k-Sides);
                        }
                    }
                }
                // Diamond embers have two fin-like profiles, giving each a
                // visible edge regardless of the split-screen camera angle.
                for(int n=0;n<Ash;n++){
                    int k=Tongues*Plume+n*6;
                    colors[k]=n%4==0?white:core;
                    colors[k+1]=n%4==0?core:ember;
                    for(int j=0;j<4;j++){
                        int a=k+j+2,b=k+(j+1)%4+2;
                        colors[a]=n%4==0?white:n%3==0?ember:mango;
                        tris.Add(k);tris.Add(a);tris.Add(b);
                        tris.Add(k+1);tris.Add(b);tris.Add(a);
                    }
                }
                for(int n=0;n<Stars;n++){
                    int center=StarStart+n*9;
                    colors[center]=white;
                    for(int j=0;j<8;j++){
                        colors[center+1+j]=j%2==1?core:white;
                        tris.Add(center);tris.Add(center+j+1);tris.Add(center+(j+1)%8+1);
                    }
                }
                mesh.MarkDynamic();
                mesh.vertices=points;mesh.normals=normal;mesh.colors=colors;
                mesh.SetTriangles(tris,0);
            }
            public void Dispose(){if(mesh)Object.Destroy(mesh);}
            public void Stop(){glow.enabled=false;}

            public void Paint(float time,float left)
            {
                if(left<=0){if(glow.enabled)Stop();return;}
                // PRM2 trays stack in pairs, .24 m between layers.
                var stack=rack.TransformPoint(new Vector3(pilot.cargo==1?.48f:0,
                    .93f+.24f*((pilot.cargo-1)/2),-1.07f));
                if(!glow.enabled){
                    glow.enabled=true;
                    sample=lit=time;
                    for(int j=0;j<history.Length;j++)history[j]=stack;
                }
                // Advance by fixed intervals, even at 20 fps in a browser.
                const float tick=.026f;
                while(time-sample>=tick){
                    sample+=tick;
                    cursor=(cursor+1)%history.Length;
                    history[cursor]=stack;
                }
                float phase=time*14.3f+pilot.id*4.8f;
                float flare=1+.27f*Clamp01(1-(time-lit)*3.4f);
                if(left<2)flare*=.91f+.12f*Cos(left*12.56f);
                var up=rack.up;
                var side=rack.right;
                var back=-rack.forward;
                var slip=Vector3.ProjectOnPlane(pilot.rb.linearVelocity,up);
                var wind=-Vector3.ClampMagnitude(slip/26f,1.15f);
                for(int n=0;n<Tongues;n++){
                    float x=n-2;
                    float wave=phase+x*1.74f;
                    float h=(n==0||n==4?1.93f:n==2?.88f:1.38f);
                    h*=flare*(1+.13f*Sin(wave)+.09f*Cos(wave*1.74f));
                    float w=n==2?.31f:.34f;
                    var root=stack+side*(x*.41f)+back*((n%2)*.21f);
                    for(int row=0;row<Rings;row++){
                        float f=(float)row/(Rings-1);
                        float radius=w*widths[row]*(1+.10f*Cos(wave-4*f));
                        var center=root+up*(h*f)+wind*(h*f*f*.88f)
                            +side*(x*.34f*f+f*.19f*Sin(wave-6*f))
                            +back*(f*.13f*Cos(wave-4*f));
                        for(int j=0;j<Sides;j++){
                            var v=circle[j];
                            points[n*Plume+row*Sides+j]=center+radius*(side*v.x+back*v.y);
                        }
                    }
                }
                for(int n=0;n<Ash;n++){
                    float age=Repeat((time-lit)*(2.62f+.19f*(n%5))+.618f*n,1);
                    // Limit rear depth to keep the chase camera clear at full boost.
                    float u=age*Min(13,6f/(tick*Max(1,pilot.speed)));
                    int prev=FloorToInt(u);
                    var here=history[(cursor-prev+16)%16];
                    var then=history[(cursor-prev+15)%16];
                    float sign=n%2==0?1:-1;
                    var center=Vector3.Lerp(here,then,u-prev)
                        +side*sign*(.56f+.45f*Sin(n*13.4f)+age*(1.33f+.54f*Cos(n)))
                        +Vector3.up*(.34f+age*(1.92f+.93f*Cos(n*7.1f)));
                    float r=(.071f+.034f*Sin(n*5.4f))*Sin(PI*age);
                    var axis=(Vector3.up*.28f+then-here).normalized;
                    float span=r*(1.53f+.17f*pilot.speed);
                    int k=Tongues*Plume+n*6;
                    points[k]=center+axis*span;
                    points[k+1]=center-axis*span;
                    points[k+2]=center+side*r;
                    points[k+3]=center+back*r;
                    points[k+4]=center-side*r;
                    points[k+5]=center-back*r;
                }
                for(int n=0;n<Stars;n++){
                    float age=Repeat((time-lit)*1.66f+n*.38f,1);
                    float sign=n%2==0?1:-1;
                    var center=stack+up*(1.34f+age*1.68f)
                        +side*sign*(.84f+age*1.07f+.35f*Sin(n*2.4f))
                        +wind*(.46f+age*2.17f);
                    float s=Sin(PI*age)*(.19f+.06f*Cos(phase+n));
                    var right=side*.74f+back*(.67f*sign);
                    int k=StarStart+n*9;
                    points[k]=center;
                    for(int j=0;j<8;j++){
                        float angle=PI*.25f*j+sign*age*.51f;
                        points[k+j+1]=center+s*(j%2==0?1:.26f)*
                            (right*Cos(angle)+up*(1.42f*Sin(angle)));
                    }
                }
                mesh.vertices=points;
                mesh.RecalculateBounds();
            }
        }

        // One shared mesh for each effect. Chunky, double-sided facets stay
        // legible from both split-screen cameras without billboarding.
        static Mesh Build(bool star)
        {
            var pos=new List<Vector3>();
            var colors=new List<Color>();
            var triangles=new List<int>();
            Color rim=new Color32(71,24,58,255), orange=new Color32(255,92,21,255);
            Color gold=new Color(1.4f,1.13f,.26f), white=new Color(1.6f,1.58f,1.3f);
            void Face(Vector3 a,Vector3 b,Vector3 c,Color paint){
                int idx=pos.Count;
                pos.Add(a);pos.Add(b);pos.Add(c);
                colors.Add(paint);colors.Add(paint);colors.Add(paint);
                triangles.Add(idx);triangles.Add(idx+1);triangles.Add(idx+2);
            }
            int count=star?5:15;
            for(int i=0;i<count;i++){
                var radial=Course.Dir(i*360f/count);
                var side=Vector3.Cross(Vector3.up,radial);
                var up=Vector3.up;
                if(star){
                    var center=radial*1.55f+up*(.21f*Sin(i*3.8f));
                    float size=.34f+.075f*Cos(i*2.4f);
                    Vector3 Ray(int j){
                        float a=j*PI/5+i*.42f;
                        return (side*Sin(a)+up*Cos(a))*(size*(j%2==0?1:.46f));
                    }
                    for(int j=0;j<10;j++){
                        var a=Ray(j);var b=Ray(j+1);
                        for(int s=-1;s<=1;s+=2){
                            var offset=radial*(s*.064f);
                            Face(center+offset*2,center+offset+a,center+offset+b,j%2==0?gold:white);
                            Face(center+offset+a,center+a*1.2f,center+b*1.2f,rim);
                            Face(center+offset+a,center+b*1.2f,center+offset+b,orange);
                        }
                    }
                }else{
                    var basePoint=radial*.85f;
                    var tip=radial*(2.99f+.54f*Sin(i*4.2f))+up*(1.55f+1.37f*Cos(i*2.6f));
                    var crest=basePoint+up*(1+.55f*Sin(i*2f));
                    var width=side*(.29f+.14f*Sin(i*1.8f));
                    Face(basePoint-width,crest,tip,orange);
                    Face(basePoint+width,tip,crest,gold);
                    Face(basePoint-width,tip,basePoint+width,i%2==0?white:gold);
                }
            }
            var mesh=new Mesh{name=star?"Seeing stars":"Snap rays"};
            mesh.SetVertices(pos);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
