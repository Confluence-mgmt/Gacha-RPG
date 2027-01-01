using UnityEditor;
using UnityEngine;

namespace Game.UiKit.Editor
{
    /// <summary>
    /// How Unity takes in the pictures of a look, of any look. Without this it would stretch each one to 64, 128 or 256 and squeeze
    /// it, and every edge would look soft.
    /// </summary>
    internal sealed class LookPictures : AssetPostprocessor
    {
        /// <summary>Large paintings without thin lines of a sign: packed on phones, or the banners would make the app 90 MB larger and not 12.</summary>
        private static void Pack(TextureImporter importer)
        {
            foreach (var phone in new[] { "iPhone", "Android" })
            {
                var settings = importer.GetPlatformTextureSettings(phone);
                settings.overridden = true;
                settings.maxTextureSize = 2560;
                settings.format = TextureImporterFormat.ASTC_6x6;
                settings.compressionQuality = 100;
                importer.SetPlatformTextureSettings(settings);
            }
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Resources/Looks/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2D; // our .meta files hold only a guid, so nothing else says it
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.sRGBTexture = true;
            if (assetPath.Contains("/Art/Banners/")) Pack(importer);
            // The faces, the things and the large frames of the fight: 3 MB and not 20. The small pieces of the gauge stay as they are and can be read, for KitArt.Together copies them.
            if (System.Text.RegularExpressions.Regex.IsMatch(assetPath, "/BattleOverlay/Resources/Looks/[^/]+/Pictures/(card_|item_|gauge_(empty|metal|glow|word_.|.)\\.)")) Pack(importer);
            // The strip of the team, its platforms and console, and the page for growing: 5 MB and not 49. The figures (stand_) are whole pixels and stay as they are.
            if (System.Text.RegularExpressions.Regex.IsMatch(assetPath, "/Units/Resources/Looks/[^/]+/Pictures/(strip_|platform_|console|columns_ground|grow_)")) Pack(importer);
            // The large people of the story, and Halden whole.
            if (System.Text.RegularExpressions.Regex.IsMatch(assetPath, "/(Story|FirstSession)/Resources/Looks/[^/]+/Pictures/(story_|whole_)")) Pack(importer);
            // The place and the dark shapes of the card before a fight.
            if (System.Text.RegularExpressions.Regex.IsMatch(assetPath, "/BattleView/Resources/Looks/[^/]+/Pictures/card_")) Pack(importer);
            importer.isReadable = System.Text.RegularExpressions.Regex.IsMatch(assetPath, "/BattleOverlay/Resources/Looks/[^/]+/Pictures/gauge_(.+_(up|across|stud)|light|star|tip)\\.");
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            if (!assetPath.Contains("/Art/Heroes/")) return;
            // Large paintings without thin lines of a sign: packed as those before an ability (UnitTextures), or the forty of them would make the app 100 MB larger and not 11.
            foreach (var phone in new[] { "iPhone", "Android" })
            {
                var settings = importer.GetPlatformTextureSettings(phone);
                settings.overridden = true;
                settings.maxTextureSize = 2048;
                settings.format = TextureImporterFormat.ASTC_6x6;
                settings.compressionQuality = 100;
                importer.SetPlatformTextureSettings(settings);
            }
        }

        public override uint GetVersion() => 7;
    }
}
