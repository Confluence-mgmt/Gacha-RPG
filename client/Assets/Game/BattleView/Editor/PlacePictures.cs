using UnityEditor;
using UnityEngine;

namespace Game.BattleView.Editor
{
    /// <summary>How Unity takes in the places of the fights and the giant: ASTC 6x6 on both phones, as the atlases of the units (Editor/ArtImport/UnitTextures). Beside the picture lies its mirror image.</summary>
    internal sealed class PlacePictures : AssetPostprocessor
    {
        private const string Folder = "Assets/Art/Places/Resources/";

        // As Unity calls them here. iOS is "iPhone".
        private static readonly string[] Phones = { "iPhone", "Android" };

        /// <summary>One higher after every change here: then Unity imports all of them again.</summary>
        public override uint GetVersion() => 1;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder, System.StringComparison.Ordinal)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2D; // our .meta files hold only a guid, so nothing else says it: Unity makes a cube of it
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = false; // places.py has put the right colors under the clear pixels already
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = true; // on a small glass, and while the camera moves, thin lines would shimmer
            importer.isReadable = false;
            importer.wrapMode = TextureWrapMode.Mirror;
            importer.filterMode = FilterMode.Trilinear;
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
    }
}
