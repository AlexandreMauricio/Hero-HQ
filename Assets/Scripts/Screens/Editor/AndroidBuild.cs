using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HeroHQ.Screens.Editor
{
    // Makes an Android build (an APK) of Battle.unity into Builds/Android/ (03 Architecture 9.3, P3-01), as PcBuild does
    // for Windows. The scene is handed to the build directly, so the project's build-scene list stays untouched. The
    // Android Player Settings it needs are committed in ProjectSettings.asset (9.2); this only checks them, so the
    // editor's Player Settings window always shows what a build uses.
    // Called by tools/build-android.sh: Unity.exe -batchmode -quit -buildTarget Android
    //   -executeMethod HeroHQ.Screens.Editor.AndroidBuild.Build
    // A failed check or build throws, so Unity exits with an error code and the script notices.
    public static class AndroidBuild
    {
        public const string OutputFolder = "Builds/Android";
        public const string ApkName = "HeroHQ.apk";
        public const string PackageName = "com.herohq.game";
        /// <summary>The name under the icon (OWNER 2026-12-22). The project's product name stays HeroHQ: Windows keeps the PC game's saved settings under it.</summary>
        public const string AppName = "Pactbreakers";
        public const string DebugStartDefine = "HEROHQ_DEBUG_START";

        [MenuItem("Hero HQ/Build for Android")]
        static void BuildFromMenu()
        {
            Build();
        }

        public static void Build()
        {
            if (!File.Exists(BattleSceneBuilder.ScenePath))
                throw new System.Exception("AndroidBuild: " + BattleSceneBuilder.ScenePath + " is missing; run tools/make-scene.sh first.");
            var package = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            if (package != PackageName)
                throw new System.Exception("AndroidBuild: the Android package name is " + package + ", not " + PackageName + " (03 Architecture 9.2).");
            if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) != ScriptingImplementation.IL2CPP
                || PlayerSettings.Android.targetArchitectures != AndroidArchitecture.ARM64)
                throw new System.Exception("AndroidBuild: Android must build with IL2CPP for ARM64 only (03 Architecture 9.2).");

            // Start clean so no file from an older build is left beside the new one.
            if (Directory.Exists(OutputFolder)) Directory.Delete(OutputFolder, true);
            Directory.CreateDirectory(OutputFolder);

            // An APK installs straight onto a phone; the store's bundle (.aab) can't. Not a Development Build: real speed.
            EditorUserBuildSettings.buildAppBundle = false;
            var options = new BuildPlayerOptions
            {
                scenes = new[] { BattleSceneBuilder.ScenePath },
                locationPathName = OutputFolder + "/" + ApkName,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            };
            // tools/build-android.sh --debug-start: the shot tool's start into battle states (DebugStart.cs) is compiled
            // in. Never for a release: a normal build leaves the define out, so none of that code is in it.
            if (System.Environment.GetEnvironmentVariable("HEROHQ_DEBUG_START_BUILD") == "1")
                options.extraScriptingDefines = new[] { DebugStartDefine };
            var projectName = PlayerSettings.productName;
            PlayerSettings.productName = AppName;
            BuildSummary summary;
            try { summary = BuildPipeline.BuildPlayer(options).summary; }
            finally { PlayerSettings.productName = projectName; }
            if (summary.result != BuildResult.Succeeded)
                throw new System.Exception("AndroidBuild failed: " + summary.result + ", " + summary.totalErrors + " error(s).");
            // The APK file's own size; summary.totalSize counts the content before it is packed (hundreds of MB).
            Debug.Log("AndroidBuild: built " + options.locationPathName + " (" + new FileInfo(options.locationPathName).Length / (1024 * 1024) + " MB)");
        }
    }
}
