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
    /// Unity tells nobody when a build fails or is cancelled: then they lie there until the next build or the next start of the editor.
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

        /// <summary>All of them or nothing.</summary>
        public static void Write()
        {
            try { WriteAll(); }
            catch
            {
                Remove();
                throw;
            }
        }

        /// <summary>Once for each start of the editor: what a failed build left. Later than the start itself, when assets can be deleted.</summary>
        [InitializeOnLoadMethod]
        private static void AtTheStart()
        {
            const string done = "Game.UnitsIntoTheBuild.Cleaned";
            if (SessionState.GetBool(done, false)) return;
            SessionState.SetBool(done, true);
            EditorApplication.delayCall += () => { if (!BuildPipeline.isBuildingPlayer) Remove(); };
        }

        private static void WriteAll()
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
