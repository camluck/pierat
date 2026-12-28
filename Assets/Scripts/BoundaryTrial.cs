using System;
using System.IO;
using UnityEngine;
using static Regatta.Course;

namespace Regatta
{
    public sealed partial class RaceDirector
    {
        string boundaryFolder;
        BoundaryTrial wallContact;
        int boundaryFrame;
        float boundaryExit;
        Vector3 returnHeading;
        (int mode,int stage,int size,int crew,int humans,bool hints,float capture,Helm input) beforeBoundary;

        // F10 from the title runs both approaches. Escape restores the title
        // and every setting borrowed by the test, including the capture clock.
        bool BoundaryCheck()
        {
            if(boundaryFolder==null && (page!=Page.Home || testDrive || !Input.GetKeyDown(KeyCode.F10)))
                return false;
            try
            {
                if(boundaryFolder==null)
                {
                    beforeBoundary=(mode,stage,size,crewSize,humans,hints,Time.captureDeltaTime,testInput);
                    boundaryFolder=Directory.CreateDirectory(Path.Combine(Application.persistentDataPath,"Boundary",
                        DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"))).FullName;
                    Time.captureFramerate=60;
                    testDrive=true;
                    hints=false;
                    mode=3;
                    crewSize=1;
                    BoundaryNote($"Native view {Screen.width}x{Screen.height} | clearance from boat center, metres | speed m/s");
                    BeginBoundary(0);
                }
                else if(Input.GetKeyDown(KeyCode.Escape) || page!=Page.Run || !wallContact)
                    EndBoundary("Interrupted");
                else if(BoundaryStep())
                {
                    if(stage==0) BeginBoundary(1);
                    else EndBoundary("Finished");
                }
            }
            catch(Exception e)
            {
                Debug.LogException(e);
                if(boundaryFolder!=null) EndBoundary("Stopped | "+e.Message);
            }
            return true;
        }

        void BeginBoundary(int arena)
        {
            stage=arena;
            StartGame();
            var boat=boats[0];
            // Approach the open south arc on the cay and the northeast arc
            // in the tub. Only the launch pose is set. All travel uses Helm.
            float bearing=stage==0?180:39;
            float side=stage==0?-1:1;
            Vector3 heading=Dir(bearing+side*26);
            Vector3 start=Dir(bearing)*(radius-2)-heading*76+Vector3.up*.06f;
            Quaternion rotation=Quaternion.LookRotation(heading);
            boat.transform.SetPositionAndRotation(start,rotation);
            boat.rb.position=start;
            boat.rb.rotation=rotation;
            boat.f=heading;
            boat.snap=true;
            returnHeading=Dir(bearing+side*116);
            wallContact=boat.gameObject.AddComponent<BoundaryTrial>();
            wallContact.director=this;
            Physics.SyncTransforms();
            testInput=new Helm {gas=1};
            boundaryFrame=0;
            boundaryExit=0;
            SetPage(Page.Run);
        }

        bool BoundaryStep()
        {
            var pilot=boats[0];
            float gap=radius-Flat(pilot.p).magnitude;
            if(wallContact.at<0)
            {
                if(boundaryFrame==0 && gap<=45) BoundaryFrame("01-far",gap);
                else if(boundaryFrame==1 && gap<=18) BoundaryFrame("02-near",gap);
                testInput.boost=gap<29;
            }
            else
            {
                float since=time-wallContact.at;
                testInput.boost=false;
                if(boundaryFrame==2 && since>=.025f)
                {
                    BoundaryNote(FormattableString.Invariant($"contact t={wallContact.at:F3} point={wallContact.point:F2} closing={wallContact.closing:F2}"));
                    BoundaryFrame("03-impact",gap);
                }
                if(since>.06f)
                {
                    float error=Vector3.SignedAngle(pilot.f,returnHeading,Vector3.up);
                    testInput.turn=Mathf.Clamp(error/28,-1,1);
                }
                if(boundaryFrame==3 && since>=1.05f)
                {
                    BoundaryFrame("04-redirect",gap);
                    boundaryExit=time+.35f;
                }
            }
            if(boundaryFrame==4 && time>=boundaryExit) return true;
            if(time<6.7f) return false;
            BoundaryNote($"CHECK | {BoundaryName} timed out after {boundaryFrame}/4 frames");
            return true;
        }

        string BoundaryName => stage==0?"Cay":"Bath";
        void BoundaryFrame(string suffix,float gap)
        {
            var pilot=boats[0];
            string name=BoundaryName+"-"+suffix;
            ScreenCapture.CaptureScreenshot(Path.Combine(boundaryFolder,name+".png"),1);
            BoundaryNote(FormattableString.Invariant($"{name} t={time:F3} clearance={gap:F2} speed={Flat(pilot.rb.linearVelocity).magnitude:F2} p={pilot.p:F2} heading={pilot.f:F2}"));
            boundaryFrame++;
        }

        void BoundaryNote(string line) => File.AppendAllText(Path.Combine(boundaryFolder,"boundary.txt"),line+"\n");

        void EndBoundary(string result)
        {
            string path=boundaryFolder;
            try { BoundaryNote(result); }
            finally
            {
                boundaryFolder=null;
                wallContact=null;
                Time.captureDeltaTime=beforeBoundary.capture;
                testDrive=false;
                testInput=beforeBoundary.input;
                mode=beforeBoundary.mode;
                stage=beforeBoundary.stage;
                size=beforeBoundary.size;
                humans=beforeBoundary.humans;
                crewSize=beforeBoundary.crew;
                hints=beforeBoundary.hints;
                if(page!=Page.Home) Home();
                Debug.Log("Boundary views | "+result+" | "+path);
            }
        }
    }

    // Record the actual first wall contact at fixed-step resolution. The
    // observer lives only on the test boat and never edits its motion.
    public sealed class BoundaryTrial : MonoBehaviour
    {
        internal RaceDirector director;
        internal float at=-1,closing;
        internal Vector3 point;

        void OnCollisionEnter(Collision collision)
        {
            if(at>=0 || !director || collision.contactCount==0 || collision.gameObject.name!="Breakwater") return;
            var hit=collision.GetContact(0);
            at=director.time;
            point=hit.point;
            closing=Mathf.Abs(Vector3.Dot(collision.relativeVelocity,hit.normal));
        }
    }
}
