using UnityEngine;
using static Regatta.Course;
using static UnityEngine.Mathf;

namespace Regatta
{
    public sealed partial class RaceDirector
    {
        public const int PieRule=3;
        public bool pieRun=>broadside&&(rule==PieRule||rule==TeamRule);
        public static int PieValue(int count)=>count==3?40:count*10;
        public Vector3 fishVelocity { get; private set; }
        Vector3 shoal,lead;
        PieRunArt feeding;
        public bool JustFed(Skiff boat)=>feeding!=null&&feeding.JustFed(boat.id,time);
        Vector3 fishHeading;

        // Closed cubic B-splines, in metres. The two daylight maps share a
        // shoreline. Neon threads the chicanes, Cinder runs behind the vents.
        static readonly Vector3[] lagoonTrail={
            V(78,29),V(93,62),V(125,81),V(125,121),V(84,127),V(64,95),
            V(32,80),V(-4,82),V(-37,88),V(-73,97),V(-98,67),V(-80,34),
            V(-72,1),V(-77,-35),V(-96,-64),V(-128,-83),V(-124,-124),V(-84,-125),
            V(-64,-94),V(-30,-81),V(4,-77),V(38,-66),V(61,-38),V(71,-5)
        };
        static readonly Vector3[] neonTrail={
            V(80,-1),V(46,-12),V(31,20),V(55,41),V(72,67),V(50,94),
            V(20,82),V(-7,74),V(-37,74),V(-63,61),V(-74,31),V(-50,12),
            V(-33,-13),V(-45,-42),V(-68,-61),V(-62,-94),V(-31,-101),V(-3,-90),
            V(24,-79),V(49,-62),V(76,-52),V(100,-29)
        };
        static readonly Vector3[] cinderTrail={
            V(85,15),V(61,41),V(49,75),V(55,107),V(72,144),V(30,160),
            V(22,121),V(21,88),V(-9,64),V(-43,61),V(-77,51),V(-96,19),
            V(-85,-15),V(-61,-41),V(-49,-75),V(-55,-107),V(-72,-144),V(-30,-160),
            V(-22,-121),V(-21,-88),V(9,-64),V(43,-61),V(77,-51),V(96,-19)
        };
        Vector3[] Trail=>stage==2?neonTrail:stage==3?cinderTrail:lagoonTrail;
        float StepSeconds=>stage==2?2.48f:2.9f;
        internal float SwimPeriod=>StepSeconds*Trail.Length;
        internal Vector3 SwimAt(float seconds){
            var points=Trail;
            int n=points.Length;
            // Start in a cross lane near the east side of the basin.
            float t=Repeat((stage==1?-seconds:seconds)/StepSeconds+(stage<2?n-.84f:stage==3?n-.4f:0),n);
            int i=FloorToInt(t);
            float u=t-i,v=1-u;
            return (points[(i+n-1)%n]*(v*v*v)+points[i%n]*(4-6*u*u+3*u*u*u)
                +points[(i+1)%n]*(4-6*v*v+3*v*v*v)+points[(i+2)%n]*(u*u*u))/6;
        }
        // The host clock fully specifies the target and its three-second
        // lead. Guests never integrate a position or award a delivery.
        void Swim(){
            shoal=SwimAt(time);
            lead=SwimAt(time+3);
            fishVelocity=(SwimAt(time+.025f)-SwimAt(time-.025f))*20;
            move=StepSeconds-Repeat(time,StepSeconds);
        }
        void BeginFeeding(){
            Swim();
            fishHeading=fishVelocity.normalized;
            course.fish.SetPositionAndRotation(goal,Quaternion.LookRotation(fishHeading));
            course.fish.localScale=Vector3.one*1.32f;
            foreach(var it in course.items)if(it.kind<0)it.tr.localScale=Vector3.one*1.55f;
            feeding=new PieRunArt(this);
        }
        void BankPies(){
            foreach(var b in boats){
                if(b.dead>0||b.hp<=0||b.cargo<=0||Dist(b.p,goal)>range)continue;
                int count=b.cargo,points=PieValue(count);
                bool relay=teamRun&&assistUntil[b.id]>time;
                if(relay){
                    int sender=helper[b.id];
                    assists[sender]++;points+=5;
                    boats[sender].Say("Assist   +5",1.15f);
                }
                if(teamRun)ClearRelay(b.id);
                b.score+=points;portPoints[b.id]+=count;
                b.cargo=b.bleed=0;
                b.hp=Min(100,b.hp+count*4);
                bite=1;fx.Pop("bank",b.p+Vector3.up,b.id);
                b.Say(relay?"Relay!   +"+points:count==3?"Full tray!   +40":count==2?"Two served   +20":"Pie served   +10",1.22f);
            }
        }
        void PaintFeeding(float dt){
            // A fish swims in its direction of travel, then turns to greet
            // the nearest loaded pilot. Never put its body through the lens.
            float hide=0,best=50;
            Vector3 want=fishVelocity.normalized;
            foreach(var b in boats){
                if(b.dead>0||b.cargo==0)continue;
                var d=Flat(b.p-goal);
                if(d.magnitude>=best||d.sqrMagnitude<1)continue;
                best=d.magnitude;want=d.normalized;
            }
            if(bite>.32f)want=fishHeading;
            fishHeading=Vector3.RotateTowards(fishHeading,want,dt*6,0).normalized;
            for(int i=0;i<humans;i++){
                var b=boats[Viewer+i];
                var axis=Flat(views[i].cam.transform.position-b.p);
                float t=Clamp01(Vector3.Dot(goal-b.p,axis)/Max(.01f,axis.sqrMagnitude));
                float gap=Dist(goal,b.p+t*axis);
                hide=Max(hide,1-SmoothStep(0,1,(gap-3)/3.7f));
            }
            dive=MoveTowards(dive,hide,dt*9);
            float bob=.22f*Sin(time*4.2f)+.58f*Sin(PI*bite);
            var turn=Quaternion.LookRotation(fishHeading)*Quaternion.Euler(-4*bite,0,4*Sin(time*3.2f));
            course.fish.SetPositionAndRotation(goal+Vector3.up*(bob-9*dive),turn);
            RegattaArt.PoseFish(course.fish.gameObject,time,Max(0,1-Abs(bite-.42f)*2.5f));
            feeding.Paint(this);
        }
    }
}
