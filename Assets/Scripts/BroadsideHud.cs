using UnityEngine;
using static UnityEngine.Mathf;
namespace Regatta {
    public sealed partial class Deck {
        void Magazine(Skiff b,float x){
            float wait=g.volleys[b.id].reload-g.time;
            Plate(x,114,260,44,scan,6);
            Keycap(b.id==0?"R":"K",x-97,114);
            Left("THROW",x-69,114,14,cream);
            for(int i=0;i<3;i++){
                float dx=x+15+i*39;
                if(i<b.cargo)Icon("pie",dx,113,37);
                else Plate(dx,114,20,10,ghost,5);
            }
            if(wait>0)Bar(x+54,133,114,3,1-wait/.82f,gold,1);
        }
        void Fight(Skiff b,Camera cam,float w,float h){
            var v=g.volleys[b.id];
            float age=g.time-v.last;
            if(age<.78f){
                // Anchor the first beat just above the collision. Keep a hit
                // still readable if the camera has swept past the victim.
                Vector3 q=cam.WorldToViewportPoint(v.impact);
                float x=q.z<1?w/2:Clamp(q.x*w,310,w-310);
                float y=q.z<1?h*.4f:Clamp((1-q.y)*h-65,164,h*.51f);
                float scale=1+.4f*Sin(PI*Clamp01(age/.18f));
                float fade=Clamp01((.78f-age)*9);
                Pop(v.call+"  +"+v.points,x,y-age*44,38*scale*fade,cream,5);
            }
            if(v.chain>1&&age<2.25f){
                float x=w-160;
                Cut(x,170,183,36,smoke);
                Label(v.chain+" HIT CHAIN",x,166,23,gold);
                Bar(x,185,145,3,1-age/2.25f,red,1);
            }
            if(g.blowIn<RaceDirector.BlowWarning&&Course.Flat(b.p).magnitude<32&&b.dead<=0){
                float mid=w/2;
                Cut(mid,107,241,36,smoke);
                Label("BLOWHOLE   "+g.blowIn.ToString("0.0"),mid,105,23,g.blowIn<.72f?alarm:gold);
            }
            if(!v.rival||b.dead>0||v.rival.dead>0)return;
            Vector3 p=cam.WorldToViewportPoint(v.rival.p);
            if(p.z>0&&p.x>.055f&&p.x<.945f){
                // A single long-range bearing keeps the opening water legible.
                // The normal hull tag takes over inside weapon range.
                float range=Course.Dist(b.p,v.rival.p);
                if(range>46 && p.y>.18f && p.y<.85f && g.time>.65f){
                    float x=Clamp(p.x*w,split?98:247,w-103);
                    float y=Clamp((1-p.y)*h-57,144,h*.55f);
                    Cut(x,y,150,30,scan);
                    Tag(v.rival.nick+"    "+RoundToInt(range)+" m",x,y,15,frost);
                    Mark("vector",x,y+22,15,gold,-90);
                }
                return;
            }
            bool right=cam.transform.InverseTransformPoint(v.rival.p).x>=0;
            float edge=right?w-55:55;
            Mark("vector",edge,h*.48f,34,navy,right?0:180);
            Mark("vector",edge,h*.48f,25,v.rival.color,right?0:180);
            Pop(v.rival.nick,edge,h*.48f+24,19,frost);
        }
    }
}
