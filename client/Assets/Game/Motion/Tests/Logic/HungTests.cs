#if !UNITY_5_3_OR_NEWER // whole fights with all that lies over them, and the desk of the overlay belongs to other tests: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Impact;
using Game.Impact.Tests;
using Game.Sim;
using NUnit.Framework;
using Desk = Game.BattleOverlay.Tests.Desk;
using Real = Game.Impact.Tests.Fights;

namespace Game.Motion.Tests
{
    /// <summary>
    /// What hangs on her is where she is seen. While she strikes she is drawn at the enemy and not where Fight.Place has her, so whatever asks there stands over empty ground. Here the real
    /// overlay, the real hits and the real effects lie over the shipped fight, in the order of the Battle scene.
    /// </summary>
    public sealed class HungTests
    {
        private const string Her = "u01";

        /// <summary>She trembles by up to two pixels of the art when she gathers strength, and stands on whole pixels. What hangs on her does neither.</summary>
        private const float Near = 4.1f;

        /// <summary>So far aside a number or a name may go when something else stands there.</summary>
        private const float Beside = 215;

        /// <summary>Numbers.FromEdge: no nearer to the edge of the glass is the middle of a number.</summary>
        private const float NumbersFromEdge = 140;

        /// <summary>The sim moves her by up to so much from one picture to the next at 2x, and the light of a blow is laid in the tick, before her new picture is reckoned.</summary>
        private const float OnePicture = 25;

