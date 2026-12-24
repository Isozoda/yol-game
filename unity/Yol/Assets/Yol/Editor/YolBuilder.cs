using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Yol.EditorTools
{
    // Exports the Xcode project for iPhone:
    //   unity build <project> --target iOS --execute-method Yol.EditorTools.YolBuilder.BuildIOS
    // Optional environment: YOL_BUNDLE_ID (default tj.yol.game), YOL_TEAM_ID (Apple team for automatic signing).
    public static class YolBuilder
    {
        // Android phone (the main target):
        //   unity build <project> --target Android --execute-method Yol.EditorTools.YolBuilder.BuildAndroid
        // Writes Builds/Android/Yol.apk (IL2CPP, ARM64), signed with Unity's debug key: fine for
        // installing on your own phone with `adb install -r`, not for Google Play.
        [MenuItem("Yol/Build Android (APK)")]
        public static void BuildAndroid()
        {
            YolSetup.Run();
            string bundle = Environment.GetEnvironmentVariable("YOL_BUNDLE_ID");
            if (string.IsNullOrEmpty(bundle)) bundle = "tj.yol.game";
            var android = UnityEditor.Build.NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, bundle);
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.bundleVersion = "0.42.0";
            PlayerSettings.Android.bundleVersionCode = 47;
            EditorUserBuildSettings.buildAppBundle = false;

            var options = new BuildPlayerOptions
            {
                scenes = new[] { YolSetup.ScenePath },
                locationPathName = "Builds/Android/Yol.apk",
                target = BuildTarget.Android,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"Yol: Android build {report.summary.result}, {report.summary.totalErrors} error(s), {report.summary.totalSize / (1024 * 1024)} MB, output {report.summary.outputPath}");
            if (report.summary.result != BuildResult.Succeeded)
            {
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw new Exception("Android build failed: " + report.summary.result);
            }
        }

        [MenuItem("Yol/Build iOS (Xcode project)")]
        public static void BuildIOS()
        {
            YolSetup.Run();
            string bundle = Environment.GetEnvironmentVariable("YOL_BUNDLE_ID");
            if (string.IsNullOrEmpty(bundle)) bundle = "tj.yol.game";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, bundle);
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.iOS.appleEnableAutomaticSigning = true;
            string team = Environment.GetEnvironmentVariable("YOL_TEAM_ID");
            if (!string.IsNullOrEmpty(team)) PlayerSettings.iOS.appleDeveloperTeamID = team;

            var options = new BuildPlayerOptions
            {
                scenes = new[] { YolSetup.ScenePath },
                locationPathName = "Builds/iOS",
                target = BuildTarget.iOS,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"Yol: iOS build {report.summary.result}, {report.summary.totalErrors} error(s), output {report.summary.outputPath}");
            if (report.summary.result != BuildResult.Succeeded)
            {
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw new Exception("iOS build failed: " + report.summary.result);
            }
        }
    }
}
