using UnityEngine;

namespace Dawnreach.Environment
{
    /// <summary>
    /// Drives the sun, moon, sky colours, fog and ambient light from a single sun elevation,
    /// so dusk and dawn share one palette and every shader agrees on the colours.
    /// </summary>
    public class SkySystem : MonoBehaviour
    {
        private struct SkyKey
        {
            public float Elevation;
            public Color Zenith, Horizon, Ground, SunGlow, Light, AmbientSky, AmbientGround;
            public float LightIntensity;
            public float FogDensity;
        }

        private static readonly SkyKey[] Keys =
        {
            Key(-16f, C(0.015f, 0.025f, 0.08f), C(0.06f, 0.08f, 0.17f), C(0.05f, 0.06f, 0.13f), C(0.04f, 0.03f, 0.07f), C(0f, 0f, 0f), 0f, C(0.12f, 0.15f, 0.28f), C(0.07f, 0.08f, 0.14f), 0.0050f),
            Key(-7f, C(0.07f, 0.08f, 0.22f), C(0.34f, 0.22f, 0.36f), C(0.2f, 0.16f, 0.28f), C(0.42f, 0.16f, 0.18f), C(0f, 0f, 0f), 0f, C(0.16f, 0.17f, 0.3f), C(0.12f, 0.11f, 0.18f), 0.0048f),
            Key(-2f, C(0.19f, 0.19f, 0.4f), C(0.86f, 0.38f, 0.3f), C(0.56f, 0.34f, 0.42f), C(0.9f, 0.32f, 0.18f), C(0.95f, 0.45f, 0.3f), 0.5f, C(0.3f, 0.27f, 0.44f), C(0.34f, 0.24f, 0.28f), 0.0046f),
            Key(3f, C(0.27f, 0.29f, 0.54f), C(1f, 0.5f, 0.3f), C(0.82f, 0.5f, 0.48f), C(1f, 0.46f, 0.2f), C(1f, 0.58f, 0.34f), 1.9f, C(0.38f, 0.35f, 0.54f), C(0.48f, 0.32f, 0.3f), 0.0044f),
            Key(10f, C(0.33f, 0.38f, 0.66f), C(1f, 0.6f, 0.34f), C(0.94f, 0.6f, 0.5f), C(1f, 0.6f, 0.3f), C(1f, 0.74f, 0.5f), 2.3f, C(0.4f, 0.43f, 0.6f), C(0.52f, 0.38f, 0.32f), 0.0042f),
            Key(25f, C(0.32f, 0.44f, 0.72f), C(1f, 0.74f, 0.5f), C(0.95f, 0.7f, 0.58f), C(1f, 0.74f, 0.45f), C(1f, 0.88f, 0.72f), 2.6f, C(0.44f, 0.5f, 0.64f), C(0.52f, 0.42f, 0.36f), 0.0040f),
        };

        private static readonly int ZenithId = Shader.PropertyToID("_DR_SkyZenith");
        private static readonly int HorizonId = Shader.PropertyToID("_DR_SkyHorizon");
        private static readonly int GroundId = Shader.PropertyToID("_DR_SkyGround");
        private static readonly int SunDirId = Shader.PropertyToID("_DR_SunDir");
        private static readonly int SunColorId = Shader.PropertyToID("_DR_SunColor");
        private static readonly int MoonDirId = Shader.PropertyToID("_DR_MoonDir");
        private static readonly int NightId = Shader.PropertyToID("_DR_Night");
        private static readonly int FogId = Shader.PropertyToID("_DR_Fog");
        private static readonly int AmbientSkyId = Shader.PropertyToID("_DR_AmbientSky");
        private static readonly int AmbientGroundId = Shader.PropertyToID("_DR_AmbientGround");
        private static readonly int BlockLightId = Shader.PropertyToID("_DR_BlockLightColor");
        private static readonly int WhiteoutId = Shader.PropertyToID("_DR_Whiteout");

        private Light keyLight;
        private Material skyMaterial;

        /// <summary>Degrees above the horizon. Negative after sunset.</summary>
        public float SunElevation { get; set; } = 22f;
        /// <summary>Compass bearing of the sun in degrees, 0 = +Z.</summary>
        public float SunAzimuth { get; set; }
        public float Whiteout { get; set; }
        public float Night { get; private set; }
        public float CloudLevel { get; set; } = 4f;
        public float FogScale { get; set; } = 0.7f;

        public void Initialise(Light light, Material sky)
        {
            keyLight = light;
            skyMaterial = sky;
            RenderSettings.skybox = skyMaterial;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.3f, 0.3f, 0.35f);
            Apply();
        }

