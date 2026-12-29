using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WorldCreator.Editor
{
    /// <summary>Project set-up and the Linux build, so both can be repeated.</summary>
    public static class BuildTools
    {
        private const string Scene = "Assets/Scenes/Town.unity";

        [MenuItem("World Creator/Set Up Project")]
        public static void SetUp()
        {
            // The scene is empty on purpose: everything is made in code.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, Scene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
            PlayerSettings.productName = "World Creator";
            PlayerSettings.companyName = "World Creator";
            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            AssetDatabase.SaveAssets();
        }

        [MenuItem("World Creator/Build Linux")]
        public static void BuildLinux()
        {
            string folder = Path.GetFullPath("Builds/calm");
            Directory.CreateDirectory(folder);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = Path.Combine(folder, "WorldCreator.x86_64"),
                target = BuildTarget.StandaloneLinux64,
                options = BuildOptions.None
            });
            Debug.Log($"Build {report.summary.result}: {report.summary.totalErrors} errors, " +
                      $"{report.summary.totalSize / (1024 * 1024)} MB");
            if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Linux build failed");
        }
    }
}
