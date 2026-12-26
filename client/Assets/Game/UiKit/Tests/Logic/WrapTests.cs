using NUnit.Framework;

namespace Game.UiKit.Tests
{
    public sealed class WrapTests
    {
        [Test]
        public void WordsBreakAtTheEndOfTheBox()
        {
            CollectionAssert.AreEqual(new[] { "one two", "three", "enormously", "four" }, Wrap.Lines("one two three enormously four", 7, s => s.Length));
            CollectionAssert.AreEqual(new[] { "a b", "", "c" }, Wrap.Lines("a b\n\nc", 7, s => s.Length));
            Assert.AreEqual(new Box(10, 68, 300, 48), Wrap.Row(new Box(10, 20, 300, 200), 40, 1));
        }
    }
}
