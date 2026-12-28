using System;
using System.IO;
using UnityEngine;
using static Regatta.Course;
using static System.FormattableString;

namespace Regatta
{
    public sealed partial class RaceDirector
    {
        const float SwirlZ=-78f;
        string jetFolder;
        float jetAt,jetEnded,jetBefore,jetBaseline,jetPeak,jetHalf,jetRecovered,jetSample;
        int jetFrames;
        (int mode,int stage,int crew,int humans,bool hints,float capture,Helm input) beforeJet;

        // F6 from the title. Keep the ordinary spawn and use throttle only.
        // Neither the current nor the pilot's boost button is set by the test.
        bool JetCheck()
        {
            if(jetFolder==null && (page!=Page.Home || testDrive || !Input.GetKeyDown(KeyCode.F6)))
                return false;
            try
            {
                if(jetFolder==null)
                {
                    beforeJet=(mode,stage,crewSize,humans,hints,Time.captureDeltaTime,testInput);
                    jetFolder=Directory.CreateDirectory(Path.Combine(Application.persistentDataPath,"Jets",
                        DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"))).FullName;
                    jetAt=jetEnded=jetHalf=jetRecovered=-1;
                    jetSample=jetBefore=jetBaseline=jetPeak=0;
                    jetFrames=0;
                    Time.captureFramerate=60;
                    mode=3; stage=0; crewSize=1; hints=false;
                    testDrive=true;
                    testInput=new Helm {gas=1};
                    StartGame();
                    SetPage(Page.Run);
                    JetNote(Invariant($"Sunstroke Cay | swirl (0, -78) | throttle only | {Screen.width}x{Screen.height} | 60 fps"));
                    JetNote("t(s) x y z speed(m/s) currentTime(s) currents boostInput boostActive fuel wet");
                }
                else if(Input.GetKeyDown(KeyCode.Escape) || page!=Page.Run) EndJet("Interrupted");
                else JetStep();
            }
            catch(Exception e)
            {
                Debug.LogException(e);
                if(jetFolder!=null) EndJet("Stopped | "+e.Message);
            }
            return true;
        }

        void JetStep()
        {
            Skiff b=boats[0];
            float speed=Flat(b.rb.linearVelocity).magnitude;
            if(time+.0001f>=jetSample)
            {
                JetNote(Invariant($"{time:F3} {b.p.x:F2} {b.p.y:F2} {b.p.z:F2} {speed:F2} {b.currentTime:F3} {b.currents} {testInput.boost} {b.boost} {b.fuel:F1} {b.wet}"));
                jetSample+=.1f;
            }
            if(jetFrames==0 && SwirlZ-b.p.z<=14)
            {
                jetBaseline=speed;
                JetFrame("01-approach",b,speed);
            }
            if(jetAt<0)
            {
                if(b.currents>0 || b.currentTime>0)
                {
                    jetAt=time;
                    JetNote(Invariant($"Trigger t={time:F3}s z={b.p.z:F2} | previous frame {jetBefore:F2} m/s | first burst frame {speed:F2} m/s | remaining {b.currentTime:F3}s"));
                }
                else jetBefore=speed;
            }
            if(jetAt>=0)
            {
                if(b.currentTime>0) jetPeak=Mathf.Max(jetPeak,speed);
                else if(jetEnded<0)
                {
                    jetEnded=time;
                    JetNote(Invariant($"Timer expired t={time:F3}s | observed duration {time-jetAt:F3}s | speed {speed:F2} m/s"));
                }
                if(jetFrames==1 && (time-jetAt>=.14f || b.currentTime<=.05f))
                    JetFrame("02-burst",b,speed);
                if(jetHalf<0 && time-jetAt>=.4999f)
                {
                    jetHalf=speed;
                    JetFrame("03-half-second",b,speed);
                }
                if(jetRecovered<0 && jetEnded>=0 && time-jetEnded>=.4999f)
                {
                    jetRecovered=speed;
                    JetFrame("04-recovery",b,speed);
                }
            }
            if(time<3.8999f) return;
            JetNote(Invariant($"m/s | approach {jetBaseline:F2} | before {jetBefore:F2} | peak {jetPeak:F2} | +0.5s from trigger {jetHalf:F2} | +0.5s from expiry {jetRecovered:F2} | final {speed:F2} | count {b.currents} | remaining {b.currentTime:F3}s"));
            bool ok=b.currents==1 && jetPeak>jetBefore && jetRecovered>=0 && speed<jetPeak && jetFrames==4;
            EndJet(ok?"Complete":"Check trigger, speed or recovery timing");
        }

        void JetFrame(string name,Skiff b,float speed)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(jetFolder,name+".png"),1);
            jetFrames++;
            JetNote(Invariant($"{name} t={time:F3}s z={b.p.z:F2} speed={speed:F2} m/s remaining={b.currentTime:F3}s"));
        }

        void JetNote(string line) => File.AppendAllText(Path.Combine(jetFolder,"jets.txt"),line+"\n");

        void EndJet(string result)
        {
            string path=jetFolder;
            try { JetNote(result); }
            finally
            {
                jetFolder=null;
                Time.captureDeltaTime=beforeJet.capture;
                testDrive=false;
                testInput=beforeJet.input;
                mode=beforeJet.mode;
                stage=beforeJet.stage;
                crewSize=beforeJet.crew;
                humans=beforeJet.humans;
                hints=beforeJet.hints;
                if(page!=Page.Home) Home();
                Debug.Log("Swirl trial | "+result+" | "+path);
            }
        }
    }
}
