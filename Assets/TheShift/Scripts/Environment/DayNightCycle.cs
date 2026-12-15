using System.Collections.Generic;
using UnityEngine;

namespace TheShift.Environment
{
    /// <summary>
    /// Drives the sun, moon, sky gradient, fog and ambient light from evening into a starry night. Each level names a
    /// sky preset in the level catalog (Sunset for level 1's golden evening, Blossom for level 2's soft pink morning; Frost, a cold blue dusk, is ready
    /// for a snowy level); the
    /// cycle blends from one preset to the next when the climb moves on. Everything is pushed to shader globals so
    /// sky, fog, water and blocks agree on the light.
    /// </summary>
    public sealed class DayNightCycle : MonoBehaviour
    {
        private struct SkyKey
        {
            public float T;
            public Color Zenith;
            public Color Horizon;
            public Color Low;
            public Color Sun;
            public Color AmbientSky;
            public Color AmbientGround;
            public Color CloudLit;
            public Color CloudShade;
            public float FogDensity;
        }

        public float TimeOfDay { get; set; }
        public bool Running { get; set; }
        public float NightAmount { get; private set; }
        public Vector3 SunDirection { get; private set; }
        public Light MainLight => _light;

        private Light _light;
        private Material _skyMaterial;
        private float _sunAzimuth;
        private SkyKey[] _keys;
        private SkyKey[] _fromKeys;
        private float _blend = 1f;
        private float _blendSpeed;
        private readonly Dictionary<string, SkyKey[]> _presets = new Dictionary<string, SkyKey[]>();

        /// <summary>The sky preset in use, or being blended to.</summary>
        public string Preset { get; private set; }

        public void Initialise(float sunAzimuthDegrees)
        {
            _sunAzimuth = sunAzimuthDegrees;
            var lightGo = new GameObject("Sun and moon");
            lightGo.transform.SetParent(transform, false);
            _light = lightGo.AddComponent<Light>();
            _light.type = LightType.Directional;
            _light.shadows = LightShadows.Soft;
            _light.shadowStrength = 0.88f;
            _light.shadowBias = 0.06f;
            _light.shadowNormalBias = 0.5f;
            RenderSettings.sun = _light;

            _skyMaterial = new Material(Resources.Load<Shader>("Shaders/ShiftSky")) { name = "Sky" };
            RenderSettings.skybox = _skyMaterial;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.3f, 0.3f, 0.35f);
            RenderSettings.fog = false;

