using NUnit.Framework;

namespace Game.UiKit.Tests
{
    public sealed class LettersTests
    {
        /// <summary>What layout.json of run 52004880640 says about the letters that UI Toolkit drew, without the empty space beside the first and the last.</summary>
        [TestCase("You can make 2", "number", 247.8f)]
        [TestCase("After chapter 6 of the story", "number", 438.6f)]
        [TestCase("Worn Clapper Spear", "body", 311.6f)]
        [TestCase("Echo Token x900", "quiet", 224.2f)]
        [TestCase("Echo Exchange", "numberBig", 327f)] // measured as 302.8 at size 50 in the same font. "section" has another font since T-076
        [TestCase("Join a room", "section", 248.3f)] // these three, in the font of headings, from run 52081618219
        [TestCase("Room code", "section", 231.6f)]
        [TestCase("Join a room", "title", 293.8f)]
        public void AsWideAsInUnity(string words, string role, float wide) => Assert.AreEqual(wide, Letters.Width(words, KitFiles.Plain().Role(role)), wide * .035f);
    }
}
