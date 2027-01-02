using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using Game.Sim.FromConfig;
using Game.UiKit;
using NUnit.Framework;

namespace Game.BattleOverlay.Tests
{
    /// <summary>What hangs on a drawn enemy (T-241): his number on his body, his name clear of his raised weapon, and of the head of whoever strikes him.</summary>
    public sealed class EnemyLabelTests
    {
        /// <summary>The comb of the captain is no part of his body: a number stands on him as high as on any knight, and not on the comb.</summary>
        [Test]
        public void TheNumberStandsOnTheBodyAndNotOnTheComb()
        {
            float Over(string stage, EnemyBody body)
            {
                var (desk, enemy) = Alone(stage, body);
                desk.Overlay.Numbers.Show(NumberKind.Dealt, enemy.Unit.Index, 100, HitFlags.None, desk.Fight.Clock.Time);
                desk.Overlay.Draw(0);
                var place = desk.Fight.PlaceOnGlass(desk.Field, enemy);
                var number = LabelTests.Seen(desk).First(a => a.Owner.StartsWith("Hits/"));
                Assert.Greater(number.Box.Y, place.FeetY - (BattleView.Body.Normal.Rows * place.Scale), body + ": under the top of a usual body");
                return place.FeetY - number.Box.Y;
            }
            Assert.AreEqual(Over("s1_4", EnemyBody.Knight), Over("s1_5", EnemyBody.Captain), .01f);
        }

        /// <summary>While he holds his weapon up nothing is written on it, on any glass. And when he has struck his name comes back over his head.</summary>
        [Test, Combinatorial]
        public void NoNameOnTheRaisedWeapon([Values(0, 1, 2)] int glass, [Values("s1_4", "s1_5")] string stage)
        {
            var body = stage == "s1_5" ? EnemyBody.Captain : EnemyBody.Knight;
            var (desk, enemy) = Alone(stage, body, glass);
            var tag = desk.Overlay.Tags.Single();
            float Over() => desk.Fight.PlaceOnGlass(desk.Field, enemy).HeadY - tag.Seen.Bottom;
            // He may be in the middle of a blow of his own.
            desk.Until(() => EnemyMoves.Now(desk.Fight, enemy).Pose is EnemyPose.Stand or EnemyPose.Breath && Over() < 20);
            enemy.Unit.Break.Orbs = desk.Fight.Rules.Break.OrbsToCast;
            desk.Overlay.Draw(0);
            Assert.AreEqual(EnemyPose.Windup, EnemyMoves.Now(desk.Fight, enemy).Pose);
            var place = desk.Fight.PlaceOnGlass(desk.Field, enemy);
            var (back, front, high) = EnemyFigures.WholeOf(body, EnemyPose.Windup);
            var weapon = new Box(place.X - (back * place.Scale), place.FeetY - (high * place.Scale), (back + front) * place.Scale, (high - enemy.Body.Head) * place.Scale);
            Assert.Greater(weapon.Height, 60, "his blade is well over his head");
            Assert.IsTrue(tag.Group.On);
            Assert.IsNull(tag.Seen.Within(weapon), $"{tag.Seen} lies on {weapon}");
            Assert.GreaterOrEqual(tag.Seen.Y, 0, "on the glass");
            enemy.Unit.Break.Orbs = 0;
            var pictures = 0;
            desk.Until(() => pictures++ > 60 && EnemyMoves.Now(desk.Fight, enemy).Pose is EnemyPose.Stand or EnemyPose.Breath && Over() < 20);
            Assert.Less(pictures, 600, "it is back");
        }

        /// <summary>Wherever she stands beside him: his name is not over her head, where what she loses is said (Overlay.SpareOverHeads), nor over her face.</summary>
        [TestCase("s1_1", EnemyBody.Hound)]
        [TestCase("s1_1", EnemyBody.Shield)]
        [TestCase("s1_4", EnemyBody.Knight)]
        public void HisNameLeavesThePlaceOverHerHead(string stage, EnemyBody body)
        {
            var (aside, over) = (0, new List<string>());
            for (var away = -160; away <= 160; away += 20)
            {
                var (desk, enemy) = Alone(stage, body);
                var she = desk.Fight.Figures[0];
                she.Drawn = desk.Fight.Place(desk.Field, enemy).X + away - desk.Fight.Place(desk.Field, she).X;
                desk.Overlay.Draw(0);
                var place = desk.Fight.PlaceOnGlass(desk.Field, she);
                var (name, usual) = (desk.Overlay.Tags.Single().Seen, desk.Fight.PlaceOnGlass(desk.Field, enemy).X);
                if (new Box(place.X - 75, place.HeadY - 80, 150, 80).Grown(-2).Within(name) != null) over.Add($"{away}: {name}");
                if (new Box(place.X - 48, place.HeadY, 96, 87).Grown(-2).Within(name) != null) over.Add($"{away}, her face: {name}");
                if (name.X > usual || name.Right < usual + 20) aside++;
            }
            Assert.IsEmpty(over);
            TestContext.Out.WriteLine($"{aside} times it went beside him");
        }

