using System;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// A camera that draws into a picture that does not exist ends Unity itself (runs 53144817603 and 53160447976). A phone can lose the picture while the app is in the background, so it is asked
    /// for before each time and not only when it is made. StageGlass needs Unity, so this reads its code. What comes of a no: SummonScreenTests.WhoBreaksWhileHeIsDrawnIsHisPainting.
    /// </summary>
    public sealed class StageGlassTests
    {
        [Test]
        public void NothingIsDrawnBeforeThePictureIsThere()
        {
            var methods = CSharpSyntaxTree.ParseText(ClientFolder.Read("Assets/Game/SummonScreens/StageGlass.cs")).GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().ToArray();
            var draw = methods.Single(m => m.ToString().Contains(".Render()"));
            var steps = draw.Body!.Statements.Select(s => s.ToString()).ToArray();
            var asked = Array.FindIndex(steps, s => s.StartsWith("if (!Fit(", StringComparison.Ordinal));
            Assert.That(asked, Is.GreaterThanOrEqualTo(0).And.LessThan(Array.FindIndex(steps, s => s.Contains(".Render()"))));
            StringAssert.Contains("Break(", steps[asked]);
            StringAssert.Contains("return;", steps[asked]);
            var fit = methods.Single(m => m.Identifier.Text == "Fit");
            Assert.AreEqual(new[] { "return _glass.IsCreated() || _glass.Create();" }, fit.DescendantNodes().OfType<ReturnStatementSyntax>().Select(r => r.ToString()), "every way out asks");
        }

        /// <summary>He is seen when the camera has drawn him, and not a step before: the page takes his painting away then, and bare ground would be left.</summary>
        [Test]
        public void HeIsSeenOnlyAfterHeWasDrawn()
        {
            var all = CSharpSyntaxTree.ParseText(ClientFolder.Read("Assets/Game/SummonScreens/StageGlass.cs")).GetRoot();
            var says = all.DescendantNodes().OfType<AssignmentExpressionSyntax>().Where(a => a.Left.ToString().Contains("IsSeen")).ToArray();
            CollectionAssert.AreEquivalent(new[] { "false", "_fight!.Bodies.Of(0)?.Picture != null" }, says.Select(a => a.Right.ToString()));
            var steps = all.DescendantNodes().OfType<MethodDeclarationSyntax>().Single(m => m.ToString().Contains(".Render()")).Body!.Statements.Select(s => s.ToString()).ToArray();
            Assert.AreEqual("_eye!.Render();", steps[steps.Length - 2]);
            StringAssert.StartsWith("IsSeen = ", steps[steps.Length - 1]);
        }

        /// <summary>After each move that begins the next stage is set up, or every tap would compute one while the picture stands still (StageFightTests.APreparedStageIsThereAtOnce). Nobody would hear of it: all looks the same.</summary>
        [Test]
        public void TheNextStageIsSetUpWhileOnePlays()
        {
            var play = CSharpSyntaxTree.ParseText(ClientFolder.Read("Assets/Game/SummonScreens/StageGlass.cs")).GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().Single(m => m.Identifier.Text == "Play");
            Assert.AreEqual(new[] { "_fight.Prepare();", "return true;" }, play.Body!.Statements.Skip(1).Select(s => s.ToString()));
            StringAssert.StartsWith("if (_fight == null || !_fight.Play(action, atOnce)) return false;", play.Body.Statements[0].ToString());
        }

        /// <summary>How dark the edge of the poster gets: nothing of it where it begins, no step on the way, dark enough for words from two fifths on, and all of it where the picture ends.</summary>
        [Test]
        public void TheFadeIsSoft()
        {
            var file = System.IO.Path.Combine(ClientFolder.Path, "Assets/Game/SummonScreens/Resources/Looks/Plain/Pictures/stage_fade.png");
            if (System.IO.File.ReadAllBytes(file)[0] != 0x89) Assert.Ignore("the pictures are not fetched: git lfs pull");
            var picture = Impact.Tests.PaintedGlass.Image.OfFile(file);
            var there = Enumerable.Range(0, picture.High).Select(y => picture.Pixel(picture.Wide / 2, y).Alpha).ToArray();
            Assert.That(there[0], Is.LessThan(.01f));
            Assert.That(there[there.Length - 1], Is.GreaterThan(.99f));
            for (var y = 1; y < there.Length; y++) Assert.That(there[y] - there[y - 1], Is.InRange(0, .025f), "row " + y);
            Assert.That(there[(int)(there.Length * .4f)], Is.GreaterThan(.7f));
        }

        /// <summary>The fight gets the size of the glass before its picture is made, and the painter the new field: what comes of it is held by StageFightTests.TheFieldIsAsLargeAsTheGlass.</summary>
        [Test]
        public void TheFightFitsTheGlass()
        {
            var fit = CSharpSyntaxTree.ParseText(ClientFolder.Read("Assets/Game/SummonScreens/StageGlass.cs")).GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().Single(m => m.Identifier.Text == "Fit").ToString();
            var at = fit.IndexOf("if (_fight!.Fit(wide, height)) _painter!.Fit();", StringComparison.Ordinal);
            Assert.That(at, Is.GreaterThan(0).And.LessThan(fit.IndexOf("new RenderTexture(width, height", StringComparison.Ordinal)));
        }

        /// <summary>
        /// "style.backgroundImage" gives back a plain picture, a sprite or a drawing of lines, and never the picture of a camera: whoever asks it for that waits for ever. It cost two runs of Unity (53198181740 and 53212609969).
        /// What a page shows stands in "resolvedStyle".
        /// </summary>
        [Test]
        public void NobodyAsksStyleForThePictureOfACamera()
        {
            var asks = new System.Text.RegularExpressions.Regex(@"\.backgroundImage\s*\.value\s*\.renderTexture");
            // As it stood there, and by other ways to the same answer. What is right has no "value" in it.
            foreach (var asked in new[] { "Picture()?.style.backgroundImage.value.renderTexture != null", "var s = one.style; s.backgroundImage.value.renderTexture", "one.style.backgroundImage\n    .value.renderTexture" }) StringAssert.IsMatch(asks.ToString(), asked);
            StringAssert.DoesNotMatch(asks.ToString(), "one.resolvedStyle.backgroundImage.renderTexture");
            foreach (var file in System.IO.Directory.GetFiles(System.IO.Path.Combine(ClientFolder.Path, "Assets"), "*.cs", System.IO.SearchOption.AllDirectories))
                StringAssert.DoesNotMatch(asks.ToString(), System.IO.File.ReadAllText(file), file);
        }
    }
}
