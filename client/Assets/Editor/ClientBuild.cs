using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Game.Editor
{
    /// <summary>
    /// Builds from the command line: -executeMethod Game.Editor.ClientBuild.Ios (or Android) -out (folder).
    /// With -development it may use a server without TLS. Without it, app-settings.json must say https: SettingsBeforeTheBuild.
    /// Nothing is signed here. Signing and TestFlight are T-008.
    /// </summary>
    public static class ClientBuild
    {
        /// <summary>Makes an Xcode project.</summary>
        public static void Ios() => Build(BuildTarget.iOS, BuildTargetGroup.iOS, "xcode");

        public static void Android() => Build(BuildTarget.Android, BuildTargetGroup.Android, "game.apk");

        private static void Build(BuildTarget target, BuildTargetGroup group, string name)
        {
            var arguments = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(arguments, "-out");
            if (at < 0 || at + 1 >= arguments.Length) throw new BuildFailedException("say where to: -out (folder)");
            Directory.CreateDirectory(arguments[at + 1]);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = Path.Combine(arguments[at + 1], name),
                target = target,
                targetGroup = group,
                options = BuildOptions.StrictMode | (arguments.Contains("-development") ? BuildOptions.Development : BuildOptions.None),
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"{target}: {report.summary.result}, {report.summary.totalErrors} errors");
        }
    }
}
