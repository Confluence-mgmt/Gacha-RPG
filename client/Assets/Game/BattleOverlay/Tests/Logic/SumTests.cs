using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;
using NUnit.Framework;

namespace Game.BattleOverlay.Tests
{
    /// <summary>T-275: a heavy hit weighs. The sum of an Arts is large, whole at once and on no face, and a critical hit says so in red.</summary>
    public sealed class SumTests
    {
        private const HitFlags Super = HitFlags.Critical | HitFlags.SuperCritical;

        /// <summary>At least a third of the field on a phone, from the first picture on, whether it has three digits or seven. What takes more of him is larger.</summary>
        [TestCase(129)]
        [TestCase(1_234)]
        [TestCase(22_169)]
        [TestCase(282_523)]
        [TestCase(1_234_567)]
        public void ASumIsAThirdOfTheField(long sum)
        {
            var wide = new List<float>();
            foreach (var life in new[] { sum * 1000, sum * 2, sum })
            {
                var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
                var target = desk.Fight.Figures.First(f => f.IsEnemy && f.Unit.Present).Unit;
                desk.Fight.SkipMoment();
                target.MaxHealth = life;
                desk.Overlay.Numbers.Show(NumberKind.Total, target.Index, sum, HitFlags.None, desk.Fight.Clock.Time);
                for (var i = 0; i < 20; i++)
                {
                    desk.Overlay.Numbers.Draw(desk.Field, desk.Fight.Clock.Time + i * .5);
                    var (group, big) = (desk.Overlay.Numbers.Shown.Single().Group, desk.Overlay.Numbers.Shown.Single().Group["/Big"]);
                    Assert.AreEqual(big.Count, Math.Min(big.Count, big.Seen), "whole at once");
                    Assert.GreaterOrEqual(Desk.Width(big.Text, big.Role) * group.Scale, (desk.Field.Width / 3) - 1, $"{sum} of {life}, picture {i}");
                    if (i == 19) wide.Add(big.Box.Width * group.Scale);
                }
            }
            Assert.IsTrue(wide[0] < wide[1] && (wide[1] < wide[2] || sum < 1000), "three digits soon are as high as they may be: " + string.Join(" ", wide));
            Assert.Less(wide[2], 1080 * .6f);
        }

        /// <summary>The player turns his tablet while it stands there: it is whole, as large as it may be, and on the glass.</summary>
        [Test]
        public void ItStaysOnAGlassThatIsTurned()
        {
            var desk = new Desk(LabelTests.Of(LabelTests.Kind.Arena, 1), 2);
            desk.Until(() => desk.Fight.Moment.Kind == MomentKind.None);
            desk.Rest(1);
            // At the right edge of the wide glass: on the narrow one nothing is there.
            desk.Overlay.Numbers.Show(NumberKind.Total, desk.Fight.Figures.Where(f => f.Unit.Alive).OrderByDescending(f => desk.Fight.PlaceOnGlass(desk.Field, f).X).First().Unit.Index, 12_345, HitFlags.None, desk.Fight.Clock.Time);
            desk.Picture();
            foreach (var glass in new[] { Desk.Glasses[1].Glass, Desk.Glasses[2].Glass, Desk.Glasses[0].Glass })
            {
                var field = new FieldLayout(glass.Width, glass.Height, glass.Below, desk.Fight.Rules.Movement.FieldWidthMilli, desk.Fight.Rules.Movement.FieldDepthMilli);
                desk.Overlay.Fit(glass, field);
                desk.Picture();
                var group = desk.Overlay.Numbers.Shown.Single(n => n.Kind == NumberKind.Total).Group;
                var ink = LabelTests.Seen(desk).Single(a => a.Owner == group.Id && a.Id.EndsWith("/Big", StringComparison.Ordinal)).Box;
                Assert.IsTrue(ink.X >= 8 && ink.Right <= glass.Width - 8 && ink.Y >= 8 && ink.Bottom <= field.FieldHeight, $"{ink} on {glass.Width} x {glass.Height}");
                Assert.Greater(ink.Width, 180);
            }
        }

