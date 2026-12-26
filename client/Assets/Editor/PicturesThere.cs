using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Whether Unity can load every picture that the app loads by its name. In run 51916382626 the files were there and right, and
    /// Resources.Load gave none of them, without a word in the log why. So this says what Unity made of a file, and what it said while it did.
    /// </summary>
    public static class PicturesThere
    {
        private const string Folder = "/Resources/";

        /// <summary>The files that cannot be loaded as a picture.</summary>
        public static string[] Missing() => AssetDatabase.GetAllAssetPaths()
            .Where(p => p.StartsWith("Assets/") && p.Contains(Folder) && p.EndsWith(".png") && !IsThere(p)).OrderBy(p => p, System.StringComparer.Ordinal).ToArray();

        /// <summary>Imports the missing ones once more, now that all our importers are compiled. Says how many there were, and shows some before and after.</summary>
        public static IEnumerable<string> ImportAgain()
        {
            var missing = Missing();
            if (missing.Length == 0) yield break;
            var shown = missing.Take(3).ToArray();
            foreach (var path in shown) yield return "before: " + About(path);
            foreach (var path in missing) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            foreach (var path in shown) yield return "after: " + About(path);
            yield return $"{missing.Length} pictures could not be loaded and were imported again, {Missing().Length} still cannot";
        }

        /// <summary>One line: the file, its importer, what came out, and what Unity said about it.</summary>
        public static string About(string path)
        {
            var importer = AssetImporter.GetAtPath(path);
            var kind = importer is TextureImporter t ? $"TextureImporter {t.textureType} {t.textureShape} {t.spriteImportMode}" : importer == null ? "no importer" : importer.GetType().Name;
            var made = string.Join(", ", AssetDatabase.LoadAllAssetsAtPath(path).Select(a => a == null ? "null" : a.GetType().Name));
            var log = AssetImporter.GetImportLog(path);
            var said = log == null ? "" : string.Join(" / ", log.logEntries.Take(5).Select(e => $"{e.flags}: {e.message}"));
            return $"{path}, {new FileInfo(path).Length} bytes, {kind}, made: {(made == "" ? "nothing" : made)}, by name: {Kind(Resources.Load(Name(path)))}, said: {(said == "" ? "nothing" : said)}"
                .Replace('\n', ' ');
        }

        private static bool IsThere(string path) => Resources.Load<Texture2D>(Name(path)) != null;

        private static string Kind(Object? asset) => asset == null ? "nothing" : asset.GetType().Name;

        private static string Name(string path)
        {
            var name = path.Substring(path.LastIndexOf(Folder, System.StringComparison.Ordinal) + Folder.Length);
            return name.Substring(0, name.Length - ".png".Length);
        }
    }
}
