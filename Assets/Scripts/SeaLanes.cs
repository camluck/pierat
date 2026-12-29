using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Regatta.Course;

namespace Regatta
{
    // The outer line is a continuous loop at ±132. Both ends of each bridge
    // feed the next arch. The inner line cuts the corner for an interception.
    internal static class SeaLanes
    {
        public static readonly Vector3[] Cuts={V(132,0),V(0,132),V(-132,0),V(0,-132)};
        public static readonly string[] Names={"LIGHTHOUSE","COMPASS","WINDMILL","ANCHOR"};
        public static Vector3 Along(Vector3 centre)=>Vector3.Cross(centre.normalized,Vector3.up);
        public static readonly Vector3 RampScale=new Vector3(1.19f,1.59f,1.28f);
        static readonly (Vector3 p,float yaw)[] standard=Build(0),neon=Build(2),cinder=Build(3);
        static readonly Vector3[] mainAxis=Axes(standard),neonAxis=Axes(neon),cinderAxis=Axes(cinder);
        static Vector3[] Axes((Vector3 p,float yaw)[] ramps)=>System.Array.ConvertAll(ramps,r=>Dir(r.yaw));
        public static (Vector3 p,float yaw)[] For(int map)=>map==2?neon:map==3?cinder:standard;
        public static (Vector3 p,float yaw)[] Ramps=>For(Theme);
        public static Vector3[] Directions=>Theme==2?neonAxis:Theme==3?cinderAxis:mainAxis;
        static (Vector3,float)[] Build(int map){
            var list=new List<(Vector3,float)>();
            void Kicker(float x,float z,float dx,float dz){
                list.Add((V(x,z),Atan2(dx,dz)*Rad2Deg));
            }
            foreach(int i in new[]{-1,1}){
                if(map==2){
                    // Launch down the chicane, or jump across a pursuer's bow.
                    Kicker(28*i,-54*i,-.25f*i,i);
                    Kicker(-71*i,-22*i,i,.27f*i);
                    Kicker(89*i,18*i,-.2f*i,i);
                    foreach(int j in new[]{-1,1}){
                        Kicker(53*i,113*j,i,.74f*j);
                        Kicker(112*i,76*j,.78f*i,-j);
                        Kicker(174*i,32*j,-.39f*i,j);
                    }
                    continue;
                }
                if(map==3){
                    // Four launches over the centre blowhole. Four tangent
                    // jumps carry a flanking player behind the lava chimneys.
                    Kicker(0,35*i,0,-i);
                    Kicker(35*i,0,-i,0);
                    foreach(int j in new[]{-1,1}){
                        Kicker(53*i,168*j,i,-.49f*j);
                        Kicker(171*i,56*j,-.54f*i,j);
                        Kicker(101*i,50*j,.71f*i,j);
                        Kicker(74*i,104*j,-i,.5f*j);
                    }
                    continue;
                }
                // Head-on jump duels, or follow the outside of the skull/port.
                Kicker(27*i,-48*i,0,i);
                Kicker(98*i,-27*i,-.31f*i,i);
                // The other inner lane banks toward the blowhole.
                Kicker(-13*i,-54*i,.27f*i,i);
                foreach(int j in new[]{-1,1}){
                    // Twin diagonals. Cut out to the rail or fly over its entry.
                    Kicker(48*i,109*j,i,.86f*j);
                    Kicker(109*i,48*j,.86f*i,j);
                    // A reverse line from the wall toward the beach.
                    Kicker(46*i,175*j,i,-.52f*j);
                }
            }
            return list.ToArray();
        }
    }

