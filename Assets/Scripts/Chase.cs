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
        float speedMix,turnMix,skidMix,airMix,dropMix,land,fallSpeed,landingForce;
        bool inAir;
        static float Blend(float response,float dt)=>1-Exp(-response*dt);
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
            if(Course.Wide){
                FollowWide(b,p,target,dt,snap,rear,cut);
                ready=true;
                return;
            }
            // A stable horizontal heading avoids a 180-degree camera swing at
            // the top of a front flip when the physical bow is behind the stern.
            float want=Heading(b.f);
            if(b.lockCam&&!rear){
                var to=Course.Flat(target-p);
                want=to.sqrMagnitude>8?Heading(to):yaw;
            }
            if(b.dead>0&&!snap)want=yaw;
            yaw=cut?want:LerpAngle(yaw,want,(b.lockCam&&!rear?9f:2.5f)*dt);
            level=snap?p.y:Lerp(level,p.y,2*dt);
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
            Place(b,p,focus,back,distance,height,focus,cut,dt);
            ready=true;
        }

        // A rigid horizontal orbit keeps the boat the same size in a hairpin.
        // Filter the heading and lens separately so abrupt reversals never
        // pull the camera through the transom. No rotation follows hull roll.
        void FollowWide(Skiff b,Vector3 p,Vector3 target,float dt,bool snap,bool rear,bool cut){
            var v=b.velocity;
            var path=Course.Flat(v);
            float pace=path.magnitude;
            bool rail=b.rail!=0,tracking=b.lockCam&&!rear;
            bool airborne=!rail&&!b.wet&&b.dead<=0;
            float speed=SmoothStep(0,1,InverseLerp(5,43,pace));
            float turn=Clamp(b.cmd.turn,-1,1)*InverseLerp(2,13,pace);
            if(rail||airborne||b.dead>0||rear||tracking||b.cmd.gas<0)turn=0;
            speedMix=snap?speed:Lerp(speedMix,speed,Blend(speed>speedMix?7:4,dt));
            turnMix=cut?0:Lerp(turnMix,turn,Blend(11,dt));
            skidMix=snap?0:Lerp(skidMix,b.slide?1:0,Blend(8,dt));

            float want=Heading(b.f);
            if(tracking){
                var to=Course.Flat(target-p);
                if(to.sqrMagnitude>9)want=Heading(to);
                else if(!snap)want=yaw;
            }else if(rail&&!rear){
                float u=Clamp01(RailLines.Parameter(p,b.rail));
                float sign=Sign(Vector3.Dot(v,Course.Tangent(u,b.rail)));
                var ahead=Course.Tangent(Clamp01(u+sign*Lerp(.04f,.082f,speedMix)),b.rail);
                want=Heading(ahead*sign);
            }else if(!rear){
                // Let the player see the exit of a slide, with enough of the
                // current travel direction still in frame to judge clearance.
                float slip=DeltaAngle(want,Heading(path));
                float align=InverseLerp(3,15,pace)*(1-InverseLerp(90,155,Abs(slip)));
                float weight=airborne ? .45f : Lerp(.18f,.4f,skidMix);
                want+=Clamp(slip,-70,70)*weight*align+turnMix*8;
            }
            if(b.dead>0&&!snap)want=yaw;
            float rate=tracking?12:rail?10:airborne?6.5f:8.6f;
            float delta=DeltaAngle(yaw,want)*Blend(rate,dt);
            float limit=(tracking?390:300)*dt;
            yaw=cut?want:DeltaAngle(0,yaw+Clamp(delta,-limit,limit));
            var forward=Course.Dir(yaw)*(rear?-1:1);
            var right=Vector3.Cross(Vector3.up,forward);

            // Keep the waterline calm. On a launch, crest with the pilot,
            // then reveal the landing zone as the boat begins to descend.
            float high=SmoothStep(0,1,InverseLerp(.3f,3.5f,p.y));
            float descent=high*InverseLerp(0,14,-v.y);
            airMix=snap?high:Lerp(airMix,high,Blend(7,dt));
            dropMix=snap?descent:Lerp(dropMix,descent,Blend(8,dt));
            if(snap){land=fallSpeed=0;inAir=false;}
            land=Max(0,land-dt*3.7f);
            if(airborne)fallSpeed=Max(fallSpeed,-v.y);
            else{
                if(inAir&&b.wet&&fallSpeed>6){
                    landingForce=InverseLerp(6,20,fallSpeed);
                    land=1;
                }
                fallSpeed=0;
            }
            inAir=airborne;
            float deck=Max(p.y,-.24f);
            level=snap?deck:Lerp(level,deck,Blend(Lerp(3.2f,15,Max(high,airMix)),dt));
            level=Clamp(level,deck-.65f,deck+.95f);
            float settle=Sin(land*PI)*land*landingForce;
            float distance=orbit+1.45f*speedMix+.8f*skidMix+.7f*airMix;
            float height=altitude-gaze-.46f*speedMix+.53f*skidMix+1.25f*airMix+1.3f*dropMix-.45f*settle;
            cam.fieldOfView=58+8*speedMix+1.25f*skidMix;
            var focus=new Vector3(p.x,level+gaze,p.z);
            var sight=focus+forward*(1.8f+.6f*speedMix-.8f*dropMix)+right*(1.1f*turnMix);
            Place(b,p,focus,-forward,distance,height,sight,cut,dt);
        }

        void Place(Skiff b,Vector3 p,Vector3 focus,Vector3 back,float distance,float height,Vector3 sight,bool cut,float dt){
            float safe=distance;
            // In open water the ray is unobstructed and the reference rig is
            // untouched. At obstructing scenery, sweep the lens along a rising arc.
            Vector3 origin=focus+Vector3.up*.58f;
            Vector3 arm=back*distance+Vector3.up*(height-.58f);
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
                // The actual arch collision mesh leaves room for the lens.
                // A cylinder here would close the entrance during a bank.
                if(Course.Wide&&o.art=="passage")continue;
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
            if(Course.Wide&&compression>.001f){
                // A raised arm that clears the side wall can hit the tunnel
                // ceiling. Sweep the new path too, then recover progressively.
                var raised=actual-origin;
                if(Physics.SphereCast(origin,lensRadius,raised.normalized,out var roof,
                   raised.magnitude,terrain,QueryTriggerInteraction.Ignore)&&roof.distance>.01f)
                    actual=origin+raised.normalized*Max(.1f,roof.distance-.1f);
                sight=Vector3.Lerp(sight,focus,SmoothStep(0,1,compression));
            }
            var direction=sight-actual;
            cam.transform.SetPositionAndRotation(actual,Quaternion.LookRotation(direction,Vector3.up));
        }
    }
}
