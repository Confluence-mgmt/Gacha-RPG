using UnityEditor;
using UnityEngine;

namespace Game.StyleLab.Editor
{
    /// <summary>
    /// How Unity takes in the pictures of the lab. Without this it would stretch each one to 256, 512 or 1024 and make small copies
    /// of it, and everything would look soft.
    /// </summary>
    internal sealed class StyleLabPictures : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Art/StyleLab/", System.StringComparison.Ordinal)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.sRGBTexture = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }

        public override uint GetVersion() => 1;
    }
}
