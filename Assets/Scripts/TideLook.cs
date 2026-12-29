using UnityEngine;
using UnityEngine.Rendering;

namespace Regatta
{
    /// <summary>
    /// Gouache-painted summer light. Turquoise water (#08BFCB), deep blue shade
    /// (#192946), mango highlights (#FFBD36) and shrimp red accents (#F54439).
    /// A single diagonal sun leaves a cool pool of reflected light under each hull.
    /// </summary>
    public sealed class TideLook : MonoBehaviour
    {
        public Material Solid { get; private set; }
        public Material Foam { get; private set; }

        static readonly int Target = Shader.PropertyToID("_Goal");
        static readonly int Fleet = Shader.PropertyToID("_Pilots");
        static readonly int Rocks = Shader.PropertyToID("_Shoals");
        static readonly int Bath = Shader.PropertyToID("_Bath");
        static readonly int Basin = Shader.PropertyToID("_Basin");
        readonly Vector4[] shoals = new Vector4[12];
        readonly Vector4[] fleet = new Vector4[8];
        Material water, sky;
        Light key;
        Mesh surface;

        static Material Paint(string asset, string fallback)
        {
            var shader = Resources.Load<Shader>("Shaders/" + asset);
            if (!shader || !shader.isSupported)
            {
                Debug.LogWarning("Using built-in replacement for " + asset);
                shader = Shader.Find(fallback);
            }
            if (!shader) shader = Shader.Find("Sprites/Default");
            return new Material(shader) { name = asset, hideFlags = HideFlags.DontSave };
        }

        public void Initialize(bool bath)
        {
            if (!Solid)
            {
                Solid = Paint("Hull", "Sprites/Default");
                Foam = Paint("Plume", "Sprites/Default");
                water = Paint("Lagoon", "Unlit/Color");
                sky = Paint("TradeWinds", "Skybox/Procedural");
                if (water.HasProperty("_Color")) water.color = new Color(.03f,.78f,.84f);
                surface = SeaMesh();
                var ocean = new GameObject("Lagoon surface", typeof(MeshFilter), typeof(MeshRenderer));
                ocean.transform.SetParent(transform, false);ocean.layer=4;
                ocean.GetComponent<MeshFilter>().sharedMesh = surface;
                var mr = ocean.GetComponent<MeshRenderer>();
                mr.sharedMaterial = water;
                mr.receiveShadows = true;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                mr.lightProbeUsage = LightProbeUsage.Off;
                key = new GameObject("Buttercream sun").AddComponent<Light>();
                key.transform.SetParent(transform, false);
                key.type = LightType.Directional;
                key.renderMode = LightRenderMode.ForcePixel;
#if UNITY_WEBGL && !UNITY_EDITOR
                key.shadows = LightShadows.Hard;
                key.shadowResolution = LightShadowResolution.High;
#else
                key.shadows = LightShadows.Soft;
                key.shadowResolution = LightShadowResolution.VeryHigh;
#endif
                key.shadowStrength = .93f;
                key.shadowBias = .034f;
                key.shadowNormalBias = .24f;
                key.shadowNearPlane = .28f;
                key.color = new Color(1f,.948f,.842f);
                key.intensity = 1.15f;

                QualitySettings.shadows = ShadowQuality.All;
                // Put the entire player in the closest cascade. A limited
                // extension on the outer cascade keeps the far buoys crisp.
                QualitySettings.shadowDistance = Course.radius + 12f;
#if UNITY_WEBGL && !UNITY_EDITOR
                QualitySettings.shadowCascades = 2;
                QualitySettings.shadowCascade2Split = .21f;
#else
                QualitySettings.shadowCascades = 4;
                QualitySettings.shadowCascade4Split = new Vector3(.123f,.296f,.571f);
#endif
                QualitySettings.pixelLightCount = Mathf.Max(1, QualitySettings.pixelLightCount);
            }
            key.transform.rotation = Quaternion.LookRotation(bath
                ? new Vector3(.34f,-.93f,.22f) : new Vector3(.51f,-.8f,.32f));
            RenderSettings.sun = key;
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.51f,.75f,1f);
            RenderSettings.ambientEquatorColor = new Color(.51f,.51f,.62f);
            RenderSettings.ambientGroundColor = new Color(.29f,.19f,.21f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = (bath ? .0039f : .0054f) / Course.scale;
            RenderSettings.fogColor = new Color(.57f,.88f,.99f);
            if (water.HasProperty(Bath))
            {
                water.SetFloat(Bath, bath ? 1 : 0);
                for(int i=0;i<shoals.Length;i++)
                {
                    if (i>=Course.rocks.Length) { shoals[i]=new Vector4(2000,2000,0,0); continue; }
                    var rock=Course.rocks[i];
                    shoals[i]=new Vector4(rock.p.x,rock.p.z,rock.r,0);
                }
                water.SetVectorArray(Rocks, shoals);
                water.SetVector(Basin,new Vector4(Course.radius,68f*Course.scale,Course.scale,0));
                Goal(Vector3.zero, 0);
                Pilots(null);
            }
            // Match the two harbour palettes to their skies. Key lights stay
            // high enough for the drivers and moving shadows to read clearly.
            Shader.SetGlobalFloat("_ArenaTheme", Course.Theme);
            if(Course.Theme==2){
                key.transform.rotation=Quaternion.LookRotation(new Vector3(-.28f,-.82f,-.57f));
                key.color=new Color(.77f,.83f,1f);
                RenderSettings.fogColor=new Color(.42f,.22f,.69f);
                RenderSettings.fogDensity=.0023f;
            }else if(Course.Theme==3){
                key.transform.rotation=Quaternion.LookRotation(new Vector3(-.44f,-.69f,-.73f));
                key.color=new Color(1f,.78f,.59f);
                RenderSettings.fogColor=new Color(1f,.49f,.36f);
                RenderSettings.fogDensity=.0021f;
            }
            Shader.SetGlobalVector("_TradeSun", -key.transform.forward);
        }

