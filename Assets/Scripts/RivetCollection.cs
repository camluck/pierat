using UnityEngine;
using static Regatta.RivetFight;
namespace Regatta
{
    // A household shares one collection. Only human drivers earn progress.
    // One counter per award makes every completed round safe to save.
    public sealed partial class RivetDirector
    {
        const string SaveKey="RivetRats.Collection.1";
        static readonly int[] awardRow={3,4,3,1,2,4,2};
        static readonly int[] awardPart={5,3,4,4,6,4,7};
        static readonly int[] goals={1,12,5,3,2,3,1};
        static readonly string[] tasks={
            "Finish a round","Land 12 weapon hits","Use a utility 5 times",
            "Land 3 rams","Launch a rival twice with Flipper",
            "Block 3 hits with Shield","Win a series"
        };
        [System.Serializable] class GarageSave { public int[] progress=new int[goals.Length]; }
        GarageSave book=new GarageSave();
        int awards;
        int shelf=2,preview=-1,shownPreview=-1;
        bool fromPit,sessionOnly;
        bool Browsing=>page==Scene.Parts;
        int Available {
            get{int n=0;for(int row=1;row<catalogue.Length;row++)n+=CountOwned(row);return n;}
        }
        int CountOwned(int row){
            int count=0;
            for(int i=0;i<catalogue[row].Length;i++)if(Owned(row,i))count++;
            return count;
        }
        int UnlockedBuilds=>CountOwned(1)*CountOwned(2)*CountOwned(3)*CountOwned(4);
        static int Award(int row,int part){
            for(int i=0;i<goals.Length;i++)if(awardRow[i]==row&&awardPart[i]==part)return i;
            return -1;
        }
        bool Owned(int row,int part){
            int a=Award(row,part);
            return a<0||book.progress[a]>=goals[a];
        }
        bool Fresh(int row,int part){
            int i=Award(row,part);
            return i>=0&&(awards&(1<<i))!=0;
        }
        string AwardName(int a)=>catalogue[awardRow[a]][awardPart[a]];
        string AwardNames(){
            var names="";
            for(int i=0;i<goals.Length;i++)if((awards&(1<<i))!=0)
                names+=(names.Length==0?"":"   /   ")+AwardName(i).ToUpperInvariant();
            return names;
        }
        int Closest(){
            int best=-1;
            for(int i=0;i<goals.Length;i++){
                if(book.progress[i]>=goals[i])continue;
                if(best<0||book.progress[i]*goals[best]>book.progress[best]*goals[i])best=i;
            }
            return best;
        }
        void ReadBook(){
            if(test)return;
            try{
                var json=PlayerPrefs.GetString(SaveKey,"");
                if(json.Length==0)return;
                var stored=JsonUtility.FromJson<GarageSave>(json);
                if(stored?.progress==null)return;
                for(int i=0;i<Mathf.Min(stored.progress.Length,goals.Length);i++)
                    book.progress[i]=Mathf.Clamp(stored.progress[i],0,goals[i]);
            }catch(System.Exception){sessionOnly=true;}
        }
        void Earn(){
            awards=0;
            int pilots=local?2:1;
            int hits=0,uses=0,rams=0,flips=0,blocks=0;
            for(int j=0;j<pilots;j++){
                var r=sim.rigs[j];
                hits+=r.weaponHits;uses+=r.utilities;rams+=r.rams;
                flips+=r.launches;blocks+=r.blocks;
            }
            int[] delta={1,hits,uses,rams,flips,blocks,IsChampion&&Winner<pilots?1:0};
            bool changed=false;
            for(int i=0;i<goals.Length;i++){
                if(delta[i]<=0||book.progress[i]>=goals[i])continue;
                book.progress[i]=Mathf.Min(goals[i],book.progress[i]+delta[i]);changed=true;
                if(book.progress[i]==goals[i])awards|=1<<i;
            }
            if(test||!changed)return;
            try{
                PlayerPrefs.SetString(SaveKey,JsonUtility.ToJson(book));
                PlayerPrefs.Save();
                sessionOnly=false;
            }catch(System.Exception){sessionOnly=true;}
        }
        int Cycle(int row,int current,int step){
            int n=catalogue[row].Length;
            for(int i=1;i<=n;i++){
                int next=(current+n+i*step)%n;
                if(Owned(row,next))return next;
            }
            return current;
        }
        int Roll(int row,int except=-1){
            int choice=-1,count=0;
            for(int i=0;i<catalogue[row].Length;i++){
                if(i!=except&&Owned(row,i)&&UnityEngine.Random.Range(0,++count)==0)choice=i;
            }
            return choice<0?except:choice;
        }
        int Opener(int row){
            int current=parts[player].Part(row);
            for(int i=0;i<goals.Length;i++)
                if((awards&(1<<i))!=0&&awardRow[i]==row&&awardPart[i]!=current)return awardPart[i];
            return Cycle(row,current,1);
        }
        void Browse(int row,bool pit){
            fromPit=pit;
            shelf=row;preview=shownPreview=-1;
            PageTo(Scene.Parts);
            cursorRow=1+parts[player].Part(row);
        }
        void BackToBuild(){
            int id=player;
            if(fromPit)for(int i=0;i<2;i++)bodies[i].gameObject.SetActive(true);
            PageTo(fromPit?Scene.Refit:Scene.Garage);
            preview=shownPreview=-1;angle=0;
            Rebuild(id);
        }
        Build PreviewBuild(){
            var b=parts[player];
            if(Browsing&&preview>=0)b.Set(shelf,preview);
            return b;
        }
        void TryPreview(int part){
            if(part<0||part>=catalogue[shelf].Length)return;
            preview=part;
            if(shownPreview==preview)return;
            shownPreview=preview;
            Rebuild(player,PreviewBuild());
        }
        void FitPart(int part){
            if(!Owned(shelf,part)){TryPreview(part);return;}
            if(fromPit){
                if(part==parts[player].Part(shelf)){BackToBuild();return;}
                Rebuild(player);
                Refit(shelf,part);
            }else{
                parts[player].Set(shelf,part);
                BackToBuild();
            }
        }

#if UNITY_STANDALONE || UNITY_EDITOR
        internal System.Collections.IEnumerator CheckShop(
            System.Action<string,bool> check,System.Func<string,System.Collections.IEnumerator> capture){
            if(!test)yield break;
            check("Start with 288 combinations",UnlockedBuilds==288&&Available==17);
            var old=parts[0];
            bool safe=true;
            for(int row=0;row<catalogue.Length;row++)
                for(int i=0;i<60;i++)safe&=Owned(row,Roll(row))&&Owned(row,Cycle(row,i%catalogue[row].Length,i%2==0?1:-1));
            check("Shuffle and cycling skip locked parts",safe);
            PageTo(Scene.Collection);
            yield return capture("Challenges");
            Browse(2,false);TryPreview(7);FitPart(7);cursorRow=8;
            check("Preview does not equip a locked part",Browsing&&parts[0].tool==old.tool&&PreviewBuild().tool==7);
            yield return capture("Locked");
            BackToBuild();
            sim.Start(parts[0],parts[1]);sim.winner=1;
            sim.rigs[1].rams=4;sim.rigs[1].blocks=9;
            sim.rigs[0].weaponHits=11;sim.rigs[0].utilities=4;
            Earn();
            check("Finish earns Repair, CPU earns nothing",awards==1&&Owned(3,5)&&!Owned(1,4)&&!Owned(4,4)&&!Owned(3,4));
            var snapshot=JsonUtility.ToJson(book);
            book=JsonUtility.FromJson<GarageSave>(snapshot);
            check("Saved collection restores partial goals",book.progress[1]==11&&book.progress[2]==4&&Owned(3,5));
            PageTo(Scene.Refit);Browse(3,true);FitPart(5);
            check("Equip a new part at the very next pit",page==Scene.Count&&parts[0].mod==5&&sim.rigs[0].mod==5);
            sim.rigs[0].weaponHits=1;sim.rigs[0].utilities=1;
            sim.rigs[0].launches=2;sim.rigs[1].rams=3;sim.rigs[1].blocks=3;
            local=true;wins[1]=3;sim.winner=1;Earn();
            check("Two humans share the full 1200 combinations",UnlockedBuilds==1200&&Available==TotalParts);
            Earn();check("No repeated awards",awards==0);
            book=new GarageSave();local=false;parts[0]=old;parts[1]=new Build(5,1,1,1);NewSeries();
            mouseEdges=3;Read(0,true);mouseEdges=0;var both=Read(0,false);var after=Read(0,false);
            check("Both mouse edges fire once",both.attack&&both.gadget&&!after.attack&&!after.gadget);
        }
#endif
    }
}
