using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CustomBuilderAction
{
    public static class CustomBuildScript
    {
        public static void BuildWindows()
        {
            Debug.Log("Starting Custom Windows 64-bit Build...");

            string[] scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled && !string.IsNullOrEmpty(s.path))
                .Select(s => s.path)
                .ToArray();

            if (scenes == null || scenes.Length == 0)
            {
                Debug.LogWarning("EditorBuildSettings.scenes was empty! Falling back to default scene list.");
                scenes = new string[]
                {
                    "Assets/Scenes/Main_Menu.unity",
                    "Assets/Scenes/Proto_v3.unity"
                };
            }

            string buildPath = "build/StandaloneWindows64/SecondChanceWorkshop.exe";
            string buildDir = Path.GetDirectoryName(buildPath);

            if (!string.IsNullOrEmpty(buildDir) && !Directory.Exists(buildDir))
                Directory.CreateDirectory(buildDir);

            BuildPlayerOptions buildPlayerOptions = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = buildPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(buildPlayerOptions);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"Build succeeded! Total size: {summary.totalSize} bytes");
                EditorApplication.Exit(0);
            }
            else
            {
                Debug.LogError($"Build failed with result: {summary.result}, errors: {summary.totalErrors}");
                EditorApplication.Exit(101);
            }
        }

        public static void BuildWebGL()
        {
            Debug.Log("Starting Custom WebGL Build...");

            string[] scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled && !string.IsNullOrEmpty(s.path))
                .Select(s => s.path)
                .ToArray();

            if (scenes == null || scenes.Length == 0)
            {
                Debug.LogWarning("EditorBuildSettings.scenes was empty! Falling back to default scene list.");
                scenes = new string[]
                {
                    "Assets/Scenes/Main_Menu.unity",
                    "Assets/Scenes/Proto_v3.unity"
                };
            }

            string buildPath = "build/WebGL";
            string buildDir = buildPath;

            if (!Directory.Exists(buildDir))
                Directory.CreateDirectory(buildDir);

            BuildPlayerOptions buildPlayerOptions = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = buildPath,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(buildPlayerOptions);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"WebGL build succeeded! Total size: {summary.totalSize} bytes");
                EditorApplication.Exit(0);
            }
            else
            {
                Debug.LogError($"WebGL build failed with result: {summary.result}, errors: {summary.totalErrors}");
                EditorApplication.Exit(101);
            }
        }
    }
}