    public sealed partial class RaceDirector
    {
        public int FeaturedCut=>FloorToInt(time/15f)%4;
        internal float ChangeIn=>15f-Repeat(time,15f);
        internal bool CutReady(int boatId,int gateIndex)=>time>=due[boatId,gateIndex];
        internal float CutWait(int boatId,int gateIndex)=>Max(0,due[boatId,gateIndex]-time);
        readonly float[,] due=new float[8,4];
        readonly Vector3[] priorBow=new Vector3[8];
        readonly float[] railUntil=new float[8];
        readonly float[] launchReady=new float[8];
        Vector3[] rampDir=>SeaLanes.Directions;
        internal float LinkTime(int id)=>Max(0,railUntil[id]-time);
        internal readonly int[] portPoints=new int[8],takeoffs=new int[8],links=new int[8];
        PortArt ports;
        void OpenPorts(){
            ports=new PortArt(course);
            System.Array.Clear(due,0,due.Length);
            foreach(var b in boats){
                int id=b.id;
                portPoints[id]=takeoffs[id]=links[id]=0;
                railUntil[id]=launchReady[id]=-1;
                priorBow[id]=b.p;
            }
        }
        // The rigidbody rides the actual inclined face. Only a forward pass
        // over the last metre can fire the lip, never a side or rear collision.
        void Springboard(Skiff b,Vector3 now,Vector3 last){
            if(now.y<1.75f||now.y>4.45f||b.rail!=0||time<launchReady[b.id])return;
            for(int i=0;i<rampDir.Length;i++){
                Vector3 d=now-SeaLanes.Ramps[i].p;
                if(d.sqrMagnitude>90)continue;
                Vector3 axis=rampDir[i];
                if(Vector3.Dot(d,axis)<3.96f||Vector3.Dot(last-SeaLanes.Ramps[i].p,axis)>=3.96f||
                   Abs(d.x*axis.z-d.z*axis.x)>6.58f)continue;
                var v=b.rb.linearVelocity;
                float speed=Vector3.Dot(axis,v);
                if(speed<7||v.y<.5f)continue;
                b.rb.AddForce(Vector3.up*Max(0,Min(16,8+speed*.23f)-v.y)+axis*3.5f,ForceMode.VelocityChange);
                b.canDodge=true;launchReady[b.id]=time+.8f;takeoffs[b.id]++;
                fx.Pop("jump",now,b.id);
                return;
            }
        }
        void TickPorts(){
            foreach(var b in boats){
                int id=b.id;
                Vector3 last=priorBow[id],now=priorBow[id]=b.p;
                // A sink and re-entry are not a scoring sweep.
                if(b.dead>0||(now-last).sqrMagnitude>16){railUntil[id]=-1;continue;}
                if(b.rail!=0){
                    if(b.grindMetres>=32)railUntil[id]=time+5;
                    continue;
                }
                Springboard(b,now,last);
                if(now.y>9||now.y< -1.5f)continue;
                for(int i=0;i<4;i++){
                    Vector3 centre=SeaLanes.Cuts[i],offset=now-centre;
                    if(Abs(offset.x)>8||Abs(offset.z)>8||!CutReady(id,i))continue;
                    var axis=SeaLanes.Along(centre);
                    float z=Vector3.Dot(axis,offset),from=Vector3.Dot(axis,last-centre);
                    if(from==0||from*z>0)continue;
                    axis*=Sign(z-from);
                    bool gold=i==FeaturedCut,link=rule==0&&railUntil[id]>time;
                    int bonus=rule==0?(gold?55:20)+(link?20:0):0;
                    b.score+=bonus;portPoints[id]+=bonus;
                    if(link)links[id]++;
                    railUntil[id]=-1;
                    due[id,i]=time+(freeRide?1.5f:rule==2?6:14);
                    b.hp=Min(100,b.hp+22);if(!freeRide)b.cargo=Min(3,b.cargo+1);b.fuel=Min(100,b.fuel+35);
                    float v=Vector3.Dot(b.rb.linearVelocity,axis);
                    b.rb.AddForce(axis*Clamp(37-v,0,10),ForceMode.VelocityChange);
                    fx.Pop("bank",now+Vector3.up,id);
                    if(freeRide)b.Say("Tunnel boost",.68f);
                    else if(rule==2)Capture(b,i);
                    else if(pieRun)b.Say("Repair    /    "+b.cargo+" of 3 pies",.88f);
                    else if(rule==1)b.Say("Rearmed    /    Repair",1.1f);
                    else b.Say((link?"Rail link":gold?"Gold passage":"Passage")+"   +"+bonus+"    /    Repair",1.26f);
                    break;
                }
            }
        }
    }
}
