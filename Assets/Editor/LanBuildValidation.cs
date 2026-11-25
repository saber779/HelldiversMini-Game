using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace MiniHelldivers
{
    public static class LanBuildValidation
    {
        public static void BuildWindowsSmoke()
        {
            var dir = Path.GetFullPath("Releases/LanSmoke"); Directory.CreateDirectory(dir);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = Path.Combine(dir,"MiniHelldivers-Lan.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("LAN build failed: " + report.summary.result);
        }
    }
}
