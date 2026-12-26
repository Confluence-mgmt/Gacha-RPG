using System;
using System.Linq;
using Game.FramePlayer;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.ArtImport
{
    /// <summary>
    /// Every atlas in Assets/Art/Units is ASTC 6x6 on both phones (15.6), whatever its .meta says, and a unit that is wrong or takes
    /// too much memory says so in the log.
    /// </summary>
    public sealed class UnitTextures : AssetPostprocessor
    {
        /// <summary>As Unity calls them here (its page on TextureImporter.GetPlatformTextureSettings). iOS is "iPhone".</summary>
        public static readonly string[] Phones = { "iPhone", "Android" };

        /// <summary>One higher after every change here: then Unity imports all atlases again.</summary>
        public override uint GetVersion() => 1;

        private void OnPreprocessTexture()
        {
            if (!UnitFolder.IsAtlas(assetPath)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = false; // The packer has put the right colours under the clear pixels already.
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.isReadable = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed; // Only what the editor itself shows.
            foreach (var phone in Phones)
            {
                var settings = importer.GetPlatformTextureSettings(phone);
                settings.overridden = true;
                settings.maxTextureSize = 2048;
                settings.format = TextureImporterFormat.ASTC_6x6;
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
