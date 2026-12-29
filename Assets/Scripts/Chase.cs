using UnityEngine;
using static UnityEngine.Mathf;

namespace Regatta
{
    // The reference JetSkiCamera uses independent position, rotation and wave
    // filters. Express its metre offsets in this boat's physical hull lengths.
    public sealed class Chase
    {
        public Camera cam;
        const float unit=4.15f/(3.66f*2.80951f);
        const float orbit=30.4f*unit, altitude=14f*unit, gaze=1.2f*unit;
        const int terrain=1<<Course.terrain;
        const float lensRadius=.32f;
        float yaw,level,compression;
        bool ready,fromRear;
        Vector3 trailing;
        readonly RaycastHit[] hits=new RaycastHit[12];

        public Chase(Transform root,int id,int humans){
            var lens=new GameObject("Chase • pilot "+(id+1));
            lens.transform.SetParent(root,false);
            cam=lens.AddComponent<Camera>();
            cam.clearFlags=CameraClearFlags.Skybox;
            cam.backgroundColor=new Color(.46f,.87f,1f);
            cam.renderingPath=RenderingPath.Forward;
            cam.nearClipPlane=.15f;
            cam.farClipPlane=325f*Course.scale;
            cam.allowMSAA=true;cam.allowHDR=false;
            cam.depth=id;
            cam.rect=humans==2?new Rect(0,id==0?.5f:0f,1,.5f):new Rect(0,0,1,1);
            cam.fieldOfView=60;
#if UNITY_WEBGL && !UNITY_EDITOR
            // Two viewport renders plus two reflection passes is costly on WebGL.
            if (humans == 1) lens.AddComponent<Watercolor>();
#else
            lens.AddComponent<Watercolor>();
#endif
        }
        static float Heading(Vector3 v)=>Atan2(v.x,v.z)*Rad2Deg;
        static Vector3 Ripple(float t){
            return new Vector3(PerlinNoise(t,0)-.5f,PerlinNoise(0,t)-.5f,PerlinNoise(t,t)-.5f)*(2*.10f*unit);
        }
        public void Follow(Skiff b,Vector3 target,float dt){
            if(!b||!b.rb)return;
            bool snap=!ready||b.snap;
            b.snap=false;
            bool rear=b.cmd.rear&&b.dead<=0;
            bool cut=snap||fromRear!=rear;fromRear=rear;
            dt=Clamp(dt,0,.1f);
            Vector3 p=snap?b.p:b.transform.position;
            // A stable horizontal heading avoids a 180-degree camera swing at
            // the top of a front flip when the physical bow is behind the stern.
            float want=Heading(b.f);
            if(b.lockCam&&!rear){
                var to=Course.Flat(target-p);
                want=to.sqrMagnitude>8?Heading(to):yaw;
            }
            bool rail=Course.Wide&&b.rail!=0;
            if(rail&&!rear&&!b.lockCam){
                var u=RailLines.Parameter(p,b.rail);
                var railDirection=Sign(Vector3.Dot(b.rb.linearVelocity,Course.Tangent(u,b.rail)));
                var tangent=Course.Tangent(Clamp01(u+.065f*railDirection),b.rail);
                want=Heading(tangent*railDirection);
            }
            if(b.dead>0&&!snap)want=yaw;
            yaw=cut?want:LerpAngle(yaw,want,(b.lockCam&&!rear?9f:rail?8f:2.5f)*dt);
            // Keep the bow and horizon in view through a fast crest.
            // The original water-level filter still smooths chop at the surface.
            float climb=Course.Wide?SmoothStep(0,1,Clamp01((p.y-.4f)/1.8f)):0;
            level=snap?p.y:Lerp(level,p.y,Lerp(2,11,climb)*dt);
            Vector3 anchor=new Vector3(p.x,level,p.z);
            Vector3 focus=anchor+Vector3.up*gaze;
            Vector3 dest=anchor+Vector3.up*altitude-Course.Dir(yaw)*(rear?-orbit:orbit);
            if(b.dead<=0)dest+=Ripple(Time.time*25f)*Clamp01(b.speed/36);
            trailing=cut?dest:Vector3.Lerp(trailing,dest,dt*7);
            // Avoid a singular view if a sudden reversal or hard ricochet
            // carries the driver to the old lens position.
            Vector3 flat=Course.Flat(trailing-focus);
            if(flat.sqrMagnitude<3.4f*3.4f)flat=Course.Flat(dest-focus).normalized*3.4f;
            Vector3 back=flat.normalized;
            float distance=flat.magnitude;
            float height=Max(altitude-gaze,trailing.y-focus.y);
            float safe=distance;
            // In open water the ray is unobstructed and the reference rig is
            // untouched. At obstructing scenery, sweep the lens along a rising arc.
            Vector3 origin=focus+Vector3.up*.58f;
            Vector3 arm=flat+Vector3.up*(height-.58f);
            float len=arm.magnitude;
            int count=Physics.SphereCastNonAlloc(origin,lensRadius,arm/len,hits,len,terrain,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++){
                var h=hits[i];
                if(h.normal.y>.62f&&h.point.y<(Course.Wide?3.05f:2.15f))continue;
                if(h.distance<.001f)continue;
                if(Course.Wide&&h.collider.gameObject.name=="Launch"&&p.y>2.2f)continue;
                safe=Min(safe,Max(.22f,(h.distance-.15f)*distance/len));
            }
            foreach(var o in Course.rocks){
                var v=Course.Flat(o.p-p);
                float d=Vector3.Dot(v,back);
                if(d<=0||d>distance+o.r)continue;
                float side=Max(0,v.sqrMagnitude-d*d);
                float r=o.r*.91f;
                if(side<r*r)safe=Min(safe,Max(.22f,d-Sqrt(r*r-side)));
            }
            var radial=Course.Flat(p);
            float off=Vector3.Dot(back,radial);
            float inner=Course.radius-.52f;
            safe=Min(safe,Max(.22f,Sqrt(Max(0,off*off+inner*inner-radial.sqrMagnitude))-off));
            float need=1-Clamp01(safe/distance);
            compression=cut?need:Max(need,Lerp(compression,need,1-Exp(-7.6f*dt)));
            float reach=distance*(1-compression);
            float lift=Sqrt(Max(height*height,height*height+distance*distance-reach*reach));
            Vector3 actual=focus+back*reach+Vector3.up*lift;
            // A small displacement on the first few frames of a solid impact.
            // It decays independently of the chase anchor and never rolls the horizon.
            actual+=b.bump*(.095f*b.jolt*b.jolt);
            var direction=focus-actual;
            cam.transform.SetPositionAndRotation(actual,Quaternion.LookRotation(direction,Vector3.up));
            ready=true;
        }
    }
}
