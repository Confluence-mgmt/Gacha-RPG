using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.BattleView;
using Game.Motion;
using Game.Sim;
using NUnit.Framework;
using Desk = Game.BattleOverlay.Tests.Desk;
using Element = Game.Sim.Element;

namespace Game.Impact.Tests
{
    /// <summary>Zoom, dark and flood of the score sheets (ticket T-161), with the shipped sheets of u01 in the real sim.</summary>
    [Parallelizable(Fights.AtOnce)]
    public sealed class CameraTests
    {
        private const float Clear = .02f;

        /// <summary>Any critical hit goes so near, with a sheet or without (add-on 7.3).</summary>
        private static float Critical => (Fights.Config.Impact!.Strikes.Critical.ZoomBp / 10_000f) + .0001f;

        /// <summary>Only the player's own Arts and above, and one at a time: who begins while another one leads has none, also not when that one is done. The dark of a Skill is <see cref="ASkillIsDarkBeforeAGiant"/>.</summary>
        [Test]
        public void OneAtATime()
        {
            var stage = new SheetStage("u01 u01");
            stage.Rest(.5f);
            var zoomed = 0f;
            stage.Perform(0, InputAction.Skill, MotionAction.Skill, _ => zoomed = Math.Max(zoomed, stage.Show.Zoom - 1));
            Assert.LessOrEqual(zoomed, Critical, "a Skill has none");

            stage.Rest(1);
            stage.Tap(0, InputAction.Arts);
            stage.Until(() => stage.Motion.Of(0)?.Action == MotionAction.Arts);
            stage.Rest(.6f);
            Assert.Greater(stage.Show.Zoom, 1.15f);
            Assert.Greater(stage.Dark.Alpha / ImpactShow.SheetCovers, .9f);
            stage.Tap(1, InputAction.SuperArts);
            stage.Until(() => stage.Motion.Of(1)?.Action == MotionAction.SuperArts);
            // As long as the first one strikes, the picture is hers alone.
            var other = new SheetStage("u01 u01");
            other.Rest(.5f);
            other.Tap(0, InputAction.Arts);
            other.Until(() => other.Motion.Of(0)?.Action == MotionAction.Arts);
            other.Until(() => other.Motion.Of(0)!.Seconds >= stage.Motion.Of(0)!.Seconds - .001);
            while (!stage.Motion.Of(0)!.IsFinished)
            {
                Assert.AreEqual(other.Dark.Alpha, stage.Dark.Alpha, .02f);
                Assert.AreEqual(other.Show.Zoom, stage.Show.Zoom, Critical + .01f, $"at {stage.Motion.Of(0)!.Seconds:0.00}");
                stage.Next();
                other.Next();
            }
            stage.Until(() => stage.Motion.Of(0) == null);
            stage.Rest(.3f);
            var late = new List<float>();
            while (stage.Motion.Of(1)?.Action == MotionAction.SuperArts)
            {
                Assert.LessOrEqual(stage.Show.Zoom - 1, Critical, "and has none for herself");
                late.Add(stage.Dark.Alpha);
                stage.Next();
            }
            Assert.Greater(late.Count, 60, "she still strikes");
            Assert.AreEqual(0, late.Max(), "and has none for herself");
            // The next one that begins has it again.
            stage.Tap(1, InputAction.Arts);
            stage.Until(() => stage.Motion.Of(1)?.Action == MotionAction.Arts);
            stage.Rest(.6f);
            Assert.Greater(stage.Show.Zoom, 1.15f);
        }

        /// <summary>
        /// In film 7 the field is dark behind the great cut of a Skill (T-179). So it is here when my own hero strikes a giant, and goes as softly as it comes. It does not come before the first cut:
        /// then the dark, the cut and its end would be three turns of the light, and the great cut would have none left (ruling R107). In a fight against small ones, where a Skill
        /// comes every few seconds, nothing gets dark, and nobody else's Skill darkens my field.
        /// </summary>
        [Test]
        public void ASkillIsDarkBeforeAGiant()
        {
            float Darkest(SheetStage stage, int hero)
            {
                var (dark, before) = (0f, 0f);
                stage.Rest(.5f);
                stage.Tap(hero, InputAction.Skill);
                stage.Until(() => stage.Motion.Of(hero)?.Action == MotionAction.Skill);
                for (var i = 0; i < 60 * 5; i++)
                {
                    stage.Next();
                    if (stage.Motion.Of(hero) is { } play && play.Seconds < play.Sheet.Hits[0]) Assert.AreEqual(0, stage.Dark.Alpha, "it waits for the first cut");
                    Assert.AreEqual(before, stage.Dark.Alpha, .34f, "in no fewer than three pictures, picture " + i);
                    (dark, before) = (Math.Max(dark, stage.Dark.Alpha), stage.Dark.Alpha);
                }
                Assert.AreEqual(0, before, "and it is gone again");
                return dark;
            }

            Assert.That(Darkest(new SheetStage("u01"), 0), Is.InRange(.6f, .8f), "a giant");
            Assert.AreEqual(0, Darkest(new SheetStage("u01", hasBoss: false), 0), "small ones");
            Assert.AreEqual(0, Darkest(new SheetStage("u01 u01", isTogether: true), 1), "somebody else's");
        }

