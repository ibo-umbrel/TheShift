using System.IO;
using Dawnreach.Core;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dawnreach.EditorTools
{
    /// <summary>
    /// Headless build entry points:
    ///   Unity -batchmode -quit -projectPath . -executeMethod Dawnreach.EditorTools.BuildScript.BuildAll
    /// </summary>
    public static class BuildScript
    {
        private const string ScenePath = "Assets/Scenes/Dawnreach.unity";
        private const string WebGLPath = "Builds/WebGL";
        private const string WindowsPath = "Builds/Windows/Dawnreach.exe";

        [MenuItem("Dawnreach/Prepare project")]
        public static void PrepareProject()
        {
            CreateScene();
            ConfigurePlayer();
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Dawnreach/Build WebGL")]
        public static void BuildWebGL()
        {
            PrepareProject();
            Build(BuildTarget.WebGL, BuildTargetGroup.WebGL, WebGLPath);
        }

        [MenuItem("Dawnreach/Build Windows")]
        public static void BuildWindows()
        {
            PrepareProject();
            Build(BuildTarget.StandaloneWindows64, BuildTargetGroup.Standalone, WindowsPath);
        }

        public static void BuildAll()
        {
            PrepareProject();
            bool web = Build(BuildTarget.WebGL, BuildTargetGroup.WebGL, WebGLPath);
            bool win = Build(BuildTarget.StandaloneWindows64, BuildTargetGroup.Standalone, WindowsPath);
            if (Application.isBatchMode) EditorApplication.Exit(web && win ? 0 : 1);
        }

        public static void BuildWebGLBatch()
        {
            BuildWebGL();
            if (Application.isBatchMode) EditorApplication.Exit(lastSucceeded ? 0 : 1);
        }

        public static void BuildWindowsBatch()
        {
            BuildWindows();
            if (Application.isBatchMode) EditorApplication.Exit(lastSucceeded ? 0 : 1);
        }

        private static bool lastSucceeded;

        private static void CreateScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var game = new GameObject("Game");
            game.AddComponent<GameRoot>();
            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        private static void ConfigurePlayer()
        {
            PlayerSettings.productName = GameConfig.GameName;
            PlayerSettings.companyName = "Dawnreach";
            PlayerSettings.runInBackground = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.WebGL.template = "PROJECT:Dawnreach";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.powerPreference = WebGLPowerPreference.HighPerformance;
            PlayerSettings.WebGL.initialMemorySize = 256;
            try
            {
                PlayerSettings.SplashScreen.showUnityLogo = false;
                PlayerSettings.SplashScreen.show = false;
            }
            catch (System.Exception)
            {
                // Some licences require the splash screen; the build still works with it.
            }
        }

        private static bool Build(BuildTarget target, BuildTargetGroup group, string path)
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(group, target);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = target,
                targetGroup = group,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            lastSucceeded = summary.result == BuildResult.Succeeded;
            Debug.Log($"[Dawnreach] Build {target}: {summary.result}, {summary.totalSize / (1024 * 1024)} MB, {summary.totalTime.TotalSeconds:0}s, errors {summary.totalErrors}");
            return lastSucceeded;
        }
    }
}
