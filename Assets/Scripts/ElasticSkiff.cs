using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Regatta
{
    // Broadside's articulated body lives under a cosmetic joint. The physical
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
        static Mesh rays, twinkles, filling;
        readonly MeshFilter impact;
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
            if(!filling)filling=Cream();
            sparks=Effect(rays,solid);
            impact=sparks.GetComponent<MeshFilter>();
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
            impact.sharedMesh=kind==8?filling:rays;
            sparks.position=boat.p+Vector3.up*.68f-Course.Flat(kick).normalized*.6f;
            sparks.rotation=Course.Yaw(time*181);
            sparks.gameObject.SetActive(true);
            stars.gameObject.SetActive(power>.6f);
        }

        public void Burst(float time)
        {
            float age=time-born;
            if(sparks.gameObject.activeSelf){
                float t=Clamp01(age/(hit==8?.42f:.25f));
                float spread=power*(.68f+.51f*(1-(1-t)*(1-t)));
                float height=power*(1-t*t);
                if(hit==8){
                    spread=power*(.46f+t*.73f);
                    height*=.74f+Sin(t*PI)*.55f;
                }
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

        public void Pose(float time,float strike)
        {
            float dt=Clamp(time-last,0,.1f);
            last=time;
            float steer=Clamp(boat.cmd.turn,-1,1)*Clamp01(boat.speed/13f);
            lean=Lerp(lean,boat.wet?steer:0,1-Exp(-dt*14));
            thrust=Lerp(thrust,boat.boost?1:0,1-Exp(-dt*10));
            float age=time-born;
            float pulse=age<.5f?power*Exp(-7.6f*age)*Cos(22*Max(0,age-.04f)):0;
            float squash=hit==8||hit==7?.68f:hit==0?.50f:hit==5?-.30f:.31f;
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
            if(boat.guard>.22f){
                float shield=SmoothStep(0,1,(boat.guard-.22f)/.22f)*(.72f+.28f*Sin(time*19));
                paint=Color.Lerp(paint,new Color(.38f,1.4f,2.6f),shield);
            }else if(age<.13f){
                paint=Color.Lerp(paint,hit==8?new Color(2.2f,1.93f,1.65f):new Color(2.4f,.71f,.53f),1-age/.13f);
            }
            ink.SetColor(tint,paint);
            foreach(var renderer in skin)renderer.SetPropertyBlock(ink);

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

        // A crown of cream with red jam flecks. Each droplet tapers toward
        // the impact, with a darker underside and a bright cap.
        static Mesh Cream()
        {
            var pos=new List<Vector3>();
            var colors=new List<Color>();
            var indices=new List<int>();
            for(int n=0;n<27;n++){
                bool jam=n%4==0;
                Vector3 radial=Course.Dir(n*137.51f);
                float d=2.6f+.87f*Sin(n*1.7f);
                float h=2.02f+1.44f*Cos(n*2.2f);
                Vector3 axis=radial*d+Vector3.up*h;
                Vector3 side=Vector3.Cross(Vector3.up,radial);
                Vector3 up=Vector3.Cross(axis.normalized,side);
                float width=jam?.16f:.24f+.09f*Sin(n*2.31f);
                Color tip=jam?new Color(1.3f,.15f,.39f):new Color(1.45f,1.39f,1.26f);
                Color baseColor=jam?new Color(.72f,.05f,.22f):new Color(1,.76f,.57f);
                int start=pos.Count;
                pos.Add(axis*(jam?.81f:n%2==0?.53f:.17f));colors.Add(baseColor);
                pos.Add(axis+axis.normalized*width);colors.Add(tip);
                for(int j=0;j<7;j++){
                    float angle=j*2*PI/7;
                    pos.Add(axis+width*(up*Cos(angle)+side*Sin(angle)));
                    colors.Add(Color.Lerp(baseColor,tip,.63f+.37f*Cos(angle)));
                    int a=start+2+j,b=start+2+(j+1)%7;
                    indices.Add(start);indices.Add(a);indices.Add(b);
                    indices.Add(start+1);indices.Add(b);indices.Add(a);
                }
            }
            var mesh=new Mesh{name="Jam and cream"};
            mesh.SetVertices(pos);mesh.SetColors(colors);mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();mesh.UploadMeshData(true);
            return mesh;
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
