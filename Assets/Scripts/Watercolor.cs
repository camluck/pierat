using UnityEngine;
namespace Regatta {
    // Render a low-frequency color silhouette below the surface. The small
    // replacement pass omits sky, water and transparent FX, with no shadow maps.
    [RequireComponent(typeof(Camera))]
    public sealed class Watercolor : MonoBehaviour {
        Camera eye,mirror;
        RenderTexture wash;
        Shader pigment;
        static readonly int View=Shader.PropertyToID("_WashView");
        static readonly int ColorMap=Shader.PropertyToID("_WashMap");
        static readonly int Strength=Shader.PropertyToID("_WashAmount");
        void Awake(){
            eye=GetComponent<Camera>();pigment=Resources.Load<Shader>("Shaders/Reflection");
            if(!pigment||!pigment.isSupported){enabled=false;return;}
            var child=new GameObject("Lagoon • reflection",typeof(Camera));
            child.transform.SetParent(transform,false);
            mirror=child.GetComponent<Camera>();mirror.enabled=false;
            mirror.clearFlags=CameraClearFlags.SolidColor;mirror.backgroundColor=Color.clear;
            mirror.cullingMask=~(1<<4);mirror.renderingPath=RenderingPath.Forward;
            mirror.allowMSAA=false;mirror.allowHDR=false;mirror.useOcclusionCulling=false;
            mirror.nearClipPlane=.12f;mirror.farClipPlane=230;
        }
        void OnPreCull(){
            if(!mirror)return;
            const int width=512;
            float aspect=Mathf.Max(.1f,eye.aspect);
            int height=Mathf.Clamp(Mathf.RoundToInt(width/aspect),80,512);
            if(!wash||Mathf.Abs(height-wash.height)>4){
                if(wash){mirror.targetTexture=null;wash.Release();Destroy(wash);}
                wash=new RenderTexture(width,height,16,RenderTextureFormat.ARGB32){name="Watercolors",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                wash.Create();mirror.targetTexture=wash;
            }
            mirror.fieldOfView=eye.fieldOfView;mirror.aspect=aspect;
            var up=Vector3.up;
            mirror.transform.SetPositionAndRotation(Vector3.Reflect(transform.position,up),
              Quaternion.LookRotation(Vector3.Reflect(transform.forward,up),-Vector3.Reflect(transform.up,up)));
            mirror.RenderWithShader(pigment,"RenderType");
            Shader.SetGlobalTexture(ColorMap,wash);
            Shader.SetGlobalMatrix(View,mirror.projectionMatrix*mirror.worldToCameraMatrix);
            Shader.SetGlobalFloat(Strength,1);
        }
        void OnPostRender(){Shader.SetGlobalFloat(Strength,0);}
        void OnDestroy(){
            if(mirror)mirror.targetTexture=null;
            if(wash){wash.Release();Destroy(wash);}
        }
    }
}
