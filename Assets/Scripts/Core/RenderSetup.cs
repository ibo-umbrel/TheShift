using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Dawnreach.Core
{
    /// <summary>Quality, pipeline and post-processing settings, applied in code at startup.</summary>
    public static class RenderSetup
    {
        public static void ConfigurePipeline()
        {
            int pcLevel = System.Array.IndexOf(QualitySettings.names, "PC");
            if (pcLevel >= 0) QualitySettings.SetQualityLevel(pcLevel, true);
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = Application.platform == RuntimePlatform.WebGLPlayer ? -1 : 120;

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)
            {
                asset.shadowDistance = 120f;
                asset.shadowCascadeCount = 3;
                asset.cascade3Split = new Vector2(0.12f, 0.36f);
                asset.mainLightShadowmapResolution = 2048;
                asset.msaaSampleCount = Application.platform == RuntimePlatform.WebGLPlayer ? 2 : 4;
                asset.supportsHDR = true;
                asset.renderScale = 1f;
                asset.supportsCameraDepthTexture = false;
                asset.supportsCameraOpaqueTexture = false;
                asset.shadowDepthBias = 0.6f;
                asset.shadowNormalBias = 0.6f;
            }
        }

        public static Camera CreateCamera()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = go.AddComponent<Camera>();
            cam.nearClipPlane = 0.06f;
            cam.farClipPlane = 900f;
            cam.fieldOfView = 72f;
            cam.clearFlags = CameraClearFlags.Skybox;
            go.AddComponent<AudioListener>();
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            data.renderShadows = true;
            return cam;
        }

        public static Light CreateSun()
        {
            var go = new GameObject("Sun");
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.85f;
            light.intensity = 2.4f;
            return light;
        }

        public static Volume CreatePostProcessing()
        {
            var go = new GameObject("Post processing");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();

            var tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.72f);
            bloom.tint.Override(new Color(1f, 0.9f, 0.8f));

            var colour = profile.Add<ColorAdjustments>(true);
            colour.postExposure.Override(0.25f);
            colour.contrast.Override(18f);
            colour.saturation.Override(20f);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.45f);
            vignette.color.Override(new Color(0.12f, 0.05f, 0.1f));

            var balance = profile.Add<WhiteBalance>(true);
            balance.temperature.Override(6f);

            volume.sharedProfile = profile;
            return volume;
        }
    }
}
