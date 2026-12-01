using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace TheShift.EditorTools
{
    /// <summary>Batch-mode builds: -executeMethod TheShift.EditorTools.BuildScript.BuildWeb / BuildWindows / BuildLinux / BuildAll.</summary>
    public static class BuildScript
    {
        public const string WebFolder = "Builds/Web";
        public const string WindowsExe = "Builds/Windows/TheShift.exe";
        public const string LinuxExe = "Builds/Linux/TheShift.x86_64";

        [MenuItem("The Shift/Build web")]
        public static void BuildWeb()
        {
            Build(BuildTarget.WebGL, WebFolder);
        }

        [MenuItem("The Shift/Build Windows")]
        public static void BuildWindows()
        {
            Build(BuildTarget.StandaloneWindows64, WindowsExe);
        }

        [MenuItem("The Shift/Build Linux")]
        public static void BuildLinux()
        {
            Build(BuildTarget.StandaloneLinux64, LinuxExe);
        }

        public static void BuildAll()
        {
            BuildWindows();
            BuildLinux();
            BuildWeb();
        }

        public static void SetupAndBuildAll()
        {
            ProjectSetup.Run();
            BuildAll();
        }

        private static void Build(BuildTarget target, string path)
        {
            if (!File.Exists(ProjectSetup.ScenePath))
            {
                ProjectSetup.Run();
            }
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.ScenePath },
                locationPathName = path,
                target = target,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log($"[TheShift] Build {target}: {summary.result}, {summary.totalSize / (1024f * 1024f):F1} MB, {summary.totalTime.TotalSeconds:F0}s, errors {summary.totalErrors}");
            if (summary.result != BuildResult.Succeeded && Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }
        }
    }
}
