#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FruitTree.Editor
{
    /// <summary>
    /// A Windows build for looking at the game on the developer's computer
    /// between phone builds: a portrait window you can resize, mouse to orbit
    /// and pick, wheel to zoom. Not a store build; ads never show on Windows.
    /// </summary>
    public static class BuildWindows
    {
        [MenuItem("Fruit Tree/Build Windows (PC preview)")]
        public static void Run()
        {
            const string scene = "Assets/Scenes/Main.unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scene) == null)
                throw new FileNotFoundException("Fruit Tree scene is missing", scene);
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
                throw new InvalidOperationException(
                    "Select Windows in Unity Build Profiles first, or run batchmode with -buildTarget Win64.");

            MusicPlaylistBuilder.Rebuild();
            ValidateProject.Run();

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string output = Path.Combine(projectRoot, "Builds", "Windows", "FruitTree.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(output));

            // The window settings are restored afterwards, so the project's own stay as they were.
            int width = PlayerSettings.defaultScreenWidth, height = PlayerSettings.defaultScreenHeight;
            FullScreenMode mode = PlayerSettings.fullScreenMode;
            bool resizable = PlayerSettings.resizableWindow, native = PlayerSettings.defaultIsNativeResolution;
            try
            {
                // A phone-shaped window that fits a 1080p laptop screen under the taskbar.
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.defaultIsNativeResolution = false;
                PlayerSettings.defaultScreenWidth = 540;
                PlayerSettings.defaultScreenHeight = 960;
                PlayerSettings.resizableWindow = true;
                var options = new BuildPlayerOptions
                {
                    scenes = new[] { scene },
                    locationPathName = output,
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None,
                    extraScriptingDefines = new[] { "FRUITTREE_TEST_ADS" }
                };
                BuildReport report = BuildPipeline.BuildPlayer(options);
                if (report == null || report.summary.result != BuildResult.Succeeded)
                    throw new Exception("Unity Windows build failed: " +
                        (report == null ? "no build report" : report.summary.result.ToString()));
                Debug.Log("Fruit Tree Windows build: " + output);
            }
            finally
            {
                PlayerSettings.defaultScreenWidth = width;
                PlayerSettings.defaultScreenHeight = height;
                PlayerSettings.fullScreenMode = mode;
                PlayerSettings.resizableWindow = resizable;
                PlayerSettings.defaultIsNativeResolution = native;
            }
        }
    }
}
#endif