        // _Goal packs horizontal location and radius. Zero suppresses all scoring FX.
        static readonly int JetCenters=Shader.PropertyToID("_Jets");
        public void Jets(Vector4[] jets){if(water)water.SetVectorArray(JetCenters,jets);}

        public void Goal(Vector3 center, float radius)
        {
            if (water && water.HasProperty(Bath))
                water.SetVector(Target, new Vector4(center.x,center.z,radius,0f));
        }

        // Cache the horizontal forward vectors so the water doesn't need to
        // evaluate two trigonometric functions per boat at every pixel.
        public void Pilots(Vector4[] xzSpeedYaw)
        {
            if (!water || !water.HasProperty(Bath)) return;
            for (int i=0; i<fleet.Length; ++i)
            {
                if (xzSpeedYaw == null || i>=xzSpeedYaw.Length || xzSpeedYaw[i].z<0f)
                {
                    fleet[i] = new Vector4(900,900,0,0);
                    continue;
                }
                Vector4 p = xzSpeedYaw[i];
                float length = 1f + Mathf.Clamp01(p.z/32f);
                fleet[i] = new Vector4(p.x,p.y,Mathf.Sin(p.w)*length,Mathf.Cos(p.w)*length);
            }
            water.SetVectorArray(Fleet, fleet);
        }

        // 65,025 vertices stay within a 16-bit index buffer. Most grid cells
        // are in the racing area; the outer 20 strips bridge to the horizon.
        static Mesh SeaMesh()
        {
            const int n=255;
            var points = new Vector3[n*n];
            var indices = new int[6*(n-1)*(n-1)];
            int k=0;
            for (int z=0; z<n; ++z)
            for (int x=0; x<n; ++x)
            {
                int i=z*n+x;
                points[i] = new Vector3(Spacing(x-n/2),0,Spacing(z-n/2));
                if (x==0 || z==0) continue;
                indices[k++]=i-n-1; indices[k++]=i-1; indices[k++]=i;
                indices[k++]=i-n-1; indices[k++]=i; indices[k++]=i-n;
            }
            var mesh = new Mesh { name="Shoal grid",vertices=points,triangles=indices };
            mesh.RecalculateNormals();
            var b = mesh.bounds; b.Expand(new Vector3(0,1f,0)); mesh.bounds=b;
            mesh.UploadMeshData(true);
            return mesh;
        }

        static float Spacing(int i)
        {
            float x=Mathf.Abs(i);
            float pitch=(Course.radius+6f)/107f;
            float edge=Mathf.Clamp01((x-107f)/20f);
            return Mathf.Sign(i)*(pitch*x+330f*Course.scale*edge*edge);
        }

        void OnDestroy()
        {
            if (RenderSettings.skybox == sky) RenderSettings.skybox = null;
            if (RenderSettings.sun == key) RenderSettings.sun = null;
            if (Solid) Destroy(Solid);
            if (Foam) Destroy(Foam);
            if (water) Destroy(water);
            if (sky) Destroy(sky);
            if (surface) Destroy(surface);
        }
    }
}