        /// <summary>
        /// He leaps, or an Arts throws him up, to the very top of the glass, with the heroes round him: his name stays beside him. It lay at the top beside "Menu", far from him (T-254).
        /// </summary>
        [Test, Combinatorial]
        public void HisNameStaysWithHimInTheAir([Values(0, 1, 2)] int glass, [Values("s1_4", "s1_5")] string stage, [Values] bool isRaised, [Values(1, 4)] int heroes)
        {
            var (desk, enemy) = Alone(stage, stage == "s1_5" ? EnemyBody.Captain : EnemyBody.Knight, glass, heroes);
            var tag = desk.Overlay.Tags.Single();
            if (isRaised) enemy.Unit.Break.Orbs = desk.Fight.Rules.Break.OrbsToCast;
            var (farthest, where, shown, all, random) = (0f, "", 0, 0, new System.Random(1));
            var ground = desk.Fight.Place(desk.Field, enemy);
            var over = EnemyMoves.Now(desk.Fight, enemy).Pose == EnemyPose.Windup ? (EnemyFigures.WholeOf(enemy.Kind!.Value, EnemyPose.Windup).High - enemy.Body.Head) * ground.Scale : 0; // his blade is over his head, and his name over it
            for (var turn = 0; turn < 60; turn++)
            {
                var across = random.Next(500);
                var at = Enumerable.Range(0, heroes).Select(_ => (X: ground.X + across + random.Next(-160, 160), Y: ground.FeetY + random.Next(-140, 140))).ToArray();
                for (var up = 0f; up < ground.HeadY; up += 20)
                {
                    (enemy.StageX, enemy.StageY) = (across, -up);
                    for (var i = 0; i < heroes; i++)
                    {
                        var she = desk.Fight.Figures[i];
                        (she.StageX, she.StageY) = (0, 0);
                        var first = desk.Fight.Place(desk.Field, she);
                        (she.StageX, she.StageY) = (at[i].X - first.X, at[i].Y - up - first.FeetY);
                    }
                    desk.Overlay.Draw(.016f);
                    all++;
                    if (!tag.Group.On) continue;
                    shown++;
                    var place = desk.Fight.PlaceOnGlass(desk.Field, enemy);
                    float sideways = System.Math.Max(0, System.Math.Max(tag.Seen.X - place.X, place.X - tag.Seen.Right) - (place.Width / 2)), down = System.Math.Max(0, System.Math.Max(tag.Seen.Y - place.FeetY, place.HeadY - tag.Seen.Bottom - over));
                    if (sideways + down > farthest) (farthest, where) = (sideways + down, $"{across}, {up:0} up: name {tag.Seen}, his head {place.X:0}, {place.HeadY:0}");
                }
            }
            TestContext.Out.WriteLine($" far {heroes} {farthest:0} at {where}; shown in {shown} of {all}");
            Assert.LessOrEqual(farthest, Near, where);
            Assert.GreaterOrEqual(shown, all * .9f, "shown");
        }

        private const float Near = 110;

        /// <summary>u01 and this one enemy of the stage, at the start of their fight.</summary>
        private static (Desk Desk, Figure Enemy) Alone(string stage, EnemyBody body, int glass = 1, int heroes = 1)
        {
            var unit = Fights.Config.Tables.UnitTable.All.First(u => u.Id == "u01");
            var whole = new FightOrder(stage, Enumerable.Range(0, heroes).Select(i => new PlayerUnit { UnitId = unit.Id, UnitSlot = i, MaxHealth = unit.Stats90.Hp, Attack = unit.Stats90.Atk / 12, Defense = unit.Stats90.Def }).ToArray(), 3).Start(Fights.Config);
            var at = Enumerable.Range(heroes, whole.Figures.Count - heroes).First(i => whole.Figures[i].Kind == body);
            var wave = new WaveSetup { Enemies = new[] { whole.Setup.Waves.SelectMany(w => w.Enemies).ElementAt(at - heroes) } };
            var fight = new Fight(whole.Rules, whole.Setup with { Waves = new[] { wave } }, 3, Enumerable.Repeat("u01", heroes).Append(whole.Figures[at].Id).ToArray(), Enumerable.Range(1, heroes + 1).ToArray());
            if (body == EnemyBody.Captain) fight.Figures[heroes].WearComb();
            fight.SkipMoment();
            var desk = new Desk(fight, glass);
            desk.Rest(.5f);
            return (desk, fight.Figures[heroes]);
        }
    }
}
