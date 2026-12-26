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
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }

        public override uint GetVersion() => 2;
    }
}
