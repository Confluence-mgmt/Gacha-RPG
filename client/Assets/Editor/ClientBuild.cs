using System;
using System.IO;
using System.Linq;
using Game.BuildInfo;
using Game.Net.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Game.Editor
{
    /// <summary>
    /// Builds from the command line: -buildTarget iOS -executeMethod Game.Editor.ClientBuild.Ios (or Android) -out (folder).
    /// For Ios, -development may use a server without TLS. Without it, app-settings.json must say https: SettingsBeforeTheBuild.
    /// Android wants what BuildOrder reads: for whom, as what, which number, which server. Its key is the debug key that Unity makes on this
    /// machine, so nobody can put it into a store. Signing for the stores and TestFlight are T-008.
    /// </summary>
    public static class ClientBuild
    {
        private const string Settings = "Assets/Game/Net/Resources/app-settings.json";

        /// <summary>Makes an Xcode project.</summary>
        public static void Ios() => Build(BuildTarget.iOS, BuildTargetGroup.iOS, "xcode",
            Environment.GetCommandLineArgs().Contains("-development") ? BuildOptions.Development : BuildOptions.None, Array.Empty<string>());

        /// <summary>Makes game.apk or game.aab. The project is afterwards as it was.</summary>
        public static void Android()
        {
            BuildOrder order;
            try { order = BuildOrder.Read(Environment.GetCommandLineArgs()); }
            catch (FormatException e) { throw new BuildFailedException(e.Message); }
            var (settings, id, number, isBundle) = (File.ReadAllText(Settings), PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android),
                PlayerSettings.Android.bundleVersionCode, EditorUserBuildSettings.buildAppBundle);
            try
            {
                Apply(order.Settings, order.Id, order.Number, order.IsBundle);
                SettingsBeforeTheBuild.ForTesters = order.IsTest;
                Build(BuildTarget.Android, BuildTargetGroup.Android, order.IsBundle ? "game.aab" : "game.apk", BuildOptions.None, order.Defines);
            }
            finally
            {
                SettingsBeforeTheBuild.ForTesters = false;
                Apply(settings, id, number, isBundle);
            }
        }

        private static void Apply(string settings, string id, int number, bool isBundle)
        {
            File.WriteAllText(Settings, settings);
            AssetDatabase.ImportAsset(Settings, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, id);
            PlayerSettings.Android.bundleVersionCode = number;
            EditorUserBuildSettings.buildAppBundle = isBundle;
        }

        private static void Build(BuildTarget target, BuildTargetGroup group, string name, BuildOptions options, string[] defines)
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
                options = BuildOptions.StrictMode | options,
                extraScriptingDefines = defines,
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"{target}: {report.summary.result}, {report.summary.totalErrors} errors");
        }
    }
}
