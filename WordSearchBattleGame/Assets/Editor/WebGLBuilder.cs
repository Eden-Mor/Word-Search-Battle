using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

// Builds the WebGL player from the command line, with the scenes and player
// settings saved in the project (the same as File > Build Settings > Build):
//
//   Unity.exe -batchmode -quit -projectPath <this project> -buildTarget WebGL
//             -executeMethod WebGLBuilder.Build -outputPath <folder> -logFile <file>
//
// For xennso.net the folder is the hub repository's games/wordsearch/web, then
// Deploy-Game.ps1 wordsearch there.
public static class WebGLBuilder
{
    public static void Build()
    {
        var args = Environment.GetCommandLineArgs();
        var at = Array.IndexOf(args, "-outputPath");
        if (at < 0 || at + 1 >= args.Length)
        {
            UnityEngine.Debug.LogError("WebGLBuilder: pass -outputPath <folder>.");
            EditorApplication.Exit(2);
            return;
        }

        var options = new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = args[at + 1],
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        };

        var summary = BuildPipeline.BuildPlayer(options).summary;
        UnityEngine.Debug.Log($"WebGLBuilder: {summary.result}, {summary.totalErrors} error(s), {summary.totalSize} bytes, {summary.totalTime}");
        if (summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}
