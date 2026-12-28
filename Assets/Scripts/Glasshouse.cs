using UnityEngine;
using UnityEngine.Rendering;

namespace Regatta
{
    // An optical shell only. The Course breakwater owns all contact geometry.
    public sealed class Glasshouse : MonoBehaviour
    {
        const int Sides = 256, RoofSteps = 36, Bays = 16, Echoes = 4;
        const float Hip = 13f, Rise = 88f;
        static readonly int Ripples = Shader.PropertyToID("_GlassHits");
        static readonly int Pilots = Shader.PropertyToID("_GlassPilots");
        readonly Vector4[] echoes = new Vector4[Echoes];
        readonly Vector4[] lights = new Vector4[2];
        int nextEcho;
        Skiff[] boats;
        GameObject shell;
        Mesh mesh;
        Material glass;

        public void Initialize()
        {
            if (glass) return;
            var shader=Resources.Load<Shader>("Shaders/Glasshouse");
            if (!shader || !shader.isSupported)
            {
                Debug.LogWarning("Sunstroke Cay glass shader is unavailable. The physical breakwater is unchanged.");
                return;
            }
            glass=new Material(shader) { name="Sea glass • sun vault", hideFlags=HideFlags.DontSave };
            for(int i=0;i<Echoes;i++)echoes[i]=new Vector4(0,0,0,-100);
            glass.SetVectorArray(Ripples,echoes);
            glass.SetVectorArray(Pilots,lights);
            mesh=BuildVault();
            shell=new GameObject("Sun vault",typeof(MeshFilter),typeof(MeshRenderer));
            shell.transform.SetParent(transform,false);
            shell.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=shell.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=glass;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            shell.SetActive(isActiveAndEnabled);
        }

        // Run after RaceDirector has created this round's boats. Only local
        // players light the wall, so bot traffic cannot flood the glass.
        void LateUpdate()
        {
            if (!glass) return;
            if (boats==null) boats=transform.root.GetComponentsInChildren<Skiff>(true);
            int count=0;
            foreach(var b in boats)
            {
                if (!b || b.bot!=null || b.dead>0) continue;
                Vector3 p=b.transform.position;
                float depth=Course.radius-Mathf.Sqrt(p.x*p.x+p.z*p.z);
                float lit=Mathf.SmoothStep(0,1,Mathf.InverseLerp(27,2,depth));
                lights[count++]=new Vector4(p.x,p.z,lit,Mathf.Clamp01(b.speed/35f));
                if(count==lights.Length)break;
            }
            for(;count<lights.Length;count++)lights[count]=Vector4.zero;
            glass.SetVectorArray(Pilots,lights);
        }

        public void Hit(Vector3 where)
        {
            if(!glass) return;
            Vector3 local=transform.InverseTransformPoint(where);
            Vector2 radial=new Vector2(local.x,local.z);
            if(radial.sqrMagnitude<.0001f)return;
            radial=radial.normalized*Course.radius;
            float time=Time.timeSinceLevelLoad;
            var hit=new Vector4(radial.x,Mathf.Clamp(local.y,1.35f,Hip),radial.y,time);
            // Multiple hull contacts in a single physics step form one wave.
            for(int i=0;i<Echoes;i++){
                Vector4 d=hit-echoes[i];
                if(d.w>=0 && d.w<.13f && d.x*d.x+d.z*d.z<18f)return;
            }
            echoes[nextEcho]=hit;
            nextEcho=(nextEcho+1)%Echoes;
            glass.SetVectorArray(Ripples,echoes);
        }

        static Mesh BuildVault()
        {
            // A straight skirt shares the physical ring's 256 bearings. The
            // elliptical roof has a vertical tangent where it meets the skirt.
            const int stride=Sides+1, bands=RoofSteps+1;
            var positions=new Vector3[(bands+1)*stride];
            var normals=new Vector3[positions.Length];
            var uv=new Vector2[positions.Length];
            var triangles=new int[(bands*2-1)*Sides*3];
            float travel=.89f,lastR=Course.radius,lastH=travel;
            int index=0;
            for(int j=0;j<=bands;j++)
            {
                float a=Mathf.Max(0,j-1)*(.5f*Mathf.PI/RoofSteps);
                float r=j==bands ? 0f : Mathf.Cos(a)*Course.radius;
                float h=j==0 ? .89f : Hip+Mathf.Sin(a)*Rise;
                travel+=new Vector2(r-lastR,h-lastH).magnitude;
                lastR=r; lastH=h;
                for(int i=0;i<=Sides;i++)
                {
                    float u=(float)i/Sides;
                    var axis=Course.Dir((i%Sides)*360f/Sides);
                    int n=stride*j+i;
                    positions[n]=axis*r+Vector3.up*h;
                    normals[n]=(axis*(Mathf.Cos(a)*Rise)+Vector3.up*(Mathf.Sin(a)*Course.radius)).normalized;
                    // The first view looks through the middle of a vaulted bay.
                    uv[n]=new Vector2(u*Bays+.5f,travel);
                    if(i==Sides || j==bands)continue;
                    triangles[index++]=n;
                    triangles[index++]=n+stride;
                    triangles[index++]=n+1;
                    if(j+1==bands)continue;
                    triangles[index++]=n+1;
                    triangles[index++]=n+stride;
                    triangles[index++]=n+stride+1;
                }
            }
            var result=new Mesh { name="Cay • sixteen vaulted spans",vertices=positions,normals=normals,uv=uv,triangles=triangles };
            result.RecalculateBounds();
            result.UploadMeshData(true);
            return result;
        }

        void OnEnable(){ if(shell)shell.SetActive(true); }
        void OnDisable(){ if(shell)shell.SetActive(false); }
        void OnDestroy()
        {
            if(shell)Destroy(shell);
            if(mesh)Destroy(mesh);
            if(glass)Destroy(glass);
        }
    }
}
