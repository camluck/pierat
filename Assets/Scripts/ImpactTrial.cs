using System;
using System.IO;
using System.Text;
using UnityEngine;
using static Regatta.Course;
using static UnityEngine.Mathf;
using static System.FormattableString;

namespace Regatta
{
    public sealed partial class RaceDirector
    {
        string impactFolder;
        ImpactTrial impactProbe;
        (int mode,int stage,int size,int crew,int humans,float capture,Helm input) beforeImpact;

        // F9 at the title only. No input is borrowed from the regular replay.
        bool ImpactCheck()
        {
            if(impactFolder==null && (page!=Page.Home || testDrive || trialDir!=null || !Input.GetKeyDown(KeyCode.F9)))
                return false;
            try
            {
                if(impactFolder==null)
                {
                    beforeImpact=(mode,stage,size,crewSize,humans,Time.captureDeltaTime,testInput);
                    impactFolder=Directory.CreateDirectory(Path.Combine(Application.persistentDataPath,"Impacts",
                        DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"))).FullName;
                    Time.captureFramerate=60;
                    mode=stage=0;
                    size=crewSize=2; // Both helms are local. Neither hull runs a bot.
                    testDrive=true;
                    testInput=default;
                    StartGame();
                    impactProbe=boats[0].gameObject.AddComponent<ImpactTrial>();
                    impactProbe.Begin(this,impactFolder);
                    SetPage(Page.Run);
                }
                else if(Input.GetKeyDown(KeyCode.Escape) || page!=Page.Run || !impactProbe)
                    EndImpacts("Interrupted");
                else if(impactProbe.Advance()) EndImpacts("Complete");
            }
            catch(Exception ex)
            {
                Debug.LogException(ex);
                if(impactFolder!=null) EndImpacts("Stopped | "+ex.Message);
            }
            return true;
        }

        void EndImpacts(string result)
        {
            string path=impactFolder;
            impactFolder=null;
            Time.captureDeltaTime=beforeImpact.capture;
            testDrive=false;
            testInput=beforeImpact.input;
            if(impactProbe) impactProbe.enabled=false;
            try
            {
                if(impactProbe) impactProbe.Flush(result);
                Debug.Log("Impact trial "+result+" | "+path);
            }
            finally
            {
                impactProbe=null;
                if(page!=Page.Home) Home();
                mode=beforeImpact.mode;
                stage=beforeImpact.stage;
                size=beforeImpact.size;
                crewSize=beforeImpact.crew;
                humans=beforeImpact.humans;
            }
        }
    }

    // Installed on P1 only for the duration of a trial. This observer neither
    // simulates physics itself nor replaces Skiff's production collision code.
    public sealed class ImpactTrial : MonoBehaviour
    {
        enum Scenario { PoweredHeadOn, RearEnd, Sideswipe, BreakerHeadOn, BreakerGraze, IslandGraze, CenterRamp }
        Scenario scenario;
        RaceDirector game;
        Skiff a,b;
        string folder;
        readonly StringBuilder report=new StringBuilder(8192);
        float startTime,firstHit,sampleAt,maxDepth,maxOverlap,lastContact;
        bool captured,coasting,followedUp;
        int encounters,observed,contactSteps;
        Vector3 preA,preB,normal,tangent,contactPosition;
        Peaks peaksA,peaksB;
        float Age => game.time-startTime;
        bool Duel => scenario<=Scenario.Sideswipe;

        struct Peaks
        {
            float low,high,tilt,roll,spin;
            public void Reset(Skiff s)
            {
                low=high=s.p.y;
                tilt=roll=spin=0;
            }
            public void Measure(Skiff s)
            {
                var body=s.rb;
                low=Min(low,s.p.y);
                high=Max(high,s.p.y);
                var up=body.rotation*Vector3.up;
                tilt=Max(tilt,Vector3.Angle(Vector3.up,up));
                roll=Max(roll,Abs(Atan2((body.rotation*Vector3.right).y,up.y)*Rad2Deg));
                spin=Max(spin,body.angularVelocity.magnitude);
            }
            public string Summary(Skiff s)
            {
                float upright=Vector3.Angle(Vector3.up,s.rb.rotation*Vector3.up);
                return Invariant($"P{s.id+1} height=[{low:F3},{high:F3}] peakRoll={roll:F1} peakTilt={tilt:F1} peakSpin={spin:F2} endTilt={upright:F1} endSpin={s.rb.angularVelocity.magnitude:F2} wet={s.wet} hp={s.hp}");
            }
        }

        internal void Begin(RaceDirector director,string path)
        {
            game=director;
            folder=path;
            a=game.boats[0];
            b=game.boats[1];
            report.AppendLine(Invariant($"Archived handling baseline | {Application.unityVersion} | {1/Time.fixedDeltaTime:F0} Hz | Sunstroke Cay"));
            report.AppendLine("Times relative to setup, m, s, kg, degrees, rad/s. Speed is horizontal. Vectors are world x/y/z.");
            report.AppendLine("Depth is deepest negative contact separation. Overlap is sampled from colliders after solving.");
            report.AppendLine("Before = start of impact step. Solver = first contact callback. Follow-up includes game impulses.");
            report.AppendLine("Normal points toward P1. Tangent follows P1 along the surface. For walls and reef hold power for 0.55 s after contact, then coast.");
            report.AppendLine("Rows: t | P1 position velocity speed hp | P2 position velocity speed hp (duels only)");
            Setup(Scenario.PoweredHeadOn);
        }

        static void Place(Skiff hull,Vector3 position,Vector3 direction,float speed,Helm helm)
        {
            hull.Spawn(false);
            position.y=.03f;
            var rotation=Quaternion.LookRotation(direction);
            hull.transform.SetPositionAndRotation(position,rotation);
            hull.rb.position=position;
            hull.rb.rotation=rotation;
            hull.rb.linearVelocity=direction*speed;
            hull.rb.angularVelocity=Vector3.zero;
            hull.rb.WakeUp();
            hull.f=direction;
            hull.speed=speed;
            hull.cmd=helm;
            hull.until=0;
        }

        void Setup(Scenario next)
        {
            scenario=next;
            startTime=game.time;
            firstHit=lastContact=-1;
            sampleAt=maxDepth=maxOverlap=0;
            encounters=contactSteps=0;
            captured=coasting=followedUp=false;
            var cruise=new Helm {gas=1};
            var powered=new Helm {gas=1,boost=true};
            game.testInput=powered;
            var forward=Vector3.forward;
            var lane=V(9,-70);
            if(Duel)
            {
                bool rear=scenario==Scenario.RearEnd;
                bool swipe=scenario==Scenario.Sideswipe;
                Place(a,lane-forward*12,forward,26,game.testInput);
                // An unpowered slower hull in the rear-end case isolates transfer.
                Place(b,lane+V(swipe?2.03f:0,rear?3:12),rear?forward:-forward,
                    rear?8:26,rear?default:powered);
            }
            else
            {
                Vector3 aim,dir;
                if(scenario==Scenario.CenterRamp)
                {
                    aim=V(0,-9*scale);
                    dir=forward;
                    game.testInput=cruise;
                }
                else if(scenario==Scenario.IslandGraze)
                {
                    var island=rocks[1];
                    aim=island.p+Vector3.right*(island.r*.96f);
                    dir=forward;
                }
                else
                {
                    aim=V(0,-radius+1.5f);
                    dir=scenario==Scenario.BreakerGraze ? V(.94f,-.34f).normalized : -forward;
                }
                Place(a,aim-dir*15,dir,scenario==Scenario.CenterRamp?21:26,game.testInput);
                // Park the other view off the line, looking across the strike.
                var watch=aim+V(10,scenario==Scenario.CenterRamp || scenario==Scenario.IslandGraze?-4:12);
                Place(b,watch,(aim-watch).normalized,0,default);
            }
            Physics.SyncTransforms();
            peaksA.Reset(a);
            peaksB.Reset(b);
            report.AppendLine().AppendLine(Invariant($"[{scenario}] gameTime={game.time:F3} P1 boost={game.testInput.boost} P2 gas={b.cmd.gas:F0} boost={b.cmd.boost}"));
            Sample();
        }

        void FixedUpdate()
        {
            if(!game || game.page!=Page.Run) return;
            // Read stability at 120 Hz, even on a two-step render frame.
            peaksA.Measure(a);
            if(Duel) peaksB.Measure(b);
        }

        void OnCollisionEnter(Collision c) => Contact(c,true);
        void OnCollisionStay(Collision c) => Contact(c,false);

        void Contact(Collision c,bool entry)
        {
            if(!isActiveAndEnabled || !game || c.contactCount==0) return;
            if(Duel ? c.rigidbody!=b.rb : c.gameObject.layer!=terrain) return;
            if(entry) encounters++;
            if(Age!=lastContact) contactSteps++;
            lastContact=Age;
            for(int i=0;i<c.contactCount;i++)
            {
                var point=c.GetContact(i);
                maxDepth=Max(maxDepth,-point.separation);
                Collider hull=point.thisCollider,other=point.otherCollider;
                if(!hull || !other) continue;
                var peer=other.attachedRigidbody;
                Vector3 p=peer?peer.position:other.transform.position;
                Quaternion r=peer?peer.rotation:other.transform.rotation;
                if(Physics.ComputePenetration(hull,a.rb.position,a.rb.rotation,other,p,r,out _,out float depth))
                    maxOverlap=Max(maxOverlap,depth);
            }
            if(firstHit>=0) return;
            firstHit=Age;
            observed++;
            var hit=c.GetContact(0);
            normal=hit.normal;
            contactPosition=a.p;
            // Skiff records the incoming velocities before integrating forces.
            // Keep this baseline fixed across all subsequent contacts.
            preA=a.incoming;
            preB=b.incoming;
            tangent=Vector3.Cross(Vector3.up,normal).normalized;
            if(Vector3.Dot(preA,tangent)<0) tangent=-tangent;
            float closing=Abs(Vector3.Dot(c.relativeVelocity,normal));
            report.AppendLine(Invariant($"first={firstHit:F4} other={c.gameObject.name} point={hit.point:F3} normal={normal:F3} closing={closing:F3} impulse={c.impulse.magnitude:F2} N.s"));
            Speeds("before",preA,preB);
            Speeds("solver",a.rb.linearVelocity,b.rb.linearVelocity);
            if(scenario!=Scenario.CenterRamp && (Flat(preA).magnitude<23 ||
               (Duel && scenario!=Scenario.RearEnd && Flat(preB).magnitude<23)))
                report.AppendLine("CHECK | powered approach below 23 m/s");
        }

        void Speeds(string label,Vector3 va,Vector3 vb)
        {
            report.Append(Invariant($"{label} P1={Flat(va).magnitude:F3} v={va:F3} normal={Vector3.Dot(va,normal):F3} tangent={Vector3.Dot(va,tangent):F3}"));
            if(Duel)
            {
                float transfer=Vector3.Dot(vb-preB,-normal);
                report.Append(Invariant($" P2={Flat(vb).magnitude:F3} v={vb:F3} normal={Vector3.Dot(vb,normal):F3} tangent={Vector3.Dot(vb,tangent):F3} P2 gain along impact={transfer:F3} m/s"));
            }
            report.AppendLine();
        }

        static string Row(Skiff s)
        {
            var v=s.rb.linearVelocity;
            return Invariant($"{s.p:F2} {v:F2} {Flat(v).magnitude:F2} {s.hp}");
        }

        void Sample()
        {
            report.Append(Invariant($"{Age:F3} | ")).Append(Row(a));
            if(Duel) report.Append(" | ").Append(Row(b));
            report.AppendLine();
            sampleAt+=.1f;
        }

        internal bool Advance()
        {
            if(Age+.0001f>=sampleAt) Sample();
            if(firstHit>=0)
            {
                float since=Age-firstHit;
                if(!followedUp && since>=.1f)
                {
                    Speeds(Invariant($"after +{since:F3}s"),a.rb.linearVelocity,b.rb.linearVelocity);
                    followedUp=true;
                }
                if(!coasting && scenario!=Scenario.CenterRamp && since>=(Duel?0:.55f))
                {
                    if(!Duel)
                    {
                        Speeds(Invariant($"held power +{since:F3}s"),a.rb.linearVelocity,b.rb.linearVelocity);
                        var travel=a.p-contactPosition;
                        float clearance=radius-Flat(a.p).magnitude;
                        report.AppendLine(Invariant($"travel away={Vector3.Dot(travel,normal):F2} along={Vector3.Dot(travel,tangent):F2} center inside boundary={clearance:F2}"));
                    }
                    game.testInput=b.cmd=default;
                    coasting=true;
                }
                if(!captured && (scenario==Scenario.PoweredHeadOn || scenario==Scenario.Sideswipe ||
                    scenario==Scenario.BreakerGraze || scenario==Scenario.CenterRamp) &&
                    since>=(scenario==Scenario.CenterRamp?.48f:.05f))
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder,scenario+".png"));
                    report.AppendLine(Invariant($"frame {scenario} at {Age:F3}"));
                    captured=true;
                }
            }
            if(Age<(scenario==Scenario.CenterRamp?2.45f:1.95f)) return false;
            if(firstHit<0) report.AppendLine("NO CONTACT");
            report.AppendLine(Invariant($"entries={encounters} contactTime={contactSteps*Time.fixedDeltaTime:F4} lastContact={lastContact:F4} depth={maxDepth:F4} overlap={maxOverlap:F4}"));
            report.AppendLine(peaksA.Summary(a));
            if(Duel) report.AppendLine(peaksB.Summary(b));
            Flush(null);
            if(scenario==Scenario.CenterRamp) return true;
            Setup(scenario+1);
            return false;
        }

        internal void Flush(string result)
        {
            if(result!=null) report.AppendLine(Invariant($"{result} | observed collisions in {observed}/7 setups"));
            File.AppendAllText(Path.Combine(folder,"impacts.txt"),report.ToString());
            report.Clear();
        }
    }
}
