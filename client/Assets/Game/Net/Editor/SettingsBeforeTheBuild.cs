using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.Net.Editor
{
    /// <summary>Stops every build, from the menu too, whose settings are not good enough for it. The rule: AppSettings.ReadForBuild.</summary>
    public sealed class SettingsBeforeTheBuild : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            var file = Path.Combine(Application.dataPath, "Game/Net/Resources/app-settings.json");
            var development = (report.summary.options & BuildOptions.Development) != 0;
            try { AppSettings.ReadForBuild(File.ReadAllText(file), development); }
            catch (FormatException e) { throw new BuildFailedException(e.Message); }
        }
    }
}