        /// <summary>Behind the row of blows of the Arts lines rush, as in film 7 (T-179). With fewer flashes there are none.</summary>
        [Test]
        public void LinesRushBehindTheRow([Values] bool isCalm)
        {
            var stage = new SheetStage();
            stage.Show.ReducedFlashes = isCalm;
            stage.Rest(.5f);
            var with = 0;
            stage.Perform(0, InputAction.Arts, MotionAction.Arts, play =>
            {
                if (stage.Dark.Picture != ImpactPicture.Rush) return;
                with++;
                Assert.That(play.Seconds, Is.InRange(play.Sheet.Hits[0] - .3, play.Sheet.Hits[play.Sheet.Hits.Length - 1]));
            });
            if (isCalm) Assert.AreEqual(0, with);
            else Assert.Greater(with, 20);
        }

        /// <summary>Somebody else's Arts moves nothing on my phone and darkens nothing. The enemy he strikes is a dark shape all the same.</summary>
        [Test]
        public void SomebodyElsesHasNone()
        {
            var stage = new SheetStage("u02 u01", isTogether: true);
            stage.Rest(.5f);
            var (most, struck) = (0f, 0f);
            stage.Perform(1, InputAction.SuperArts, MotionAction.SuperArts, _ =>
            {
                Assert.LessOrEqual(stage.Show.Zoom - 1, Critical);
                most = Math.Max(most, stage.Dark.Alpha);
                struck = Math.Max(struck, stage.Show.LookOf(stage.Enemy.Unit.Index).Dark);
            });
            Assert.AreEqual(0, most);
            Assert.Greater(struck, .5f);
        }

        /// <summary>A hero without a sheet looks as ever: whether the others have sheets or not, every piece is the same.</summary>
        [Test]
        public void WithoutASheet()
        {
            SheetStage with = new SheetStage("u02 u05"), without = new SheetStage("u02 u05", hasSheets: false);
            var isAnswered = false; // whoever is struck is dark for a moment, whoever it was of us (T-258)
            for (var picture = 0; picture < 60 * 12; picture++)
            {
                foreach (var stage in new[] { with, without })
                {
                    if (picture % 200 == 30) stage.Tap(0, InputAction.Arts);
                    if (picture % 200 == 60) stage.Tap(1, InputAction.TrueArts);
                    stage.Next();
                }
                CollectionAssert.AreEqual(without.Show.Field, with.Show.Field, "picture " + picture);
                Assert.IsTrue(without.Fight.Gate.View.Is(with.Fight.Gate.View));
                isAnswered |= !with.Show.LookOf(with.Enemy.Unit.Index).IsNothing;
            }
            Assert.IsTrue(isAnswered);
        }

        /// <summary>When a line of the sheet stands, the glass has what it says: so near, around that place, so dark.</summary>
        [Test]
        public void FollowsTheSheet([Values(1, 2, 3)] int ability, [Values(0, 1, 2)] int phone)
        {
            var stage = new SheetStage("u01", phone);
            var (tap, action) = SheetStage.Abilities[ability];
            var seen = new HashSet<SheetLine>();
            stage.Rest(.5f);
            stage.Perform(0, tap, action, play =>
            {
                foreach (var line in play.Sheet.Camera)
                {
                    if (!play.Shows(line, out var age) || age < line.Go + .1f || age > line.Lasts - .02f || play.Sheet.Camera.Count(l => play.Shows(l, out _)) > 1 || play.Sheet.Hits.Any(h => h <= play.Seconds && h > play.Seconds - 1)) continue;
                    seen.Add(line);
                    Assert.AreEqual(line.Zoom, stage.Show.Zoom, .01f, $"{line.At} at {play.Seconds:0.00}");
                    if (line.From != Origin.Enemy) continue;
                    var enemy = stage.Fight.Place(stage.Layout, stage.Enemy);
                    Assert.AreEqual(enemy.X + (line.X * 1080), stage.Show.FocusX, 12, line.At.ToString());
                    Assert.AreEqual(Math.Max(0, enemy.FeetY - (line.Y * 1080)), stage.Show.FocusY, 12, line.At.ToString());
                }
                var dark = play.Sheet.Dark.Where(l => play.Shows(l, out _)).ToArray();
                if (dark.Length != 1 || play.Sheet.Flood.Any(l => play.Shows(l, out _)) || !play.Shows(dark[0], out var since) || since < dark[0].Comes + .15f || since > dark[0].Lasts - .02f) return;
                seen.Add(dark[0]);
                Assert.AreEqual((1 - Math.Pow(1 - dark[0].Much, 2.2)) * ImpactShow.SheetCovers, stage.Dark.Alpha, .01, $"{dark[0].At} at {play.Seconds:0.00}");
            });
            var sheet = SheetStage.SheetsOf("u01")!.Of(action)!;
            CollectionAssert.IsSubsetOf(sheet.Dark, seen);
            Assert.Greater(sheet.Camera.Count(seen.Contains), 0);
        }

