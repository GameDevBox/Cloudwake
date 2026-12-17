using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;

static class CloudwakeBuildProbe
{
    public static void Build()
    {
        string output = Path.GetFullPath("../CloudwakeProbe/Cloudwake.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var build = BuildPipeline.BuildPlayer(
            new[] { "Assets/Cloudwake/Cloudwake.unity" }, output, BuildTarget.StandaloneWindows64, BuildOptions.None);
        if (build.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException(build.summary.result.ToString());
    }

    public static void RetuneAndBuild()
    {
        CloudwakeAuthoring.TuneCloudMaterial();
        Build();
    }
}
