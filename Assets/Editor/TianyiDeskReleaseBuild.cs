using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class TianyiDeskReleaseBuild
{
    public static void BuildWindows()
    {
        string output = Environment.GetEnvironmentVariable("TIANYIDESK_BUILD_DIR");
        if (string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("Set TIANYIDESK_BUILD_DIR first.");
        output = Path.GetFullPath(output);
        Directory.CreateDirectory(output);
        string scene = "Assets/MATE ENGINE - Scenes/Mate Engine Main.unity";
        if (!File.Exists(scene)) throw new FileNotFoundException(scene);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scene, true) };
        PlayerSettings.productName = "TianyiDesk";
        PlayerSettings.companyName = "RIAN";
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.defaultIsNativeResolution = false;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "com.rian.tianyidesk");
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        AssetDatabase.SaveAssets();
        // Load the saved scene before shader preprocessors inspect and restore it.
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scene, UnityEditor.SceneManagement.OpenSceneMode.Single);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] { scene },
            locationPathName = Path.Combine(output, "TianyiDesk.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.StrictMode
        });
        Debug.Log("TianyiDesk build result: " + report.summary.result + "; errors=" + report.summary.totalErrors + "; bytes=" + report.summary.totalSize);
        if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Windows build failed.");
    }
}