using UnityEngine;
using static UnityEngine.Mathf;
using static Regatta.Course;

namespace Regatta
{
    internal sealed partial class PortArt
    {
        Transform crown;
        Mesh[] teamRings, pennants;
        MeshFilter[] standards;

        // One local-space model per crew colour. Both entrances change hands
        // together. A flag floats over each approach, outside the tunnel roof.
        public void BeginParty(RaceDirector g){
            if(g.rule==1){
                crown=Put(Crown(),Vector3.zero,Quaternion.identity).transform;
                crown.gameObject.SetActive(false);
                return;
            }
            teamRings=new Mesh[g.boats.Length];
            pennants=new Mesh[g.boats.Length+1];
            foreach(var b in g.boats){
                teamRings[b.id]=Hoop(b.color,Navy,Milk,false);
                pennants[b.id]=Pennant(b.color,true);
            }
            var neutral=pennants[g.boats.Length]=Pennant(Aqua,false);
            standards=new MeshFilter[8];
            for(int i=0;i<8;i++){
                var centre=SeaLanes.Cuts[i/2];
                var axis=SeaLanes.Along(centre)*(i%2==0?1:-1);
                standards[i]=Put(neutral,centre+axis*14+Vector3.up*12,Quaternion.LookRotation(axis));
            }
        }
        Mesh Pennant(Color32 silk,bool claimed){
            var u=Vector3.up;
            Vector3 P(float x,float y,float depth=0)=>new Vector3(x,y,depth);
            void Face(float w,float top,float foot,float d,Color32 ink){
                for(int s=-1;s<=1;s+=2){
                    Quad(P(0,top,d),P(w*s,top,d),P(w*s,foot+.95f,d),P(0,foot,d),ink,u);
                }
            }
            Face(3,1.55f,-2.36f,0,Navy);
            for(int side=-1;side<=1;side+=2){
                Face(2.8f,1.36f,-2.1f,side*.02f,claimed?silk:Ocean);
                Face(2.8f,-.06f,-1.73f,side*.04f,Navy);
                Face(2.8f,1.36f,-1.38f,side*.06f,silk);
                float z=side*.08f;
                Quad(P(-.96f,.39f,z),P(0,1.21f,z),P(.96f,.39f,z),P(0,-.46f,z),Navy,u);
                if(claimed)Quad(P(-.56f,.39f,z*1.25f),P(0,.87f,z*1.25f),P(.56f,.39f,z*1.25f),P(0,-.09f,z*1.25f),Milk,u);
            }
            return Finish("Port standard");
        }
        Mesh Crown(){
            var up=Vector3.up;
            for(int j=0;j<12;j++){
                var a=Dir(j*30);var b=Dir(j*30+30);
                bool rising=j%2==0;
                Vector3 L(Vector3 p,float r,float y)=>p*r+up*y;
                void Rim(float r,float y,float r2,float y2,Color32 ink){
                    Quad(L(a,r,y),L(b,r,y),L(b,r2,y2),L(a,r2,y2),ink,up);
                }
                Rim(.94f,0,1,.09f,Navy);
                Rim(1,.09f,1,.24f,Orange);
                Rim(1,.24f,.95f,.30f,Milk);
                Rim(.95f,.30f,1,.68f,Yellow);
                var left=L(a,rising?1:1.31f,rising?.68f:1.47f);
                var right=L(b,rising?1.31f:1,rising?1.47f:.68f);
                Quad(L(a,1,.68f),L(b,1,.68f),right,left,rising?Yellow:Orange,up);
                Quad(left,right,right*.94f,left*.94f,Milk,up);
                if(!rising)continue;
                var ray=b;
                var x=Vector3.Cross(up,ray);
                var o=ray*1.035f+up*.54f;
                var t=o+up*.24f;var l=o-x*.21f;var r=o+x*.21f;var d=o-up*.24f;
                Quad(l,t,r,d,Red,up);
                Quad(l,t,o+ray*.015f,o+ray*.015f,Milk,up);
                var gem=right+up*.05f;
                Quad(gem-up*.21f,gem+x*.18f,gem+up*.21f,gem-x*.18f,Yellow,up);
            }
            return Finish("Captain's crown");
        }
        public void PaintParty(RaceDirector g){
            if(g.rule==1){
                if(crown.gameObject.activeSelf!=(g.crownId>=0))crown.gameObject.SetActive(g.crownId>=0);
                if(g.crownId<0)return;
                var b=g.boats[g.crownId];
                bool mine=g.humans==1&&b.id==g.Viewer;
                float pop=Max(0,g.crownUnlock-g.time);
                float scale=(mine?.50f:1.05f)*(1+pop*pop*.44f);
                var p=b.transform.position+Vector3.up*((mine?3.12f:4.45f)+.17f*Sin(g.time*4)+pop*.42f);
                // Keep the local crown out of the forward sightline.
                if(mine)p-=b.f*1.5f;
                crown.SetPositionAndRotation(p,Quaternion.Euler(-5,g.time*93+pop*180,7));
                crown.localScale=Vector3.one*scale;
                return;
            }
            for(int i=0;i<8;i++){
                var flag=standards[i];
                int id=g.portOwner[i/2];
                var next=pennants[id<0?g.boats.Length:id];
                if(flag.sharedMesh!=next)flag.sharedMesh=next;
                var p=flag.transform.position;
                p.y=12+.25f*Sin(g.time*2.55f+i*2);
                flag.transform.position=p;
            }
        }
    }
}
