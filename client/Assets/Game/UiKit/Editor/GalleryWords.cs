using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Game.UiKit.Editor
{
    /// <summary>Puts the words of the game into a build for the gallery (../ArtLab) and takes the copies away again. In the editor it reads strings/ itself.</summary>
    internal sealed class GalleryWords : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        private static readonly string[] Files = { "names", "text" };

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            if ((report.summary.options & BuildOptions.Development) == 0) return; // a build for players has no gallery
            foreach (var name in Files)
            {
                File.WriteAllText(Copy(name), File.ReadAllText("../strings/" + name + ".en.json"));
                AssetDatabase.ImportAsset(Copy(name), ImportAssetOptions.ForceSynchronousImport);
            }
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            foreach (var name in Files) AssetDatabase.DeleteAsset(Copy(name));
        }

        private static string Copy(string name) => "Assets/Game/UiKit/Resources/UiKit/words-" + name + ".json";
    }
}
