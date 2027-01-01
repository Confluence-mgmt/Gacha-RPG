using System;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using NUnit.Framework;

namespace Game.BattleOverlay.Tests
{
    /// <summary>T-266, 2: "1  6" and "4,5" stood on the glass for more than a second, because a cut-in had stopped the time in the middle of a number.</summary>
    public sealed class WholeNumberTests
    {
        private static Mark Digits(Group group) => new[] { "/Big", "/Small", "/Healed" }.Select(n => group[n]).Single(m => m.On);

        [Test]
        public void WhenTheTimeStandsItIsWhole([Values(Hold.CutIn, Hold.Reading, Hold.Player, Hold.Saving)] Hold why, [Values(0, 1, 3, 6)] int picturesAfterTheHit, [Values(HitFlags.None, HitFlags.Critical)] HitFlags flags)
        {
            var desk = new Desk(FightOrder.Test(Fights.Config, 1).Start(Fights.Config));
            desk.Until(() => desk.Fight.Moment.Kind == MomentKind.None);
            var target = desk.Fight.Figures.First(f => f.IsEnemy && f.Unit.Present).Unit.Index;
            var numbers = desk.Overlay.Numbers;
            numbers.Show(NumberKind.Dealt, target, 1_234_567, flags, desk.Fight.Clock.Time);
            Group Own() => numbers.Shown.Single(n => n.Sum == 1_234_567).Group;
            for (var i = 0; i < picturesAfterTheHit; i++) desk.Picture(1f / 60);
            if (picturesAfterTheHit == 3) Assert.Less(Digits(Own()).Seen, Digits(Own()).Count, "it comes digit by digit");
            desk.Fight.Clock.Set(why, true);
            desk.Picture(1f / 60);
            var (mark, size) = (Digits(Own()), Own().Scale);
            Assert.AreEqual(mark.Count, mark.Seen, "no digit is missing while the time stands");
            for (var i = 0; i < 30; i++) desk.Picture(1f / 60);
            Assert.AreEqual(size, Own().Scale, "and it stands still");
            desk.Fight.Clock.Set(why, false);
            for (var i = 0; i < 6; i++)
            {
                desk.Picture(1f / 60);
                Assert.AreEqual(mark.Count, mark.Seen, "it is not begun anew afterwards");
            }
        }
    }
}
