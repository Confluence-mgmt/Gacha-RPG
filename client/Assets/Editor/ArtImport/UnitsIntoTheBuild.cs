using System;
using System.IO;
using System.Linq;
using Game.FramePlayer;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.Editor.ArtImport
{
    /// <summary>
    /// Takes every unit of Assets/Art/Units along into a build: one file for each, in a Resources folder that git does not know, so that
    /// the app loads one unit without the others. They are made anew for every build and taken away after it. A wrong unit stops the build.
    /// </summary>
    public sealed class UnitsIntoTheBuild : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        public const string Made = "Assets/Game/FramePlayer/Generated";

        private const string Resources = Made + "/Resources";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            try { Write(); }
            catch (FormatException e) { throw new BuildFailedException(e.Message); }
        }

        public void OnPostprocessBuild(BuildReport report) => Remove();

        public static void Write()
        {
            Remove();
            Directory.CreateDirectory(Resources + "/" + UnitLibrary.ArtFolder);
            var units = UnitFolder.All(UnitFolder.Root);
            File.WriteAllText(Resources + "/" + UnitLibrary.NamesFile + ".txt", string.Join("\n", units.Select(u => u.Name)));
            AssetDatabase.Refresh();
            foreach (var unit in units)
                AssetDatabase.CreateAsset(UnitArt.From(unit, (place, file) => AssetDatabase.LoadAssetAtPath<Texture2D>(place + "/" + file)), $"{Resources}/{UnitLibrary.ArtFolder}/{unit.Name}.asset");
            AssetDatabase.SaveAssets();
        }

        /// <summary>Only what Write made.</summary>
        public static void Remove()
        {
            if (AssetDatabase.IsValidFolder(Made)) AssetDatabase.DeleteAsset(Made);
        }
    }
}
