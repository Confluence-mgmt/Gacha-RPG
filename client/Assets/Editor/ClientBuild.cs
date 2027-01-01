using System;
using System.IO;
using System.Linq;
using Game.BuildInfo;
using Game.Net.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Editor
{
    /// <summary>
    /// Builds from the command line: -buildTarget iOS -executeMethod Game.Editor.ClientBuild.Ios (or Android) -out (folder).
    /// For Ios, -development may use a server without TLS. Without it, app-settings.json must say https: SettingsBeforeTheBuild.
    /// Android wants what BuildOrder reads: for whom, as what, which number, which server. Its key is the debug key that Unity makes on this
    /// machine, so nobody can put it into a store. Signing for the stores and TestFlight are T-008.
    /// Linux (-buildTarget StandaloneLinux64, -as linux) is the test build of the phones for the robot that plays it: tools/robot/README.md.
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
            var order = Order(isLinux: false);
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

        /// <summary>
        /// Makes game.x86_64 and what belongs to it: the same scenes and the same code. Unity's Linux editor brings all it needs for that with Mono, which is its usual choice here, no part more:
        /// Editor/Data/PlaybackEngines/LinuxStandaloneSupport. What a computer has and a phone has not is set here and nowhere else, and is afterwards as it was.
        /// </summary>
        public static void Linux()
        {
            var order = Order(isLinux: true);
            const BuildTarget target = BuildTarget.StandaloneLinux64;
            var settings = File.ReadAllText(Settings);
            var (mode, width, height, native, resizable, background) = (PlayerSettings.fullScreenMode, PlayerSettings.defaultScreenWidth, PlayerSettings.defaultScreenHeight,
                PlayerSettings.defaultIsNativeResolution, PlayerSettings.resizableWindow, PlayerSettings.runInBackground);
            var (usual, apis) = (PlayerSettings.GetUseDefaultGraphicsAPIs(target), PlayerSettings.GetGraphicsAPIs(target));
            try
            {
                Write(order.Settings);
                // A window of any size, which whoever starts it says: -screen-width, -screen-height.
                Window(FullScreenMode.Windowed, 1080, 1920, false, true);
                PlayerSettings.runInBackground = true; // on a virtual screen nobody gives a window the focus, and without it the game would stand still
                // Mesa draws it with the processor, as for the pictures of every run: client/README.md says why not Vulkan.
                PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
                PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.OpenGLCore });
                SettingsBeforeTheBuild.ForTesters = order.IsTest;
                Build(target, BuildTargetGroup.Standalone, "game.x86_64", BuildOptions.None, order.Defines);
            }
            finally
            {
                SettingsBeforeTheBuild.ForTesters = false;
                Write(settings);
                Window(mode, width, height, native, resizable);
                PlayerSettings.runInBackground = background;
                PlayerSettings.SetGraphicsAPIs(target, apis);
                PlayerSettings.SetUseDefaultGraphicsAPIs(target, usual);
            }
        }

        private static BuildOrder Order(bool isLinux)
        {
            BuildOrder order;
            try { order = BuildOrder.Read(Environment.GetCommandLineArgs()); }
            catch (FormatException e) { throw new BuildFailedException(e.Message); }
            return order.IsLinux == isLinux ? order : throw new BuildFailedException("-as linux goes with ClientBuild.Linux, and with nothing else");
        }

        private static void Window(FullScreenMode mode, int width, int height, bool native, bool resizable)
        {
            PlayerSettings.fullScreenMode = mode;
            PlayerSettings.defaultIsNativeResolution = native;
            PlayerSettings.defaultScreenWidth = width;
            PlayerSettings.defaultScreenHeight = height;
            PlayerSettings.resizableWindow = resizable;
        }

        private static void Write(string settings)
        {
            File.WriteAllText(Settings, settings);
            AssetDatabase.ImportAsset(Settings, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        }

        private static void Apply(string settings, string id, int number, bool isBundle)
        {
            Write(settings);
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
