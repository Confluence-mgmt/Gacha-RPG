#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.IO;
using System.Linq;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Sim.FromConfig;
using Game.UiKit;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Desk = Game.BattleOverlay.Tests.Desk;
using Element = Game.Sim.Element;

namespace Game.Impact.Tests
{
    /// <summary>Whoever fights stands out before every painted place (T-214, rulings R87 and R91), and pictures of real fights to look at.</summary>
    [Parallelizable(Fights.AtOnce)]
    public sealed class PlaceTests
    {
        private const float Scale = .16f;

        /// <summary>
        /// At rest, on three phones: of each figure at least 60% of the outline differs from the place by 10 in CIE Lab, and at least 45% by 5 in lightness alone. Nothing is left out
        /// of the count, as LightLimitsTests does with what cannot be seen without effects either: there the place itself would have hidden it.
        /// </summary>
        [Test, Combinatorial]
        public void EverybodyStandsOut([ValueSource(nameof(Places))] string place, [Values(0, 1, 2)] int phone, [Values(true, false)] bool hasBoss)
        {
            var stage = new SheetStage("u01 u02 u04 u05", phone, hasBoss: hasBoss);
            var glass = new Glass(stage.Fight, stage.Layout, Scale) { Painted = new PaintedGlass(Of(place)) };
            glass.Draw(stage.Show, null, true, isBare: true);
            var looked = 0;
            foreach (var figure in stage.Fight.Figures.Where(f => f.Unit.Present))
            {
                if (!(Outline(glass, glass, figure.Unit.Index) is { } outline)) continue;
                looked++;
                var what = $"{place}, {SheetStage.Phones[phone].Name}, {figure.Id}: {outline.Color:0%} of the outline stands out, {outline.Light:0%} by lightness alone";
                TestContext.Out.WriteLine(what);
                Assert.GreaterOrEqual(outline.Color, .6f, what);
                Assert.GreaterOrEqual(outline.Light, .45f, what);
            }
            Assert.GreaterOrEqual(looked, hasBoss ? 5 : 6);
        }

        /// <summary>The painted giant under Arts without a pause, before each place: R91 at the worst moment, and never nearly white (R87).</summary>
        [Test, Combinatorial]
        public void TheGiantStandsOutBehindTheEffects([ValueSource(nameof(Places))] string place, [ValueSource(typeof(Attacks), nameof(Attacks.Elements))] Element element)
        {
            var fight = Attacks.AgainstTheBoss(2, setup => Attacks.Endless(Attacks.With(element)(setup)));
            var layout = new FieldLayout(1080, 1871, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli);
            var effects = Attacks.Of(fight);
            var show = new ImpactShow(fight, Fights.Config.Impact!, Fights.Config.Combat.CutIn, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off }, effects: effects);
            show.Fit(layout);
            var painted = new PaintedGlass(Of(place));
            Glass with = new Glass(fight, layout, Scale) { Painted = painted }, without = new Glass(fight, layout, Scale) { Painted = painted };
            var boss = fight.Figures.First(f => f.IsGiant).Unit.Index;
            var tap = Attacks.Tapping(fight);
            var (color, light, white, looked) = (1f, 1f, 0f, 0);
            for (var picture = 0; picture < 60 * 4; picture++)
            {
                tap();
                fight.Pass(Stage.Picture);
                show.Draw(Stage.Picture);
                while (show.TakeSound(out _)) { }
                if (picture < 30 || picture % 3 != 0 || effects.Under.Count + effects.Over.Count == 0) continue;
                with.Draw(show, effects);
                without.Draw(show, effects, true);
                white = Math.Max(white, WhiteOf(with));
                if (!(Outline(with, without, boss) is { } outline)) continue;
                (color, light) = (Math.Min(color, outline.Color), Math.Min(light, outline.Light));
                looked++;
            }
            var what = $"{place}, {element}: at the worst moment {color:0%} of the outline stands out, {light:0%} by lightness alone, in {looked} pictures, nearly white at most {white:0.0%} of the field";
            TestContext.Out.WriteLine(what);
            Assert.Greater(looked, 30, what);
            Assert.GreaterOrEqual(color, .6f, what);
            Assert.GreaterOrEqual(light, .45f, what);
            Assert.Less(white, LightLimits.CoreShare, what);
        }