        /// <summary>In whole fights with everybody's Arts: each sum is there, comes on no face and has left before it is late, and on a tall phone none is under a third of the field.</summary>
        [Test]
        public void NoSumComesOnAFace([Values(0, 1, 2)] int glass, [Values(LabelTests.Kind.Arena, LabelTests.Kind.Crowd)] LabelTests.Kind kind)
        {
            int came = 0, pictures = 0, away = 0, onAFace = 0, late = 0, small = 0;
            for (ulong seed = 1; seed <= 3; seed++)
            {
                var desk = new Desk(LabelTests.Of(kind, seed), glass);
                var were = new Dictionary<(Group, long), double>(); // since when
                var under = new Dictionary<(Group, long), double>(); // and since when somebody is under it
                for (var i = 0; i < 60 * 60 && desk.Overlay.End.Phase == EndPhase.Fighting; i++)
                {
                    desk.Picture();
                    var sums = desk.Overlay.Numbers.Shown.Where(n => n.Kind == NumberKind.Total).ToArray();
                    foreach (var gone in were.Keys.Where(k => sums.All(n => (n.Group, n.Sum) != k)).ToArray())
                    {
                        were.Remove(gone);
                        under.Remove(gone);
                    }
                    if (sums.Length == 0) continue;
                    var faces = desk.Fight.Figures.Where(f => f.Unit.Present && f.Unit.Alive).Select(f => (f.IsGiant, At: desk.Fight.PlaceOnGlass(desk.Field, f)))
                        .Select(f => f.IsGiant ? new Box(f.At.X - f.At.Height * .05f, f.At.HeadY, f.At.Height * .32f, f.At.Height * .3f) : new Box(f.At.X - f.At.Height * .23f, f.At.HeadY, f.At.Height * .46f, f.At.Height * .42f)).ToArray();
                    var seen = LabelTests.Seen(desk);
                    foreach (var n in sums)
                    {
                        pictures++;
                        if (n.Group.Alpha == 0) away++;
                        var isOn = seen.Any(a => a.Owner == n.Group.Id && faces.Any(f => f.Grown(-2).Within(a.Box) != null));
                        if (isOn) onAFace++;
                        if (were.TryGetValue((n.Group, n.Sum), out var since))
                        {
                            // .8 s to read it, and then as long as it takes to go.
                            var now = desk.Fight.Clock.Time;
                            if (!isOn) under.Remove((n.Group, n.Sum));
                            else if (!under.TryGetValue((n.Group, n.Sum), out var from)) under.Add((n.Group, n.Sum), now);
                            else if (now - Math.Max(from, since + 24) > 5) late++;
                            continue;
                        }
                        were.Add((n.Group, n.Sum), desk.Fight.Clock.Time);
                        came++;
                        Assert.IsFalse(isOn, $"{n.Sum}, seed {seed}, tick {desk.Fight.State.Tick}");
                        if (Desk.Width(n.Group["/Big"].Text, "hit") * n.Group.Scale < (desk.Field.Width / 3) - 1) small++;
                    }
                }
            }
            TestContext.Out.WriteLine($"{kind} on {Desk.Glasses[glass].Name}: {came} sums, {small} under a third of the field, pictures {pictures}, away {away}, somebody walked under one {onAFace}, late {late}");
            Assert.Greater(came, 4);
            Assert.AreEqual(0, away, "every one is there");
            Assert.AreEqual(0, late, "once it has been read it lies on no face: then it goes early");
            if (glass == 0) Assert.LessOrEqual(onAFace, pictures / 50, "it comes with air around the faces");
            if (glass == 0) Assert.AreEqual(0, small);
        }