        /// <summary>Day progress 0 (golden afternoon) to 1 (deep night).</summary>
        public static float ElevationForProgress(float progress)
        {
            return Mathf.Lerp(15f, -16f, Mathf.Clamp01(progress));
        }

        public static Vector3 DirectionFrom(float azimuth, float elevation)
        {
            float az = azimuth * Mathf.Deg2Rad;
            float el = elevation * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el));
        }

        private void LateUpdate()
        {
            Apply();
        }

        private void Apply()
        {
            SkyKey k = Sample(SunElevation);
            Vector3 sunDir = DirectionFrom(SunAzimuth, SunElevation);
            Vector3 moonDir = DirectionFrom(SunAzimuth + 150f, 34f);
            Night = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-4f, -11f, SunElevation));

            Shader.SetGlobalColor(ZenithId, k.Zenith);
            Shader.SetGlobalColor(HorizonId, k.Horizon);
            Shader.SetGlobalColor(GroundId, k.Ground);
            Shader.SetGlobalVector(SunDirId, new Vector4(sunDir.x, sunDir.y, sunDir.z, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-3f, 0.5f, SunElevation))));
            Shader.SetGlobalColor(SunColorId, k.SunGlow);
            Shader.SetGlobalVector(MoonDirId, new Vector4(moonDir.x, moonDir.y, moonDir.z, Night));
            Shader.SetGlobalFloat(NightId, Night);
            Shader.SetGlobalVector(FogId, new Vector4(k.FogDensity * FogScale, 0f, CloudLevel, 1f));
            Shader.SetGlobalColor(AmbientSkyId, k.AmbientSky);
            Shader.SetGlobalColor(AmbientGroundId, k.AmbientGround);
            Shader.SetGlobalColor(BlockLightId, new Color(1f, 0.74f, 0.5f));
            Shader.SetGlobalFloat(WhiteoutId, Whiteout);

            if (keyLight == null) return;
            // Sunlight while the sun is up, moonlight once it has gone. The switch happens in the dark.
            if (SunElevation > -3f)
            {
                // Keep the shadow-casting angle from going flat so shadows stay crisp.
                Vector3 lightDir = DirectionFrom(SunAzimuth, Mathf.Max(SunElevation, 11f));
                keyLight.transform.rotation = Quaternion.LookRotation(-lightDir);
                keyLight.color = k.Light;
                keyLight.intensity = k.LightIntensity * Mathf.InverseLerp(-3f, 0f, SunElevation);
            }
            else
            {
                keyLight.transform.rotation = Quaternion.LookRotation(-moonDir);
                keyLight.color = new Color(0.56f, 0.66f, 1f);
                keyLight.intensity = 0.6f * Mathf.InverseLerp(-3f, -10f, SunElevation);
            }
            keyLight.shadowStrength = 0.85f;
        }

        private static SkyKey Sample(float elevation)
        {
            if (elevation <= Keys[0].Elevation) return Keys[0];
            if (elevation >= Keys[Keys.Length - 1].Elevation) return Keys[Keys.Length - 1];
            for (int i = 0; i < Keys.Length - 1; i++)
            {
                SkyKey a = Keys[i];
                SkyKey b = Keys[i + 1];
                if (elevation > b.Elevation) continue;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a.Elevation, b.Elevation, elevation));
                return new SkyKey
                {
                    Elevation = elevation,
                    Zenith = Color.Lerp(a.Zenith, b.Zenith, t),
                    Horizon = Color.Lerp(a.Horizon, b.Horizon, t),
                    Ground = Color.Lerp(a.Ground, b.Ground, t),
                    SunGlow = Color.Lerp(a.SunGlow, b.SunGlow, t),
                    Light = Color.Lerp(a.Light, b.Light, t),
                    LightIntensity = Mathf.Lerp(a.LightIntensity, b.LightIntensity, t),
                    AmbientSky = Color.Lerp(a.AmbientSky, b.AmbientSky, t),
                    AmbientGround = Color.Lerp(a.AmbientGround, b.AmbientGround, t),
                    FogDensity = Mathf.Lerp(a.FogDensity, b.FogDensity, t)
                };
            }
            return Keys[Keys.Length - 1];
        }

        private static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

        private static SkyKey Key(float elevation, Color zenith, Color horizon, Color ground, Color sunGlow, Color light,
            float intensity, Color ambientSky, Color ambientGround, float fog)
        {
            return new SkyKey
            {
                Elevation = elevation,
                Zenith = zenith,
                Horizon = horizon,
                Ground = ground,
                SunGlow = sunGlow,
                Light = light,
                LightIntensity = intensity,
                AmbientSky = ambientSky,
                AmbientGround = ambientGround,
                FogDensity = fog
            };
        }
    }
}