        /// <summary>The card before the fight, the strip of the boss and the lists of the menus say the same.</summary>
        [Test]
        public void TheCardAgreesWithTheFightAndTheLists()
        {
            var words = Game.BattleOverlay.Tests.Fights.Texts();
            var fight = new FightWords(words, Fights.Config);
            foreach (var stage in Fights.Config.Tables.StageTable.All)
            {
                Assert.AreEqual(fight.NameOfStage(stage.Id), StageCard.NameOf(Fights.Config, words, stage.Id), stage.Id);
                Assert.AreEqual(Game.Quests.Stages.Stars(stage), StageCard.StarsOf(Fights.Config, stage.Id), stage.Id);
                Assert.LessOrEqual(Desk.Width(fight.NameOfStage(stage.Id), "title"), 960, stage.Id + " has room");
            }
        }

        private static readonly (string Name, string Stage, string Party, Func<Fight, bool> There)[] Real =
        {
            ("giant", "fire_giant_advanced", "u01 u02 u04 u05", f => f.State.Wave == f.State.WaveCount - 1 && f.Moment.Kind == MomentKind.None && f.State.Tick % 30 == 0 && Hits(f)),
            ("story", "s2_4", "u01 u02 u04 u05", f => f.State.Tick > 18 && Hits(f)),
            ("raid", "raid_dawn_herald_3", "u01 u02 u04 u05", f => f.State.Tick > 110 && Hits(f)),
            ("fire", "s1_5", "u01 u02 u04 u05", f => f.State.Tick > 18 && Hits(f)),
            ("earth", "s3_4", "u01 u02 u04 u05", f => f.State.Tick > 18 && Hits(f)),
        };

        private static bool Hits(Fight fight) => fight.Strikes.Any(s => fight.Clock.Time - s.Since is > 3 and < 6);

