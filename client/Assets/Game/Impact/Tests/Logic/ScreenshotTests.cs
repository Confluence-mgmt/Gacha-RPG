using System;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Effects;
using Game.Sim;
using NUnit.Framework;
using ActionSlot = Game.Sim.ActionSlot;
using Element = Game.Sim.Element;

namespace Game.Impact.Tests
{
    /// <summary>
    /// Pictures of the effects, made without Unity by <see cref="Glass"/>, in client/Build/effects (not in git). A figure is 120 pixels high in
    /// them, as on a small phone.
    /// </summary>
    public sealed class ScreenshotTests
    {
        private const float Small = 120;

        /// <summary>
        /// Four units and a boss, and everybody attacks with all he has. In every tenth picture the test compares each figure with the same
        /// picture without effects: light may lie over somebody for a moment, but he stays in sight.
        /// </summary>
        [Test]
        public void CrowdedFight()
        {
            var fight = Attacks.AgainstTheBoss(2, Attacks.Endless);
            var seen = new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off };
            var (show, effects, layout) = Bring(fight, seen);
            var party = fight.Figures.Where(f => !f.IsEnemy).ToArray();
            var scale = Small / party.Max(f => fight.Place(layout, f).Height);
            Glass with = new Glass(fight, layout, scale), without = new Glass(fight, layout, scale);
            var tap = Attacks.Tapping(fight);
            var hidden = new int[fight.Figures.Count];
            var longest = 0;
            var log = ""; // DBG
            var (most, at) = (0, 0);
            for (var picture = 0; picture < 60 * 12; picture++)
            {
                tap();
                Next(fight, show);
                if (picture % 6 != 0) continue;
                with.Draw(show, effects);
                without.Draw(show, effects, true);
                var quads = effects.Over.Count + effects.Under.Count;
                if (picture > 60 && quads > most)
                {
                    (most, at) = (quads, picture);
                    with.Save(Attacks.Picture("crowded.ppm"), false);
                    with.Save(Attacks.Picture("crowded-gray.ppm"), true);
                }
                foreach (var figure in fight.Figures.Where(f => f.Unit.Present && f.Unit.Alive))
                {
                    var i = figure.Unit.Index;
                    hidden[i] = Seen(with, without, fight.Place(layout, figure), scale) < .35f ? hidden[i] + 1 : 0;
                    longest = Math.Max(longest, hidden[i]);
                    if (hidden[i] > 3) log += $"LOG {picture / 60f:0.0} {i} {hidden[i]}\n"; // DBG
                }
            }
            TestContext.Out.WriteLine(log); // DBG
            TestContext.Out.WriteLine($"most quads {most} at {at / 60f:0.00} s, longest out of sight {longest / 10f:0.0} s");
            Assert.IsTrue(fight.Figures.Any(f => f.IsGiant && f.Unit.Present), "a boss is there");
            Assert.Greater(most, 60, "it is crowded");
            Assert.LessOrEqual(longest, 3, "tenths of a second that somebody is out of sight");
        }

        /// <summary>One row of gray moments of an Arts for each element, for a judge who does not know which is which.</summary>
        [Test]
        public void EachElementInGray()
        {
            foreach (var element in Attacks.Elements)
            {
                var fight = Attacks.AgainstTheBoss(2, setup => Attacks.OnlyOneArts(Attacks.Endless(Attacks.All(setup, element))));
                var (show, effects, layout) = Bring(fight, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off });
                for (var i = 0; i < 90; i++) Next(fight, show);
                var scale = Small / fight.Place(layout, fight.Figures[0]).Height;
                var glass = new Glass(fight, layout, scale);
                var setup = fight.Figures[0].Unit.Setup;
                while (fight.Figures[0].Unit.Action.Phase != ActionPhase.None) Next(fight, show);
                fight.Press(new BattleInput(0, setup.PlayerSlot, setup.UnitSlot, InputAction.Arts));
                while (!(fight.Figures[0].Unit.Action.Phase == ActionPhase.Performing && fight.Figures[0].Unit.Action.Slot == ActionSlot.Arts)) Next(fight, show);
                var hits = 0;
                fight.Ticked += () => hits += Enumerable.Range(0, fight.Events.Count).Count(i => fight.Events[i].Type == BattleEventType.Hit && fight.Events[i].Source == 0);
                var since = 0;
                var drawn = 0;
                for (var picture = 0; picture < 120; picture++)
                {
                    Next(fight, show);
                    since = hits == 0 ? 0 : since + 1;
                    var moment = hits == 0 ? Array.IndexOf(new[] { 14, 24 }, picture) : 2 + Array.IndexOf(new[] { 3, 8, 16, 30 }, since);
                    if (moment < (hits == 0 ? 0 : 2)) continue;
                    glass.Draw(show, effects);
                    glass.Save(Attacks.Picture($"{element}-{moment}.ppm"), true);
                    drawn++;
                }
                Assert.AreEqual(6, drawn, element.ToString());
            }
        }

        private static (ImpactShow, EffectShow, FieldLayout) Bring(Fight fight, SeenCutIns seen)
        {
            var layout = new FieldLayout(1080, 1871, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli);
            var effects = Attacks.Of(fight);
            var show = new ImpactShow(fight, Fights.Config.Impact!, Fights.Config.Combat.CutIn, seen, effects: effects);
            show.Fit(layout);
            return (show, effects, layout);
        }

        private static void Next(Fight fight, ImpactShow show)
        {
            fight.Pass(Stage.Picture);
            show.Draw(Stage.Picture);
            while (show.TakeSound(out _)) { }
        }

        /// <summary>How much of a figure looks as it does without effects: the places that are no more than a fifth brighter or darker.</summary>
        private static float Seen(Glass with, Glass without, FigurePlace place, float scale)
        {
            int all = 0, same = 0;
            for (var y = (int)((place.FeetY - place.Height) * scale); y < place.FeetY * scale; y += 3)
                for (var x = (int)((place.X - (place.Width * .3f)) * scale); x < (place.X + (place.Width * .3f)) * scale; x += 3)
                {
                    if (x < 0 || y < 0 || x >= with.Width || y >= with.Height) continue;
                    all++;
                    if (Math.Abs(with.Gray(x, y) - without.Gray(x, y)) < .2f) same++;
                }
            return all == 0 ? 1 : same / (float)all;
        }
    }
}