        [Test]
        public void ItHangsWhereSheIsSeen()
        {
            var (numbers, plates, lights, sprays, away, right, over, gives) = (0, 0, 0, 0, 0, 0, 0, 0);
            var wrong = new List<string>();
            for (var i = 0; i < 6; i++)
            {
                var fight = Real.Start((ulong)i + 1, setup => Game.BattleOverlay.Tests.Fights.Saving(Restless(Real.WithSetHealth(setup))));
                var show = new MotionShow(fight, Real.Config, Sheets, _ => { });
                var bodies = new BodyShow(fight, show, Sheets);
                var desk = new Desk(fight, i % 3);
                var effects = Attacks.Of(fight);
                var impact = new ImpactShow(fight, Real.Config.Impact!, Real.Config.Combat.CutIn, new SeenCutIns(null, _ => { }), effects: effects);
                impact.Fit(desk.Field);
                bodies.Fit(desk.Field, 1);
                if (i % 2 == 1) fight.Clock.NextSpeed();
                var hero = fight.Figures.Single(f => f.Id == Her);
                var (at, column) = (hero.Unit.Index, hero.Unit.Slot);
                var (was, struck) = (0f, false);
                fight.Ticked += () => { struck = OnlyOn(at, fight.Events) ?? struck; };
                for (var picture = 0; picture < 60 * 45 && !fight.IsOver && hero.Unit.Alive; picture++)
                {
                    if (picture % 40 == 10) fight.Press(new BattleInput(0, 0, column, Scene.Tapped[picture / 40 % 4].Tap));
                    for (var c = 0; picture % 40 == 30 && c < 4; c++) fight.Press(new BattleInput(0, 0, c, InputAction.Equip1 + (picture / 40 % 3)));
                    struck = false;
                    // She bears so much that no blow is worth a number (Numbers.Counts), so here is one.
                    if (picture % 30 == 0) desk.Overlay.Numbers.Show(Game.BattleOverlay.NumberKind.Taken, at, 1234, HitFlags.None, fight.Clock.Time);
                    fight.Pass(Scene.Picture);
                    var shot = bodies.Of(at)!.Value;
                    impact.Draw(Scene.Picture);
                    desk.Overlay.Draw(Scene.Picture);
                    while (impact.TakeSound(out _)) { }

                    var (wide, where) = (desk.Field.Width, $"fight {i}, picture {picture}, {show.Of(at)?.Action.ToString() ?? "-"}, she is at {shot.X:0}, her place at {fight.Place(desk.Field, hero).X:0}");
                    if (Math.Abs(shot.X - fight.Place(desk.Field, hero).X) > 150) away++;
                    // Numbers and plates lie over the field: while the camera is near (T-161) they hang where the glass shows her.
                    var seen = fight.Gate.View.OnGlass(shot.X, 0).X;
                    // While a cut-in holds the fight nothing moves, and one moment would count a hundred times. How far aside anything may be counts then too.
                    var moves = !fight.Clock.IsHeld;
                    foreach (var n in desk.Overlay.Numbers.Shown.Where(n => n.Target == at && n.Kind != Game.BattleOverlay.NumberKind.Total))
                    {
                        // Where its place is taken it goes aside (T-219, NothingCoversANumber), but never so far that it is not hers any more, and none leaves the glass.
                        if (n.Group.Alpha == 0) continue;
                        if (moves) numbers++;
                        var off = n.Group.X + 230 - seen;
                        if (moves && Math.Abs(off) <= Near) right++;
                        // As for a name below: she struck 79 from the edge, where no number may stand, and that is no way aside (T-264: the enemies stand apart, so it found another place).
                        var on = Math.Max(NumbersFromEdge, Math.Min(wide - NumbersFromEdge, seen));
                        if (Math.Abs(n.Group.X + 230 - on) > Beside && n.Group.X > -89 && n.Group.X < wide - 371) wrong.Add($"a number {off:0} beside her, {where}");
                    }
                    // Names of items over all four: she fights where great hits and faces are, the others have room.
                    foreach (var one in fight.Figures.Where(f => !f.IsEnemy && f.Unit.Alive))
                    {
                        var there = fight.Gate.View.OnGlass(bodies.Of(one.Unit.Index)?.X ?? fight.Place(desk.Field, one).X, 0).X;
                        foreach (var plate in desk.Overlay.Sheet.Groups.Where(g => g.On && g.Id.StartsWith($"Used {one.Unit.Slot + 1}.", StringComparison.Ordinal)))
                        {
                            // Whoever stands at the edge of the glass has his name as near as the glass lets it be.
                            var nearest = Math.Max(9 + (plate.Box.Width / 2), Math.Min(wide - 9 - (plate.Box.Width / 2), there));
                            var off = plate.X + (plate.Box.Width / 2) - nearest;
                            if (Math.Abs(off) > Beside && plate.X > 9 && plate.X < wide - plate.Box.Width - 9) wrong.Add($"a plate {off:0} beside {one.Id}, {where}");
                            if (!moves) continue;
                            if (IsTaken(desk, one, plate)) gives++;
                            else
                            {
                                plates++;
                                if (Math.Abs(off) <= Near) over++;
                            }
                        }
                    }
                    if (struck)
                    {
                        // The blow falls in the tick, before the picture is drawn: it lies where she is now, where she was a picture ago, or between.
                        var (from, to) = (Math.Min(was, shot.X) - OnePicture, Math.Max(was, shot.X) + OnePicture);
                        lights++;
                        if (impact.StruckX is var focus && !(focus > from && focus < to)) wrong.Add($"the light of a blow {focus - shot.X:0} beside her, {where}");
                    }
                    foreach (var (source, target, fromX, toX) in effects.Places(desk.Field))
                    {
                        if (source != at && target != at) continue;
                        sprays++;
                        if ((source == at && Math.Abs(fromX - shot.X) > Near) || (target == at && Math.Abs(toX - shot.X) > Near)) wrong.Add($"an effect from {fromX:0} to {toX:0}, {where}");
                    }
                    was = shot.X;
                }
                bodies.Stop();
                Assert.AreEqual(0, hero.Drawn);
            }
            TestContext.Out.WriteLine($"{numbers} numbers, of them right over her {right}, {plates} plates with a free place, of them {over} over her, {gives} without one, {lights} blows, {sprays} effects; in {away} pictures she is far from her place; wrong {wrong.Count}: {string.Join(" | ", wrong.Take(5))}");
            Assert.That(new[] { numbers, plates, lights, sprays, away }, Has.All.GreaterThan(20));
            CollectionAssert.IsEmpty(wrong.Take(5));
            Assert.Greater(right, numbers / 2, "most stand right over her");
            // A name goes aside for a great hit or a face (T-219), and soon comes back when its place is free.
            Assert.Greater(over, plates / 2);
        }

