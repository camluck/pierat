#if UNITY_STANDALONE || UNITY_EDITOR
using System.Collections;
using UnityEngine;
using static Regatta.Course;
using static UnityEngine.Mathf;
namespace Regatta
{
    public sealed partial class BroadsideTrial
    {
        IEnumerator CarveTrial(){
            g.Home();g.rule=RaceDirector.FreeRule;
            StartRound(4,8,2);
            var a=g.boats[0];
            Check("free ride strips opponents and pickups",g.freeRide&&g.boats.Length==1&&g.humans==1&&g.course.items.Count==0&&a.cargo==0&&!g.course.fish.gameObject.activeSelf);
            g.left=.01f;
            g.testInput=new Helm{gas=1};
            yield return new WaitForSeconds(.8f);
            var cruise=a.speed;
            Check("free ride no horn and fast plane",g.page==Page.Run&&cruise>20);
            yield return Frame("FreeRide");
            var before=a.f;
            g.testInput=new Helm{gas=1,turn=1};
            yield return new WaitForSeconds(.45f);
            float turn=Vector3.Angle(before,a.f);
            Record($"CARVE cruise={cruise:F2} turn={turn:F1} speed={a.speed:F2}");
            Check("powered carve retains pace",turn>55&&turn<99&&a.speed>cruise*.84f);
            g.testInput=new Helm{gas=1,turn=1,slide=true};
            yield return new WaitForSeconds(.56f);
            var angle=Vector3.Angle(Flat(a.velocity),a.f);
            float entering=a.speed,charge=a.charge;
            yield return Frame("Drift");
            g.testInput=new Helm{gas=1};
            yield return new WaitForSeconds(.14f);
            Record($"DRIFT angle={angle:F2} charge={charge:F2} speed={entering:F2} exit={a.speed:F2}");
            Check("release converts a charged drift to forward thrust",angle>22&&charge>.42f&&a.speed>entering+3&&a.surge>0);
            a.Spawn(false);
            g.testInput=new Helm{gas=1,boost=true};
            yield return new WaitForSeconds(1);
            float fov=g.views[0].cam.fieldOfView;
            Record($"BOOST speed={a.speed:F2} FOV={fov:F2}");
            Check("unlimited jet and dynamic lens",a.fuel==100&&a.speed>33&&fov>60&&fov<70);
            g.testInput=new Helm{gas=1,jump=true};
            yield return new WaitForSeconds(.24f);
            var air=a.p.y;
            g.testInput=new Helm{gas=1,turn=1,jump=true};
            yield return new WaitForSeconds(.11f);
            bool dodge=a.dodging&&!a.canDodge;
            g.testInput=new Helm{gas=1};float minY=1,maxY=0;
            for(int k=0;k<78;k++){
                var eye=g.views[0].cam;
                var q=eye.WorldToViewportPoint(a.p+Vector3.up);
                minY=Min(minY,q.y);maxY=Max(maxY,q.y);
                yield return null;
            }
            Record($"AIR y={air:F2} camera={minY:F2}..{maxY:F2} wet={a.wet} speed={a.speed:F1}");
            Check("air dodge, recovery and steady framing",air>1&&dodge&&a.wet&&minY>.14f&&maxY<.84f);
            a.Spawn(false);
            Place(a,V(0,-199,.05f),Vector3.back);
            a.rb.linearVelocity=Vector3.back*30;
            g.testInput=new Helm{gas=1};
            yield return new WaitForSeconds(.28f);
            g.testInput=new Helm{gas=1,jump=true,turn=1};
            yield return new WaitForSeconds(.21f);
            Record($"KICK z={a.p.z:F2} speed={a.velocity.z:F1} height={a.p.y:F2}");
            Check("rim kick redirects a wall hit",a.p.z> -205&&a.velocity.z>6&&a.p.y>1);
            g.testInput=default;
            a.Spawn(false);Place(a,V(0,-201,.05f),Vector3.back);
            a.rb.linearVelocity=Vector3.back*29;
            g.testInput=new Helm{gas=1,boost=true};
            yield return new WaitForSeconds(1.65f);
            Record($"WALL pos={a.p} speed={a.speed:F1}");
            Check("square throttle hit escapes the wall",a.speed>11&&Flat(a.p).magnitude<radius&&Abs(a.p.x)>6);
            g.Home();yield return null;g.rule=0;
            StartRound(4);
            a=g.boats[0];var b=g.boats[1];
            void Pair(float gap, Vector3 heading,float pace,float other){
                Place(a,V(0,-70-gap*.5f,.05f),Vector3.forward);Place(b,V(0,-70+gap*.5f,.05f),heading);
                a.rb.linearVelocity=a.f*pace;b.rb.linearVelocity=b.f*other;
            }
            Pair(16,Vector3.back,26,26);
            yield return new WaitForSeconds(.64f);
            Record($"RAM hp={a.hp}/{b.hp} gap={Dist(a.p,b.p):F1} hits={a.hits}/{b.hits}");
            Check("head on collision separates and scores once",a.hp<100&&a.hp==b.hp&&a.hits==1&&b.hits==1&&Dist(a.p,b.p)>5);
            yield return new WaitForSeconds(.45f);
            a.Spawn(false);b.Spawn(false);
            Pair(9,Vector3.forward,27,6);
            yield return new WaitForSeconds(.52f);
            Check("rear impact charges only the driver behind",a.hp==100&&b.hp<100);
            yield return new WaitForSeconds(.46f);
            a.Spawn(false);b.Spawn(false);
            Pair(4.3f,Vector3.back,0,0);g.testInput=b.cmd=new Helm{gas=1};
            yield return new WaitForSeconds(1.35f);
            Record($"PIN gap={Dist(a.p,b.p):F1} hp={a.hp}/{b.hp}");
            Check("powered bow lock breaks without repeated damage",Dist(a.p,b.p)>5&&a.hp==100&&b.hp==100);
            g.Home();yield return null;
        }
    }
}
#endif
