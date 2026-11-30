using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RuneDefense.Editor
{
    /// <summary>
    /// Android APK build for Meta Quest 3. Run via -executeMethod RuneDefense.Editor.BuildScript.BuildAndroid.
    /// </summary>
    public static class BuildScript
    {
        private const string OutputApk = "Builds/RuneDefense.apk";
        private const string FallbackScene = "Assets/_Project/Scenes/Bootstrap.unity";

        [MenuItem("Rune Defense/Build Android APK")]
        public static void BuildAndroid()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogWarning($"[Build] no scenes enabled, falling back to {FallbackScene}");
                scenes = new[] { FallbackScene };
            }

            var missing = scenes.Where(s => !File.Exists(s)).ToArray();
            if (missing.Length > 0)
            {
                Debug.LogError($"[Build] missing scenes: {string.Join(", ", missing)}");
                if (Application.isBatchMode) EditorApplication.Exit(2);
                return;
            }

            var contentErrors = ContentValidator.ValidateAll();
            if (contentErrors.Count > 0)
            {
                ContentValidator.Report(contentErrors);
                Debug.LogError("[Build] aborted: content validation failed");
                if (Application.isBatchMode) EditorApplication.Exit(5);
                return;
            }

            EditorUserBuildSettings.buildAppBundle = false;
            Directory.CreateDirectory(Path.GetDirectoryName(OutputApk) ?? "Builds");

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputApk,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            };

            Debug.Log($"[Build] scenes: {string.Join(", ", scenes)}");
            Debug.Log($"[Build] output: {OutputApk}");

            BuildReport report;
            try
            {
                report = BuildPipeline.BuildPlayer(options);
            }
            catch (Exception e)
            {
                Debug.LogError($"[Build] exception: {e}");
                if (Application.isBatchMode) EditorApplication.Exit(3);
                return;
            }

            var summary = report.summary;
            Debug.Log($"[Build] result={summary.result} size={summary.totalSize / (1024 * 1024)} MB " +
                      $"errors={summary.totalErrors} warnings={summary.totalWarnings} time={summary.totalTime}");

            if (Application.isBatchMode)
                EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 4);
        }
    }
}