        /// <summary>
        /// The place that is drawn goes on beyond the field, and no shake ever shows its end. Before somebody small the camera shows nothing beyond the field at all; before a giant it does, for he
        /// stands where the film has him (ruling R105), and never below the field: there the cards begin. Beside it
        /// 47 on a phone and 137 on a tablet, where the giant has more way to go.
        /// </summary>
        private static void NothingBesideThePlace(SheetStage stage, FieldView view, bool isGiant)
        {
            var layout = stage.Layout;
            var ((left, top), (right, bottom)) = (view.InField(0, 0), view.InField(layout.Width, layout.FieldHeight));
            float shakeX = Math.Abs(stage.Show.ShakeX), shakeY = Math.Abs(stage.Show.ShakeY);
            Assert.That(left - shakeX, Is.GreaterThanOrEqualTo(-FieldLayout.GoesOnBeside));
            Assert.That(right + shakeX, Is.LessThanOrEqualTo(layout.Width + FieldLayout.GoesOnBeside));
            Assert.That(top - shakeY, Is.GreaterThanOrEqualTo(-FieldLayout.GoesOnAbove));
            Assert.That(bottom + shakeY, Is.LessThanOrEqualTo(layout.FieldHeight + FieldLayout.GoesOnBelow));
            Assert.That(bottom, Is.LessThanOrEqualTo(layout.FieldHeight + Clear));
            Assert.That(-top, Is.LessThanOrEqualTo(isGiant ? 211 : Clear));
            Assert.That(Math.Max(-left, right - layout.Width), Is.LessThanOrEqualTo(isGiant ? 140 : Clear));
        }

        /// <summary>Wherever in the band the giant stands, on every phone, and with the hardest shake: the place goes on as far as the camera looks.</summary>
        [Test]
        public void ThePlaceGoesOnWhereverTheGiantStands([Values(0, 1, 2)] int phone, [Values(0f, .5f, 1f)] float across, [Values(0f, .5f, 1f)] float row)
        {
            var stage = new SheetStage("u01", phone);
            var rules = stage.Fight.Rules.Movement;
            var giant = stage.Layout.Place(across * rules.FieldWidthMilli, row * rules.FieldDepthMilli, true, stage.Enemy.Body, 1);
            var (aside, down) = SheetCamera.WayOf(giant, stage.Layout);
            Assert.That(down, Is.GreaterThanOrEqualTo(0), "never below the field: there the cards begin");
            Assert.That(down + 90, Is.LessThanOrEqualTo(FieldLayout.GoesOnAbove));
            Assert.That(Math.Abs(aside) + 90, Is.LessThanOrEqualTo(FieldLayout.GoesOnBeside));
        }

        /// <summary>
        /// On every phone, in every ability: nothing beside the field comes into sight, whatever shakes; the enemy who is struck stays in sight; and nobody loses his orientation, for between two pictures
        /// the field never jumps.
        /// </summary>
        [Test]
        public void StaysInTheField([Values(0, 1, 2)] int phone, [Values(1, 2, 3)] int ability, [Values(true, false)] bool hasBoss)
        {
            var stage = new SheetStage("u01", phone, hasBoss: hasBoss);
            var (tap, action) = SheetStage.Abilities[ability];
            var layout = stage.Layout;
            stage.Rest(.5f);
            var (least, jump, before) = (1f, 0f, stage.Fight.Gate.View);
            stage.Perform(0, tap, action, play =>
            {
                var view = stage.Fight.Gate.View;
                NothingBesideThePlace(stage, view, hasBoss);
                Assert.That(view.More, Is.InRange(0f, SheetCamera.MostMore + .001f));
                var (x, y) = view.OnGlass(0, 0);
                var (x1, y1) = before.OnGlass(0, 0);
                var (x2, _) = view.OnGlass(layout.Width, 0);
                var (x3, _) = before.OnGlass(layout.Width, 0);
                if (play.Sheet.Hits.All(h => Math.Abs(h - play.Seconds) > .06)) jump = Math.Max(jump, Math.Max(Math.Max(Math.Abs(x - x1), Math.Abs(y - y1)), Math.Abs(x2 - x3)));
                before = view;
                if (play.Target < 0) return;
                var place = view.OnGlass(stage.Fight.Place(layout, stage.Fight.Figures[play.Target]));
                var wide = place.Width * (hasBoss ? .75f : 1); // his frame is wider than he is
                least = Math.Min(least, Math.Min(layout.Width, place.X + (wide / 2)) - Math.Max(0, place.X - (wide / 2)) is var there ? there / wide : 0);
                Assert.Greater(place.HeadY, -20, "his head");
            });
            TestContext.Out.WriteLine($"{SheetStage.Phones[phone].Name} {action}: {least:0%} of him in sight at least, {jump:0} units from one picture to the next at most");
            Assert.Greater(least, .75f);
            Assert.Less(jump, 75);
        }

