using System;
using System.IO;
using UnityEngine;
using static Regatta.Course;
using static System.FormattableString;

namespace Regatta
{
    public sealed partial class RaceDirector
    {
        const int TrialRail=-1;
        string railFolder;
        int railShots;
        float railCatch,railJump,railAir,railLanding,railPeak,railHeight,releaseHeight,nextRailSample;
        (int mode,int stage,int crew,int humans,bool hints,float capture,Helm input) beforeRail;

        // F7 from the title. The initial position and velocity are the only
        // setup overrides. Skiff must catch the rail and launch on its own.
        bool RailCheck()
        {
            if(railFolder==null && (page!=Page.Home || testDrive || !Input.GetKeyDown(KeyCode.F7)))
                return false;
            try
            {
                if(railFolder==null) BeginRailTrial();
                else if(Input.GetKeyDown(KeyCode.Escape) || page!=Page.Run) EndRailTrial("Interrupted");
                else RideRail();
            }
            catch(Exception e)
            {
                Debug.LogException(e);
                if(railFolder!=null) EndRailTrial("Stopped | "+e.Message);
            }
            return true;
        }

        void BeginRailTrial()
        {
            beforeRail=(mode,stage,crewSize,humans,hints,Time.captureDeltaTime,testInput);
            railFolder=Directory.CreateDirectory(Path.Combine(Application.persistentDataPath,"Rails",
                DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"))).FullName;
            Time.captureFramerate=60;
            testDrive=true;
            testInput=new Helm {gas=1};
            mode=3; stage=0; crewSize=1; hints=false;
            railCatch=railJump=railAir=railLanding=-1;
            railPeak=railHeight=releaseHeight=nextRailSample=0;
            railShots=0;
            StartGame();
            var b=boats[0];
            Vector3 heading=Flat(Tangent(0,TrialRail)).normalized;
            Vector3 start=Flat(Rail(0,TrialRail))-heading*21.5f+Vector3.up*.05f;
            Quaternion rotation=Quaternion.LookRotation(heading);
            b.transform.SetPositionAndRotation(start,rotation);
            b.rb.position=start;
            b.rb.rotation=rotation;
            b.rb.linearVelocity=heading*21;
            b.f=heading;
            b.speed=21;
            b.snap=true;
            Physics.SyncTransforms();
            RailNote(Invariant($"Sunstroke Cay | {Screen.width}x{Screen.height} | simulation {1/Time.fixedDeltaTime:F0} Hz | 60 fps capture"));
            RailNote("t(s) position(m) speed(m/s) vertical(m/s) rail wet");
            SetPage(Page.Run);
        }

        void RideRail()
        {
            var b=boats[0];
            Vector3 velocity=b.rb.linearVelocity;
            float u=(TrialRail*b.p.z/scale+30)/60f;
            if(time>=nextRailSample)
            {
                RailNote(Invariant($"{time:F3} {b.p:F2} {Flat(velocity).magnitude:F2} {velocity.y:F2} {b.rail} {b.wet}"));
                nextRailSample+=.25f;
            }
            if(railShots==0 && Dist(b.p,Rail(0,TrialRail))<=5.5f)
                RailFrame("01-entry",0);

            if(b.rail==TrialRail)
            {
                if(railCatch<0)
                {
                    railCatch=time;
                    RailNote(Invariant($"Caught at {time:F3}s | velocity alignment {Vector3.Dot(velocity.normalized,Tangent(u,TrialRail)):F3}"));
                }
                railHeight=Mathf.Max(railHeight,b.p.y);
                if(railShots==1 && u>=.485f) RailFrame("02-grind",u);
                // Use the inward slope just past the apex. The boat still has
                // altitude for a high jump and its momentum clears the wall.
                if(railJump<0 && u>=.59f)
                {
                    railJump=time;
                    releaseHeight=b.p.y;
                    testInput.jump=true;
                    RailNote(Invariant($"Jump requested at {time:F3}s | u={u:F3} | height {b.p.y:F2}m"));
                }
            }
            else if(railJump>=0)
            {
                if(railAir<0)
                {
                    railAir=time;
                    RailNote(Invariant($"Released at {time:F3}s | velocity {velocity:F2}"));
                }
                railPeak=Mathf.Max(railPeak,b.p.y);
                if(railShots==2 && time-railAir>=.34f && !b.wet)
                    RailFrame("03-pop",u);
                if(railLanding<0 && time-railAir>.45f && b.wet && b.p.y<.5f)
                {
                    railLanding=time;
                    RailNote(Invariant($"Splashdown at {time:F3}s | airtime {time-railAir:F3}s"));
                }
                if(railLanding>=0 && railShots==3 && time-railLanding>=.067f)
                    RailFrame("04-landing",u);
            }
            if(railShots==4 && time-railLanding>=.4f)
            {
                bool clear=railPeak>releaseHeight+1 && b.wet && b.rail==0 && b.dead<=0;
                EndRailTrial(clear?"Complete":"Check launch height or landing");
            }
            else if(time>=5.98f)
                EndRailTrial(railCatch<0?"Missed entry":railJump<0?"Lost rail before crest":"Incomplete landing");
        }

        void RailFrame(string name,float u)
        {
            var b=boats[0];
            var aim=Flat(Tangent(Mathf.Clamp01(u),TrialRail)).normalized;
            var lens=Flat(views[0].cam.transform.forward).normalized;
            ScreenCapture.CaptureScreenshot(Path.Combine(railFolder,name+".png"),1);
            RailNote(Invariant($"{name} {time:F3}s | height {b.p.y:F2}m | bow vs rail {Vector3.Angle(b.f,aim):F1} deg | camera vs bow {Vector3.Angle(lens,b.f):F1} deg"));
            railShots++;
        }

        void RailNote(string line) => File.AppendAllText(Path.Combine(railFolder,"rail.txt"),line+"\n");

        void EndRailTrial(string result)
        {
            string path=railFolder;
            try
            {
                RailNote(Invariant($"{result} | peak on rail {railHeight:F2}m | peak in air {railPeak:F2}m | {railShots}/4 frame requests"));
            }
            finally
            {
                railFolder=null;
                Time.captureDeltaTime=beforeRail.capture;
                testDrive=false;
                testInput=beforeRail.input;
                mode=beforeRail.mode;
                stage=beforeRail.stage;
                crewSize=beforeRail.crew;
                humans=beforeRail.humans;
                hints=beforeRail.hints;
                if(page!=Page.Home) Home();
                Debug.Log("Rail trial | "+result+" | "+path);
            }
        }
    }
}
