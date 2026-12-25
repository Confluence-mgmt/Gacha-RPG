using NUnit.Framework;

namespace Game.App.Tests
{
    public sealed class SafeAreaMathTests
    {
        // A plain phone, a phone with a notch above and a bar below, a tablet with a bar.
        [TestCase(0, 0, 1080, 1920, 1080, 1920, 0f, 0f, 1f, 1f)]
        [TestCase(0, 102, 1080, 2106, 1080, 2340, 0f, 0.04359f, 1f, 0.94359f)]
        [TestCase(0, 40, 1640, 2320, 1640, 2360, 0f, 0.01695f, 1f, 1f)]
        // Something at the left, and something at both sides.
        [TestCase(108, 0, 972, 1920, 1080, 1920, 0.1f, 0f, 1f, 1f)]
        [TestCase(108, 192, 756, 1536, 1080, 1920, 0.1f, 0.1f, 0.8f, 0.9f)]
        // Bigger than the screen: cut off at its edge.
        [TestCase(-10, -10, 1100, 1940, 1080, 1920, 0f, 0f, 1f, 1f)]
        public void Shares(int x, int y, int width, int height, int screenWidth, int screenHeight, float left, float bottom, float right, float top)
        {
            var share = SafeAreaMath.Share(x, y, width, height, screenWidth, screenHeight);
            Assert.AreEqual(left, share.Left, 0.0001f);
            Assert.AreEqual(bottom, share.Bottom, 0.0001f);
            Assert.AreEqual(right, share.Right, 0.0001f);
            Assert.AreEqual(top, share.Top, 0.0001f);
        }

        [TestCase(0, 0, 0, 0, 1080, 1920)]
        [TestCase(0, 0, 1080, 1920, 0, 0)]
        [TestCase(2000, 0, 100, 1920, 1080, 1920)]
        [TestCase(float.NaN, 0, 1080, 1920, 1080, 1920)]
        public void NonsenseGivesTheWholeScreen(float x, float y, float width, float height, float screenWidth, float screenHeight)
        {
            var share = SafeAreaMath.Share(x, y, width, height, screenWidth, screenHeight);
            Assert.AreEqual((0f, 0f, 1f, 1f), (share.Left, share.Bottom, share.Right, share.Top));
        }
    }
}
