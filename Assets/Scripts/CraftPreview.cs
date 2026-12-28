using UnityEngine;
namespace Regatta {
    public sealed class CraftPreview:MonoBehaviour {
        Camera camera;RenderTexture target;Transform stage;GameObject craft;
        int model=-1,paint=-1,stripe=-1,number=-1;float lastRender=-1;bool visible=true;
        public void Initialize(){
            var root=new GameObject("Garage display");root.layer=30;root.transform.SetParent(transform,false);
            root.transform.position=new Vector3(0,1200,0);stage=root.transform;
            var lens=new GameObject("Garage camera",typeof(Camera));lens.transform.SetParent(stage,false);
            camera=lens.GetComponent<Camera>();camera.cullingMask=1<<30;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.018f,.039f,.065f);
            camera.fieldOfView=36;camera.nearClipPlane=.1f;camera.farClipPlane=30;camera.allowHDR=false;
            camera.transform.localPosition=new Vector3(7,4.2f,-7.6f);camera.transform.LookAt(stage.position+Vector3.up*.42f);
            camera.depth=-50;camera.enabled=false;target=new RenderTexture(1000,650,24,RenderTextureFormat.ARGB32){name="Garage live preview",antiAliasing=1};target.Create();camera.targetTexture=target;
        }
        public Texture Art(RaceDirector g){
            if(!stage)return Texture2D.blackTexture;
            if(model!=g.model||!craft){if(craft)Destroy(craft);model=g.model;craft=Hydrocraft.Make(stage,model,RaceDirector.finishes[g.paint],Color.cyan,g.number,g.stripe);paint=-1;}
            if(paint!=g.paint||stripe!=g.stripe||number!=g.number){paint=g.paint;stripe=g.stripe;number=g.number;Hydrocraft.Refinish(craft,RaceDirector.finishes[paint],new Color(.16f,.92f,1f),number,stripe);}
            craft.transform.localRotation=Quaternion.Euler(0,Time.unscaledTime*12f,0);
            if(visible&&Time.unscaledTime-lastRender>.033f&&camera&&target){camera.Render();lastRender=Time.unscaledTime;}
            return target;
        }
        public void Visible(bool on){visible=on;if(camera)camera.enabled=false;}
        void OnDestroy(){if(camera)camera.targetTexture=null;if(target){target.Release();Destroy(target);}if(stage)Destroy(stage.gameObject);}
    }
}
