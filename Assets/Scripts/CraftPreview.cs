using UnityEngine;
namespace Regatta {
    public sealed class CraftPreview:MonoBehaviour {
        Camera camera;RenderTexture target;Transform stage;GameObject craft;
        Material podium,ring,top;
        int model=-1,paint=-1,stripe=-1,number=-1;float lastRender=-1;bool visible=true;
        public void Initialize(){
            var root=new GameObject("Garage display");root.layer=30;root.transform.SetParent(transform,false);
            root.transform.position=new Vector3(0,1200,0);stage=root.transform;
            var lens=new GameObject("Garage camera",typeof(Camera));lens.transform.SetParent(stage,false);
            camera=lens.GetComponent<Camera>();camera.cullingMask=1<<30;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.045f,.050f,.073f);
            camera.fieldOfView=36;camera.nearClipPlane=.1f;camera.farClipPlane=30;camera.allowHDR=false;
            camera.transform.localPosition=new Vector3(5.8f,3.8f,-6.8f);camera.transform.LookAt(stage.position+Vector3.up*.42f);
            var shader=Resources.Load<Shader>("Shaders/Flux");
            podium=new Material(shader){color=new Color(.055f,.068f,.10f)};
            ring=new Material(shader){color=new Color(.12f,.45f,.57f)};
            top=new Material(shader){color=new Color(.055f,.066f,.09f)};
            Plinth("Plinth base",new Vector3(0,-1.24f,0),new Vector3(5.8f,.15f,5.8f),podium);
            Plinth("Illuminated edge",new Vector3(0,-1.06f,0),new Vector3(5.6f,.025f,5.6f),ring);
            Plinth("Plinth surface",new Vector3(0,-1.015f,0),new Vector3(5.45f,.026f,5.45f),top);
            camera.depth=-50;camera.enabled=false;target=new RenderTexture(1000,650,24,RenderTextureFormat.ARGB32){name="Garage live preview",antiAliasing=1};target.Create();camera.targetTexture=target;
        }
        void Plinth(string title,Vector3 at,Vector3 size,Material material){
            var g=GameObject.CreatePrimitive(PrimitiveType.Cylinder);g.name=title;g.layer=30;
            g.transform.SetParent(stage,false);g.transform.localPosition=at;g.transform.localScale=size;
            g.GetComponent<Collider>().enabled=false;Destroy(g.GetComponent<Collider>());
            g.GetComponent<MeshRenderer>().sharedMaterial=material;
        }
        public Texture Art(RaceDirector g){
            if(!stage)return Texture2D.blackTexture;
            if(model!=g.model||!craft){if(craft)Destroy(craft);model=g.model;craft=Hydrocraft.Make(stage,model,RaceDirector.finishes[g.paint],Color.cyan,g.number,g.stripe);paint=-1;}
            if(paint!=g.paint||stripe!=g.stripe||number!=g.number){paint=g.paint;stripe=g.stripe;number=g.number;Hydrocraft.Refinish(craft,RaceDirector.finishes[paint],new Color(.16f,.92f,1f),number,stripe);}
            craft.transform.localRotation=Quaternion.Euler(0,Time.unscaledTime*9f,0);
            if(visible&&Time.unscaledTime-lastRender>.033f&&camera&&target){camera.Render();lastRender=Time.unscaledTime;}
            return target;
        }
        public void Visible(bool on){visible=on;if(camera)camera.enabled=false;}
        void OnDestroy(){if(camera)camera.targetTexture=null;if(target){target.Release();Destroy(target);}if(stage)Destroy(stage.gameObject);if(podium)Destroy(podium);if(ring)Destroy(ring);if(top)Destroy(top);}
    }
}
