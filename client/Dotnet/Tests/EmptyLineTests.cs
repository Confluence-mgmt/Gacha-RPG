using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game.App;
using Game.Boot;
using Game.Contracts;
using Game.Strings;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// TextMeshPro writes a warning when it is asked to learn no letters, and Unity's tests are red for a warning that nobody expected (run 52299310318). The first page of a new player has two
    /// paragraphs, so the line between them is empty, and the kit asked for it.
    /// </summary>
    public sealed class EmptyLineTests
    {
        [Test]
        public async Task TheFirstPageHasALineWithoutLetters()
        {
            var repo = Path.GetFullPath(Path.Combine(ClientFolder.Path, ".."));
            var texts = await WordFiles.LoadAsync(WordFiles.In(repo), f => Task.FromResult(File.ReadAllText(Path.Combine(repo, f))), id => Assert.Fail("no words: " + id));
            var page = StartPage.For(StartStep.FirstStart, texts, null, false, logins: new[] { LoginProvider.Apple });
            CollectionAssert.Contains(Wrap.Lines(page.Body!, 40, line => line.Length), "");
        }

        /// <summary>So there is one way to teach a font its letters, and it knows the empty line.</summary>
        [Test]
        public void NobodyAsksTextMeshProForNothing()
        {
            var asks = Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets/Game"), "*.cs", SearchOption.AllDirectories)
                .SelectMany(f => File.ReadLines(f).Where(l => l.Contains("TryAddCharacters", StringComparison.Ordinal)).Select(l => Path.GetFileName(f) + ": " + l.Trim()));
            CollectionAssert.AreEqual(new[] { "KitArt.cs: if (text != \"\") font.TryAddCharacters(text);" }, asks, "ask KitArt.Learn");
        }
    }
}