        /// <summary>
        /// A name that hangs over somebody is read, so it does not tremble: never a small step one way and in the next picture one back. Whole fights, on each glass; seed 21 on a tablet is the one in which
        /// the review of f8c0616d saw it.
        /// </summary>
        [Test]
        public void ANameDoesNotTremble()
        {
            var (steps, back, seen) = (0, 0, 0);
            var where = new List<string>();
            for (var i = 0; i < 60; i++)
            {
                var fight = Real.Start((ulong)i + 1, setup => Game.BattleOverlay.Tests.Fights.Saving(Restless(Real.WithSetHealth(setup))));
                var desk = new Desk(fight, i % 3);
                if (i % 2 == 1) fight.Clock.NextSpeed();
                var hero = fight.Figures.Single(f => f.Id == Her);
                var was = new Dictionary<string, (int Picture, float X, float Y, float Step)>();
                for (var picture = 0; picture < 60 * 45 && !fight.IsOver && hero.Unit.Alive; picture++)
                {
                    if (picture % 40 == 10) fight.Press(new BattleInput(0, 0, hero.Unit.Slot, Scene.Tapped[picture / 40 % 4].Tap));
                    for (var c = 0; picture % 40 == 30 && c < 4; c++) fight.Press(new BattleInput(0, 0, c, InputAction.Equip1 + (picture / 40 % 3)));
                    if (picture % 30 == 0) desk.Overlay.Numbers.Show(Game.BattleOverlay.NumberKind.Taken, hero.Unit.Index, 1234, HitFlags.None, fight.Clock.Time);
                    fight.Pass(Scene.Picture);
                    desk.Overlay.Draw(Scene.Picture);
                    foreach (var plate in desk.Overlay.Sheet.Groups.Where(g => g.On && g.Id.StartsWith("Used ", StringComparison.Ordinal)))
                    {
                        seen++;
                        // From one picture to the next. Far to a side, or far up: a great number came, and it has gone to another place.
                        var step = was.TryGetValue(plate.Id, out var before) && before.Picture == picture - 1 && Math.Abs(plate.X - before.X) < 12 ? plate.Y - before.Y : 0;
                        if (Math.Abs(step) is < .05f or > 12) step = 0;
                        if (step != 0)
                        {
                            if (Math.Abs(step) >= .5f) steps++;
                            if (step * before.Step < 0) back++;
                            if (Math.Abs(step) >= .5f) where.Add($"fight {i}, picture {picture}, {plate.Id}: {step:0.0}");
                        }
                        was[plate.Id] = (picture, plate.X, plate.Y, step);
                    }
                }
            }
            TestContext.Out.WriteLine($"{seen} pictures of names, {steps} small steps, {back} of them straight back: {string.Join(" | ", where.Take(40))}");
            Assert.That(seen, Is.GreaterThan(500));
            Assert.AreEqual(0, back, string.Join(" | ", where));
            Assert.That(steps * 1000, Is.LessThan(seen), "without the gap there are 2 in 5,506: " + string.Join(" | ", where));
        }

        /// <summary>A number or a face stands where the name wants to be: right over the head.</summary>
        private static bool IsTaken(Desk desk, Figure hero, Game.BattleOverlay.Group plate)
        {
            var her = desk.Fight.PlaceOnGlass(desk.Field, hero);
            var wants = new Game.UiKit.Box(her.X - plate.Box.Width / 2, her.HeadY - 62, plate.Box.Width, plate.Box.Height).Grown(12); // the air between two of them
            if (desk.Overlay.Sheet.Pieces().Any(p => (p.Id.StartsWith("Hits/", StringComparison.Ordinal) || p.Id.StartsWith("Last/", StringComparison.Ordinal)) && p.Box.Within(wants) != null)) return true;
            return desk.Fight.Figures.Where(f => f != hero && f.Unit.Alive && f.Unit.Present).Select(f => desk.Fight.PlaceOnGlass(desk.Field, f))
                .Any(at => new Game.UiKit.Box(at.X - at.Height * .23f, at.HeadY, at.Height * .46f, at.Height * .42f).Within(wants) != null);
        }

        /// <summary>Everybody bears much, her abilities and items are ready at once, and the enemies strike often.</summary>
        private static BattleSetup Restless(BattleSetup setup) => setup with
        {
            Players = setup.Players.Select(p => p with { Unit = p.Unit with { MaxHealth = p.Unit.MaxHealth * 100, Actions = p.Unit.Actions.Select(a => a with { GaugeCostMilli = 0, CooldownTicks = Math.Min(30, a.CooldownTicks) }).ToArray() } }).ToArray(),
            Waves = setup.Waves.Select(w => w with { Enemies = w.Enemies.Select(e => e with { Unit = e.Unit with { MaxHealth = e.Unit.MaxHealth * 20, Actions = e.Unit.Actions.Select(a => a with { CooldownTicks = a.CooldownTicks / 3 }).ToArray() } }).ToArray() }).ToArray(),
        };

        /// <summary>Whether all blows of this tick fall on this one. Null: there is none.</summary>
        private static bool? OnlyOn(int target, EventLog events)
        {
            bool? all = null;
            for (var i = 0; i < events.Count; i++)
                if (events[i].Type == BattleEventType.Hit) all = all != false && events[i].Target == target && events[i].Amount > 0;
            return all;
        }

        private static MotionSheets? Sheets(string id) => id == Her ? Scene.Sheets : null;
    }
}
#endif
