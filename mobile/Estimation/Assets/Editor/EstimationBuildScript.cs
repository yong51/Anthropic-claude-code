using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Estimation.EditorTools
{
    /// <summary>
    /// Build entry points for Android and iOS, usable from the Editor menu
    /// or headless via:
    ///   Unity -batchmode -quit -projectPath mobile/Estimation \
    ///     -executeMethod Estimation.EditorTools.EstimationBuildScript.BuildAndroidAab
    ///
    /// Android release signing reads from environment variables so CI never
    /// needs the keystore committed to source control:
    ///   ANDROID_KEYSTORE_PATH, ANDROID_KEYSTORE_PASS, ANDROID_KEY_ALIAS, ANDROID_KEY_PASS
    /// Without them, builds fall back to Unity's debug keystore — fine for
    /// local device testing, NOT valid for a Play Console upload.
    /// </summary>
    public static class EstimationBuildScript
    {
        // Table must be first so it's the scene that launches on cold start.
        private static readonly string[] ScenePaths =
            { EstimationSceneBuilder.ScenePath, EstimationSceneBuilder.ProfileScenePath };

        [MenuItem("Estimation/Build/Android AAB (Release)")]
        public static void BuildAndroidAab() => BuildAndroid(BuildOptions.None, asBundle: true);

        [MenuItem("Estimation/Build/Android APK (Debug, on device)")]
        public static void BuildAndroidApkDebug() =>
            BuildAndroid(BuildOptions.Development | BuildOptions.AllowDebugging, asBundle: false);

        [MenuItem("Estimation/Build/iOS Xcode Project")]
        public static void BuildIos()
        {
            RequireSceneExists();
            EstimationProjectSettings.Apply();

            var outputDir = "Build/iOS";
            Directory.CreateDirectory(outputDir);

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = ScenePaths,
                locationPathName = outputDir,
                target = BuildTarget.iOS,
                options = BuildOptions.None
            });

            LogSummary(report);
            Debug.Log($"[Estimation] Xcode project generated at {outputDir}. Open it in Xcode, " +
                       "set your signing team, then Archive → upload to TestFlight.");
        }

        public static void BuildAndroid(BuildOptions options, bool asBundle)
        {
            RequireSceneExists();
            EstimationProjectSettings.Apply();

            EditorUserBuildSettings.buildAppBundle = asBundle;
            ApplyAndroidKeystoreFromEnvironment();

            var outputDir = "Build/Android";
            Directory.CreateDirectory(outputDir);
            var outputPath = Path.Combine(outputDir, asBundle ? "Estimation.aab" : "Estimation.apk");

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = ScenePaths,
                locationPathName = outputPath,
                target = BuildTarget.Android,
                options = options
            });

            LogSummary(report);
        }

        private static void RequireSceneExists()
        {
            if (!File.Exists(EstimationSceneBuilder.ScenePath))
                throw new InvalidOperationException(
                    "Table.unity doesn't exist yet. Run Estimation > Setup > 2) Assemble Table Scene first.");
            if (!File.Exists(EstimationSceneBuilder.ProfileScenePath))
                throw new InvalidOperationException(
                    "Profile.unity doesn't exist yet. Run Estimation > Setup > 3) Assemble Profile Scene first.");
        }

        private static void ApplyAndroidKeystoreFromEnvironment()
        {
            var keystorePath = Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PATH");
            var keystorePass = Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PASS");
            var keyAlias = Environment.GetEnvironmentVariable("ANDROID_KEY_ALIAS");
            var keyPass = Environment.GetEnvironmentVariable("ANDROID_KEY_PASS");

            if (string.IsNullOrEmpty(keystorePath))
            {
                Debug.LogWarning("[Estimation] ANDROID_KEYSTORE_PATH not set — using Unity's debug " +
                                  "keystore. Fine for local device testing, NOT valid for a Play Console " +
                                  "upload. Create a release keystore (Player Settings > Publishing " +
                                  "Settings) and back it up before your first real release — losing it " +
                                  "means you can never update the app again.");
                return;
            }

            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = keystorePath;
            PlayerSettings.Android.keystorePass = keystorePass;
            PlayerSettings.Android.keyaliasName = keyAlias;
            PlayerSettings.Android.keyaliasPass = keyPass;
        }

        private static void LogSummary(BuildReport report)
        {
            var summary = report.summary;
            Debug.Log($"[Estimation] Build {summary.result} — {summary.totalSize} bytes, " +
                       $"{summary.totalErrors} errors, {summary.totalWarnings} warnings, " +
                       $"output: {summary.outputPath}");

            if (summary.result != BuildResult.Succeeded)
                throw new Exception($"[Estimation] Build failed: {summary.result}");
        }
    }
}
