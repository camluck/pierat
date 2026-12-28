using UnityEngine;
using System.IO;
using System;

namespace Regatta
{
    public sealed partial class RaceDirector
    {
        // Optional local QA replay. F8 on the title screen starts a run.
        // This drives the same helm as a player. No positions or scores are edited.
        string trialDir;
        int trialStep;
        float sampleAt;
        bool corner;
        float previousCapture;
        bool trialJump,trialRoll;
        void WriteFrame(string key){
            ScreenCapture.CaptureScreenshot(Path.Combine(trialDir,key+".png"));
        }
        void Note(string s)=>File.AppendAllText(Path.Combine(trialDir,"trial.txt"),s+"\n");
        bool TrialUpdate(){
            if(trialDir==null){
                if(page!=Page.Home||!Input.GetKeyDown(KeyCode.F8))return false;
                string parent=Application.persistentDataPath;
                #if UNITY_STANDALONE_OSX && !UNITY_EDITOR
                var folder=Directory.GetParent(Application.dataPath);
                if(folder.Name=="Contents"&&folder.Parent.Parent.Name=="Builds")
                    parent=folder.Parent.Parent.FullName;
                #endif
                trialDir=Directory.CreateDirectory(Path.Combine(parent,"Trials",DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"))).FullName;
                previousCapture=Time.captureDeltaTime;Time.captureFramerate=60;
                trialStep=0;sampleAt=0;trialJump=trialRoll=false;
                corner=false;testDrive=true;testInput=new Helm{gas=1};
                mode=0;crewSize=1;size=4;stage=0;
                Note("sec x y z speed cargo served hull wet canDodge");WriteFrame("Title");
                return true;
            }
            if(Input.GetKeyDown(KeyCode.Escape)){StopTrial();return true;}
            if(page==Page.Home){SetPage(Page.Setup);WriteFrame("Setup");return true;}
            if(page==Page.Setup){SetPage(Page.Help);WriteFrame("Guide");return true;}
            if(page==Page.Help){StartGame();return true;}
            if(page==Page.Grid){
                if(countdown<1.55f&&trialStep==0){WriteFrame("Grid");trialStep++;}
                countdown-=Time.unscaledDeltaTime;
                if(countdown<=0)SetPage(Page.Run);
                return true;
            }
            var b=boats[0];
            if(time>=sampleAt){
                var c=views[0].cam;
                var point=c.WorldToViewportPoint(b.transform.position);
                var offset=c.transform.position-b.transform.position;
                File.AppendAllText(Path.Combine(trialDir,"camera.txt"),FormattableString.Invariant($"{time:F3} {c.fieldOfView:F1} {offset.y:F2} {Course.Flat(offset).magnitude:F2} {c.transform.eulerAngles.x:F1} {point.x:F3} {point.y:F3}\n"));
                var p=b.p;
                Note(FormattableString.Invariant($"{time:F3} {p.x:F2} {p.y:F2} {p.z:F2} {b.speed:F2} {b.cargo} {b.score} {b.hp} {b.wet} {b.canDodge}"));sampleAt+=.1f;
            }
            if(trialStep==1&&time>=.80f){WriteFrame("Cay");trialStep++;}
            if(trialStep==2&&time>=2.36f){WriteFrame("Approach");trialStep++;}
            if(trialStep==3&&time>=3.55f){WriteFrame("Launch");trialStep++;}
            if(trialStep==4&&(b.score>0||time>=6.92f)){WriteFrame("Delivery");trialStep++;}
            if(time>=5.97f&&time<7.19f)testInput.turn=-1;
            if(time>=6.67f&&!corner){WriteFrame("Cutback");corner=true;}
            if(time>=7.19f&&!trialJump){trialJump=true;testInput.turn=0;testInput.jump=true;}
            if(time>=7.46f&&!trialRoll){trialRoll=true;testInput.jump=true;}
            if(trialStep==5&&time>=7.68f){WriteFrame("Flip");trialStep++;}
            if(trialStep==6&&time>=9.63f){
                Note("Brawl score "+b.score+" | after landing "+b.wet);
                mode=2;stage=1;size=8;crewSize=2;StartGame();trialStep++;countdown=.45f;testInput=new Helm{gas=1,boost=true};
            }
            if(trialStep==7&&time>=1.4f){WriteFrame("Tub");trialStep++;}
            if(trialStep==8&&time>=2.65f){
                Note("Split circuit | pilots "+humans+" | fleet "+boats.Length+" | gate count "+b.passed);
                SetPage(Page.Pause);trialStep++;
                WriteFrame("Pause");
            }else if(trialStep==9){
                countdown+=Time.unscaledDeltaTime;
                if(countdown>.42f){SetPage(Page.Results);WriteFrame("Results");trialStep++;}
            }else if(trialStep==10){
                StopTrial();
            }
            return true;
        }
        void StopTrial(){
            Time.captureDeltaTime=previousCapture;testDrive=false;trialDir=null;testInput=default;
            crewSize=1;mode=0;size=4;stage=0;Home();
        }
    }
}
