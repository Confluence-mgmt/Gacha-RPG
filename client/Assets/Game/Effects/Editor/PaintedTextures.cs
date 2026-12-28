using UnityEditor;
using UnityEngine;

namespace Game.Effects.Editor
{
    /// <summary>The atlases of the painted effects are ASTC 6x6 on both phones, whatever their .meta says: as those of the units (Editor/ArtImport/UnitTextures).</summary>
    public sealed class PaintedTextures : AssetPostprocessor
    {
        private const string Folder = "Assets/Art/Effects/Resources/PaintedEffects/";

        // As Unity calls them here. iOS is "iPhone".
        private static readonly string[] Phones = { "iPhone", "Android" };

        /// <summary>One higher after every change here: then Unity imports all atlases again.</summary>
        public override uint GetVersion() => 2;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder, System.StringComparison.Ordinal)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2D; // our .meta files hold only a guid, so nothing else says it: Unity makes a cube of it
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = false; // painted.py has put the right colors under the clear pixels already.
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
    }
}