        /// <summary>The word is red and large, over the number: on what an enemy loses and on a sum. What one of us loses stays one running number with its stars (R119).</summary>
        [TestCase(NumberKind.Dealt, HitFlags.Critical, "Critical")]
        [TestCase(NumberKind.Dealt, HitFlags.Critical | HitFlags.ElementStrong, "Critical")]
        [TestCase(NumberKind.Dealt, Super, "Super critical")]
        [TestCase(NumberKind.Dealt, Super | HitFlags.ElementWeak, "Super critical")]
        [TestCase(NumberKind.Total, HitFlags.Critical, "Critical")]
        [TestCase(NumberKind.Dealt, HitFlags.None, null)]
        [TestCase(NumberKind.Dealt, HitFlags.ElementStrong, null)]
        [TestCase(NumberKind.Total, HitFlags.None, null)]
        [TestCase(NumberKind.Taken, HitFlags.Critical, null)]
        public void ACriticalHitHasItsWordInRed(NumberKind kind, HitFlags flags, string? word)
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            desk.Overlay.Numbers.Show(kind, kind == NumberKind.Taken ? 0 : 4, 1234, flags, 0);
            desk.Overlay.Numbers.Draw(desk.Field, 10);
            var group = desk.Overlay.Numbers.Shown.Single().Group;
            var great = group["/Critical"];
            Assert.AreEqual(word != null, great.On);
            if (word == null) return;
            Assert.AreEqual(word, great.Text);
            var color = Desk.Look.Color(great.WordColor);
            Assert.IsTrue(color.R > .9f && color.G < .3f && color.B < .3f, "red");
            Assert.Greater(Desk.Look.Role(great.Role).Size, Desk.Look.Role("label").Size);
            Assert.IsFalse(group["/Word"].On, "one word");
            // All of its row beside each other: the stars, the sign of the element, the word; and the number under it.
            var row = group.Marks.Where(m => m.On && m.Kind == PieceKind.Picture).Select(m => m.Box).Append(new Box(great.Box.X, great.Box.Y, Desk.Width(word, great.Role), great.Box.Height)).ToArray();
            for (var i = 1; i < row.Length; i++) Assert.GreaterOrEqual(row[i].X, row[i - 1].Right);
            Assert.GreaterOrEqual(row[0].X, 0);
            Assert.LessOrEqual(row[^1].Right, 460);
            Assert.GreaterOrEqual(group["/Big"].Box.Y, great.Box.Bottom - .01f);
        }

