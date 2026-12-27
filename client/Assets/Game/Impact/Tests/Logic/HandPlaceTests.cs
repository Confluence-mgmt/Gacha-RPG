using System.Linq;
using Game.BattleView;
using Game.Effects;
using Game.Sim;
using NUnit.Framework;
using Drawn = Game.FramePlayer.Figure;

namespace Game.Impact.Tests
{
    /// <summary>An effect that begins at a hand stays at the hand, whatever size the picture has (ticket T-137).</summary>
    public sealed class HandPlaceTests
    {
        // In the frame of the stand-ins: 96 to the left of the feet and 206 over them, of 260.
        private const float Across = 96 - 192, Up = 344 - 138;

        [Test]
        public void AStandInHoldsItWhereItsHandIs()
        {
            var fight = Fights.Start(1);
            var layout = new FieldLayout(1080, 2340, 0, 20_000, 4_000);
            var book = Attacks.Book(fight);
            foreach (var figure in fight.Figures.Where(f => f.Unit.Config.Element != Element.Neutral))
            {
                var place = fight.Place(layout, figure);
                var hand = Hand(book, figure.Unit.Index);
                float size = figure.IsGiant ? 2 : 1;
                Assert.AreEqual(Up / 260 * place.Height, hand.Up * place.Scale, .01f, figure.Id);
                Assert.AreEqual(Across * size * place.PlainScale, hand.Right * place.Scale, .01f, figure.Id);
            }
        }

        /// <summary>The art names a point in its own pixels, and one of them is as large as in the figure: 256 wide, or 320 for the tank.</summary>
        [TestCase(256, 128, 232)]
        [TestCase(320, 160, 296)]
        public void ArtHoldsItOnThePixelItNames(int frame, int feetX, int feetY)
        {
            var fight = Fights.Start(1);
            var json = Attacks.StandIn(Element.Fire).Replace("\"pivot\": [192, 344]", $"\"pivot\": [{feetX}, {feetY}]").Replace("[384, 384]", $"[{frame}, {frame}]").Replace("\"weapon\": [96, 138]", "\"weapon\": [100, 130]");
            StringAssert.Contains($"[{frame}, {frame}]", json);
            var book = new EffectBook(fight, id => Drawn.Read(id, null, _ => json), _ => null, text => Assert.Fail(text));
            var hand = Hand(book, 0);
            Assert.AreEqual((100f - feetX, feetY - 130f), (hand.Right, hand.Up));
        }

        /// <summary>The farthest place of an Arts from the feet: the weapon.</summary>
        private static EffectCue Hand(EffectBook book, int figure) => book.Of(figure, Pose.Arts).OrderByDescending(c => c.Up).First();
    }
}
