using NUnit.Framework;
using UnityEngine;

namespace Game.Effects.Tests
{
    /// <summary>What only Unity knows: how it has taken the atlases of the painted effects in.</summary>
    public sealed class PaintedInUnityTests
    {
        [Test]
        public void TheAtlasesAreFlatAndAsLargeAsTheyWereMade()
        {
            var file = Resources.Load<TextAsset>(PaintedBook.Folder + PaintedBook.FileName);
            Assert.IsNotNull(file);
            var pages = PaintedBook.Read(file.text).PageSizes;
            for (var i = 0; i < pages.Count; i++)
            {
                var page = Resources.Load<Texture2D>($"{PaintedBook.Folder}{PaintedBook.FileName}_{i}");
                Assert.IsNotNull(page, $"atlas {i}");
                Assert.AreEqual((pages[i].Wide, pages[i].High, 1), (page.width, page.height, page.mipmapCount));
                Assert.AreEqual((TextureWrapMode.Clamp, FilterMode.Bilinear), (page.wrapMode, page.filterMode));
            }
        }
    }
}
