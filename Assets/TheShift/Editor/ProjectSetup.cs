using System.IO;
using System.Linq;
using TheShift.Testing;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TheShift.EditorTools
{
    /// <summary>
    /// One-shot project configuration, runnable from the menu or in batch mode:
    /// creates the main scene, tunes the render pipeline for the voxel world, and sets player options.
    /// </summary>
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/Scenes/Main.unity";
        private const string RpAssetPath = "Assets/Settings/PC_RPAsset.asset";
        private const string RendererPath = "Assets/Settings/PC_Renderer.asset";
        private const string IconPath = "Assets/TheShift/Art/Icon.png";
        public const string Version = "1.3.0";

        [MenuItem("The Shift/Set up project")]
        public static void Run()
        {
            CreateScene();
            ConfigureRenderPipeline();
            ConfigureQuality();
            ConfigurePlayer();
            AssetDatabase.SaveAssets();
            Debug.Log("[TheShift] Project setup complete");
        }

        private static void CreateScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var game = new GameObject("Game");
            game.AddComponent<GameDirector>();
            var bridge = new GameObject("PlaytestBridge");
            bridge.AddComponent<PlaytestBridge>();
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        private static void ConfigureRenderPipeline()
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(RpAssetPath);
            if (asset == null)
            {
                Debug.LogError("[TheShift] URP asset not found at " + RpAssetPath);
                return;
            }
            var so = new SerializedObject(asset);
            Set(so, "m_RequireDepthTexture", false);
            Set(so, "m_RequireOpaqueTexture", false);
            Set(so, "m_SupportsHDR", true);
            Set(so, "m_MSAA", 1);
            Set(so, "m_RenderScale", 1f);
            Set(so, "m_MainLightShadowsSupported", true);
            Set(so, "m_MainLightShadowmapResolution", 2048);
            Set(so, "m_AdditionalLightsRenderingMode", 0);
            Set(so, "m_AdditionalLightShadowsSupported", false);
            Set(so, "m_ShadowDistance", GameConfig.ShadowDistance);
            Set(so, "m_ShadowCascadeCount", 3);
            Set(so, "m_Cascade3Split", new Vector2(0.12f, 0.36f));
            Set(so, "m_CascadeBorder", 0.15f);
            Set(so, "m_ShadowDepthBias", 1.0f);
            Set(so, "m_ShadowNormalBias", 0.9f);
            Set(so, "m_SoftShadowsSupported", true);
            Set(so, "m_SoftShadowQuality", 2);
            Set(so, "m_UseAdaptivePerformance", false);
            Set(so, "m_SupportsTerrainHoles", false);
            Set(so, "m_EnableLODCrossFade", false);
            Set(so, "m_SupportDataDrivenLensFlare", false);
            Set(so, "m_SupportScreenSpaceLensFlare", false);
            Set(so, "m_UseSRPBatcher", true);
            Set(so, "m_ColorGradingMode", 0);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer != null)
            {
                // Ambient occlusion is baked into the voxel vertices, so screen-space AO is removed outright
                // (a disabled feature is still constructed in the player and fails once its shaders are stripped).
                foreach (var feature in renderer.rendererFeatures.ToArray())
                {
                    if (feature != null)
                    {
                        AssetDatabase.RemoveObjectFromAsset(feature);
                        Object.DestroyImmediate(feature, true);
                    }
                }
                var rso = new SerializedObject(renderer);
                Set(rso, "m_RenderingMode", 0);
                Set(rso, "m_DepthPrimingMode", 0);
                rso.FindProperty("m_RendererFeatures").ClearArray();
                rso.FindProperty("m_RendererFeatureMap").ClearArray();
                rso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(renderer);
                AssetDatabase.SaveAssets();
            }
            GraphicsSettings.defaultRenderPipeline = asset;
        }

        private static void ConfigureQuality()
        {
            var asset = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(RpAssetPath);
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = asset;
                QualitySettings.vSyncCount = 1;
                QualitySettings.antiAliasing = 0;
            }
            QualitySettings.SetQualityLevel(current, false);

            // Use the same quality tier everywhere, including the browser.
            var qualityAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            if (qualityAsset.Length > 0)
            {
                var so = new SerializedObject(qualityAsset[0]);
                var defaults = so.FindProperty("m_PerPlatformDefaultQuality");
                if (defaults != null)
                {
                    for (int i = 0; i < defaults.arraySize; i++)
                    {
                        var entry = defaults.GetArrayElementAtIndex(i);
                        entry.FindPropertyRelative("second").intValue = 1;
                    }
                }
                var levels = so.FindProperty("m_QualitySettings");
                if (levels != null)
                {
                    for (int i = 0; i < levels.arraySize; i++)
                    {
                        var excluded = levels.GetArrayElementAtIndex(i).FindPropertyRelative("excludedTargetPlatforms");
                        if (excluded != null)
                        {
                            excluded.ClearArray();
                        }
                    }
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "The Shift";
            PlayerSettings.productName = "The Shift";
            PlayerSettings.bundleVersion = Version;
            ConfigureIcon();
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.usePlayerLog = true;
            PlayerSettings.SplashScreen.show = false;

            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.template = "PROJECT:TheShift";
            PlayerSettings.WebGL.dataCaching = false;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.WebGL.powerPreference = WebGLPowerPreference.HighPerformance;
            PlayerSettings.WebGL.initialMemorySize = 256;
            PlayerSettings.WebGL.maximumMemorySize = 2048;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Low);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.Standalone, ApiCompatibilityLevel.NET_Standard);
        }

        /// <summary>The app icon is a real in-game render of a tuft (see docs/press).</summary>
        private static void ConfigureIcon()
        {
            var importer = AssetImporter.GetAtPath(IconPath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning("[TheShift] Icon not found at " + IconPath);
                return;
            }
            importer.textureType = TextureImporterType.Default;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        }

        private static void Set(SerializedObject so, string name, bool value)
        {
            var p = so.FindProperty(name);
            if (p == null)
            {
                Debug.LogWarning("[TheShift] Missing property " + name);
                return;
            }
            p.boolValue = value;
        }

        private static void Set(SerializedObject so, string name, int value)
        {
            var p = so.FindProperty(name);
            if (p == null)
            {
                Debug.LogWarning("[TheShift] Missing property " + name);
                return;
            }
            p.intValue = value;
        }

        private static void Set(SerializedObject so, string name, float value)
        {
            var p = so.FindProperty(name);
            if (p == null)
            {
                Debug.LogWarning("[TheShift] Missing property " + name);
                return;
            }
            p.floatValue = value;
        }

        private static void Set(SerializedObject so, string name, Vector2 value)
        {
            var p = so.FindProperty(name);
            if (p == null)
            {
                Debug.LogWarning("[TheShift] Missing property " + name);
                return;
            }
            p.vector2Value = value;
        }
    }
}
