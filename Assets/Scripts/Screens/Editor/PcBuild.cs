using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HeroHQ.Screens.Editor
{
    // Makes a Windows build of Battle.unity into Builds/PC/ (03 Architecture 8.4, 8.10 P2b-12).
    // The scene is handed to the build directly, so the project's build-scene list and Player Settings stay untouched.
    // Called by tools/build-pc.sh: Unity.exe -batchmode -quit -executeMethod HeroHQ.Screens.Editor.PcBuild.Build
    // A failed build throws, so Unity exits with an error code and the script notices.
    public static class PcBuild
    {
        public const string OutputFolder = "Builds/PC";
        public const string ExeName = "HeroHQ.exe";

        [MenuItem("Hero HQ/Build for PC")]
        static void BuildFromMenu()
        {
            Build();
        }

        public static void Build()
        {
            if (!File.Exists(BattleSceneBuilder.ScenePath))
                throw new System.Exception("PcBuild: " + BattleSceneBuilder.ScenePath + " is missing; run tools/make-scene.sh first.");

            // Start clean so no file from an older build is left beside the new one.
            if (Directory.Exists(OutputFolder)) Directory.Delete(OutputFolder, true);
            Directory.CreateDirectory(OutputFolder);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { BattleSceneBuilder.ScenePath },
                locationPathName = OutputFolder + "/" + ExeName,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            BuildSummary summary = BuildPipeline.BuildPlayer(options).summary;
            if (summary.result != BuildResult.Succeeded)
                throw new System.Exception("PcBuild failed: " + summary.result + ", " + summary.totalErrors + " error(s).");
            Debug.Log("PcBuild: built " + options.locationPathName + " (" + summary.totalSize / (1024 * 1024) + " MB)");
        }
    }
}
