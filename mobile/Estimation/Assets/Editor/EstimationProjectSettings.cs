using UnityEditor;
using UnityEngine;

namespace Estimation.EditorTools
{
    /// <summary>
    /// Applies the Player Settings called for in Docs/UnitySetupGuide.md
    /// Part 1, programmatically instead of by hand: bundle identifier,
    /// landscape orientation, IL2CPP + ARM64, min OS versions.
    ///
    /// Safe to re-run any time (idempotent) — also runs once automatically
    /// on editor load via EstimationAutoSetup.
    /// </summary>
    public static class EstimationProjectSettings
    {
        public const string BundleIdentifier = "com.estimation.game";
        private const string CompanyName = "Estimation Games";
        private const string ProductName = "Estimation";

        [MenuItem("Estimation/Setup/Apply Recommended Project Settings")]
        public static void Apply()
        {
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.productName = ProductName;
            PlayerSettings.bundleVersion = string.IsNullOrEmpty(PlayerSettings.bundleVersion)
                ? "0.1.0"
                : PlayerSettings.bundleVersion;

            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, BundleIdentifier);
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, BundleIdentifier);

            // GDD reference design is landscape-only (table + hand bar layout).
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            PlayerSettings.SetApiCompatibilityLevel(BuildTargetGroup.Android, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.SetApiCompatibilityLevel(BuildTargetGroup.iOS, ApiCompatibilityLevel.NET_Standard);

            // IL2CPP is required on iOS and recommended on Android (also required
            // if/when Unity IAP or other native plugins are added).
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.iOS, ScriptingImplementation.IL2CPP);

            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24; // Android 7.0+
            if (PlayerSettings.Android.bundleVersionCode < 1)
                PlayerSettings.Android.bundleVersionCode = 1;

            PlayerSettings.iOS.targetOSVersionString = "13.0";
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;

            Debug.Log("[Estimation] Recommended project settings applied " +
                      "(bundle id, landscape orientation, IL2CPP, ARM64, min OS versions). " +
                      "Next: Estimation > Setup > 1) Import TMP Essential Resources, " +
                      "then Estimation > Setup > 2) Assemble Table Scene.");
        }
    }
}