        /// <summary>
        /// Fewer flashes: no flood, only half dark, nothing that comes at once. Less shaking: the camera stands still. Both can be changed in the middle of an ability.
        /// </summary>
        [Test]
        public void Comfort([Values(1, 2, 3)] int ability)
        {
            var (tap, action) = SheetStage.Abilities[ability];
            var calm = new SheetStage("u01");
            (calm.Show.ReducedFlashes, calm.Show.ReducedShake) = (true, true);
            calm.Rest(.5f);
            var (dark, struck, rise, before, shades, seen) = (0f, 0f, 0f, 0f, new HashSet<string>(), 0);
            calm.Perform(0, tap, action, _ =>
            {
                Assert.AreEqual((0f, 0f, 1f), (calm.Show.ShakeX, calm.Show.ShakeY, calm.Show.Zoom));
                Assert.AreEqual(0, calm.Fight.Gate.View.More);
                dark = Math.Max(dark, calm.Dark.Alpha);
                if (calm.Dark.Alpha > 0 && calm.Dark.Shade != 0) shades.Add(string.Join(" ", Enumerable.Range(0, 3).Select(i => FilmColor.PartOf(calm.Dark.Shade, i) < .2f)));
                var look = calm.Show.LookOf(calm.Enemy.Unit.Index);
                struck = Math.Max(struck, look.Dark);
                rise = Math.Max(rise, look.Dark - before);
                before = look.Dark;
                seen++;
            });
            Assert.Greater(seen, 60);
            Assert.That(dark, Is.InRange(.3f, Fights.Config.Impact!.Dark.ArtsBp / 10_000f), "dark, and never black");
            CollectionAssert.AreEquivalent(new[] { "True True True" }, shades, "no flood");
            Assert.That(struck, Is.InRange(.2f, .5f), "he is still dark, and less so");
            Assert.Less(rise, .08f, "bit by bit");

            var other = new SheetStage("u01");
            other.Rest(.5f);
            other.Tap(0, tap);
            other.Until(() => other.Show.Zoom > 1.05f);
            other.Show.ReducedShake = true;
            other.Next();
            Assert.AreEqual(1, other.Show.Zoom, "at once");
            other.Show.ReducedShake = false;
            other.Next();
            Assert.Greater(other.Show.Zoom, 1.04f);
        }

        /// <summary>He is stunned or falls in the middle of it: the camera goes back in a moment, not at once, and the field gets light again.</summary>
        [Test]
        public void CutOffItGoesBack()
        {
            var stage = new SheetStage("u01 u02", isAwake: false);
            stage.Rest(.5f);
            stage.Tap(0, InputAction.Arts);
            stage.Until(() => stage.Motion.Of(0)?.Seconds > .7);
            var zoom = stage.Show.Zoom;
            Assert.Greater(zoom, 1.15f);
            stage.Fight.Figures[0].Unit.Health = 0;
            stage.Until(() => stage.Motion.Of(0)?.Action != MotionAction.Arts);
            Assert.That(stage.Show.Zoom, Is.InRange(1.1f, zoom), "it does not jump");
            stage.Rest(SheetCamera.Changes + .05f);
            Assert.AreEqual(1, stage.Show.Zoom);
            stage.Rest(.5f);
            Assert.AreEqual(0, stage.Dark.Alpha);
        }

        /// <summary>And a pause holds the way back too.</summary>
        [Test]
        public void ThePauseHoldsTheWayBack()
        {
            var stage = new SheetStage("u01 u02");
            stage.Rest(.5f);
            stage.Tap(0, InputAction.Arts);
            stage.Until(() => stage.Motion.Of(0)?.Seconds > .7);
            stage.Fight.Figures[0].Unit.Health = 0;
            stage.Until(() => stage.Motion.Of(0)?.Action != MotionAction.Arts);
            stage.Rest(.05f);
            var view = stage.Fight.Gate.View;
            Assert.That(view.More, Is.InRange(.02f, .17f), "on its way");
            stage.Fight.Clock.Set(Hold.Player, true);
            for (var i = 0; i < 30; i++)
            {
                stage.Next();
                Assert.IsTrue(view.Is(stage.Fight.Gate.View));
            }
            stage.Fight.Clock.Set(Hold.Player, false);
            stage.Rest(.3f);
            Assert.AreEqual(1, stage.Show.Zoom);
        }

        /// <summary>A sheet that wants to be far too near, and around places far beside the glass: 1.35 is the most, and no edge comes into sight.</summary>
        [Test]
        public void NoSheetLeadsOutOfTheField([Values(-3, 3)] int x, [Values(-3, 3)] int y)
        {
            var stage = new SheetStage("u01", sheets: SheetStage.WithCamera("arts", (0, 1.9, x, y), (1.6, 1.9, x, y)));
            stage.Rest(.5f);
            var most = 0f;
            stage.Perform(0, InputAction.Arts, MotionAction.Arts, _ =>
            {
                var view = stage.Fight.Gate.View;
                most = Math.Max(most, view.More);
                NothingBesideThePlace(stage, view, true);
            });
            Assert.AreEqual(.35f, most, .001f);
        }

