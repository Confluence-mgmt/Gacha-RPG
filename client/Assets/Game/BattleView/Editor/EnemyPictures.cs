using UnityEditor;
using UnityEngine;

namespace Game.BattleView.Editor
{
    /// <summary>How Unity takes in the drawings of the enemies: true pixels, so nothing is packed with loss, scaled or mixed (R75), as the drawings of the heroes (Editor/ArtImport/UnitTextures).</summary>
    internal sealed class EnemyPictures : AssetPostprocessor
    {
        private const string Folder = "Assets/Art/Enemies/Resources/";

        // As Unity calls them here. iOS is "iPhone".
        private static readonly string[] Phones = { "iPhone", "Android" };

        /// <summary>One higher after every change here: then Unity imports all of them again.</summary>
        public override uint GetVersion() => 2;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder, System.StringComparison.Ordinal)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2D; // our .meta files hold only a guid, so nothing else says it: Unity makes a cube of it
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.isReadable = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Point; // Figures.shader reads only the middles of the pixels, but the rim of whoever is struck (Impact, Struck.shader) reads anywhere
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            foreach (var phone in Phones)
            {
                var settings = importer.GetPlatformTextureSettings(phone);
                settings.overridden = true;
                settings.maxTextureSize = 2048;
                settings.format = TextureImporterFormat.RGBA32;
                importer.SetPlatformTextureSettings(settings);
            }
        }
    }
}
