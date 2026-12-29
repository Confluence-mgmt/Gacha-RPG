using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using EffectTarget = Game.Sim.EffectTarget;
using StatusKind = Game.Sim.StatusKind;
#if !UNITY_5_3_OR_NEWER
using Game.Impact;
using Game.Impact.Tests;
using Real = Game.Impact.Tests.Fights;
#endif

namespace Game.Motion.Tests
{
    /// <summary>The enemy takes part: what he shows in real fights, held against the sheets, the film and the events of the sim.</summary>
    public sealed class EnemyTests
    {
        private const float Picture = Scene.Picture;
        private static readonly EnemyDrawing[] Short = { EnemyDrawing.Struck, EnemyDrawing.Sink, EnemyDrawing.Windup };

        private const string Json = @"{ ""atlases"": { ""motion_enemy_0.png"": [2000, 800] }, ""mb"": 1, ""soles"": 0.985, ""field"": 1080, ""drawings"": {
            ""stand"": [{ ""atlas"": 0, ""rect"": [3, 3, 740, 700], ""offset"": [2, 40], ""size"": [744, 744] }], ""windup"": [{ ""atlas"": 0, ""rect"": [3, 3, 742, 762], ""offset"": [0, 0], ""size"": [742, 762] }],
            ""punch"": [{ ""atlas"": 0, ""rect"": [3, 3, 764, 671], ""offset"": [0, 0], ""size"": [764, 671] }], ""hurt"": [{ ""atlas"": 0, ""rect"": [3, 3, 677, 790], ""offset"": [0, 0], ""size"": [677, 790] }],
            ""knee"": [{ ""atlas"": 0, ""rect"": [3, 3, 530, 578], ""offset"": [0, 0], ""size"": [530, 578] }], ""struck"": [{ ""atlas"": 0, ""rect"": [3, 3, 734, 751], ""offset"": [0, 0], ""size"": [734, 751] }],
            ""sink"": [{ ""atlas"": 0, ""rect"": [3, 3, 664, 684], ""offset"": [0, 0], ""size"": [664, 684] }] } }";

        private static EnemyParts Parts => EnemyParts.Read(Json, "en_x");

        /// <summary>
        /// Must hold. In whole fights in which he strikes, warns, is struck by every ability, broken and beaten, at 1x and 2x and at 30 and 60 pictures: two drawings that are held never follow
        /// each other, each short one is seen, and a strike comes out of a wind-up. And the same for every pair there is.
        /// </summary>
        [Test]
        public void Between()
        {
            foreach (EnemyDrawing from in Enum.GetValues(typeof(EnemyDrawing)))
                foreach (EnemyDrawing to in Enum.GetValues(typeof(EnemyDrawing)))
                {
                    var way = new List<EnemyDrawing> { from };
                    while (way[^1] != to && way.Count < 9) way.Add(EnemyDrawings.Next(way[^1], to));
                    Assert.AreEqual(to, way[^1], $"{from} to {to}");
                    Neighbours(way);
                }

            var seen = new HashSet<EnemyDrawing>();
            foreach (var (picture, isFast) in new[] { (Picture, false), (1f / 30, false), (1f / 30, true) })
                foreach (var health in new[] { 1_000_000_000_000, 60_000 })
                {
                    var fight = Scene.Make(enemy: u => Boss(u) with { MaxHealth = health }, rules: Quick);
                    if (isFast) fight.Clock.NextSpeed();
                    var (scene, show) = Of(fight);
                    var way = new List<EnemyDrawing>();
                    var tap = 0;
                    for (var i = 0; i < 40 / picture; i++)
                    {
                        if (i % 40 == 0) scene.Tap(Scene.Tapped[tap++ % 4].Tap);
                        fight.Pass(picture);
                        var now = show.Of(Scene.Enemy)!.Value.Drawing;
                        if (way.Count == 0 || way[^1] != now) way.Add(now);
                    }
                    Neighbours(way);
                    seen.UnionWith(way);
                    if (health > 1_000_000_000) continue;
                    Assert.IsFalse(fight.Figures[Scene.Enemy].Unit.Alive);
                    Assert.AreEqual(EnemyDrawing.Knee, way[^1], "beaten");
                }
            CollectionAssert.AreEquivalent(Enum.GetValues(typeof(EnemyDrawing)), seen);

            static void Neighbours(List<EnemyDrawing> way)
            {
                for (var i = 1; i < way.Count; i++)
                {
                    var what = $"{way[i - 1]}, {way[i]} in {string.Join(" ", way.Skip(Math.Max(0, i - 4)).Take(6))}";
                    Assert.IsTrue(Short.Contains(way[i - 1]) || Short.Contains(way[i]), what);
                    if (way[i] == EnemyDrawing.Punch) Assert.AreEqual(EnemyDrawing.Windup, way[i - 1], what);
                    if (way[i] == EnemyDrawing.Knee || way[i - 1] == EnemyDrawing.Knee) Assert.IsTrue(way[i] == EnemyDrawing.Sink || way[i - 1] == EnemyDrawing.Sink, what);
                }
            }
        }

        /// <summary>One has him reel, the other sends him to his knee: he is on his knee. Asked the other way round too, and the harder lean counts.</summary>
        [Test]
        public void StrongerWins()
        {
            foreach (var kneels in new[] { 0, 1 })
            {
                var json = JObject.Parse(Scene.Json);
                json["actions"]!["skill"]!["enemy"] = JArray.Parse(@"[{ ""at"": 0.64, ""hit"": 0, ""pose"": ""struck"", ""for"": 0.05 }, { ""at"": 0.69, ""hit"": 0, ""pose"": ""hurt"", ""for"": 1.5 }]");
                json["actions"]!["skill"]!["lean"] = JArray.Parse(@"[{ ""at"": 0.7, ""hit"": 0, ""rot"": -2, ""x"": -0.02, ""for"": 1.5 }]");
                var kneeling = JObject.Parse(json.ToString());
                foreach (var one in kneeling["actions"]!["skill"]!["enemy"]!) one["pose"] = (string)one["pose"]! == "hurt" ? "knee" : "sink";
                kneeling["actions"]!["skill"]!["lean"]![0]!["rot"] = -7;
                var whole = Scene.Make(Scene.FromAfar);
                var two = whole.Setup with { Players = Enumerable.Range(0, 2).Select(i => whole.Setup.Players[0] with { UnitSlot = i, StartY = 1_000 + (i * 1_500) }).ToArray() };
                var fight = new Fight(whole.Rules, two, 1, new[] { "a", "b", "en_x" }, new[] { 1, 2 });
                fight.SkipMoment();
                MotionSheets reels = MotionSheets.Read(json.ToString(), "u01"), falls = MotionSheets.Read(kneeling.ToString(), "u01");
                var said = new List<string>();
                var show = new MotionShow(fight, Scene.Config, id => id == "en_x" ? null : (id == "a") == (kneels == 0) ? falls : reels, said.Add);
                CollectionAssert.IsEmpty(said);
                var enemies = Enemies(fight, show);
                for (var i = 0; i < 2; i++) fight.Press(new BattleInput(0, 0, i, InputAction.Skill));
                var both = 0;
                for (var i = 0; i < 90; i++)
                {
                    fight.Pass(Picture);
                    var shot = enemies.Of(2)!.Value;
                    if (show.Of(0) is not { } a || show.Of(1) is not { } b || Math.Min(a.Seconds, b.Seconds) < 1 || Math.Max(a.Seconds, b.Seconds) > 1.4) continue;
                    both++;
                    Assert.AreEqual(EnemyDrawing.Knee, shot.Drawing);
                    Assert.Less(shot.Rot, -6);
                    Assert.Greater(shot.Rot, -9.5f, "not both together");
                }
                Assert.Greater(both, 10);
            }
        }

        /// <summary>
        /// Must hold. From the last orb to the great blow he holds up his fist, however often he is struck meanwhile, and from there until its hit: as long as the sim gives, to
        /// a picture and the .05 s of the drawing between. He strikes with the hit, and a break ends it at once.
        /// </summary>
        [Test]
        public void Warning()
        {
            foreach (var isBroken in new[] { false, true })
            {
                var fight = Scene.Make(enemy: Boss, rules: Quick);
                var (scene, show) = Of(fight);
                int warned = -1, given = 0, hit = -1, broken = -1, blows = 0, blow = 0;
                fight.Ticked += () =>
                {
                    for (var i = 0; i < fight.Events.Count; i++)
                    {
                        var what = fight.Events[i];
                        if (what.Type == BattleEventType.BossWarning && warned < 0) (warned, given) = (fight.State.Tick, (int)what.Amount);
                        if (what.Type == BattleEventType.Hit && what.Source == Scene.Enemy && warned > 0 && hit < 0 && fight.State.Tick >= warned + given) hit = fight.State.Tick;
                        if (what.Type == BattleEventType.Hit && what.Target == Scene.Enemy) blow = fight.State.Tick;
                        if (what.Type == BattleEventType.Hit && what.Target == Scene.Enemy && warned > 0 && hit < 0) blows++;
                    }
                };
                float deepest = 0;
                var layout = BodyTests.Glass(0, fight).Layout;
                var struck = 0;
                for (var i = 0; i < 60 * 30 && hit < 0; i++)
                {
                    if (i % 50 == 0) scene.Tap(InputAction.Skill);
                    fight.Pass(Picture);
                    if (warned < 0) continue;
                    if (isBroken && broken < 0 && fight.State.Tick > warned + 30)
                    {
                        // As BreakModule does it: his orbs are empty in the same tick.
                        (fight.Figures[Scene.Enemy].Unit.Break.IsBroken, fight.Figures[Scene.Enemy].Unit.Break.BrokenUntil, fight.Figures[Scene.Enemy].Unit.Break.Orbs) = (true, int.MaxValue, 0);
                        broken = fight.State.Tick;
                    }
                    var (now, shot) = (fight.State.Tick, show.Of(Scene.Enemy)!.Value);
                    if (broken >= 0)
                    {
                        if (now > broken + 6) Assert.AreEqual(EnemyDrawing.Knee, shot.Drawing);
                        if (now > broken + 60) break;
                        continue;
                    }
                    if (now < warned + 6 || (hit < 0 && shot.Drawing == EnemyDrawing.Punch && now >= warned + given)) continue;
                    if (hit < 0) Assert.AreEqual(EnemyDrawing.Windup, shot.Drawing, $"{now - warned} ticks after the warning");
                    else Assert.AreEqual(EnemyDrawing.Punch, shot.Drawing, "with the hit");
                    // The fist is in the upper left corner of the drawing, 742 x 762.
                    if (hit < 0 && now > warned + 8 && now > blow + 20) // a blow jolts him for a moment
                    {
                        var corner = 762 * Math.Sin(-shot.Rot * Math.PI / 180);
                        Assert.Greater(fight.Place(layout, fight.Figures[Scene.Enemy]).X + shot.X - 371 - corner, -8, "his fist is on the glass");
                    }
                    struck++;
                    deepest = Math.Min(deepest, shot.Rot);
                }
                Assert.AreEqual(fight.Rules.Break.WarningTicks, given);
                Assert.Greater(struck, 30);
                if (isBroken) continue;
                Assert.Greater(hit, warned + given, "it came");
                Assert.Greater(blows, 1, "he was struck meanwhile");
                Assert.Less(deepest, -6, "he leans back for it, deeper and deeper");
            }
        }

        /// <summary>The party is beaten by this very blow: it is seen to its end. Then he stands, and warns of nothing any more.</summary>
        [Test]
        public void TheBlowThatBeatsTheParty([Values(false, true)] bool isFast)
        {
            var fight = Scene.Make(u => Scene.OnlyTaps(u) with { MaxHealth = 1 }, Boss, rules: Quick);
            if (isFast) fight.Clock.NextSpeed();
            var (_, show) = Of(fight);
            for (var i = 0; i < 6000 && !fight.IsOver; i++) { fight.Pass(1f / 30); show.Of(Scene.Enemy); }
            Assert.AreEqual(BattleOutcome.Defeat, fight.State.Outcome);
            var (over, held) = (fight.Clock.Time, 0.0);
            while (show.Of(Scene.Enemy)!.Value.Drawing is EnemyDrawing.Punch or EnemyDrawing.Windup)
            {
                Assert.IsTrue(show.Of(Scene.Enemy)!.Value.Drawing == EnemyDrawing.Punch || fight.Clock.Time - over < 3);
                fight.Pass(1f / 30);
                held = fight.Clock.Time - over;
            }
            Assert.That(held, Is.InRange(9, 15), "ticks");
            fight.Figures[Scene.Enemy].Unit.Break.Orbs = 5; // as when he had warned already
            for (var i = 0; i < 60; i++) { fight.Pass(1f / 30); show.Of(Scene.Enemy); }
            Assert.AreEqual(EnemyDrawing.Stand, show.Of(Scene.Enemy)!.Value.Drawing);
            Assert.Less(Math.Abs(show.Of(Scene.Enemy)!.Value.X), 1, "back at his place");
        }

        /// <summary>A hit-stop holds how he takes a blow, but his own fist is down when the damage comes, however late he is.</summary>
        [Test]
        public void AHitStopHoldsWhatHeSuffersOnly()
        {
            var fight = Scene.Make(Scene.OnlyTaps, u => Boss(u) with { Actions = Boss(u).Actions.Where(a => a.Slot == ActionSlot.Basic).ToArray() });
            var (scene, show) = Of(fight);
            var figure = fight.Figures[Scene.Enemy];
            var strikes = 0;
            for (var i = 0; i < 60 * 12; i++)
            {
                fight.Pass(Picture);
                var action = figure.Unit.Action;
                var ticks = fight.State.Tick + fight.Clock.Blend - action.StartTick;
                figure.Late = action.Phase == ActionPhase.Performing && ticks > 9 && ticks < 15 ? 6 : 0;
                var now = show.Of(Scene.Enemy)!.Value;
                if (action.Phase != ActionPhase.Performing || ticks < 13.9 || ticks > 20) continue; // the hit is at 15
                Assert.AreEqual(EnemyDrawing.Punch, now.Drawing, $"tick {ticks}");
                strikes++;
            }
            Assert.Greater(strikes, 20);

            // Struck, and time stands still for him: he stays in the first moment of the blow.
            (scene, show) = Of(Scene.Make(Scene.FromAfar));
            scene.Tap(InputAction.TrueArts);
            scene.Until(() => { show.Of(Scene.Enemy); return show.Of(Scene.Enemy)!.Value.Drawing == EnemyDrawing.Struck; });
            var rot = show.Of(Scene.Enemy)!.Value.Rot;
            for (var i = 0; i < 12; i++)
            {
                scene.Fight.Figures[Scene.Enemy].Late += Picture * 30;
                scene.Fight.Pass(Picture);
                Assert.AreEqual(EnemyDrawing.Struck, show.Of(Scene.Enemy)!.Value.Drawing);
                Assert.AreEqual(rot, show.Of(Scene.Enemy)!.Value.Rot, .6);
            }
        }

        /// <summary>Stunned he goes to his knee, also out of the middle of his own blow, and comes up again.</summary>
        [Test]
        public void StunnedHeKneels()
        {
            var whole = Scene.Make(Scene.FromAfar, Boss, rules: Quick);
            var skill = whole.Setup.Players[0].Unit.ActionIn(ActionSlot.Skill)!;
            var unit = Scene.With(whole.Setup.Players[0].Unit, ActionSlot.Skill, a => a with { DurationTicks = 10, Hits = a.Hits.Take(1).Select(h => h with { AtTick = 2, Effects = new[] { Scene.Ailment(StatusKind.Faint, EffectTarget.HitTarget, 45) } }).ToArray() });
            var fight = new Fight(whole.Rules, whole.Setup with { Players = new[] { whole.Setup.Players[0] with { Unit = unit } } }, 1, new[] { "u01", "en_x" }, new[] { 1, 2 });
            fight.SkipMoment();
            fight.Clock.NextSpeed(); // one tick in each picture
            var (scene, show) = Of(fight);
            show.ReducedShake = true; // the jolt of the blow is another matter
            var figure = fight.Figures[Scene.Enemy];
            var (kneels, rises, held, down, frozen, stopped, strikes) = (0, 0, 0, 0, 0, 0, 0);
            var (was, most) = (EnemyDrawing.Stand, float.MinValue);
            for (var i = 0; i < 60 * 30; i++)
            {
                // In turn: stunned in the picture after his fist came down, when his own hit-stop holds him there, and stunned while he holds the blow. It takes him two ticks.
                var action = figure.Unit.Action;
                var ticks = action.Phase == ActionPhase.Performing ? fight.State.Tick - action.StartTick : -1;
                if (ticks == 1) strikes++;
                var isFrozen = strikes % 2 == 0;
                if (ticks == (isFrozen ? 12 : 15)) scene.Tap(InputAction.Skill);
                if (isFrozen && ticks == 13) stopped = 8;
                fight.Pass(Picture);
                figure.Late = stopped-- > 0 ? figure.Late + 1 : 0;
                var shot = show.Of(Scene.Enemy)!.Value;
                var now = shot.Drawing;
                if (figure.IsHelpless && held == 0 && now == EnemyDrawing.Punch) frozen++;
                if (figure.IsHelpless && held == 0 && was == EnemyDrawing.Punch) down++;
                held = figure.IsHelpless ? held + 1 : 0;
                if (held > (isFrozen ? 16 : 7)) Assert.AreEqual(EnemyDrawing.Knee, now);
                // The blow that stuns him has him lean back by .02 of the field, 22 units. His lunge is 140.
                most = now == EnemyDrawing.Punch ? Math.Max(most, shot.X) : float.MinValue;
                if (now == EnemyDrawing.Punch) Assert.Greater(shot.X, most - 25, "while his fist is to be seen he does not draw it back");
                if (now == EnemyDrawing.Knee && was != now) kneels++;
                if (now == EnemyDrawing.Stand && was != now && kneels > 0) rises++;
                was = now;
            }
            TestContext.Out.WriteLine($"{strikes} strikes, stunned with the fist down {down}, held there by a hit-stop {frozen}, {kneels} times on his knee");
            Assert.Greater(frozen, 0);
            Assert.Greater(down, frozen);
            Assert.Greater(kneels, 3);
            Assert.Greater(rises, 0);
        }

        /// <summary>Beaten he slumps lower than on his knee. Walking he treads from one foot to the other, standing he does not.</summary>
        [Test]
        public void SlumpsAndTreads()
        {
            var fight = Scene.Make(enemy: u => u with { MaxHealth = 60_000 });
            var (scene, show) = Of(fight);
            for (var i = 0; i < 6000 && fight.Figures[Scene.Enemy].Unit.Alive; i++) { if (i % 40 == 0) scene.Tap(InputAction.SuperArts); fight.Pass(Picture); show.Of(Scene.Enemy); }
            for (var i = 0; i < 50; i++) { fight.Pass(Picture); show.Of(Scene.Enemy); }
            var shot = show.Of(Scene.Enemy)!.Value;
            Assert.AreEqual(EnemyDrawing.Knee, shot.Drawing);
            Assert.Less(shot.High, .95f);
            Assert.Greater(shot.Rot, 3);

            fight = Scene.Make(Scene.OnlyTaps, u => Boss(u) with { Actions = Boss(u).Actions.Take(1).Select(a => a with { ReachMilli = 1_000 }).ToArray() });
            (_, show) = Of(fight);
            var (steps, highest, still) = (0, 0f, 0f);
            for (var i = 0; i < 600; i++)
            {
                fight.Pass(Picture);
                var (pose, up) = (fight.Figures[Scene.Enemy].Pose, show.Of(Scene.Enemy)!.Value.Up);
                if (pose == Pose.Move) (steps, highest) = (steps + 1, Math.Max(highest, up));
                if (pose == Pose.Idle && fight.Clock.Time - fight.Figures[Scene.Enemy].PoseSince > 10) still = Math.Max(still, up);
            }
            Assert.Greater(steps, 10);
            Assert.Greater(highest, 5);
            Assert.AreEqual(0, still);
        }