        /// <summary>The heaviest blow throws the camera at the enemy, in two pictures, and it falls back by itself. The light blows before it do not.</summary>
        [Test]
        public void TheHeaviestBlowThrowsTheCamera()
        {
            var stage = new SheetStage("u01", sheets: SheetStage.WithCamera("arts"));
            var (blows, light, heavy, since) = (0, 0f, 0f, 0);
            stage.Fight.Ticked += () => blows += Enumerable.Range(0, stage.Fight.Events.Count).Count(i => stage.Fight.Events[i].Type == BattleEventType.Hit && stage.Fight.Events[i].Source == 0);
            stage.Rest(.5f);
            stage.Perform(0, InputAction.Arts, MotionAction.Arts, _ =>
            {
                if (blows < 7) light = Math.Max(light, stage.Show.Zoom - 1);
                else if (since++ < 6)
                {
                    heavy = Math.Max(heavy, stage.Show.Zoom - 1);
                    if (since == 5) Assert.AreEqual(stage.Fight.Place(stage.Layout, stage.Enemy).X, stage.Show.FocusX, 5);
                }
                else if (since == 60) Assert.Less(stage.Show.Zoom - 1, .01f);
            });
            Assert.AreEqual(7, blows);
            Assert.LessOrEqual(light, Critical);
            Assert.That(heavy, Is.InRange(.1f, .13f + Critical));
        }

        /// <summary>With fewer flashes two darks of a sheet are one and the same half dark, so the second one takes no room from anybody.</summary>
        [Test]
        public void ACalmDarkIsPlannedOnce()
        {
            var stage = new SheetStage("u01");
            stage.Show.ReducedFlashes = true;
            stage.Rest(1.5f);
            stage.Tap(0, InputAction.TrueArts);
            stage.Until(() => stage.Motion.Of(0) is { Action: MotionAction.TrueArts } play && play.Seconds > .8);
            Assert.AreEqual(.5f, stage.Dark.Alpha, .001f);
            Assert.IsTrue(stage.Fight.Flashes.HasRoom(3), "of the four changes within a second it took one");
        }

        /// <summary>Four large changes within a second were there already: the guard has no room, and the dark waits for it.</summary>
        [Test]
        public void TheDarkAsksTheGuard()
        {
            var stage = new SheetStage("u01");
            stage.Rest(.5f);
            stage.Tap(0, InputAction.Arts);
            stage.Until(() => stage.Fight.Figures[0].Unit.Action.Phase != ActionPhase.None);
            for (var i = 0; i < 4; i++) stage.Fight.Flashes.Change(.1f);
            stage.Until(() => stage.Motion.Of(0)?.Action == MotionAction.Arts);
            for (var i = 0; i < 30; i++)
            {
                Assert.AreEqual(0, stage.Dark.Alpha, "picture " + i);
                stage.Next();
            }
            stage.Rest(.8f);
            Assert.Greater(stage.Dark.Alpha / ImpactShow.SheetCovers, .9f);
        }

        /// <summary>Two times passed and nobody drew: all is cleared away, and the camera too.</summary>
        [Test]
        public void AJumpLeavesNoView([Values(true, false)] bool isEnd)
        {
            var stage = new SheetStage("u01");
            stage.Rest(.5f);
            stage.Tap(0, InputAction.Arts);
            stage.Until(() => stage.Motion.Of(0)?.Seconds > .7);
            Assert.Greater(stage.Fight.Gate.View.More, .1f);
            if (isEnd) stage.Show.Stop();
            else
            {
                stage.Fight.Pass(SheetStage.Picture);
                stage.Next();
            }
            Assert.AreEqual(0, stage.Fight.Gate.View.More);
            Assert.AreEqual(0, stage.Dark.Alpha);
        }

        /// <summary>The name of an item stands over the head of whoever uses it, also when the camera is near.</summary>
        [Test]
        public void PlatesGoAlong()
        {
            var desk = new Desk(Fights.Start(1));
            desk.Rest(1);
            var hero = desk.Fight.Figures[1];
            desk.Fight.Press(new BattleInput(0, 0, 1, InputAction.Equip1));
            var plate = desk.Group("Used 2.1");
            desk.Until(() => plate.On);
            desk.Fight.Gate.View = FieldView.Around(0, 0, .3f);
            desk.Overlay.Draw(0);
            var place = desk.Fight.PlaceSeen(desk.Field, hero);
            var middle = Math.Min(desk.Field.Width - 8 - (plate.Box.Width / 2), place.X * 1.3f);
            Assert.AreEqual(middle, plate.X + (plate.Box.Width / 2), .1f);
            Assert.AreEqual((place.HeadY * 1.3f) - 62, plate.Y, .1f);
        }

        /// <summary>The phone is unfolded in the middle of it.</summary>
        [Test]
        public void AnotherGlass()
        {
            var stage = new SheetStage("u01", 0);
            stage.Rest(.5f);
            stage.Tap(0, InputAction.Arts);
            stage.Until(() => stage.Motion.Of(0)?.Seconds > .7);
            var (focus, zoom) = (stage.Show.FocusX, stage.Show.Zoom);
            stage.Turn(2);
            stage.Next();
            Assert.AreEqual(zoom, stage.Show.Zoom, .01f);
            Assert.AreEqual(stage.Bodies.Of(0)!.Value.X, stage.Show.FocusX, 30, "she stands elsewhere");
            Assert.Greater(Math.Abs(focus - stage.Show.FocusX), 30); // 40, and she herself 61. It was 69 while her film on the other glass began where she had stood on the first one: BodyShow was asked before Impact had moved her (DrawnTests)
        }