            _presets["Sunset"] = new[]
            {
                Key(0.00f, "#3E5C9C", "#FFA463", "#F0A68C", "#FFB86E", 2.0f, "#9496B8", "#B08272", "#FFC08C", "#7E6CA6", 0.0013f),
                Key(0.25f, "#33478A", "#FF8A4E", "#E88F7A", "#FF9750", 1.7f, "#8880AA", "#A07068", "#FFA47A", "#6E5E98", 0.0015f),
                Key(0.45f, "#232961", "#EB6B4D", "#99616B", "#FF7340", 1.0f, "#62558A", "#78525A", "#F28066", "#4E4474", 0.0019f),
                Key(0.60f, "#0D0F2B", "#5C3852", "#382B45", "#000000", 0.0f, "#2E2E52", "#241F33", "#73526B", "#262442", 0.0022f),
                Key(0.78f, "#03050E", "#0F1A33", "#101624", "#000000", 0.0f, "#1C2340", "#10131F", "#4A5675", "#151829", 0.0022f),
                Key(1.00f, "#03050E", "#0F1A33", "#101624", "#000000", 0.0f, "#1C2340", "#10131F", "#4A5675", "#151829", 0.0042f)
            };
            // A cold, clear dusk: pale ice-blue horizon, low white sun, violet shadows, a green-teal night.
            _presets["Frost"] = new[]
            {
                Key(0.00f, "#4F7FBF", "#D8E9F2", "#A9C6DA", "#F4F1E6", 1.8f, "#9FB8D6", "#6E7F99", "#F2F6FA", "#8597C2", 0.0016f),
                Key(0.25f, "#3D69AD", "#C4DCEB", "#93B2CF", "#E6E6DC", 1.5f, "#8EA6CC", "#62718C", "#E0E9F2", "#7586B5", 0.0018f),
                Key(0.45f, "#273F80", "#8FB3D1", "#5C7BA0", "#C9D6E8", 0.9f, "#64789E", "#4A566E", "#B8CBE0", "#56628F", 0.0021f),
                Key(0.60f, "#0B1830", "#2E5560", "#1C3340", "#000000", 0.0f, "#2A3E52", "#1A2433", "#5A8090", "#1E2C40", 0.0024f),
                Key(0.78f, "#020812", "#0A2228", "#0A161C", "#000000", 0.0f, "#18303A", "#0C161C", "#3E6670", "#102028", 0.0024f),
                Key(1.00f, "#020812", "#0A2228", "#0A161C", "#000000", 0.0f, "#18303A", "#0C161C", "#3E6670", "#102028", 0.0044f)
            };
            // A soft blossom morning: powder-blue zenith over a rose horizon, warm pale sun, lilac shadows.
            _presets["Blossom"] = new[]
            {
                Key(0.00f, "#6E9BD6", "#FFC9D6", "#F7B7C8", "#FFE8D0", 1.9f, "#B7B4D8", "#C49AA4", "#FFE2EA", "#A893C2", 0.0012f),
                Key(0.25f, "#5A83C8", "#FFB2C4", "#EFA0B6", "#FFD2B8", 1.7f, "#A6A0CC", "#B48890", "#FFCCD8", "#9682B6", 0.0014f),
                Key(0.45f, "#3E5594", "#E890AE", "#B87094", "#FFB09A", 1.0f, "#7C6FA4", "#845C6C", "#F0A6BC", "#6A5A92", 0.0018f),
                Key(0.60f, "#121838", "#4A3460", "#2A2240", "#000000", 0.0f, "#2E2A4C", "#1C1626", "#6A5684", "#241E3A", 0.0022f),
                Key(0.78f, "#05061A", "#1A1636", "#121024", "#000000", 0.0f, "#1E1E3C", "#12101C", "#4A4670", "#18162C", 0.0022f),
                Key(1.00f, "#05061A", "#1A1636", "#121024", "#000000", 0.0f, "#1E1E3C", "#12101C", "#4A4670", "#18162C", 0.0042f)
            };
            // A clear warm afternoon: deep blue zenith, a pale gold haze low down, a strong sun and bright white clouds,
            // easing into an amber evening.
            _presets["Highsun"] = new[]
            {
                Key(0.00f, "#2F6FC4", "#CFE2F0", "#E8D9B8", "#FFF4DC", 2.2f, "#A9C2E0", "#9C8466", "#FFFFFF", "#9FB2CC", 0.0010f),
                Key(0.30f, "#2B64B8", "#C6DAEA", "#E6CFA6", "#FFE8C4", 2.0f, "#9FB8D8", "#94785A", "#FFF8EE", "#96A8C4", 0.0011f),
                Key(0.50f, "#3A5A9E", "#F2C48E", "#E09A62", "#FFC27A", 1.3f, "#8E98B8", "#8A6446", "#FFD8A8", "#8A7E9C", 0.0015f),
                Key(0.62f, "#141E3E", "#6A4A4E", "#3A2C34", "#000000", 0.0f, "#2C3048", "#1E1A1E", "#7A6270", "#262A40", 0.0020f),
                Key(0.78f, "#060A1E", "#1C2034", "#121420", "#000000", 0.0f, "#1E2238", "#12121A", "#464C6A", "#181C2E", 0.0020f),
                Key(1.00f, "#060A1E", "#1C2034", "#121420", "#000000", 0.0f, "#1E2238", "#12121A", "#464C6A", "#181C2E", 0.0040f)
            };
            // A golden morning: pale gold low sky under a soft blue, a warm low sun and a light fog in the distance,
            // clearing towards midday, then a rosy evening.
            _presets["Mist"] = new[]
            {
                Key(0.00f, "#7FA6CF", "#F3D9A8", "#EFC892", "#FFE3B0", 1.8f, "#B8B6B0", "#A08A6A", "#FFF1DA", "#A8A49E", 0.0024f),
                Key(0.25f, "#5E8FC8", "#E8E0C8", "#E2CDA6", "#FFEED0", 2.0f, "#A8B4C4", "#98806A", "#FFF8EC", "#9CA6B4", 0.0018f),
                Key(0.48f, "#46609E", "#F0B48C", "#DC8E70", "#FFB48A", 1.1f, "#8E8AA8", "#84604E", "#FFCCB0", "#80789A", 0.0020f),
                Key(0.60f, "#151C3C", "#5C4456", "#352A38", "#000000", 0.0f, "#2C2E48", "#1C181E", "#705C70", "#252840", 0.0024f),
                Key(0.78f, "#070B1F", "#1E2236", "#131522", "#000000", 0.0f, "#1E2238", "#12121A", "#464C6A", "#181C2E", 0.0024f),
                Key(1.00f, "#070B1F", "#1E2236", "#131522", "#000000", 0.0f, "#1E2238", "#12121A", "#464C6A", "#181C2E", 0.0042f)
            };
            Preset = "Sunset";
            _keys = _presets[Preset];
            Apply();
        }