#if !UNITY_5_3_OR_NEWER // whole fights with the real hit-stops
        /// <summary>
        /// He winds up aside from the edge of the glass, and goes there in steps that an eye can follow: also when he winds up again before he is back, and when somebody strikes him while he
        /// warns. Every boss there is, in the hardest of his stages, and one raid in which he once jumped 400 units in one picture.
        /// </summary>
        [Test]
        public void NeverJumpsAside()
        {
            // Of "dawn_herald_l70" the name without its last word: one stage for each figure, the last there is.
            var chosen = Real.Config.Tables.StageTable.All.SelectMany(st => st.Waves.SelectMany(w => w.Enemies).Where(e => e.Boss != null).Select(e => (st.Id, Boss: e.Boss!.Substring(0, e.Boss.LastIndexOf('_')))))
                .GroupBy(x => x.Boss).Select(g => (Stage: g.Last().Id, Seed: 3ul)).Append((Stage: "raid_dawn_herald_5", Seed: 61ul)).ToArray();
            Assert.Greater(chosen.Length, 5, "every boss there is");
            var steps = new List<(float Size, string Where)>();
            foreach (var (stage, seed) in chosen)
            {
                var fight = new FightOrder(stage, FightOrder.Test(Real.Config, seed).Party, seed).Start(Real.Config);
                fight.SkipMoment();
                var show = new MotionShow(fight, Real.Config, id => id == "u01" ? Scene.Sheets : null, _ => { });
                var layout = new FieldLayout(1080, 1920, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli);
                var enemies = new EnemyShow(fight, show, id => fight.Figures.Any(f => f.Id == id && f.IsGiant) ? Parts : null);
                enemies.Fit(layout);
                var tap = Attacks.Tapping(fight);
                var was = new float[fight.Figures.Count];
                for (var picture = 0; picture < 60 * 90 && !fight.IsOver; picture++)
                {
                    tap();
                    fight.Pass(Scene.Picture);
                    foreach (var boss in fight.Figures.Where(f => f.IsGiant && f.Unit.Present))
                    {
                        enemies.Of(boss.Unit.Index);
                        steps.Add((Math.Abs(boss.Drawn - was[boss.Unit.Index]), $"{stage}, seed {seed}, tick {fight.State.Tick}: {was[boss.Unit.Index]:0} to {boss.Drawn:0}"));
                        was[boss.Unit.Index] = boss.Drawn;
                    }
                }
                enemies.Stop();
            }
            var largest = steps.OrderByDescending(x => x.Size).Take(4).ToArray();
            TestContext.Out.WriteLine($"{chosen.Length} fights, {steps.Count} pictures, {steps.Count(x => x.Size > 120)} steps over 120; largest {string.Join(" | ", largest.Select(x => x.Where))}");
            Assert.Greater(steps.Count(x => x.Size > 5), 200, "he does go aside here");
            Assert.LessOrEqual(largest[0].Size, 100, largest[0].Where);
        }

        /// <summary>
        /// The shipped boss against the shipped party, with the hit-stops and pushes of Impact, wherever they press him. His fist is down with the damage, his blow goes towards whom he strikes
        /// and never away, and from the raised fist to the one that is down all of it is on the glass, as far as there is room for both.
        /// </summary>
        [Test]
        public void StrikesInRealFights()
        {
            var (strikes, late, back, beyond, worst, aside, warned) = (0, 0, 0, 0, 0f, 0, 0);
            for (var seed = 1; seed <= 12; seed++)
            {
                var fight = Attacks.AgainstTheBoss((ulong)seed, setup => Game.BattleOverlay.Tests.Fights.Saving(Attacks.Endless(setup)));
                if (seed % 2 == 0) fight.Clock.NextSpeed();
                var boss = fight.Figures.Single(f => f.IsGiant);
                var show = new MotionShow(fight, Real.Config, id => id == "u01" ? Scene.Sheets : null, _ => { });
                var layout = new FieldLayout(1080, 1920, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli);
                var impact = new ImpactShow(fight, Real.Config.Impact!, Real.Config.Combat.CutIn, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off }, effects: Attacks.Of(fight));
                impact.Fit(layout);
                var bodies = new BodyShow(fight, show, id => id == "u01" ? Scene.Sheets : null);
                bodies.Fit(layout, 1);
                impact.Follow(show, bodies);
                var enemies = new EnemyShow(fight, show, id => id == boss.Id ? Parts : null);
                enemies.Fit(layout);
                enemies.ReducedShake = true; // what others throw him about is another matter
                var tap = Attacks.Tapping(fight);
                var since = -1;
                fight.Ticked += () =>
                {
                    for (var i = 0; i < fight.Events.Count; i++)
                        if (fight.Events[i] is { Type: BattleEventType.Hit } what && what.Source == boss.Unit.Index && what.ActionSerial == boss.Unit.Action.Serial)
                        {
                            // With all his orbs full he shows the warning whatever he strikes meanwhile (EnemyShow.Does): those are not asked here.
                            var warns = boss.Unit.Break.Orbs >= fight.Rules.Break.OrbsToCast;
                            since = warns ? -1 : 0;
                            if (warns) warned++;
                        }
                };
                float raised = 0;
                for (var picture = 0; picture < 60 * 40; picture++)
                {
                    tap();
                    fight.Pass(Scene.Picture);
                    var shot = enemies.Of(boss.Unit.Index)!.Value;
                    impact.Draw(Scene.Picture);
                    while (impact.TakeSound(out _)) { }
                    if (shot.Drawing == EnemyDrawing.Windup) raised = shot.X;
                    if (Math.Abs(boss.Drawn) > 100) aside++;
                    if (since < 0 || ++since != 3) continue;
                    since = -1;
                    if (boss.IsHelpless || !boss.Unit.Alive) continue;
                    // The last orb came in these three pictures: then he warns already, as above.
                    if (boss.Unit.Break.Orbs >= fight.Rules.Break.OrbsToCast)
                    {
                        warned++;
                        continue;
                    }
                    strikes++;
                    if (shot.Drawing != EnemyDrawing.Punch) { late++; continue; }
                    // How the blows of others have him lean may take some of it.
                    if (shot.X < raised) (back, worst) = (back + 1, Math.Min(worst, shot.X - raised));
                    if (fight.Place(layout, boss).X + shot.X + (764 / 2) > 1080 + 20) beyond++;
                }
                enemies.Stop();
                Assert.AreEqual(0, boss.Drawn);
            }
            TestContext.Out.WriteLine($"{strikes} strikes and {warned} in a warning, {late} late, {back} backwards (worst {worst:0}), {beyond} beyond the right edge; in {aside} pictures he stands far aside for the glass");
            Assert.Greater(strikes, 60);
            Assert.Greater(aside, 100, "the edge matters here");
            Assert.AreEqual(0, late);
            Assert.AreEqual(0, back);
            Assert.AreEqual(0, beyond);
        }