        /// <summary>A pause, a cut-in and an open text hold the camera too.</summary>
        [Test]
        public void StandsWhenTheFightStands()
        {
            var stage = new SheetStage("u01");
            stage.Rest(.5f);
            stage.Tap(0, InputAction.Arts);
            stage.Until(() => stage.Motion.Of(0)?.Seconds > .15);
            stage.Fight.Clock.Set(Hold.Player, true);
            stage.Next();
            var view = stage.Fight.Gate.View;
            Assert.Greater(view.More, .01f);
            for (var i = 0; i < 60; i++)
            {
                stage.Next();
                Assert.IsTrue(view.Is(stage.Fight.Gate.View));
            }
        }

        /// <summary>
        /// The gate is full: the dark does not come.
        /// </summary>
        [Test]
        public void EveryChangeAsksTheGate()
        {
            var stage = new SheetStage("u01");
            stage.Rest(.5f);
            var gate = stage.Fight.Gate;
            // Somebody whom the guard does not know makes the whole field black and light again.
            for (var i = 0; i < 12; i++)
            {
                gate.Paint(LightSheet.Words).Lay(LightBox.Everywhere, 0, i % 2 == 0 ? 1 : 0);
                if (!gate.Shows()) break;
                stage.Next();
            }
            stage.Tap(0, InputAction.SuperArts);
            stage.Until(() => stage.Motion.Of(0)?.Action == MotionAction.SuperArts);
            var (waited, was) = (0, stage.Show.Kept[(int)LightSheet.Dark]);
            for (var i = 0; i < 30; i++)
            {
                var before = stage.Dark.Alpha;
                stage.Next();
                if (stage.Show.Kept[(int)LightSheet.Dark] == was) continue;
                (waited, was) = (waited + 1, stage.Show.Kept[(int)LightSheet.Dark]);
                Assert.AreEqual(before, stage.Dark.Alpha);
            }
            Assert.Greater(waited, 3, "the gate was full");
            stage.Rest(1);
            Assert.Greater(stage.Dark.Alpha / ImpactShow.SheetCovers, .9f, "and it comes when there is room");
        }

        /// <summary>
        /// A light in the field has to stay as it was, for one change more would be too many. A step of the camera would make it larger all the same. So the camera stands still for each such picture,
        /// and then catches up without a jump.
        /// </summary>
        /// <param name="isCut">The show stops while the camera waits: then it is gone, or the names of whoever stays would hang where nothing is.</param>
        [Test]
        public void TheCameraWaitsForALightThatHasToStay([Values(false, true)] bool isCut)
        {
            var shipped = Fights.Config.Impact!;
            var stage = new SheetStage("u01", rules: shipped with { Strikes = shipped.Strikes with { Break = shipped.Strikes.Break with { ScreenBp = 0, EdgeBp = 0, FlashSize = 1000, FlashMs = 250, SparksMin = 0, SparksMax = 0, ShakeSize = 0, ShakeMs = 1200, ZoomBp = 3000, FreezeMs = 0 } } });
            // Nobody acts: this blow brings the only light and the only camera. For .6 s it is near, then it goes back for .6 s.
            stage.Rest(1.5f);
            stage.Show.Strike(StrikeKind.Break, 0, stage.Enemy.Unit.Index, Element.Light);
            stage.Next();
            // Two walls before the glass, and each that is taken away is one more change: after the last one the star is seen, and there it has to stay.
            var gate = stage.Fight.Gate;
            void Wall(LightSheet sheet, float light, float alpha) => gate.Paint(sheet).Lay(LightBox.Everywhere, light, alpha);
            Wall(LightSheet.WayBand, 0, 1);
            Wall(LightSheet.Words, 1, 1);
            Assert.IsTrue(gate.Shows());
            stage.Next();
            foreach (var (sheet, alpha) in new[] { (LightSheet.Words, 0), (LightSheet.Words, 1), (LightSheet.Words, 0), (LightSheet.WayBand, 0) })
            {
                Wall(sheet, 1, alpha);
                Assert.IsTrue(gate.Shows(), $"{sheet} {alpha}");
                stage.Next();
            }
            int Kept() => stage.Show.Kept[(int)LightSheet.Target] + stage.Show.Kept[(int)LightSheet.Element] + stage.Show.Kept[(int)LightSheet.Flash] + stage.Show.Kept[(int)LightSheet.Struck];
            stage.Until(() => stage.Show.Zoom < 1.29f || Kept() > 0);
            if (isCut)
            {
                stage.Show.Stop();
                Assert.AreEqual(0, gate.View.More);
                return;
            }
            var (waited, moved, jump) = (0, 0, 0f);
            for (var i = 0; i < 90; i++)
            {
                var (before, was) = (gate.View, Kept());
                stage.Next();
                jump = Math.Max(jump, Math.Abs(gate.View.More - before.More));
                Assert.LessOrEqual(gate.View.More, .301f, "no nearer than the blow asks for");
                if (Kept() == was) moved += gate.View.Is(before) ? 0 : 1;
                else
                {
                    waited++;
                    Assert.IsTrue(gate.View.Is(before), "picture " + i);
                }
            }
            TestContext.Out.WriteLine($"stood still for {waited} pictures, moved in {moved}, at most {jump:0.000} at once");
            Assert.Greater(waited, 3);
            Assert.Greater(moved, 10);
            Assert.Less(jump, .06f);
        }

