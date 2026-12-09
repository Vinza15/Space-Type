using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

internal static class SpaceTypeReleaseBuild
{
    public static void BuildWebGL()
    {
        string output = Environment.GetEnvironmentVariable("SPACETYPE_WEBGL_OUTPUT");
        if (string.IsNullOrWhiteSpace(output))
            throw new InvalidOperationException("SPACETYPE_WEBGL_OUTPUT must name a build directory.");

        var options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/SampleScene.unity" },
            locationPathName = output,
            target = BuildTarget.WebGL,
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        Debug.Log($"SPACETYPE_WEBGL {report.summary.result} {report.summary.totalSize} bytes");
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("Space Type WebGL build failed.");
    }
}

