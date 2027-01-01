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

        /// <summary>In whole fights with everybody's Arts: each sum is there, comes on no face, and on a tall phone none is under a third of the field.</summary>
        [Test]
        public void NoSumComesOnAFace([Values(0, 1, 2)] int glass, [Values(LabelTests.Kind.Arena, LabelTests.Kind.Crowd)] LabelTests.Kind kind)
        {
            int came = 0, pictures = 0, away = 0, onAFace = 0, small = 0;
            for (ulong seed = 1; seed <= 3; seed++)
            {
                var desk = new Desk(LabelTests.Of(kind, seed), glass);
                var were = new HashSet<(Group, long)>();
                for (var i = 0; i < 60 * 60 && desk.Overlay.End.Phase == EndPhase.Fighting; i++)
                {
                    desk.Picture();
                    var sums = desk.Overlay.Numbers.Shown.Where(n => n.Kind == NumberKind.Total).ToArray();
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
                        if (!were.Add((n.Group, n.Sum))) continue;
                        came++;
                        Assert.IsFalse(isOn, $"{n.Sum}, seed {seed}, tick {desk.Fight.State.Tick}");
                        if (Desk.Width(n.Group["/Big"].Text, "hit") * n.Group.Scale < (desk.Field.Width / 3) - 1) small++;
                    }
                }
            }
            TestContext.Out.WriteLine($"{kind} on {Desk.Glasses[glass].Name}: {came} sums, {small} under a third of the field, pictures {pictures}, away {away}, somebody walked under one {onAFace}");
            Assert.Greater(came, 4);
            Assert.AreEqual(0, away, "every one is there");
            Assert.LessOrEqual(onAFace, pictures / 50, "who walks under one sends it aside as soon as there is room");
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

        /// <summary>A sum says that it was critical when half of it was, and not for one scratch among ten blows. What it holds goes when it comes, once it could be read.</summary>
        [Test]
        public void ASumSaysWhatItWas()
        {
            int said = 0, silent = 0;
            for (ulong seed = 1; seed <= 6; seed++)
            {
                var desk = new Desk(LabelTests.Of(LabelTests.Kind.Crowd, seed));
                var blows = new Dictionary<int, (long All, long Great, int Last)>();
                desk.Fight.Ticked += () =>
                {
                    for (var i = 0; i < desk.Fight.Events.Count; i++)
                    {
                        var e = desk.Fight.Events[i];
                        if (e.Type == BattleEventType.Hit && e.Amount > 0)
                        {
                            blows.TryGetValue(e.ActionSerial, out var b);
                            blows[e.ActionSerial] = (b.All + e.Amount, b.Great + ((e.Flags & HitFlags.Critical) != 0 ? e.Amount : 0), e.Tick);
                        }
                        if (e.Type != BattleEventType.ActionFinished || !blows.TryGetValue(e.ActionSerial, out var its)) continue;
                        foreach (var n in desk.Overlay.Numbers.Shown.Where(n => n.Kind == NumberKind.Total && n.Sum == its.All && n.Target == e.Target))
                        {
                            var isGreat = (n.Flags & HitFlags.Critical) != 0;
                            if (its.Great * 2 >= its.All) Assert.IsTrue(isGreat);
                            if (its.Great == 0) Assert.IsFalse(isGreat);
                            if (isGreat) said++;
                            else silent++;
                        }
                    }
                };
                for (var i = 0; i < 60 * 60 && !desk.Fight.IsOver; i++) desk.Picture();
            }
            TestContext.Out.WriteLine($"{said} said it, {silent} did not");
            Assert.IsTrue(said > 3 && silent > 30);
        }
    }
}
