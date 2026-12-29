using UnityEngine;
using static UnityEngine.Mathf;
using static Regatta.Course;

namespace Regatta
{
    // The perimeter links four channels end to end. The shorter lines fold
    // inward around each headland for an early launch into the combat lanes.
    internal static class RailLines
    {
        static readonly int[] original={-1,1};
        static readonly int[] broadside={1,2,3,4,5,6,7,8};
        public static int[] Ids=>Wide?broadside:original;

        // Clockwise quarter turns. Keep each mouth on the same axis as
        // the next channel, including when riding against the curve.
        static Vector3 Rotate(Vector3 p,int turns){
            switch(turns&3){
                case 1:return V(p.z,-p.x,p.y);
                case 2:return V(-p.x,-p.z,p.y);
                case 3:return V(-p.z,p.x,p.y);
                default:return p;
            }
        }

        public static Vector3 Point(float t,int id){
            float q=t*(1-t);
            // Both axes get the same offset: (x-z) stays linear in t.
            // The outer path eases to zero curvature at the waterline, so
            // the boat leaves the spring already aimed down the channel.
            bool outer=id<=4;
            float bend=outer?q*(70+q*(70+200*q)):-q*(53+36*q);
            float x=(outer?62+70*t:37+53*t)+bend;
            float z=(outer?132-70*t:90-53*t)+bend;
            float y=.5f+(outer?10:9)*Sin(PI*t);
            return Rotate(V(x,z,y),id-1);
        }

        public static float Parameter(Vector3 p,int id){
            if(!Wide)return (id*p.z/scale+30)/60f;
            var local=Rotate(p,1-id);
            return .5f+(local.x-local.z)/(id<=4?140:106);
        }

        // One possible line per quadrant and band. Project onto the local
        // tangent near an entry so lateral misses are measured perpendicular
        // to the track, even beside the flaring shoulders of the gate.
        public static bool Catch(Vector3 p,Vector3 v,out int id,out float direction){
            direction=0;
            if(Wide){
                id=p.x>=0?(p.z>=0?1:2):(p.z<0?3:4);
                float x=Abs(p.x),z=Abs(p.z);
                if(x<31||z<31||x>139||z>139)return false;
                if(x+z<160)id+=4;
            }else{
                id=p.x<0?1:-1;
                if(Abs(p.x)<=34*scale)return false;
            }
            float projected=Parameter(p,id),t=projected;
            if(Wide){
                if(t<-.05f||t>1.05f)return false;
                var guide=Rail(t,id);
                if((guide-p).sqrMagnitude>49)return false;
                var d=(Rail(t+.001f,id)-Rail(t-.001f,id))*500;
                t+=Vector3.Dot(p-guide,d)/d.sqrMagnitude;
            }
            if(t<0||t>1)return false;
            var delta=Rail(t,id)-p;
            float end=Min(t,1-t)*(Wide?(id<=4?140:106):60*scale);
            float reach=end<7?(Wide?3.35f:3.15f):2.2f;
            if(delta.sqrMagnitude>=reach*reach||delta.y>=2.25f)return false;
            float approach=Vector3.Dot(v.normalized,Tangent(t,id));
            direction=Sign(approach);
            // An outward skim of the end cap is not a new ride.
            if(direction>0?projected>1:projected<0)return false;
            return Abs(approach)>.63f;
        }
    }
}
