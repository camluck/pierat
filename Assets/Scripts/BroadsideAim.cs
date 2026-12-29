using UnityEngine;
using static UnityEngine.Mathf;
using static Regatta.Course;

namespace Regatta
{
    public sealed partial class RaceDirector
    {
        bool usingMouse;
        Vector2 lastMouse;
        void ResetPointer(){
            lastMouse=Input.mousePosition;
            usingMouse=false;
        }
        void ReadPointer(Skiff a,ref Helm h){
            Vector2 screen=Input.mousePosition;
            var cam=views[0].cam;
            bool primary=Input.GetMouseButton(0)||Input.GetMouseButtonDown(0);
            bool secondary=Input.GetMouseButtonDown(1);
            if(menuClick||!cam.pixelRect.Contains(screen)||a.dead>0){
                if(primary)h.shoot=h.shootDown=false;
                if(secondary)h.pie=false;
                ResetPointer();
                return;
            }
            // An idle mouse from a menu should not hijack keyboard or pad fire.
            if((screen-lastMouse).sqrMagnitude>4||primary||secondary){
                usingMouse=true;
                lastMouse=screen;
            }
            if(!primary&&!secondary&&(h.shoot||h.pie||h.fire&&a.weapon==1&&!Input.GetKey(KeyCode.F)))
                usingMouse=false;
            h.pointing=usingMouse;
            if(h.pointing)h.cursor=cam.ScreenToViewportPoint(screen);
        }
        internal struct Aim
        {
            public Vector3 dir;
            public float range;
            public Skiff target;
        }
        internal Vector2? Pointer(Skiff a)=>(a.id==Viewer||online)&&a.bot==null&&a.cmd.pointing?a.cmd.cursor:(Vector2?)null;

        // Project onto hull height. Projecting onto the bottom of the hull
        // would bias abeam shots several metres forward in a low chase view.
        static Aim OpenWater(Camera cam,Vector2 cursor,Vector3 origin){
            Ray ray=cam.ViewportPointToRay(cursor);
            Vector3 along=Flat(ray.direction).normalized;
            float depth=ray.direction.y<-.001f?Clamp((1f-ray.origin.y)/ray.direction.y,0,85):85;
            Vector3 delta=Flat(ray.GetPoint(depth)-origin);
            // The pilot occupies the middle of the view. Keep the bearing
            // stable when the pointer crosses the gun's own pivot.
            if(delta.sqrMagnitude<2.25f)
                return new Aim{dir=along.sqrMagnitude>.01f?along:Flat(cam.transform.forward).normalized,range=38};
            float distance=Clamp(delta.magnitude,3,60);
            // Let a skiff on a rail or ramp shoot down onto the water.
            Vector3 point=delta.normalized*distance+Vector3.down*Max(0,origin.y-1.28f);
            return new Aim{dir=point.normalized,range=point.magnitude};
        }

        // A pointer picks one visible hull in screen space, independent of
        // rudder, camera yaw or whether the shot is across the stern.
        internal Aim ResolveAim(Skiff a,Vector2? pointer){
            if(pointer.HasValue&&online&&a.id!=Viewer&&!replica)return a.remoteAim;
            Vector3 top=a.p+Vector3.up;
            Camera cam=pointer.HasValue?views[0].cam:null;
            var solution=cam?OpenWater(cam,pointer.Value,top):new Aim{dir=a.f,range=38};
            float speed=ShotSpeed(a),best=cam?1:.04f;
            foreach(var b in boats){
                if(b==a||b.dead>0||b.guard>(cam ? .22f : 0)||Allies(a,b))continue;
                Vector3 d=b.p-a.p;
                if(d.sqrMagnitude>46*46)continue;
                float cost;
                if(cam){
                    Vector3 center=b.transform.position+Vector3.up*1.25f;
                    Vector3 q=cam.WorldToViewportPoint(center);
                    if(q.z<=0||q.x<0||q.x>1||q.y<0||q.y>1)continue;
                    Vector2 pixels=Vector2.Scale((Vector2)q-pointer.Value,cam.pixelRect.size);
                    float scale=cam.pixelHeight/(2*Tan(cam.fieldOfView*Deg2Rad*.5f)*q.z);
                    float radius=1.75f*scale+Max(6,cam.pixelHeight*.015f);
                    cost=pixels.sqrMagnitude/(radius*radius);
                    if(cost>best||Physics.Linecast(cam.transform.position,center,1<<terrain))continue;
                }else{
                    cost=1-Vector3.Dot(a.f,d.normalized);
                    if(cost>best)continue;
                }
                if(Physics.Linecast(top,top+d,1<<terrain))continue;
                var v=b.velocity;
                // Solve |d + vt| = muzzle offset + speed*t for positive t.
                float c=d.sqrMagnitude-2.7f*2.7f;
                float r=Vector3.Dot(d,v)-2.7f*speed;
                float f=speed*speed-v.sqrMagnitude;
                if(f<=0)continue;
                float t=c>0?(r+Sqrt(r*r+f*c))/f:0;
                Vector3 lead=d+v*t;
                if(t>1.22f||(!cam&&Vector3.Dot(a.f,lead.normalized)<.94f)||
                   Physics.SphereCast(top,.46f,lead.normalized,out _,lead.magnitude,1<<terrain))continue;
                best=cost;
                solution=new Aim{dir=lead.normalized,range=lead.magnitude,target=b};
            }
            return solution;
        }
        internal Vector3 GunAim(Skiff a,out float range,out bool assisted){
            var aim=ResolveAim(a,Pointer(a));
            range=aim.range;assisted=aim.target;
            return aim.dir;
        }
    }
}
