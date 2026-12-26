using System.Linq;
using NUnit.Framework;

namespace Game.Editor.Tests
{
    /// <summary>Needs Unity: edit mode. A screen without its pictures is not built at all, and then says only the name of the first one.</summary>
    public sealed class PicturesThereCheck
    {
        [Test]
        public void EveryPictureCanBeLoadedByItsName()
        {
            var missing = PicturesThere.Missing();
            Assert.IsEmpty(missing, missing.Length + " cannot. The first ones:\n" + string.Join("\n", missing.Take(5).Select(PicturesThere.About)));
        }
    }
}
