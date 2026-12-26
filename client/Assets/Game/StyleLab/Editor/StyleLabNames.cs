using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Game.StyleLab.Editor
{
    /// <summary>Puts the names of the game into a build and takes the copy away again. In the editor the lab reads strings/ itself.</summary>
    internal sealed class StyleLabNames : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        private const string Copy = "Assets/Game/StyleLab/Resources/StyleLab/names.json";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            File.WriteAllText(Copy, File.ReadAllText(LabArt.NamesFile));
            AssetDatabase.ImportAsset(Copy, ImportAssetOptions.ForceSynchronousImport);
        }

        public void OnPostprocessBuild(BuildReport report) => AssetDatabase.DeleteAsset(Copy);
    }
}