        /// <summary>What lies in the field is seen larger when the camera is near, so the gate has to count it so.</summary>
        [Test]
        public void TheGateSeesWhatTheGlassShows()
        {
            var map = new LightMap();
            map.See(FieldView.Around(540, 540, 1));
            map.Lay(LightBox.Around(540, 540, 270, 270), 1, 1);
            Assert.AreEqual(81, map.Adds.Count(a => a > 0), 12, "twice as wide and high: a quarter of the field");
            var (x, y) = map.MiddleOf(0, 0);
            Assert.AreEqual((285f, 285f), ((float)Math.Round(x), (float)Math.Round(y)), "the corner of the glass shows a place nearer to the middle");
            Assert.AreEqual(1080f / 18 / 2, map.Wide, .01f);

            var gate = new LightGate { View = FieldView.Around(0, 0, 1) };
            var (inside, over) = (gate.Paint(LightSheet.Target), gate.Paint(LightSheet.CutIn));
            Assert.AreEqual(30, inside.Wide, .01f);
            Assert.AreEqual(60, over.Wide, .01f, "a cut-in lies over the field");
        }

        /// <summary>Numbers, names and bars belong to somebody in the field: they go where he is seen, never out of the glass, and are as large as ever.</summary>
        [Test]
        public void NamesAndNumbersGoAlong([Values(0, 1, 2)] int glass)
        {
            var desk = new Desk(Fights.Start(1), glass);
            desk.Rest(1);
            var field = desk.Field;
            var foe = desk.Fight.Figures.First(f => f.IsEnemy && f.Unit.Present && f.Unit.Alive);
            foreach (var (x, y) in new[] { (0f, 0f), (field.Width, field.FieldHeight), (field.Width / 2, field.BandTop) })
            {
                desk.Overlay.Numbers.Show(Game.BattleOverlay.NumberKind.Dealt, foe.Unit.Index, 1234, HitFlags.None, desk.Fight.Clock.Time);
                desk.Fight.Gate.View = default;
                desk.Overlay.Draw(0);
                var number = desk.Overlay.Numbers.Shown.Last(n => n.Target == foe.Unit.Index && n.Kind == Game.BattleOverlay.NumberKind.Dealt).Group;
                var tag = desk.Group("Enemy " + foe.Unit.Index);
                var (wasNumber, wasTag, size, place) = (number.X, tag.X, tag.Scale, desk.Fight.Place(field, foe));
                desk.Fight.Gate.View = FieldView.Around(x, y, .3f);
                desk.Overlay.Draw(0);
                var moved = desk.Fight.Gate.View.OnGlass(place.X, 0).X - place.X;
                if (tag.X > 0 && tag.X < field.Width - tag.Box.Width) Assert.AreEqual(moved, tag.X - wasTag, .1f);
                Assert.AreEqual(moved, number.X - wasNumber, Math.Abs(moved));
                Assert.AreEqual(size, tag.Scale);
                foreach (var group in new[] { tag, number })
                {
                    Assert.That(group.X, Is.InRange(-90.1f, field.Width - group.Box.Width + 90.1f));
                    Assert.That(group.Y, Is.InRange(0f, field.FieldHeight));
                }
            }
        }

        /// <summary>Two views added up are a view, and one there and back is the same place.</summary>
        [Test]
        public void AViewIsAddedUp()
        {
            var one = FieldView.Around(300, 700, .2f);
            var both = one + FieldView.Around(900, 100, .1f);
            Assert.AreEqual(1.3f, both.Zoom, .0001f);
            Assert.AreEqual(500, both.FocusX, .01f);
            Assert.AreEqual(500, both.FocusY, .01f);
            var (x, y) = both.InField(both.OnGlass(123, 456).X, both.OnGlass(123, 456).Y);
            Assert.AreEqual(123, x, .01f);
            Assert.AreEqual(456, y, .01f);
            Assert.AreEqual(300, one.OnGlass(300, 700).X, .01f);
            Assert.AreEqual(700, one.OnGlass(300, 700).Y, .01f);
            Assert.IsTrue((both - both).Times(1).Is(default) || (both - both).More == 0);
        }