#endif

        /// <summary>His fist comes down with the hit of the sim: until 1.5 ticks before it is raised, then it is down.</summary>
        [Test]
        public void StrikesWithTheHit()
        {
            var fight = Scene.Make(Scene.OnlyTaps, u => Boss(u) with { Actions = Boss(u).Actions.Where(a => a.Slot == ActionSlot.Basic).ToArray() });
            var (_, show) = Of(fight);
            var strikes = 0;
            for (var i = 0; i < 60 * 12; i++)
            {
                fight.Pass(Picture);
                var action = fight.Figures[Scene.Enemy].Unit.Action;
                if (action.Phase != ActionPhase.Performing) continue;
                var ticks = fight.State.Tick + fight.Clock.Blend - action.StartTick;
                var now = show.Of(Scene.Enemy)!.Value;
                if (ticks > 5 && ticks < 13) Assert.AreEqual(EnemyDrawing.Windup, now.Drawing, $"tick {ticks}");
                if (ticks > 15 && ticks < 25) Assert.AreEqual(EnemyDrawing.Punch, now.Drawing, $"tick {ticks}");
                if (ticks > 18 && ticks < 25) Assert.Greater(now.X, 100, "he lunges");
                if (ticks > 18 && ticks < 25) strikes++;
            }
            Assert.Greater(strikes, 20);
        }

        /// <summary>
        /// Each ability as the file has it, by a hero who strikes at arm's length and so walks home before the sheet is at its end. What is on his knee at 5.2 s in the film is it here.
        /// Each blow throws him back, and the heavy one has him lean.
        /// </summary>
        [Test]
        public void TakesEachBlow([Values(false, true)] bool isAfar)
        {
            foreach (var (_, kind, tap) in Scene.Tapped)
            {
                var fight = Scene.Make(isAfar ? Scene.FromAfar : (Func<UnitConfig, UnitConfig>)Scene.OnlyTaps);
                var (scene, show) = Of(fight);
                scene.Perform(tap, kind);
                var sheet = scene.Now!.Sheet;
                var (hits, thrown, least, seen, seconds, was) = (0, 0, 0f, new HashSet<EnemyDrawing>(), 0.0, 0f);
                var isNew = false;
                fight.Ticked += () => { for (var i = 0; i < fight.Events.Count; i++) if (fight.Events[i].Type == BattleEventType.Hit) (hits, isNew) = (hits + 1, true); };
                for (var i = 0; i < 60 * 8; i++)
                {
                    fight.Pass(Picture);
                    var shot = show.Of(Scene.Enemy)!.Value;
                    seconds = scene.Now is { Sheet: var now } && now == sheet ? scene.Now.Seconds : seconds + Picture;
                    if (isNew && shot.Rot != was) thrown++;
                    (isNew, was) = (false, shot.Rot);
                    least = Math.Min(least, shot.Rot);
                    seen.Add(shot.Drawing);
                    var line = sheet.Enemy.FirstOrDefault(l => l.At + .13 < seconds && seconds < l.At + l.Lasts - .03 && l.Lasts > .2);
                    if (line != null) Assert.AreEqual(line.Pose, shot.Drawing.ToString().ToLowerInvariant(), $"{kind} at {seconds:0.00}");
                    if (hits == 0) Assert.AreEqual(EnemyDrawing.Stand, shot.Drawing);
                }
                Assert.AreEqual(sheet.Hits.Length, hits);
                Assert.AreEqual(hits, thrown, "each blow moves him");
                Assert.Less(least, -7, kind + ": the heavy one");
                Assert.AreEqual(kind == MotionAction.SuperArts, seen.Contains(EnemyDrawing.Knee));
                Assert.IsTrue(seen.Contains(EnemyDrawing.Hurt));
                Assert.AreEqual(EnemyDrawing.Stand, show.Of(Scene.Enemy)!.Value.Drawing, "he comes to himself");
                Assert.Less(Math.Abs(show.Of(Scene.Enemy)!.Value.Rot), .01);
            }
        }

        /// <summary>A second enemy stuns her in the middle of it: he does not go on reeling under blows that never come.</summary>
        [Test]
        public void CutOffHeRises()
        {
            var whole = Scene.Make(Scene.FromAfar, enemies: new[] { 2 });
            var strike = whole.Setup.Players[0].Unit.ActionIn(ActionSlot.Skill)!;
            var wave = whole.Setup.Waves[0].Enemies.ToArray();
            wave[0] = wave[0] with
            {
                Unit = wave[0].Unit with
                {
                    Actions = new[] { strike with { Id = 9003, Slot = ActionSlot.Basic, ReachMilli = 20_000, DurationTicks = 110, CooldownTicks = 9_000,
                Hits = new[] { strike.Hits[0] with { AtTick = 100, RateBp = 1, Effects = new[] { Scene.Ailment(StatusKind.Faint, EffectTarget.HitTarget, 90) } } } } }
                }
            };
            var fight = new Fight(whole.Rules, whole.Setup with { Waves = new[] { whole.Setup.Waves[0] with { Enemies = wave } } }, 1, new[] { "u01", "en_x", "en_x" }, new[] { 1, 2 });
            fight.SkipMoment();
            var (scene, enemies) = Of(fight);
            var (hurt, cutAt, cut) = (0, -1, false);
            fight.Ticked += () => { for (var i = 0; i < fight.Events.Count; i++) cut |= fight.Events[i].Type == BattleEventType.ActionCancelled && fight.Events[i].Source == Scene.Hero; };
            scene.Perform(InputAction.SuperArts, MotionAction.SuperArts);
            var struck = scene.Now!.Target;
            for (var i = 0; i < 60 * 6 && (cutAt < 0 || i < cutAt + 30); i++)
            {
                fight.Pass(Picture);
                var shot = enemies.Of(struck)!.Value;
                if (cut && cutAt < 0) cutAt = i;
                if (cutAt < 0 && shot.Drawing == EnemyDrawing.Hurt) hurt++;
                Assert.AreNotEqual(EnemyDrawing.Knee, shot.Drawing);
            }
            Assert.Greater(cutAt, 0, "she was cut off");
            Assert.Greater(hurt, 10);
            Assert.AreEqual(EnemyDrawing.Stand, enemies.Of(struck)!.Value.Drawing);
            Assert.AreEqual(0, enemies.Of(struck)!.Value.Rot, .5);
        }

        /// <summary>Nine of ten heroes have no sheets yet. A heavy blow has him reel all the same, a plain attack only throws him, and one that missed does nothing.</summary>
        [Test]
        public void WithoutASheet()
        {
            var fight = Scene.Make(Scene.FromAfar);
            var show = new MotionShow(fight, Scene.Config, _ => null, _ => { });
            var enemies = Enemies(fight, show);
            fight.Press(new BattleInput(0, 0, 0, InputAction.TrueArts));
            var way = new List<EnemyDrawing>();
            for (var i = 0; i < 60 * 6; i++)
            {
                fight.Pass(Picture);
                var now = enemies.Of(1)!.Value.Drawing;
                if (way.Count == 0 || way[^1] != now) way.Add(now);
            }
            // By u01's table the last three blows are light ones and the shares are even: the test config has no heavy one, so he only jolts.
            var heaviest = fight.Setup.Players[0].Unit.ActionIn(ActionSlot.TrueArts)!.Hits.Max(h => h.RateBp) / (double)fight.Setup.Players[0].Unit.ActionIn(ActionSlot.TrueArts)!.Hits.Sum(h => h.RateBp);
            Assert.AreEqual(heaviest >= .4 ? "Stand Struck Hurt Struck Stand" : "Stand", string.Join(" ", way));

            var plain = Scene.Make();
            var plainShow = Enemies(plain, new MotionShow(plain, Scene.Config, _ => null, _ => { }));
            float least = 0;
            for (var i = 0; i < 300; i++)
            {
                plain.Pass(Picture);
                var shot = plainShow.Of(1)!.Value;
                Assert.AreEqual(EnemyDrawing.Stand, shot.Drawing);
                least = Math.Min(least, shot.Rot);
            }
            Assert.Less(least, -1.5f);
            Assert.Greater(least, -4);
        }

        /// <summary>Half of these blows miss: only the others throw him, and none throws him as a miss.</summary>
        [Test]
        public void AMissDoesNothing()
        {
            var fight = Scene.Make(u => Scene.FromAfar(u) with { Passives = new[] { Scene.Ailment(StatusKind.Blind, EffectTarget.Self, SimInfo.Forever) } },
                rules: r => r with { Status = r.Status with { Effects = r.Status.Effects.Select(s => s.Kind == StatusKind.Blind ? s with { MissBp = 5000 } : s).ToArray() } });
            var (scene, show) = Of(fight);
            var (missed, struck) = (false, false);
            var (misses, blows) = (0, 0);
            fight.Ticked += () =>
            {
                for (var i = 0; i < fight.Events.Count; i++)
                {
                    if (fight.Events[i].Type != BattleEventType.Hit) continue;
                    if ((fight.Events[i].Flags & HitFlags.Missed) != 0) missed = true; else struck = true;
                }
            };
            var before = 0f;
            for (var i = 0; i < 60 * 40; i++)
            {
                if (i % 300 == 0) scene.Tap(InputAction.SuperArts);
                (missed, struck) = (false, false);
                fight.Pass(Picture);
                var now = show.Of(Scene.Enemy)!.Value;
                Assert.AreEqual(0, fight.Figures[Scene.Enemy].Drawn, "light does not jolt with him: README");
                var leap = Math.Abs(now.Rot - before);
                if (missed && !struck) misses++;
                if (missed && !struck) Assert.Less(leap, 1, "a miss");
                if (struck && leap > 1) blows++;
                before = now.Rot;
            }
            Assert.Greater(misses, 10);
            Assert.Greater(blows, 5);
        }

        /// <summary>Less shaking: no blow throws him, but he shows that he was struck.</summary>
        [Test]
        public void LessShaking()
        {
            var fight = Scene.Make(Scene.FromAfar);
            var (scene, show) = Of(fight);
            show.ReducedShake = true;
            scene.Tap(InputAction.Skill);
            var (least, isHurt) = (0f, false);
            for (var i = 0; i < 200; i++)
            {
                fight.Pass(Picture);
                var shot = show.Of(Scene.Enemy)!.Value;
                least = Math.Min(least, shot.Rot);
                isHurt |= shot.Drawing == EnemyDrawing.Hurt;
            }
            Assert.AreEqual(-3, least, .01, "only the lean of the sheet");
            Assert.IsTrue(isHurt);
        }

        /// <summary>His head stays on the glass while he reels, however high his row begins. Where there is room his ground is that of the sim.</summary>
        [Test]
        public void HisHeadStaysOnTheGlass()
        {
            var fight = Scene.Make(enemy: Boss);
            var (_, show) = Of(fight);
            foreach (var height in new[] { 1871, 1920, 2300 })
            {
                var layout = new FieldLayout(1080, height, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli);
                show.Fit(layout);
                fight.Pass(Picture);
                var (feet, lower) = (fight.Place(layout, fight.Figures[Scene.Enemy]).FeetY, show.Of(Scene.Enemy)!.Value.Lower);
                if (feet > 830) Assert.AreEqual(0, lower);
                else if (lower < 160) Assert.AreEqual(790 * .985 + 30, feet + lower, .1);
                Assert.LessOrEqual(lower, 160);
                if (height == 2300) Assert.AreEqual(0, lower, "a tall phone has room");
                if (height == 1871) Assert.Greater(lower, 0);
            }
        }

        [Test]
        public void WhoHasNoDrawingsStaysAsHeIs()
        {
            var fight = Scene.Make();
            var show = new EnemyShow(fight, new MotionShow(fight, Scene.Config, _ => null, _ => { }), _ => null);
            fight.Pass(Picture);
            Assert.IsNull(show.Of(Scene.Enemy));
            // Nor does a hero become an enemy because somebody has drawings for his name.
            show = new EnemyShow(fight, new MotionShow(fight, Scene.Config, _ => null, _ => { }), _ => Parts);
            Assert.IsNull(show.Of(Scene.Hero));
            Assert.IsNotNull(show.Of(Scene.Enemy));
        }

        [Test]
        public void ReadsWhatThePackerWrites()
        {
            var parts = Parts;
            Assert.AreEqual(1, parts.Pixel);
            var (x, y) = parts.Of(EnemyDrawing.Stand).Pivot(parts.Soles);
            Assert.AreEqual((372 - 2) / 740.0, x, 1e-5);
            Assert.AreEqual(1 - (((744 * .985) - 40) / 700), y, 1e-5);
            CollectionAssert.AreEqual(new[] { "Motion/en_bell_warden_l15/", "Motion/en_bell_warden/" }, EnemyParts.FoldersOf("en_bell_warden_l15"));
            foreach (var (path, value, says) in new[]
            {
                ("soles", "0", "soles"), ("field", "0", "field"), ("drawings.knee", "[]", "no picture 'knee'"), ("atlases", "{}", "motion_enemy_0"),
                ("drawings.hurt[0].rect", "[1500, 3, 677, 790]", "does not lie"), ("drawings.hurt[0].atlas", "1", "atlas"), ("drawings.sink[0].size", "[0, 5]", "size"),
            })
            {
                var json = JObject.Parse(Json);
                json.SelectToken(path)!.Replace(JToken.Parse(value));
                StringAssert.Contains(says, Assert.Throws<FormatException>(() => EnemyParts.Read(json.ToString(), "en_x"))!.Message);
            }
        }

        /// <summary>His drawings look to the right and lean to the left of the glass, whether his holder is turned or not.</summary>
        [Test]
        public void LeansBackUnderATurnedHolder()
        {
            var shot = new EnemyShot(EnemyDrawing.Hurt, 0, 0, -10, 1, 1, 0);
            foreach (var isTurned in new[] { false, true })
            {
                var (wide, high, turn) = shot.Under(isTurned);
                var angle = turn * Math.PI / 180;
                // A place on the drawing, up and to its right, goes through its own stretch and turn and then through the holder.
                double X(double right, double up) => (isTurned ? -1 : 1) * ((wide * right * Math.Cos(angle)) - (high * up * Math.Sin(angle)));
                Assert.Greater(X(1, 0), 0, "he looks to the right");
                Assert.Less(X(0, 1), 0, "his head goes to the left");
            }
        }

        [Test]
        public void MakesNoGarbage()
        {
            var fight = BodyTests.Four("boss", 1_000_000_000_000);
            var show = new MotionShow(fight, Scene.Config, id => id == "u01" ? Scene.Sheets : null, _ => { });
            var enemies = Enemies(fight, show);
            GC.Collect(); // what earlier tests left would else be counted here
            var tick = (Action)Delegate.CreateDelegate(typeof(Action), enemies, "Tick");
            long made = 0;
            for (var picture = 0; picture < 60 * 12; picture++)
            {
                if (picture % 150 == 10)
                    for (var hero = 0; hero < 4; hero++) fight.Press(new BattleInput(0, 0, hero, InputAction.Arts));
                fight.Pass(Picture);
                var before = GC.GetAllocatedBytesForCurrentThread();
                tick();
                enemies.Of(4);
                if (picture > 300) made += GC.GetAllocatedBytesForCurrentThread() - before;
            }
            Assert.AreEqual(0, made);
        }

        /// <summary>He strikes, and he has a great blow that he warns of.</summary>
        private static UnitConfig Boss(UnitConfig unit)
        {
            var strike = Scene.Make().Setup.Players[0].Unit.ActionIn(ActionSlot.Basic)!;
            HitConfig[] At(int tick) => new[] { strike.Hits[0] with { AtTick = tick, RateBp = 1 } };
            return unit with
            {
                IsBoss = true,
                Break = unit.Break with { OrbTicks = 20 },
                Actions = new[]
                {
                    strike with { Id = 9001, ReachMilli = 20_000, DurationTicks = 40, CooldownTicks = 90, Hits = At(15) },
                    strike with { Id = 9002, Slot = ActionSlot.BossAttack, ReachMilli = 20_000, DurationTicks = 90, CooldownTicks = 0, Hits = At(34) },
                },
            };
        }

        private static BattleConfig Quick(BattleConfig rules) => rules with { Break = rules.Break with { OrbsToCast = 5, WarningTicks = 60 } };

        private static (Scene Scene, EnemyShow Show) Of(Fight fight)
        {
            var scene = new Scene(fight);
            return (scene, Enemies(fight, scene.Show));
        }

        private static EnemyShow Enemies(Fight fight, MotionShow show)
        {
            var enemies = new EnemyShow(fight, show, id => id == "en_x" ? Parts : null);
            enemies.Fit(BodyTests.Glass(0, fight).Layout);
            return enemies;
        }
    }
}