        /// <summary>
        /// Switches to a level's sky preset, blending over the given time (0 switches at once). Unknown names keep
        /// the current sky and log an error.
        /// </summary>
        public void SetPreset(string name, float blendSeconds)
        {
            if (string.IsNullOrEmpty(name) || name == Preset)
            {
                return;
            }
            if (!_presets.TryGetValue(name, out SkyKey[] keys))
            {
                Debug.LogError($"[TheShift] Unknown sky preset '{name}'");
                return;
            }
            Preset = name;
            if (blendSeconds <= 0f)
            {
                _keys = keys;
                _blend = 1f;
                Apply();
                return;
            }
            _fromKeys = _keys;
            _keys = keys;
            _blend = 0f;
            _blendSpeed = 1f / blendSeconds;
        }

        private static SkyKey Key(float t, string zenith, string horizon, string low, string sun, float sunIntensity, string ambSky, string ambGround, string cloudLit, string cloudShade, float fog)
        {
            return new SkyKey
            {
                T = t,
                Zenith = Hex(zenith),
                Horizon = Hex(horizon),
                Low = Hex(low),
                Sun = Hex(sun) * sunIntensity,
                AmbientSky = Hex(ambSky),
                AmbientGround = Hex(ambGround),
                CloudLit = Hex(cloudLit),
                CloudShade = Hex(cloudShade),
                FogDensity = fog
            };
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }

        private void Update()
        {
            if (Running)
            {
                TimeOfDay = Mathf.Min(1f, TimeOfDay + Time.deltaTime / Levels.DayLengthSeconds);
            }
            if (_blend < 1f)
            {
                _blend = Mathf.Min(1f, _blend + Time.unscaledDeltaTime * _blendSpeed);
            }
            Apply();
        }

        private SkyKey Sample(float t)
        {
            SkyKey current = Sample(_keys, t);
            if (_blend >= 1f || _fromKeys == null)
            {
                return current;
            }
            float f = Mathf.SmoothStep(0f, 1f, _blend);
            return Mix(Sample(_fromKeys, t), current, f);
        }

        private static SkyKey Mix(SkyKey a, SkyKey b, float f)
        {
            return new SkyKey
            {
                T = b.T,
                Zenith = Color.Lerp(a.Zenith, b.Zenith, f),
                Horizon = Color.Lerp(a.Horizon, b.Horizon, f),
                Low = Color.Lerp(a.Low, b.Low, f),
                Sun = Color.Lerp(a.Sun, b.Sun, f),
                AmbientSky = Color.Lerp(a.AmbientSky, b.AmbientSky, f),
                AmbientGround = Color.Lerp(a.AmbientGround, b.AmbientGround, f),
                CloudLit = Color.Lerp(a.CloudLit, b.CloudLit, f),
                CloudShade = Color.Lerp(a.CloudShade, b.CloudShade, f),
                FogDensity = Mathf.Lerp(a.FogDensity, b.FogDensity, f)
            };
        }

