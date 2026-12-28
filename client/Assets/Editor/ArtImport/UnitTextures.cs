using System;
using System.Linq;
using Game.FramePlayer;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.ArtImport
{
    /// <summary>
    /// Every atlas in Assets/Art/Units, and every painting before an ability, is ASTC 6x6 on both phones (15.6), whatever its .meta says, and a unit that is wrong or takes
    /// too much memory says so in the log. A hero in true pixels (Motion, or "pixels" in his animation.json) stays as he is: ASTC 6x6 puts 23 of 100 of
    /// their pixels in another color, green on the bright blade. That costs 4.5 MB for each hero, in place of 0.5.
    /// </summary>
    public sealed class UnitTextures : AssetPostprocessor
    {
        /// <summary>As Unity calls them here (its page on TextureImporter.GetPlatformTextureSettings). iOS is "iPhone".</summary>
        public static readonly string[] Phones = { "iPhone", "Android" };

        /// <summary>One higher after every change here: then Unity imports all atlases again.</summary>
        public override uint GetVersion() => 5;

        private void OnPreprocessTexture()
        {
            var isTrue = UnitFolder.IsDrawings(assetPath) || UnitFolder.IsPixels(assetPath);
            if (!isTrue && !UnitFolder.IsAtlas(assetPath) && !UnitFolder.IsShowcase(assetPath)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2D; // our .meta files hold only a guid, so nothing else says it: Unity makes a cube of it
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = false; // The packer has put the right colours under the clear pixels already.
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.isReadable = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = isTrue ? FilterMode.Point : FilterMode.Bilinear;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed; // Only what the editor itself shows.
            foreach (var phone in Phones)
            {
                var settings = importer.GetPlatformTextureSettings(phone);
                settings.overridden = true;
                settings.maxTextureSize = 2048;
                settings.format = isTrue ? TextureImporterFormat.RGBA32 : TextureImporterFormat.ASTC_6x6;
                settings.compressionQuality = 100;
                importer.SetPlatformTextureSettings(settings);
            }
        }

        private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            var units = importedAssets.Concat(movedAssets).Select(UnitFolder.UnitOf).Where(u => u != null).Distinct().ToArray();
            if (units.Length == 0) return;
            foreach (var folder in UnitFolder.All(UnitFolder.Root).Where(f => units.Contains(f.Name)))
                if (Complaint(folder) is { } text) Debug.LogWarning(text);
        }

        /// <summary>What is wrong with a unit, or null.</summary>
        public static string? Complaint(UnitFolder folder)
        {
            try { return ArtMemory.Warning(folder.Read()); }
            catch (FormatException e) { return e.Message; }
        }
    }
}
