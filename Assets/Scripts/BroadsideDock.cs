using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Regatta
{
    public sealed partial class RaceDirector
    {
        internal BroadsideDock dock;
        internal struct Look
        {
            internal int rat,paint,kit;
            internal Look(int rat,int paint,int kit){
                this.rat=rat;this.paint=paint;this.kit=kit;
            }
        }
        Look[] outfits;
        internal Look Outfit(int id)=>online&&id<outfits.Length?outfits[id]:new Look(id,id,0);

        static Look[] Styles(int n,int[] rats,int[] paints,int[] kits){
            if(n<1||n>8)throw new InvalidDataException();
            bool defaults=rats==null&&paints==null&&kits==null;
            if(!defaults&&(rats?.Length!=n||paints?.Length!=n||kits?.Length!=n))throw new InvalidDataException();
            var seats=new Look[n];
            for(int i=0;i<n;i++){
                if(defaults){seats[i]=new Look(i,i,0);continue;}
                if((uint)rats[i]>=8||(uint)paints[i]>=8||(uint)kits[i]>=3)throw new InvalidDataException();
                seats[i]=new Look(rats[i],paints[i],kits[i]);
            }
            return seats;
        }
        void Preview(StartOrder order){
            if(!partyOpen||online)return;
            var seats=Styles(order.rats?.Length??0,order.rats,order.paints,order.kits);
            if((uint)order.viewer>=seats.Length)throw new InvalidDataException();
            if(!dock){
                ui.ShowDock(true);
                var root=new GameObject("Crew dock");
                root.transform.SetParent(foyer.transform,false);
                dock=root.AddComponent<BroadsideDock>();
                dock.Build();
            }
            dock.LineUp(seats,order.viewer);
        }
        void CloseDock(){
            if(!dock)return;
            dock.gameObject.SetActive(false);Destroy(dock.gameObject);dock=null;
            ui.ShowDock(false);
        }
    }

    public sealed partial class Deck
    {
        internal void ShowDock(bool active){canvas.enabled=!active;}
    }

    // The dock is rendered by Unity directly in the browser canvas. Its
    // viewport sits in the opening between the room header and the controls.
    // Use unscaled time because the race clock is stopped in the lobby.
    internal sealed class BroadsideDock:MonoBehaviour
    {
        internal Camera lens;
        internal readonly GameObject[] models=new GameObject[8];
        readonly Transform[] berths=new Transform[8];
        readonly RaceDirector.Look[] choices=new RaceDirector.Look[8];
        readonly float[] entered=new float[8];
        readonly float[] window={0,.5f,1,.4f,0};
        Transform panorama;
        Material solid,sky,wake;
        Mesh pool,quad;
        float clock,yaw;
        int count,viewer;
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern void PieRat_DockFrame([System.Runtime.InteropServices.Out] float[] window);
#endif
        Transform Part(string title,Transform parent,Mesh mesh,Material mat){
            var piece=new GameObject(title,typeof(MeshFilter),typeof(MeshRenderer));
            piece.transform.SetParent(parent,false);
            piece.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=piece.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=mat;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            return piece.transform;
        }
        internal void Build(){
            solid=new Material(Resources.Load<Shader>("Shaders/Hull"));
            sky=new Material(Resources.Load<Shader>("Shaders/Dock"));
            wake=new Material(Resources.Load<Shader>("Shaders/Plume"));
            RenderSettings.fog=false;Shader.SetGlobalFloat("_ArenaTheme",0);
            var key=new GameObject("Late sun").AddComponent<Light>();
            key.type=LightType.Directional;key.color=new Color(1,.96f,.86f);key.intensity=1.15f;
            key.transform.SetParent(transform,false);
            key.transform.rotation=Quaternion.LookRotation(new Vector3(.54f,-.84f,.52f));
            lens=gameObject.AddComponent<Camera>();
            lens.clearFlags=CameraClearFlags.SolidColor;lens.backgroundColor=new Color(.08f,.56f,.78f);
            lens.orthographic=true;lens.orthographicSize=3;lens.nearClipPlane=.1f;lens.farClipPlane=60;
            lens.depth=2;lens.allowHDR=false;
            var rot=Quaternion.Euler(12,0,0);
            transform.SetPositionAndRotation(new Vector3(0,1.04f,0)-rot*Vector3.forward*18,rot);
            quad=new Mesh{name="Shoreline"};
            quad.vertices=new[]{new Vector3(-.5f,-.5f,0),new Vector3(-.5f,.5f,0),new Vector3(.5f,.5f,0),new Vector3(.5f,-.5f,0)};
            quad.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
            quad.triangles=new[]{0,1,2,0,2,3};
            panorama=Part("Lagoon",transform,quad,sky);
            panorama.localPosition=new Vector3(0,0,36);
            pool=Waterline();
        }
        static Mesh Waterline(){
            const int n=80;
            var mesh=new Mesh{name="Hull shadow and ripples"};
            var verts=new Vector3[n*6];var colors=new Color32[n*6];
            var uv=new Vector2[verts.Length];var faces=new int[18*n];
            for(int ring=0;ring<3;ring++)for(int i=0;i<n;i++){
                float a=i*(2*PI/n),x=Cos(a),z=Sin(a);
                int j=(ring*n+i)*2,k=(ring*n+(i+1)%n)*2;
                float r=ring==0?2.33f:2.08f+.24f*ring+.055f*Sin(5*a+ring);
                Vector3 axis=new Vector3(x,0,z*.85f);
                verts[j]=axis*(ring==0?0:r-.037f);
                verts[j+1]=axis*r;
                byte alpha=(byte)(ring==0?154:Max(0,176*Sin(4*a+ring)));
                colors[j]=colors[j+1]=ring==0?new Color32(9,43,68,alpha):new Color32(219,253,255,alpha);
                uv[j]=uv[j+1]=new Vector2(.5f,.5f);
                if(ring==0)uv[j+1]=new Vector2(.5f+x*.5f,.5f+z*.5f);
                int t=j*3;faces[t]=j;faces[t+1]=k;faces[t+2]=j+1;
                faces[t+3]=k;faces[t+4]=k+1;faces[t+5]=j+1;
            }
            mesh.vertices=verts;mesh.uv=uv;mesh.colors32=colors;mesh.triangles=faces;
            return mesh;
        }
        internal void LineUp(RaceDirector.Look[] looks,int self){
            viewer=self;
            for(int i=0;i<8;i++){
                if(i>=looks.Length){
                    if(berths[i]){berths[i].gameObject.SetActive(false);Destroy(berths[i].gameObject);}
                    berths[i]=null;models[i]=null;continue;
                }
                if(!berths[i]){
                    var node=new GameObject("Slip "+(i+1)).transform;
                    node.SetParent(transform,false);node.rotation=Quaternion.identity;
                    berths[i]=node;
                    Part("Ripple",node,pool,wake).localPosition=Vector3.down*.13f;
                    entered[i]=clock;
                }
                var l=looks[i];var old=choices[i];
                if(models[i]&&old.rat==l.rat&&old.paint==l.paint&&old.kit==l.kit)continue;
                if(models[i]){models[i].SetActive(false);Destroy(models[i]);}
                models[i]=Shipwright.Outfit(berths[i],solid,l.rat,l.paint,l.kit);
                choices[i]=l;
            }
            count=looks.Length;
        }
        void LateUpdate(){
#if UNITY_WEBGL && !UNITY_EDITOR
            PieRat_DockFrame(window);
#endif
            clock+=Min(Time.unscaledDeltaTime,.075f);
            var frame=new Rect(window[0],window[1],window[2],window[3]);
            lens.rect=frame;
            float aspect=frame.width*Screen.width/Max(1,frame.height*Screen.height);
            yaw=Lerp(yaw,window[4],1-Exp(-Time.unscaledDeltaTime*23));
            Layout(aspect,yaw,clock);
        }
        internal void Layout(float aspect,float turn,float t){
            lens.aspect=aspect;
            panorama.localScale=new Vector3(6*aspect,6,1);
            sky.SetFloat("_Aspect",aspect);sky.SetFloat("_DockTime",t);
            float span=6*aspect,step=Min(span/Max(1,count),6*.99f);
            float scale=Min(1.1f,step/4.65f);
            for(int i=0;i<count;i++){
                var node=berths[i];var model=models[i];
                float side=i-(count-1)*.5f,phase=1.84f*i+t;
                float arrival=SmoothStep(0,1,(t-entered[i])/.45f);
                node.position=new Vector3(side*step,(1-scale)*.91f+.035f*Sin(phase*2.35f),0);
                node.localScale=Vector3.one*scale*(.7f+.3f*arrival);
                var hull=model.transform;
                hull.localPosition=Vector3.up*(1-arrival)*1.15f;
                float bearing=(side>0?1:-1)*(count>5?23:32);
                hull.localRotation=Quaternion.Euler(1.4f*Sin(phase*2.4f),
                    180+bearing+2.2f*Sin(phase)+(i==viewer?turn:0),1.75f*Cos(phase*2.2f));
                RegattaArt.PoseBoat(model,t,.08f*Sin(phase),0,false,-bearing*.55f+6*Sin(phase*.85f));
            }
        }
        void OnDestroy(){
            if(solid)Destroy(solid);if(sky)Destroy(sky);if(wake)Destroy(wake);
            if(quad)Destroy(quad);if(pool)Destroy(pool);
        }
    }
}