        private static SkyKey Sample(SkyKey[] keys, float t)
        {
            for (int i = 0; i < keys.Length - 1; i++)
            {
                if (t <= keys[i + 1].T)
                {
                    float f = Mathf.InverseLerp(keys[i].T, keys[i + 1].T, t);
                    f = f * f * (3f - 2f * f);
                    SkyKey a = keys[i];
                    SkyKey b = keys[i + 1];
                    SkyKey mixed = Mix(a, b, f);
                    mixed.T = t;
                    return mixed;
                }
            }
            return keys[keys.Length - 1];
        }

        private static Vector3 FromAngles(float azimuthDeg, float elevationDeg)
        {
            float a = azimuthDeg * Mathf.Deg2Rad;
            float e = elevationDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e)).normalized;
        }

        private void Apply()
        {
            float t = TimeOfDay;
            SkyKey k = Sample(t);

            float sunElevation = Mathf.Lerp(12f, -16f, Mathf.Clamp01(t / 0.62f));
            if (t > 0.62f)
            {
                sunElevation = Mathf.Lerp(-16f, -26f, (t - 0.62f) / 0.38f);
            }
            Vector3 sunDir = FromAngles(_sunAzimuth, sunElevation);
            float moonElevation = Mathf.Lerp(-12f, 38f, Mathf.Clamp01((t - 0.35f) / 0.6f));
            Vector3 moonDir = FromAngles(_sunAzimuth + 155f, moonElevation);
            SunDirection = sunDir;

            float sunVisible = Mathf.Clamp01((sunElevation + 3f) / 7f);
            float moonVisible = Mathf.Clamp01((moonElevation + 2f) / 10f) * Mathf.Clamp01((t - 0.45f) / 0.2f);
            NightAmount = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.78f, t));

            Color moonColor = new Color(0.5f, 0.6f, 0.9f) * 0.55f;
            float sunStrength = sunVisible * Mathf.Max(k.Sun.r, Mathf.Max(k.Sun.g, k.Sun.b));
            float moonStrength = moonVisible * 0.55f;
            if (sunStrength >= moonStrength)
            {
                _light.transform.rotation = Quaternion.LookRotation(-sunDir);
                _light.color = k.Sun * sunVisible;
                _light.intensity = 1f;
            }
            else
            {
                _light.transform.rotation = Quaternion.LookRotation(-moonDir);
                _light.color = moonColor * moonVisible;
                _light.intensity = 1f;
            }
            _light.shadowStrength = Mathf.Lerp(0.88f, 0.6f, NightAmount);

            Shader.SetGlobalColor("_ShiftSkyZenith", k.Zenith);
            Shader.SetGlobalColor("_ShiftSkyHorizon", k.Horizon);
            Shader.SetGlobalColor("_ShiftSkyLow", k.Low);
            Shader.SetGlobalVector("_ShiftSunDir", new Vector4(sunDir.x, sunDir.y, sunDir.z, Mathf.Clamp01((sunElevation + 8f) / 10f)));
            Shader.SetGlobalColor("_ShiftSunColor", k.Sun.maxColorComponent > 0.01f ? k.Sun : (Color)(new Color(1f, 0.45f, 0.3f) * 0.6f));
            Shader.SetGlobalVector("_ShiftMoonDir", new Vector4(moonDir.x, moonDir.y, moonDir.z, moonVisible));
            Shader.SetGlobalColor("_ShiftMoonColor", new Color(0.82f, 0.86f, 1f));
            Shader.SetGlobalColor("_ShiftAmbientSky", k.AmbientSky);
            Shader.SetGlobalColor("_ShiftAmbientGround", k.AmbientGround);
            Shader.SetGlobalColor("_ShiftCloudLit", k.CloudLit);
            Shader.SetGlobalColor("_ShiftCloudShade", k.CloudShade);
            Shader.SetGlobalVector("_ShiftFog", new Vector4(k.FogDensity, 55f, GameConfig.CloudSeaHeight + 30f, 0.9f));
            Shader.SetGlobalVector("_ShiftGlow", new Vector4(0.9f + NightAmount * 1.6f, Time.timeSinceLevelLoad, NightAmount, 1f));
        }
    }
}