        /// <summary>A sum is what all its blows did, and is called critical only when half of it was. What it holds goes when it comes: the great ones at once, the small ones once they could be read.</summary>
        [TestCase("small ones too", "400 300 200 90 9 1", 1000, null)]
        [TestCase("a critical scratch, long ago", "10! 500 490", 1000, null)]
        [TestCase("a critical scratch right at the end", "500 490 10!", 1000, null)]
        [TestCase("a little less than half", "501 499!", 1000, null)]
        [TestCase("half of it", "500 500!", 1000, "Critical")]
        [TestCase("all of it", "700! 300!", 1000, "Critical")]
        [TestCase("one blow", "1000!", 1000, "Critical")]
        [TestCase("one of the critical ones was super", "600! 200!! 200", 1000, "Critical")]
        [TestCase("half of it super", "500!! 500", 1000, "Super critical")]
        [TestCase("one super blow", "1000!!", 1000, "Super critical")]
        public void ASumSaysWhatItWas(string what, string blows, long all, string? word)
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            var (numbers, enemy, now) = (desk.Overlay.Numbers, desk.Fight.Figures.First(f => f.IsEnemy).Unit.Index, 0d);
            numbers.Hear(new BattleEvent(BattleEventType.ActionStarted, 0) { ActionSerial = 7, Kind = (int)ActionSlot.Arts }, now);
            foreach (var blow in blows.Split(' '))
            {
                var flags = blow.EndsWith("!!", StringComparison.Ordinal) ? Super : blow.EndsWith("!", StringComparison.Ordinal) ? HitFlags.Critical : HitFlags.None;
                numbers.Hear(new BattleEvent(BattleEventType.Hit, 0, enemy) { ActionSerial = 7, Amount = long.Parse(blow.TrimEnd('!')), Flags = flags }, now += 3);
                // Each has its own word, and only its own.
                var own = numbers.Shown.Last().Group["/Critical"];
                Assert.AreEqual(flags == Super ? "Super critical" : flags != 0 ? "Critical" : null, own.On ? own.Text : null, what + ": " + blow);
                // Somebody else strikes him too, and that is not in it.
                numbers.Hear(new BattleEvent(BattleEventType.Hit, 1, enemy) { ActionSerial = 8, Amount = 77 }, now);
            }
            numbers.Hear(new BattleEvent(BattleEventType.ActionFinished, 0, enemy) { ActionSerial = 7, Kind = (int)ActionSlot.Arts }, now += 1);
            var sum = numbers.Shown.Single(n => n.Kind == NumberKind.Total);
            Assert.AreEqual(all, sum.Sum, what);
            StringAssert.StartsWith("1,000", sum.Group["/Big"].Text);
            var said = sum.Group["/Critical"];
            Assert.AreEqual(word, said.On ? said.Text : null, what);
            Assert.IsFalse(numbers.Shown.Any(n => n.Kind == NumberKind.Dealt && n.Flags != HitFlags.None), "the great ones are in it");
            Assert.IsFalse(numbers.Shown.Any(n => n.Kind == NumberKind.Dealt && n.Sum != 77 && n.Group.On && blows.Split(' ').Length > 4 && n.Sum == 400), "what was read long ago is in it");
            Assert.IsTrue(numbers.Shown.Any(n => n.Sum == 77), "what somebody else did stays");
        }

        /// <summary>The same in whole fights, for the sum of each Arts, against the blows as the sim tells them.</summary>
        [Test]
        public void EverySumIsWhatItsBlowsDid()
        {
            int sums = 0, scratches = 0;
            for (ulong seed = 1; seed <= 6; seed++)
            {
                var desk = new Desk(LabelTests.Of(LabelTests.Kind.Crowd, seed));
                var arts = new Dictionary<int, (long All, long Least)>();
                desk.Fight.Ticked += () =>
                {
                    for (var i = 0; i < desk.Fight.Events.Count; i++)
                    {
                        var e = desk.Fight.Events[i];
                        if (e.Type == BattleEventType.ActionStarted && e.Source is >= 0 and < 4 && e.Kind >= (int)ActionSlot.Arts && e.Kind <= (int)ActionSlot.SuperArts) arts[e.ActionSerial] = (0, long.MaxValue);
                        if (!arts.TryGetValue(e.ActionSerial, out var its)) continue;
                        if (e.Type == BattleEventType.Hit && e.Target >= 0 && e.Amount > 0) arts[e.ActionSerial] = (its.All + e.Amount, Math.Min(its.Least, e.Amount));
                        if (e.Type is not (BattleEventType.ActionFinished or BattleEventType.ActionCancelled) || its.All == 0) continue;
                        sums++;
                        if (its.Least * 10 < its.All) scratches++;
                        Assert.IsTrue(desk.Overlay.Numbers.Shown.Any(n => n.Kind == NumberKind.Total && n.Sum == its.All && n.Target == (e.Target >= 0 ? e.Target : e.Source)), $"{its.All}, seed {seed}, tick {e.Tick}");
                    }
                };
                for (var i = 0; i < 60 * 60 && !desk.Fight.IsOver; i++) desk.Picture();
            }
            TestContext.Out.WriteLine($"{sums} sums, {scratches} with a blow of less than a tenth");
            Assert.IsTrue(sums > 30 && scratches > 10);
        }

        /// <summary>
        /// It stands still as long as it is read, whoever walks there and whatever comes: names go around it. Once in a whole fight something that has one place, a button or the Arts Chain, may send it away.
        /// </summary>
        [Test]
        public void ASumStandsStill([Values(0, 1, 2)] int glass)
        {
            int came = 0, moved = 0;
            for (ulong seed = 1; seed <= 4; seed++)
                foreach (var kind in new[] { LabelTests.Kind.Arena, LabelTests.Kind.Crowd })
                {
                    var desk = new Desk(LabelTests.Of(kind, seed), glass);
                    var was = new Dictionary<(Group, long), (float X, float Y)>();
                    for (var i = 0; i < 60 * 60 && desk.Overlay.End.Phase == EndPhase.Fighting; i++)
                    {
                        desk.Picture();
                        var now = new Dictionary<(Group, long), (float X, float Y)>();
                        foreach (var n in desk.Overlay.Numbers.Shown.Where(n => n.Kind == NumberKind.Total))
                        {
                            var box = n.Group["/Big"].Box;
                            var at = (X: n.Group.X + n.Group.Box.MiddleX + ((box.MiddleX - n.Group.Box.MiddleX) * n.Group.Scale), Y: n.Group.Y + n.Group.Box.MiddleY + ((box.MiddleY - n.Group.Box.MiddleY) * n.Group.Scale));
                            now[(n.Group, n.Sum)] = at;
                            if (!was.TryGetValue((n.Group, n.Sum), out var before)) came++;
                            else if (Math.Abs(at.X - before.X) + Math.Abs(at.Y - before.Y) > 8) moved++; // less is only how it lands and gets smaller
                        }
                        was = now;
                    }
                }
            TestContext.Out.WriteLine($"{Desk.Glasses[glass].Name}: {came} sums, {moved} times one went elsewhere");
            Assert.Greater(came, 50);
            Assert.LessOrEqual(moved, came / 50);
        }
    }
}
