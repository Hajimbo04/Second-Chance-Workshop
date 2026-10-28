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

            // Query enabled scenes from Build Settings
            string[] scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled && !string.IsNullOrEmpty(s.path))
                .Select(s => s.path)
                .ToArray();

            // Fallback safety: If EditorBuildSettings was somehow empty in batch mode, use the project's known scenes
            if (scenes == null || scenes.Length == 0)
            {
                Debug.LogWarning("EditorBuildSettings.scenes was empty! Falling back to default scene list.");
                scenes = new string[]
                {
                    "Assets/Scenes/Main_Menu.unity",
                    "Assets/Scenes/Proto_v3.unity"
                };
            }

            Debug.Log($"Building with {scenes.Length} scenes: " + string.Join(", ", scenes));

            string buildPath = "build/StandaloneWindows64/StandaloneWindows64.exe";
            string buildDir = Path.GetDirectoryName(buildPath);
            if (!string.IsNullOrEmpty(buildDir) && !Directory.Exists(buildDir))
            {
                Directory.CreateDirectory(buildDir);
            }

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
    }
}

