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

        /// <summary>
        /// "style.backgroundImage" gives back a plain picture, a sprite or a drawing of lines, and never the picture of a camera: whoever asks it for that waits for ever. It cost two runs of Unity (53198181740 and 53212609969).
        /// What a page shows stands in "resolvedStyle".
        /// </summary>
        [Test]
        public void NobodyAsksStyleForThePictureOfACamera()
        {
            var asks = new System.Text.RegularExpressions.Regex(@"(?<!resolvedS)(?:\bs|S)tyle\.backgroundImage\.value\.renderTexture");
            StringAssert.IsMatch(asks.ToString(), "Picture()?.style.backgroundImage.value.renderTexture != null"); // as it stood there
            foreach (var file in System.IO.Directory.GetFiles(System.IO.Path.Combine(ClientFolder.Path, "Assets"), "*.cs", System.IO.SearchOption.AllDirectories))
                StringAssert.DoesNotMatch(asks.ToString(), System.IO.File.ReadAllText(file), file);
        }
    }
}
