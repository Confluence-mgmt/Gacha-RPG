using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.UiKit.Tests
{
    public sealed class LettersTests
    {
        /// <summary>What layout.json of run 52004880640 says about the letters that UI Toolkit drew, without the empty space beside the first and the last.</summary>
        [TestCase("You can make 2", "number", 247.8f)]
        [TestCase("After chapter 6 of the story", "number", 438.6f)]
        [TestCase("Worn " + "Clapper" + " Spear", "body", 311.6f)] // the name of that day, and its measured width
        [TestCase("Echo Token x900", "quiet", 224.2f)]
        [TestCase("Echo Exchange", "numberBig", 327f)] // measured as 302.8 at size 50 in the same font. "section" has another font since T-076
        [TestCase("Join a room", "section", 248.3f)] // these three, in the font of headings, from run 52081618219
        [TestCase("Room code", "section", 231.6f)]
        [TestCase("Join a room", "title", 293.8f)]
        public void AsWideAsInUnity(string words, string role, float wide)
        {
            // The letters as they were on that day, whatever size a role has by now: what is held here is the measure and the font files.
            var (size, family, weight) = role switch
            {
                "number" => (40f, "text", 700),
                "body" => (40f, "text", 600),
                "quiet" => (34f, "text", 600),
                "numberBig" => (54f, "text", 700),
                "section" => (54f, "heading", 800),
                _ => (64f, "heading", 800),
            };
            Assert.AreEqual(wide, Letters.Width(words, new Role("", size, KitFiles.Plain().Font(family), weight, "", "", 0, 0)), wide * .035f);
        }

        /// <summary>The cards of a team stand close beside each other. A long name gets smaller there, a very long one is only its first word, and all of them stay on their card.</summary>
        [TestCase("Level 120", "Level 120", "number")]
        [TestCase("Kaeda Voss", "Kaeda Voss", "number")]
        [TestCase("Rusk Aldergrave", "Rusk Aldergrave", "small")]
        [TestCase("Wilhelmina Wintermere", "Wilhelmina", "number")]
        [TestCase("Maximiliana Wintermere", "Maximiliana", "number")]
        public void ANameStaysOnItsCard(string name, string shown, string role)
        {
            var layout = new ScreenLayout("team", new[] { new Element { Id = "Card", Part = "unit-card", Numbers = new[] { 5f, 100, 257, 362 }, Form = "team", Text = name } });
            var word = Composer.Pieces(layout, new Placing(KitFiles.Glasses[0].Glass, layout), KitFiles.Plain()).Single(p => p.Id == "Card/Band/Level");
            Assert.AreEqual((shown, role), (word.Text, word.Role));
            Assert.IsTrue(Letters.Fit(word, KitFiles.Plain()));
        }

        /// <summary>
        /// The J of Grenze begins 3 units left of its place at the size of a title, and Unity measured it so in run 52081618219. Nothing cuts it
        /// off there, so the box that tools/ui holds a word against is as much wider as its first or last letter leans out, for every
        /// letter and role that a word in English can have. SLACK of tools/ui/uicheck/layout.py lets 2 units pass anyway.
        /// </summary>
        [Test]
        public void ABoxLeavesRoomForALetterThatLeansOut()
        {
            var look = KitFiles.Plain();
            var leaning = "";
            foreach (var name in look.Roles)
                for (var letter = '!'; letter <= '~'; letter++)
                {
                    var role = look.Role(name);
                    var (left, right) = Letters.Lean(letter, role);
                    var word = new Piece("Word", PieceKind.Word, new Box(100, 0, 400, 60)) { Text = letter.ToString(), Role = name, Align = "left", Counts = "text" };
                    var rect = JObject.Parse(CaptureFile.Write(new[] { word }, look, KitFiles.Glasses[0].Glass, _ => new Box[0], null, null))["elements"]![0]!["rect"]!.Select(n => (float)n).ToArray();
                    Assert.That(100 - left, Is.GreaterThanOrEqualTo(rect[0] - 1), name + " " + letter);
                    Assert.That(500 + right, Is.LessThanOrEqualTo(rect[0] + rect[2] + 1), name + " " + letter);
                    Assert.That(rect[2], Is.LessThanOrEqualTo(400 + 2 * .08f * role.Size), "room for a letter, not for a word");
                    if ("Jjf".IndexOf(letter) < 0) Assert.AreEqual(400, rect[2], name + " " + letter);
                    if (name == "section" && left > 2) leaning += letter;
                }
            Assert.AreEqual("Jj", leaning, "what the font file says");
        }
    }
}