        /// <summary>The numbers that are written here again are those of the film. Whoever changes one there hears of it.</summary>
        [Test]
        public void TheNumbersOfTheFilm()
        {
            var film = File.ReadAllText(Path.Combine(Fights.Project, "tools/motion/play.py"));
            float[] Of(string pattern)
            {
                var found = Regex.Match(film, pattern);
                Assert.IsTrue(found.Success, "the film says it in another way: " + pattern);
                return found.Groups.Cast<Group>().Skip(1).Select(g => float.Parse(g.Value, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            }
            CollectionAssert.AreEqual(new[] { SheetCamera.Punch, SheetCamera.PunchIn, SheetCamera.PunchGoes }, Of(@"k=\(([\d.]+) if h\.get\('big'\) else h\.get\('punch',\.02\)\)\*min\(max\(a,0\)/([\d.]+),1\)\*math\.exp\(-max\(a,0\)\*([\d.]+)\)"));
            CollectionAssert.AreEqual(new[] { SheetCamera.PunchHigh }, Of(@"cy\+=\(GY-([\d.]+)\*W-cy\)\*k\*4"));
            CollectionAssert.AreEqual(new[] { StruckShow.StaysLong, StruckShow.Stays, StruckShow.Goes }, Of(@"smooth\(\(t-h\['at'\]-\(([\d.]+) if h\.get\('big'\) else ([\d.]+)\)\)/([\d.]+)\)"));
            CollectionAssert.AreEqual(new[] { StruckShow.RimAlways, StruckShow.RimStruck }, Of(@"alpha=([\d.]+)\+([\d.]+)\*cold"));
            CollectionAssert.AreEqual(new[] { StruckShow.DarkRed, StruckShow.DarkGreen, StruckShow.DarkBlue, StruckShow.Mix }, Of(@"tint=np\.float32\(\[([\d.]+),([\d.]+),([\d.]+)\]\),mix=([\d.]+)\*dk"));
            CollectionAssert.AreEqual(new[] { StruckShow.HaloMost }, Of(@"pc\.put\(HALO,.*own=True,alpha=([\d.]+)\)"));
            CollectionAssert.AreEqual(new[] { StruckShow.HaloRed, StruckShow.HaloGreen, StruckShow.HaloBlue }, Of(@"halo=np\.dstack\(\[_h\*([\d.]+),_h\*([\d.]+),_h\*([\d.]+),_h\]\)"));
            // Its own rim is a warm white, laid in a cool light.
            var (warm, cool) = (Of(@"rim=np\.dstack\(\[_w,_w\*([\d.]+),_w\*([\d.]+),_w\]\)"), Of(@"RIM\*np\.float32\(\[([\d.]+),([\d.]+),([\d.]+),1\]\)"));
            Assert.AreEqual(cool[0], StruckShow.RimRed, .005f);
            Assert.AreEqual(warm[0] * cool[1], StruckShow.RimGreen, .005f);
            Assert.AreEqual(warm[1] * cool[2], StruckShow.RimBlue, .005f);
        }

        /// <summary>What a dark or a flood of the film leaves and brings looks the same on a glass that adds up light, over the grounds of the field.</summary>
        [Test]
        public void ColorsLookAsInTheFilm()
        {
            var (worst, worstOfSheets) = (0f, 0f);
            foreach (var ground in new[] { .17f, .21f, .29f, .36f })
                foreach (var stays in new[] { .07f, .28f, .45f, .66f, .9f })
                    foreach (var comes in new[] { 0, .05f, .15f, .3f })
                    {
                        if (comes > 1 - stays) continue;
                        var one = FilmColor.Over(stays, comes, comes, comes);
                        var seen = BodyLight.Film((BodyLight.Light(ground) * (1 - one.Alpha)) + (BodyLight.Light(one.Red) * one.Alpha));
                        var off = Math.Abs(seen - ((ground * stays) + comes));
                        worst = Math.Max(worst, off);
                        if (comes <= .05f || stays < .1f) worstOfSheets = Math.Max(worstOfSheets, off);
                    }
            TestContext.Out.WriteLine($"at most {worstOfSheets:0.000} beside the film for what the sheets have, {worst:0.000} for all");
            // A strong flood without a dark is right over one ground and a little beside it over others: glass cannot do both. No sheet has that.
            Assert.Less(worstOfSheets, .045f, "no more than for the light of a body (BodyLight.Ground)");
            Assert.Less(worst, .06f);
        }

        // The counter of bytes also counts what a thread loses when another one makes the runtime collect. So nobody runs beside it.
        [Parallelizable(ParallelScope.None)]
        [Test]
        public void MakesNoGarbage()
        {
            var stage = new SheetStage("u01 u01");
            void Play()
            {
                stage.Tap(0, InputAction.SuperArts);
                for (var i = 0; i < 60 * 8; i++)
                {
                    if (i == 200) stage.Tap(1, InputAction.TrueArts);
                    stage.Next();
                }
            }
            Play(); // whatever is made once is there now
            long made = 0;
            stage.Tap(0, InputAction.SuperArts);
            for (var i = 0; i < 60 * 8; i++)
            {
                if (i == 200) stage.Tap(1, InputAction.TrueArts);
                stage.Fight.Pass(SheetStage.Picture);
                stage.Bodies.Of(0);
                var before = GC.GetAllocatedBytesForCurrentThread();
                stage.Show.Draw(SheetStage.Picture);
                made += GC.GetAllocatedBytesForCurrentThread() - before;
                while (stage.Show.TakeSound(out _)) { }
            }
            Assert.Greater(stage.Fight.State.Tick, 400);
            Assert.AreEqual(0, made);
        }
    }
}