        /// <summary>
        /// Five real fights on three phones, to look at, in client/Build/places (not in git): the field as <see cref="Glass"/> draws it, with its effects, and the pieces of the overlay that
        /// Paint~/fights.mjs lays over it. The heroes are their approved figures, as T-212 brings them into the fight. FIGHT_PICTURES=1 writes them.
        /// </summary>
        [Test, Combinatorial]
        public void PicturesOfRealFights([Values(0, 1, 2, 3, 4)] int which, [Values(0, 1, 2)] int glass)
        {
            var (name, stage, party, there) = Real[which];
            var players = Players(party);
            var fight = new FightOrder(stage, players, 3).Start(Fights.Config);
            var desk = new Desk(fight, glass);
            var effects = Attacks.Of(fight);
            var show = new ImpactShow(fight, Fights.Config.Impact!, Fights.Config.Combat.CutIn, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off }, effects: effects);
            show.Fit(desk.Field);
            // u01 plays her sheets, with the run-up that keeps her clear of a boss, as in the app.
            var motion = new Game.Motion.MotionShow(fight, Fights.Config, SheetStage.SheetsOf, text => throw new InvalidOperationException(text));
            var bodies = new Game.Motion.BodyShow(fight, motion, SheetStage.SheetsOf);
            bodies.Fit(desk.Field, 1);
            show.Follow(motion, bodies);
            // The first is the moment of a leap. The others are between two blows, as a fight looks most of the time: nobody lies in the dark of a hit.
            bool IsIt() => there(fight) && (which == 0 || (motion.Of(0) == null && fight.Figures.Where(f => f.IsEnemy).All(f => show.LookOf(f.Unit.Index).IsNothing)));
            for (var i = 0; i < 60 * 200 && !IsIt(); i++)
            {
                desk.Picture(Stage.Picture);
                for (var one = 0; one < 4; one++) bodies.Of(one);
                show.Draw(Stage.Picture);
                while (show.TakeSound(out _)) { }
            }
            Assert.IsTrue(IsIt(), "the fight never came there: " + fight.State.Outcome);
            if (Environment.GetEnvironmentVariable("FIGHT_PICTURES") != "1") return;
            Save(name + "-" + Desk.Glasses[glass].Name, desk, stage, show, bodies);
            var file = Path.Combine(Fights.Project, "client/Build/places", name + "-" + Desk.Glasses[glass].Name);
            var card = StageCard.Make(Fights.Config, Game.BattleOverlay.Tests.Fights.Texts(), stage);
            Write(Path.Combine(Path.GetDirectoryName(file)!, "card-" + name + "-" + Desk.Glasses[glass].Name), desk.Glass, new JArray(Composer.Pieces(card, new Placing(desk.Glass, card), Desk.Look).Select(p => Json(p, 1, 0, 1))));
        }

        private static Game.Sim.FromConfig.PlayerUnit[] Players(string party)
        {
            var units = Fights.Config.Tables.UnitTable.All;
            var test = FightOrder.Test(Fights.Config, 3).Party[0];
            return party.Split(' ').Select((id, i) => units.First(u => u.Id == id) is var u ? test with
            {
                UnitId = id,
                UnitSlot = i,
                MaxHealth = u.Stats90.Hp * 3,
                Attack = u.Stats90.Atk,
                Defense = u.Stats90.Def,
                Equipment = u.Slots.Select(s => Fights.Config.Tables.EquipmentTable.All.FirstOrDefault(e => e.Type == s.Type && e.Stars <= s.Max)?.Id).ToArray()
            } : test).ToArray();
        }

        /// <summary>
        /// One real fight of u01 against each body, moment by moment, to look at, in client/Build/places (not in git): he stands, winds up, strikes, she strikes him, he is struck, he lies. FIGHT_PICTURES=1 writes them.
        /// </summary>
        [TestCase("s1_1", EnemyBody.Hound, 1)]
        [TestCase("s1_1", EnemyBody.Hound, 0)]
        [TestCase("s1_1", EnemyBody.Shield, 1)]
        [TestCase("s1_1", EnemyBody.Shield, 0)]
        [TestCase("s1_1", EnemyBody.Mage, 1)]
        [TestCase("s1_1", EnemyBody.Mage, 0)]
        [TestCase("s1_3", EnemyBody.Knight, 1)]
        [TestCase("s1_3", EnemyBody.Knight, 0)]
        [TestCase("s1_5", EnemyBody.Captain, 1)]
        [TestCase("s1_5", EnemyBody.Captain, 0)]
        public void StripOfAnEnemy(string stage, EnemyBody body, int glass)
        {
            // The captain is a knight of the config: the stage makes him one.
            var kind = body == EnemyBody.Captain ? EnemyBody.Knight : body;
            // Weak, so that it takes some blows. The others of his wave would stand before him: only he is left.
            var whole = new FightOrder(stage, Players("u01").Select(p => p with { Attack = p.Attack / 12 }).ToArray(), 3).Start(Fights.Config);
            var at = Enumerable.Range(1, whole.Figures.Count - 1).First(i => EnemyFigures.BodyOf(whole.Figures[i].Id) == kind);
            var alone = new Game.Sim.WaveSetup { Enemies = new[] { whole.Setup.Waves.SelectMany(w => w.Enemies).ElementAt(at - 1) } };
            var fight = new Fight(whole.Rules, whole.Setup with { Waves = new[] { alone } }, 3, new[] { "u01", whole.Figures[at].Id }, new[] { 1, 2 });
            if (body == EnemyBody.Captain) fight.Figures[1].WearComb();
            var desk = new Desk(fight, glass);
            var show = new ImpactShow(fight, Fights.Config.Impact!, Fights.Config.Combat.CutIn, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off }, effects: Attacks.Of(fight));
            show.Fit(desk.Field);
            var motion = new Game.Motion.MotionShow(fight, Fights.Config, SheetStage.SheetsOf, text => throw new InvalidOperationException(text));
            var bodies = new Game.Motion.BodyShow(fight, motion, SheetStage.SheetsOf);
            bodies.Fit(desk.Field, 1);
            show.Follow(motion, bodies);
            var enemy = fight.Figures.First(f => EnemyFigures.BodyOf(f.Id) == kind);
            EnemyPose Now() => EnemyMoves.Of(fight, enemy, body, enemy.Pose, (float)Math.Max(0, fight.Clock.Time - enemy.Late - enemy.PoseSince)).Pose;
            // Aimed at him: a wide blow at another one strikes him too, and then she stands before that one.
            bool Hers(int from, int to) => motion.Of(0)?.Target == enemy.Unit.Index && fight.Strikes.Any(s => s.Source == 0 && s.Target == enemy.Unit.Index && fight.Clock.Time - s.Since is var ago && ago >= from && ago < to);
            var moments = new (string Name, Func<bool> Is)[]
            {
                ("1-stands", () => fight.State.Tick > 2 && Now() == EnemyPose.Stand), ("2-winds-up", () => Now() == EnemyPose.Windup), ("3-strikes", () => Now() == EnemyPose.Strike),
                ("4-her-blow", () => Hers(0, 2)), ("5-a-little-later", () => Hers(3, 5)), ("6-struck", () => Hers(0, 40) && Now() == EnemyPose.Struck), ("7-lies", () => !enemy.Unit.Alive && Now() == EnemyPose.Down),
            };
            var seen = new System.Collections.Generic.HashSet<string>();
            var (pictures, onHerFace, onHisBlade, jumps, gone, tagWas) = (0, 0, 0, 0, 0, (Game.UiKit.Box?)null);
            for (var i = 0; i < 60 * 100 && seen.Count < moments.Length; i++)
            {
                desk.Picture(Stage.Picture);
                if (desk.Overlay.Tags.Single() is { Group: { On: true } } tag)
                {
                    // Her face as Overlay spares it, and the ink of name and bar, without the air between them.
                    var her = fight.PlaceOnGlass(desk.Field, fight.Figures[0]);
                    var box = tag.Seen;
                    pictures++;
                    if (new Game.UiKit.Box(her.X - (her.Height * .23f), her.HeadY, her.Height * .46f, her.Height * .42f).Grown(-2).Within(box) != null) onHerFace++;
                    // What of him is over his head while he winds up: blade and hands.
                    var (stands, reach) = (fight.PlaceOnGlass(desk.Field, enemy), EnemyFigures.WholeOf(body, EnemyPose.Windup));
                    if (Now() == EnemyPose.Windup && reach.High > enemy.Body.Head && new Game.UiKit.Box(stands.X - (reach.Back * stands.Scale), stands.FeetY - (reach.High * stands.Scale), (reach.Back + reach.Front) * stands.Scale, (reach.High - enemy.Body.Head) * stands.Scale).Within(box) != null) onHisBlade++;
                    if (tagWas is { } was && Math.Abs(was.X - box.X) + Math.Abs(was.Y - box.Y) > 40) jumps++;
                    tagWas = box;
                }
                else
                {
                    if (enemy.Unit.Alive && desk.Overlay.Tags.Single().Group.Alpha > 0) gone++;
                    tagWas = null;
                }
                for (var one = 0; one < fight.Figures.Count; one++) bodies.Of(one);
                show.Draw(Stage.Picture);
                while (show.TakeSound(out _)) { }
                foreach (var (name, is_) in moments)
                {
                    if (seen.Contains(name) || !is_()) continue;
                    seen.Add(name);
                    var his = fight.PlaceSeen(desk.Field, enemy);
                    TestContext.Out.WriteLine($"{name}: tick {fight.State.Tick}, he at {his.X:0}, {his.FeetY:0}");
                    if (Environment.GetEnvironmentVariable("FIGHT_PICTURES") == "1") Save($"{body}-{Desk.Glasses[glass].Name}-{name}".ToLowerInvariant(), desk, stage, show, bodies);
                }
            }
            CollectionAssert.AreEquivalent(moments.Select(m => m.Name), seen);
            TestContext.Out.WriteLine($"{body}: {pictures} pictures with his name, {onHerFace} of them over her face, {onHisBlade} over his raised weapon, it jumps {jumps} times and is away in {gone}");
            Assert.LessOrEqual(onHerFace, pictures / 50, "his name lies over her face");
            Assert.LessOrEqual(onHisBlade, pictures / 50, "his name lies over the raised weapon");
        }

        /// <summary>The field and what lies over it, for Paint~/fights.mjs.</summary>
        internal static void Save(string name, Desk desk, string stage, ImpactShow show, Game.Motion.BodyShow bodies)
        {
            Assert.IsTrue(PaintedGlass.IsFetched, "git lfs pull");
            var seen = new Glass(desk.Fight, desk.Field, 1) { Painted = new PaintedGlass(Place.Of(Fights.Config, stage), true) { Fight = desk.Fight, HasCaptain = EnemyFigures.HasCaptain(Fights.Config, stage) }, Hers = new Drawings(CameraPictures.Read), HasOrderOfBlows = true };
            seen.Draw(show, show.Effects!, bodies: bodies);
            var file = Path.Combine(Fights.Project, "client/Build/places", name);
            seen.Save(file + ".ppm", false);
            Write(file, desk.Glass, new JArray(desk.Overlay.Sheet.Painted().Select(p => Json(p.Item1, p.Item2, p.Item3, p.Item4))));
        }

        internal static void Write(string file, Game.UiKit.Glass glass, JArray pieces) =>
            File.WriteAllText(file + ".json", new JObject { ["canvas"] = new JArray(glass.Width, glass.Height), ["pieces"] = pieces }.ToString(Formatting.None));

        /// <summary>As BattleOverlay's ScreenshotTests write them for UiKit/Preview~/paint.js.</summary>
        internal static JObject Json(Game.UiKit.Piece p, float alpha, float dark, float scale)
        {
            var look = Desk.Look;
            var role = p.Kind == PieceKind.Word ? look.Role(p.Role) : null;
            return new JObject
            {
                ["id"] = p.Id,
                ["kind"] = p.Kind.ToString(),
                ["box"] = new JArray(p.Box.X, p.Box.Y, p.Box.Width, p.Box.Height),
                ["picture"] = p.Picture,
                ["tint"] = p.Tint == "" ? "" : look.Color(p.Tint).Hex,
                ["alpha"] = (p.Tint == "" ? 1 : look.Color(p.Tint).A) * alpha,
                ["dark"] = dark,
                ["share"] = p.Share,
                ["cover"] = p.Cover,
                ["align"] = p.Align,
                ["text"] = p.Text,
                ["color"] = role == null ? "" : look.Color(p.WordColor == "" ? role.Color : p.WordColor).Hex,
                ["wrap"] = p.Lines,
                ["slice"] = new JArray(look.SliceDown(p.Picture), look.Slice(p.Picture)),
                ["role"] = role == null ? null : new JObject { ["file"] = role.FontFile, ["size"] = role.Size * scale, ["outline"] = role.Outline == "" ? "" : look.Color(role.Outline).Hex, ["width"] = role.OutlineWidth, ["shadow"] = role.ShadowDown, ["slant"] = role.Slant },
            };
        }

        private static string[] Places() => Place.All.Select(p => p.Id).ToArray();
        private static Place Of(string id) => Place.All.First(p => p.Id == id);

        private static float WhiteOf(Glass glass)
        {
            var white = 0;
            for (var y = 0; y < glass.Height; y++)
                for (var x = 0; x < glass.Width; x++)
                    if (glass.Gray(x, y) >= LightLimits.NearlyWhite) white++;
            return white / (float)(glass.Width * glass.Height);
        }

        /// <summary>How much of the whole outline of this one, against the place, differs from it by enough. Null: he can hardly be seen for others.</summary>
        private static (float Color, float Light)? Outline(Glass glass, Glass who, int figure)
        {
            const int beside = 3;
            int all = 0, color = 0, light = 0;
            for (var y = beside; y < glass.Height - beside; y++)
                for (var x = beside; x < glass.Width - beside; x++)
                {
                    if (Who(x, y) != figure) continue;
                    foreach (var (right, down) in new[] { (1, 0), (-1, 0), (0, -1) })
                    {
                        if (Who(x + right, y + down) != -1 || Who(x + (right * beside), y + (down * beside)) != -1 || Who(x - (right * beside), y - (down * beside)) != figure) continue;
                        all++;
                        var (l, a, b) = LightLimitsTests.Lab(glass, x - (right * beside), y - (down * beside));
                        var (l2, a2, b2) = LightLimitsTests.Lab(glass, x + (right * beside), y + (down * beside));
                        if (Math.Sqrt(((l - l2) * (l - l2)) + ((a - a2) * (a - a2)) + ((b - b2) * (b - b2))) >= 10) color++;
                        if (Math.Abs(l - l2) >= 5) light++;
                    }
                }
            return all < 20 ? ((float, float)?)null : (color / (float)all, light / (float)all);

            int Who(int x, int y) => who.Who[(y * glass.Width) + x];
        }
    }
}
#endif
