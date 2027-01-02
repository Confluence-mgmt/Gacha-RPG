using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.FirstSession.Tests
{
    /// <summary>Every page of the session on three kinds of glass: for the preview without Unity (UiKit/README.md), and nothing that can be tapped or read lies over another or off the glass.</summary>
    public sealed class ScreenshotTests
    {
        [Test, TestCase(0), TestCase(1), TestCase(2), TestCase(3)]
        public void Places(int size)
        {
            var (name, glass) = PaperMenu.Glasses[size];
            void Look(SessionCalls all, string page)
            {
                Held(all.Menu, glass, page + " on " + name);
                all.Menu.WritePieces("First-" + page, name);
            }
            using (var all = new SessionCalls(glass, SessionStep.OpeningFight))
            {
                all.Menu.Start();
                all.Menu.Pass(1000);
                Look(all, "giant");
                all.Menu.Pass(3000);
                all.Menu.ComeBack();
                all.Menu.Pass(2000);
                Look(all, "giant-again");
                all.Tap("WayOut");
                Look(all, "way-out-skip");
            }
            using (var all = new SessionCalls(glass, SessionStep.Starter))
            {
                all.Menu.Start();
                all.Menu.Pass(1000);
                Look(all, "starter");
                all.Tap("WayOut");
                Look(all, "way-out");
                all.Tap("WayOut/Close");
                all.Tap("Hero/u10");
                Look(all, "starter-u10");
                all.Tap("Hero/u08");
                Look(all, "starter-u08");
                all.Tap("Go");
                Look(all, "for-ever");
                all.Tap("Yes", 420);
                Look(all, "joins");
                all.Menu.Pass(3000);
                Look(all, "free");
                all.Tap("Go");
                all.Tap("Open", 2600);
                Look(all, "portal");
                for (var i = 0; i < 60 && all.Menu.Desk.PopUp != null; i++) all.Menu.Pass(1000); // to the end of the portal, and no longer
                Assert.IsNull(all.Menu.Desk.PopUp);
                all.Menu.Pass(600);
                Look(all, "free-came");
                all.Tap("Chances");
                Look(all, "chances");
                all.Tap("Close");
                all.Tap("Go");
                Look(all, "keep");
                all.Tap("Yes", 2000);
                Look(all, "team");
            }
            using (var all = new SessionCalls(glass, SessionStep.Grow))
            {
                all.Menu.Start();
                all.Menu.Pass(1000);
                Look(all, "level");
                all.Tap("Go", 480);
                Look(all, "level-up");
                all.Menu.Pass(3500);
                Look(all, "wear");
                all.Tap("Go", 480);
                Look(all, "wear-done");
                all.Menu.Pass(3500);
                Look(all, "team-later");
            }
            using (var all = new SessionCalls(glass, SessionStep.LaterStages))
            {
                all.Menu.Start();
                all.Menu.Pass(1000);
                all.ElsewhereTo(SessionStep.Finished); // the third battle is won
                all.Menu.Desk.Refresh();
                all.Menu.Pass(1500);
                Look(all, "auto");
            }
            using (var all = new SessionCalls(glass, SessionStep.Finished))
            {
                foreach (var tab in MenuFrame.Tabs.Where(t => MenuPlaces.Find(t) == null)) MenuPlaces.Add(new MenuPlace(tab, _ => { })); // of other features
                all.Menu.Player.Units.RemoveRange(4, all.Menu.Player.Units.Count - 4);
                all.Menu.Start();
                all.Menu.Pass(1000);
                all.Menu.WritePieces("First-home", name);
            }
            Assert.IsNotEmpty(Directory.GetFiles(Path.Combine(PaperMenu.Repo, "client/Build/pieces/Plain/First-team")));
        }

        /// <summary>The first battle that gives something: empty places that say what belongs there, and the light for whoever does not know what to do.</summary>
        private static void ByHand(int size)
        {
            var (name, glass) = PaperMenu.Glasses[size];
            var party = "u08 u05 u14 u07".Split(' ').Select((id, i) => new Sim.FromConfig.PlayerUnit
            {
                UnitId = id,
                UnitSlot = i,
                MaxHealth = 1000,
                Attack = 450,
                Defense = 300,
                Equipment = new string?[3],
                Auto = new Sim.AutoSetup { Modes = Enumerable.Repeat(Sim.AutoMode.Off, Sim.AutoState.Slots).ToArray() },
            }).ToArray();
            var desk = new OpeningDesk(glass, new FightOrder("s1_1", party, 1));
            var hints = new FirstFightHints(desk.Overlay, PaperMenu.Words);
            for (var i = 0; i < 600 && hints.Column < 0; i++)
            {
                desk.Fight.Pass(1f / 30);
                desk.Overlay.Draw(1f / 30);
                hints.Pass(1f / 30);
            }
            Assert.GreaterOrEqual(hints.Column, 0);
            Write(desk, "First-lesson-by-hand", name, glass, hints.Layout()!);
        }

        /// <summary>The three lessons over a fight, as CoachScreen shows them. The field itself is drawn by Unity only: here stand the pictures of the look in its places.</summary>
        [Test, TestCase(0), TestCase(1), TestCase(2), TestCase(3)]
        public void Lessons(int size)
        {
            var (name, glass) = PaperMenu.Glasses[size];
            var desk = new OpeningDesk(size);
            foreach (var lesson in new[] { Lesson.Skill, Lesson.Arts, Lesson.Break })
            {
                desk.Until(() => desk.Lessons.Waits, lesson.ToString());
                for (var i = 0; i < 12; i++) desk.Pass();
                Write(desk, "First-lesson-" + lesson.ToString().ToLowerInvariant(), name, glass);
                if (lesson == Lesson.Arts)
                {
                    // A pull that was too short: from now on a tap will do, and the card says so.
                    var card = desk.Overlay.Sheet.Groups.Single(g => g.Id == "Card " + (desk.Lessons.Column + 1)).Box;
                    desk.Overlay.Gestures.Down(1, card.MiddleX, card.MiddleY);
                    desk.Overlay.Gestures.Up(1, card.MiddleX, card.MiddleY - 50);
                    for (var i = 0; i < 20; i++) desk.Pass();
                    Write(desk, "First-lesson-arts-help", name, glass);
                }
                if (lesson == Lesson.Arts) desk.Overlay.Hands.Flicked(desk.Lessons.Column);
                else desk.Tap(desk.Lessons.Column);
                desk.Pass();
                if (lesson != Lesson.Skill) continue;
                for (var i = 0; i < 30; i++) desk.Pass();
                Write(desk, "First-lesson-between", name, glass);
            }
            ByHand(size); // the same light, over the cards of a fight that does not wait
        }

        private static void Write(OpeningDesk desk, string page, string name, Glass glass, ScreenLayout? over = null)
        {
            var pieces = new List<Piece> { new Piece("Ground", PieceKind.Picture, new Box(0, 0, glass.Width, desk.Field.FieldHeight + 40)) { Picture = "place_field", Cover = true, Tint = "" } };
            foreach (var figure in desk.Fight.Figures.OrderBy(f => desk.Fight.PlaceOnGlass(desk.Field, f).Order)) // who stands nearer lies over the others
            {
                var place = desk.Fight.PlaceOnGlass(desk.Field, figure);
                var picture = figure.IsGiant ? "boss" : figure.IsEnemy ? "card_foe_" + (EnemyFigures.BodyOf(figure.Id) ?? EnemyBody.Hound).ToString().ToLowerInvariant() : Menu.Things.Figure(figure.Id);
                var (wide, high) = figure.IsGiant ? (place.Height * 1.1f, place.Height * 1.1f) : (360f, 432f);
                pieces.Add(new Piece("Figure " + figure.Unit.Index, PieceKind.Picture, new Box(place.X - wide / 2, place.FeetY - high, wide, high)) { Picture = picture, Tint = "" });
            }
            pieces.AddRange(desk.Overlay.Sheet.Painted().Where(p => p.Item2 > .3f && p.Item1.Id != "Dark" && !p.Item1.Id.StartsWith("Touch")).Select(p => p.Item1));
            var layout = over ?? desk.Lessons.Layout()!;
            var placing = new Placing(glass, layout);
            pieces.AddRange(Composer.Pieces(layout, placing, OpeningDesk.Look));
            PreviewFile.Write(Path.Combine(PaperMenu.Repo, "client/Build"), page, name, pieces.ToArray(), OpeningDesk.Look, glass);
        }

        /// <summary>Whatever takes a finger is on the glass and free of its neighbours. What the portal does not show now stands far beside it.</summary>
        private static void Held(PaperMenu menu, Glass glass, string page)
        {
            var parts = menu.Ids.Distinct().Select(id => (Id: id, menu.Part(id).Part, Box: menu.Place(id))).Where(p => p.Part is "main-button" or "second-button" or "unit-card" or "item-card" && p.Id != "Asked" && p.Box.X < 2500).ToArray();
            foreach (var (id, _, box) in parts)
            {
                Assert.IsTrue(box.X >= 0 && box.Right <= glass.Width && box.Y >= glass.Above && box.Bottom <= glass.Height - glass.Below + 1, page + ": " + id + " " + box.X + " " + box.Y + " " + box.Right + " " + box.Bottom);
                foreach (var (other, _, its) in parts.Where(p => string.CompareOrdinal(p.Id, id) > 0 && menu.Desk.PopUp == null && !menu.Has("WayOut/Box")))
                    Assert.IsFalse(box.X < its.Right - 1 && its.X < box.Right - 1 && box.Y < its.Bottom - 1 && its.Y < box.Bottom - 1, page + ": " + id + " and " + other);
            }
        }
    }
}
