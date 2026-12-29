#if UNITY_STANDALONE || UNITY_EDITOR
using System.IO;
using System.Collections;
using UnityEngine;

namespace Regatta
{
    public sealed partial class BroadsideTrial
    {
        void DockCapture(string title){
            if(!capture)return;
            var lens=g.dock.lens;
            int w=1600,h=346;
            var target=RenderTexture.GetTemporary(w,h,24);
            var old=RenderTexture.active;
            var pixels=new Texture2D(w,h,TextureFormat.RGB24,false);
            var rect=lens.rect;float aspect=lens.aspect;
            lens.rect=new Rect(0,0,1,1);
            g.dock.Layout((float)w/h,0,3);
            lens.targetTexture=target;lens.Render();RenderTexture.active=target;
            pixels.ReadPixels(new Rect(0,0,w,h),0,0);pixels.Apply();
            var path=Path.Combine(output,"Broadside-"+title+".png");
            File.WriteAllBytes(path,pixels.EncodeToPNG());Record("CAPTURE "+path);
            lens.targetTexture=null;lens.rect=rect;lens.aspect=aspect;
            RenderTexture.active=old;RenderTexture.ReleaseTemporary(target);Destroy(pixels);
        }

        IEnumerator DockTrial(){
            g.Home();yield return null;
            g.HandlePacket("H");
            const string team="{\"viewer\":0,\"rats\":[5,1,4],\"paints\":[2,6,0],\"kits\":[1,2,0]}";
            g.HandlePacket("P"+team);
            yield return null;
            var boats=g.dock.models;
            string MeshAt(GameObject boat,string joint)=>boat.transform.Find(joint).GetComponent<MeshFilter>().sharedMesh.name;
            Check("dock mixes pilot, independent paint and kit",MeshAt(boats[0],"Helm")=="boat5/Helm"&&
                MeshAt(boats[0],"Head")=="boat5/Head"&&MeshAt(boats[0],"Hull")=="boat2/Hull"&&
                MeshAt(boats[0],"Shipyard")=="Hydroplane fittings 2/1");
            DockCapture("Marina");
            var same=boats[1];
            g.HandlePacket("P{\"viewer\":0,\"rats\":[0,1,2,3,4,5,6,7],\"paints\":[1,6,7,2,3,0,4,5],\"kits\":[2,2,0,1,1,0,2,1]}");
            yield return null;
            bool correct=boats[1]==same;
            for(int i=0;i<8;i++)correct&=MeshAt(boats[i],"Head")=="boat"+i+"/Head"&&!boats[i].GetComponentInChildren<Collider>();
            Check("all eight berths populated, unchanged pilots retained",correct);
            DockCapture("Lineup");
            g.HandlePacket("P"+team);
            Check("departed boats cleared from dock",!boats[3]&&boats[1]==same);
            g.HandlePacket("S{\"map\":0,\"rule\":0,\"bots\":1,\"names\":[\"Cat\",\"Rye\",\"Sea\"],"+team.Substring(1));
            Check("kickoff uses dock selection and unmodified physics",!g.dock&&g.online&&g.boats[0].color==RaceDirector.livery[2]&&
                MeshAt(g.boats[0].rig,"Head")=="boat5/Head"&&MeshAt(g.boats[1].rig,"Shipyard")=="Hydroplane fittings 6/2"&&
                g.boats[0].rb.mass==g.boats[3].rb.mass&&g.boats[0].GetComponentsInChildren<Collider>().Length==1&&
                g.boats[3].bot!=null&&g.boats[0].bot==null);
            g.SetPage(Page.Run);g.countdown=0;
            g.testInput=new Helm{gas=1};
            yield return new WaitForSeconds(1.45f);
            yield return Frame("Dressed");
            g.testInput=default;
            g.HandlePacket("H");g.HandlePacket("P"+team);
            yield return null;
            Check("returning to the room restores the lineup",g.dock&&MeshAt(g.dock.models[0],"Hull")=="boat2/Hull");
            g.HandlePacket("X");
            yield return null;
            Check("room cleanup restores the home menu",!g.dock&&!g.online&&!g.partyOpen&&g.page==Page.Home&&FindAnyObjectByType<Canvas>().enabled);
        }
    }
}
#endif
