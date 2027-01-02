using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleOverlay;
using Game.BattleView;
using Game.FirstSession.Tests;
using Game.Menu.Tests;
using Game.UiKit;
using NUnit.Framework;
using Glass = Game.UiKit.Glass;

namespace Game.Client.Tests
{
    /// <summary>
    /// T-270: the card before a fight goes softly, over the field that is played already. For as long as it faded its "tap anywhere" lay over the whole glass, and the first swipe of the player was gone,
    /// with the whole finger. Only Unity saw it (SwipeSceneTests, run of 074f2c57).
    /// </summary>
    public sealed class FirstTouchTests
    {
        private const float Picture = 1f / 30;

        /// <summary>Each of the first pictures after the card began to go, on each glass, as a swipe and as a tap.</summary>
        [Test]
        public void TheFirstFingerReachesTheField([Values(0, 1, 2)] int size, [Range(0, 4)] int pictures, [Values(false, true)] bool isSwipe)
        {
            var glass = PaperMenu.Glasses[size].Glass;
            var desk = new OpeningDesk(size);
            desk.Fight.SkipMoment();
            desk.Pass(Picture);
            var surface = new Places();
            var layout = StageCard.Make(PaperMenu.Config, PaperMenu.Words, "s1_1", 0);
            var card = new LiveScreen(layout, Way.Fade);
            card.Build(surface, OpeningDesk.Look, glass);
            card.Now = 2000;
            var at = desk.Overlay.Sheet.Groups.Single(g => g.Id == "Card 2").Box;
            Assert.IsTrue(surface.Takes(at.MiddleX, at.MiddleY), "as long as it stands a tap anywhere goes on");
            TakeAway(card);

            var heard = 0;
            desk.Overlay.Hands.Refused += (place, _) => heard += place.Equals(new TouchPlace(PlaceKind.Card, 1)) ? 1 : 0;
            desk.Overlay.Hands.Called += (column, _, __) => heard += column == 1 ? 1 : 0;
            desk.Overlay.Hands.Touched += (place, _, __) => heard += !isSwipe && place.Equals(new TouchPlace(PlaceKind.Card, 1)) ? 1 : 0;
            for (var i = 0; i < pictures; i++) Next();
            // As the event system has it: whoever lies in front where the finger goes down has it until it lifts.
            var isTaken = surface.Takes(at.MiddleX, at.MiddleY);
            if (!isTaken) desk.Overlay.Gestures.Down(1, at.MiddleX, at.MiddleY);
            for (var i = 1; i <= 3; i++)
            {
                Next();
                if (!isTaken && isSwipe) desk.Overlay.Gestures.Move(1, at.MiddleX, at.MiddleY - (30 * i));
            }
            if (!isTaken) desk.Overlay.Gestures.Up(1, at.MiddleX, at.MiddleY - (isSwipe ? 90 : 0));
            Assert.GreaterOrEqual(heard, 1, $"{pictures} pictures after the fight was there the card still took the finger");

            void Next()
            {
                card.Now += Picture * 1000;
                desk.Pass(Picture);
            }
        }

        /// <summary>As BattleScreen does it, which only Unity compiles: this is its very line.</summary>
        private static void TakeAway(LiveScreen card)
        {
            var screen = File.ReadAllText(Path.Combine(PaperMenu.Repo, "client/Assets/Game/BattleView/BattleScreen.cs"));
            card.Close(letsThrough: screen.Contains("_card.Close(letsThrough: true);", StringComparison.Ordinal));
        }

        private static int Spent(OpeningDesk desk) => desk.Fight.Inputs.Count(i => i.Action != Game.Sim.InputAction.SetAuto) + desk.Fight.Waiting.Count(i => i.Action != Game.Sim.InputAction.SetAuto);

        /// <summary>
        /// "Tap to begin" lies over his items and cards. Who taps twice quickly wanted the fight to begin, twice: the second one spends no item and no skill. A swipe means something from its first
        /// picture on, and so does a tap after that, or one of a player who did not tap the card at all.
        /// </summary>
        [TestCase("taps twice", .15f, 0, false)]
        [TestCase("taps twice, and the fight was there at once", .1f, 2, false)]
        [TestCase("taps twice slowly", .35f, 6, false)]
        [TestCase("holds the second one long", .15f, 1, false, .3f)]
        [TestCase("swipes after the tap", .1f, 1, true)]
        [TestCase("did not tap the card", float.PositiveInfinity, 1, true)]
        [TestCase("tapped it long before the fight was there, and again while the card fades", 1.5f, 1, false)]
        [TestCase("tapped it long before, and again when the card is gone", 1.5f, 8, true)]
        [TestCase("taps again after a while", .6f, 8, true)]
        public void ASecondTapSpendsNothing(string what, float sinceTheTap, int pictures, bool counts, float rests = 0)
        {
            var desk = new OpeningDesk(1);
            desk.Fight.SkipMoment();
            var (hands, gestures, second) = (desk.Overlay.Hands, desk.Overlay.Gestures, new SecondTap());
            gestures.IsSecondTap = () => second.IsOn;
            while (hands.RefusalOf(0, Game.Sim.ActionSlot.Skill) != Game.Sim.ActionRefusal.None) desk.Pass(Picture);
            // The card was tapped, the fight was there so many pictures before the next finger comes, and it began to go.
            if (!float.IsInfinity(sinceTheTap))
            {
                second.Tapped();
                second.Pass(Math.Max(0, sinceTheTap - (pictures * Picture)));
            }
            second.Goes();
            for (var i = 0; i < pictures; i++) second.Pass(Picture);

            var isSwipe = what.StartsWith("swipes", StringComparison.Ordinal);
            if (isSwipe) desk.Overlay.Mine[0].Unit.Gauge.Milli = 0;
            var (before, swiped) = (Spent(desk), 0);
            hands.Refused += (place, _) => swiped += place.Equals(new TouchPlace(PlaceKind.Card, 0)) ? 1 : 0;
            var card = desk.Overlay.Sheet.Groups.Single(g => g.Id == "Card 1").Box;
            gestures.Down(1, card.MiddleX, card.MiddleY);
            for (var t = 0f; t < rests; t += Picture) Next();
            for (var i = 1; isSwipe && i <= 3; i++)
            {
                Next();
                gestures.Move(1, card.MiddleX, card.MiddleY - (30 * i));
            }
            gestures.Up(1, card.MiddleX, card.MiddleY - (isSwipe ? 90 : 0));
            for (var i = 0; i < 3; i++) Next();
            Assert.AreEqual(counts, isSwipe ? swiped > 0 : Spent(desk) > before, what);

            // And the tap after it always counts.
            if (counts) return;
            for (var i = 0; i < 15; i++) Next();
            gestures.Down(1, card.MiddleX, card.MiddleY);
            gestures.Up(1, card.MiddleX, card.MiddleY);
            for (var i = 0; i < 3; i++) Next();
            Assert.Greater(Spent(desk), before, "the next one");

            void Next()
            {
                second.Pass(Picture);
                desk.Pass(Picture);
            }
        }

        /// <summary>Each item under "Tap to begin" too, on each glass.</summary>
        [Test]
        public void NoItemGoesWithASecondTap([Values(0, 1, 2)] int size)
        {
            var (answered, items) = (0, 0);
            for (var i = 1; i <= 12; i++)
            {
                if (!(Answers(i, true) is { } withTheGuard)) continue;
                items++;
                Assert.IsFalse(withTheGuard, "item " + i);
                if (Answers(i, false) == true) answered++;
            }
            Assert.Greater(items, 0);
            Assert.GreaterOrEqual(answered * 2, items, "without the guard most of them answer: a hero may be busy for long");

            // A fight of its own for each: what is busy waits for a second before it answers. Null: nothing is worn there.
            bool? Answers(int item, bool isSecond)
            {
                var desk = new Game.BattleOverlay.Tests.Desk(FightOrder.Test(PaperMenu.Config, 1).Start(PaperMenu.Config));
                var (glass, movement) = (PaperMenu.Glasses[size].Glass, desk.Fight.Rules.Movement);
                desk.Overlay.Fit(glass, new FieldLayout(glass.Width, glass.Height, glass.Below, movement.FieldWidthMilli, movement.FieldDepthMilli));
                desk.Fight.SkipMoment();
                desk.Picture(Picture);
                if (!(desk.Overlay.Sheet.Groups.SingleOrDefault(g => g.Id == "Item " + item) is { } group)) return null;
                var said = 0;
                desk.Overlay.Gestures.IsSecondTap = () => isSecond;
                desk.Overlay.Hands.Refused += (_, __) => said++;
                int All() => said + desk.Fight.Inputs.Count + desk.Fight.Waiting.Count;
                var before = All();
                desk.Overlay.Gestures.Down(1, group.Box.MiddleX, group.Box.MiddleY);
                desk.Overlay.Gestures.Up(1, group.Box.MiddleX, group.Box.MiddleY);
                for (var i = 0; i < 40; i++) desk.Picture(Picture);
                return All() > before;
            }
        }

        /// <summary>Two thumbs at once, on two cards or on the same one: each of them repeats the tap, and each is swallowed for itself. Who comes after that counts, also while the other one still lies there.</summary>
        [TestCase(0, 1, true, 0)]
        [TestCase(1, 0, true, 0)]
        [TestCase(0, 0, true, 0)]
        [TestCase(0, 1, false, 1)]
        [TestCase(0, 0, false, 1)]
        public void EachFingerIsASecondTapForItself(int first, int other, bool bothInTime, int count)
        {
            var desk = new OpeningDesk(1);
            desk.Fight.SkipMoment();
            var (hands, gestures, isSecond) = (desk.Overlay.Hands, desk.Overlay.Gestures, true);
            gestures.IsSecondTap = () => isSecond;
            while (hands.RefusalOf(0, Game.Sim.ActionSlot.Skill) != Game.Sim.ActionRefusal.None || hands.RefusalOf(1, Game.Sim.ActionSlot.Skill) != Game.Sim.ActionRefusal.None) desk.Pass(Picture);
            var before = Spent(desk);
            var (a, b) = (Card(first), Card(other));
            gestures.Down(1, a.MiddleX, a.MiddleY);
            desk.Pass(Picture);
            isSecond = bothInTime;
            gestures.Down(2, b.MiddleX, b.MiddleY);
            desk.Pass(Picture);
            isSecond = false;
            gestures.Up(1, a.MiddleX, a.MiddleY);
            desk.Pass(Picture);
            Assert.AreEqual(before, Spent(desk), "the first finger");
            gestures.Up(2, b.MiddleX, b.MiddleY);
            for (var i = 0; i < 3; i++) desk.Pass(Picture);
            Assert.AreEqual(before + count, Spent(desk), "the other one");

            Box Card(int column) => desk.Overlay.Sheet.Groups.Single(g => g.Id == "Card " + (column + 1)).Box;
        }

        /// <summary>A finger that came in time and then swiped, slid away or was lost leaves nothing behind: the next tap on that card counts.</summary>
        [Test]
        public void NothingOfASecondTapStays([Values("swiped", "slid away", "was lost")] string what)
        {
            var desk = new OpeningDesk(1);
            desk.Fight.SkipMoment();
            var (hands, gestures, isSecond) = (desk.Overlay.Hands, desk.Overlay.Gestures, true);
            gestures.IsSecondTap = () => isSecond;
            while (hands.RefusalOf(0, Game.Sim.ActionSlot.Skill) != Game.Sim.ActionRefusal.None) desk.Pass(Picture);
            desk.Overlay.Mine[0].Unit.Gauge.Milli = 0;
            var card = desk.Overlay.Sheet.Groups.Single(g => g.Id == "Card 1").Box;
            gestures.Down(1, card.MiddleX, card.MiddleY);
            if (what == "was lost") gestures.Cancel(1);
            else gestures.Up(1, card.MiddleX + (what == "swiped" ? 0 : 130), card.MiddleY - (what == "swiped" ? 90 : 0));
            isSecond = false;
            desk.Pass(Picture);
            var before = Spent(desk);
            gestures.Down(1, card.MiddleX, card.MiddleY);
            gestures.Up(1, card.MiddleX, card.MiddleY);
            for (var i = 0; i < 3; i++) desk.Pass(Picture);
            Assert.AreEqual(before + 1, Spent(desk), what);
        }

        /// <summary>"Tap to begin" lies over Auto, the pace and the menu too: the second tap switches nothing, and the next one does.</summary>
        [Test]
        public void ASecondTapSwitchesNothing([Values(0, 1, 2)] int size, [Values("Auto", "Speed", "Menu")] string button)
        {
            var desk = new Game.BattleOverlay.Tests.Desk(FightOrder.Test(PaperMenu.Config, 1).Start(PaperMenu.Config));
            var (glass, movement) = (PaperMenu.Glasses[size].Glass, desk.Fight.Rules.Movement);
            desk.Overlay.Fit(glass, new FieldLayout(glass.Width, glass.Height, glass.Below, movement.FieldWidthMilli, movement.FieldDepthMilli));
            desk.Fight.SkipMoment();
            desk.Picture(Picture);
            var (pressed, isSecond, isAuto) = (0, true, desk.Overlay.IsAuto);
            desk.Overlay.Gestures.IsSecondTap = () => isSecond;
            desk.Overlay.Hands.Button += _ => pressed++;
            var box = desk.Overlay.Sheet.Groups.Single(g => g.Id == button).Box;
            Tap();
            Assert.AreEqual(0, pressed);
            Assert.AreEqual(isAuto, desk.Overlay.IsAuto);
            isSecond = false;
            Tap();
            Assert.AreEqual(1, pressed, "the next one");
            if (button == "Auto") Assert.AreNotEqual(isAuto, desk.Overlay.IsAuto);

            void Tap()
            {
                desk.Overlay.Gestures.Down(1, box.MiddleX, box.MiddleY);
                desk.Overlay.Gestures.Up(1, box.MiddleX, box.MiddleY);
                desk.Picture(Picture);
            }
        }

        /// <summary>
        /// Only the card before a fight lets fingers through. Any other screen that goes swallows a second tap, or it would hit what lies behind it: buy, pull, spend. PaperMenu says so in every test of a
        /// menu; what only Unity compiles is read here.
        /// </summary>
        [Test]
        public void EveryOtherScreenSwallowsASecondTap()
        {
            string Read(string file) => File.ReadAllText(Path.Combine(PaperMenu.Repo, "client/Assets/Game", file));
            StringAssert.Contains("public void Close(bool letsThrough = false) => _live.Close(letsThrough);", Read("UiKit/KitScreen.cs"));
            StringAssert.Contains("public void Close() => _screen.Close();", Read("Menu/KitGlass.cs"));
            var all = Directory.GetFiles(Path.Combine(PaperMenu.Repo, "client/Assets/Game"), "*.cs", SearchOption.AllDirectories).Select(f => f.Replace('\\', '/')).Where(f => !f.Contains("/Tests/"));
            CollectionAssert.AreEquivalent(new[] { "BattleScreen.cs", "KitScreen.cs", "LiveScreen.cs" }, all.Where(f => LetsThrough(File.ReadAllText(f))).Select(Path.GetFileName));
            foreach (var way in new[] { "_box.Close(true);", "_box.Close(letsThrough: true);", "_box.Close(letsThrough: on);", "_box.Close(on);", "_box?.Close(!_pays);", "_box.Close(\n    Goes());" })
                Assert.IsTrue(LetsThrough("KitScreen? _box; " + way), way);
            Assert.IsFalse(LetsThrough("KitScreen? _box; _box.Close(); Desk.Close(this);"));

            // And where somebody pays: the button that asks goes, and as long as it is seen it takes every finger over what lies behind.
            foreach (var name in new[] { "buy", "pull", "spend" })
            {
                var surface = new Places();
                var box = new LiveScreen(new ScreenLayout(name, new[] { new Element { Id = "Yes", Part = "main-button", At = "middle", Numbers = new float[] { 150, 1100, 780, 132 }, Text = "Yes" } }), Way.PopUp);
                box.Build(surface, OpeningDesk.Look, PaperMenu.Glasses[1].Glass);
                box.Now = 1000;
                box.Close();
                Assert.AreEqual(1, surface.Count, name);
                Assert.IsFalse(box.Press("Yes"), "and does nothing with it");
            }
        }

        /// <summary>It says the word, or it has a screen of the kit and closes something with a word of its own, however that is written. Desk.Close(popUp) takes a pop-up away and is no such word.</summary>
        private static bool LetsThrough(string source) =>
            source.Contains("letsThrough", StringComparison.Ordinal) ||
            (source.Contains("KitScreen", StringComparison.Ordinal) && System.Text.RegularExpressions.Regex.IsMatch(source, @"(?<!\b[Dd]esk)\.Close\(\s*[^)\s]"));

        /// <summary>The field takes fingers before the card in front of it lets them through: else the first picture after it has nobody who listens. Only Unity compiles these two.</summary>
        [Test]
        public void TheFieldListensBeforeTheCardGoes()
        {
            string Read(string file) => File.ReadAllText(Path.Combine(PaperMenu.Repo, "client/Assets/Game", file));
            var screen = Read("BattleView/BattleScreen.cs");
            var (fits, ready, goes) = (screen.IndexOf("Fit(true);\n            Apply();\n            _whenReady?.Invoke();", StringComparison.Ordinal), screen.IndexOf("_whenReady?.Invoke();", StringComparison.Ordinal),
                screen.IndexOf("TakeTheCard(); // in the same picture", StringComparison.Ordinal));
            Assert.IsTrue(fits >= 0 && ready > fits && goes > ready, $"{fits} {ready} {goes}");
            var overlay = Read("BattleOverlay/OverlayScreen.cs");
            var when = overlay.Substring(overlay.IndexOf("_screen.WhenReady(", StringComparison.Ordinal));
            when = when.Substring(0, when.IndexOf("catch (Exception e)", StringComparison.Ordinal));
            StringAssert.Contains("if (_screen.Layout is { } field) Fit(field);", when);
        }

        /// <summary>The guard against a second tap is asked in the real fight, and it is told of the tap, of the card that goes and of the time. Only Unity compiles these two.</summary>
        [TestCase("BattleOverlay/OverlayScreen.cs", "overlay.Gestures.IsSecondTap = () => _screen.IsSecondTap;")]
        [TestCase("BattleView/BattleScreen.cs", "public bool IsSecondTap => _second.IsOn;")]
        [TestCase("BattleView/BattleScreen.cs", "_second.Tapped();")]
        [TestCase("BattleView/BattleScreen.cs", "_second.Goes();")]
        [TestCase("BattleView/BattleScreen.cs", "_second.Pass(GameTime.Delta);")]
        public void TheRealFightAsksForTheSecondTap(string file, string line) =>
            StringAssert.Contains(line, File.ReadAllText(Path.Combine(PaperMenu.Repo, "client/Assets/Game", file)));

        /// <summary>What LiveScreen asks for when the card has faded, only Unity compiles: each thing that is drawn gets clear by itself, and all of it is off before Unity destroys it (T-275).</summary>
        [Test]
        public void WhatHasFadedIsClearByItself()
        {
            var source = File.ReadAllText(Path.Combine(PaperMenu.Repo, "client/Assets/Game/UiKit/CanvasSurface.cs"));
            string Body(string of) => source.Substring(source.IndexOf(of, StringComparison.Ordinal)).Split("\n        }\n")[0];
            StringAssert.Contains("foreach (var g in node.Graphics) g.canvasRenderer.SetAlpha(0);", Body("public void Vanish()"));
            var away = Body("public void Dispose()");
            Assert.IsTrue(away.IndexOf("_root.gameObject.SetActive(false);", StringComparison.Ordinal) is var off && off > 0 && off < away.IndexOf("Destroy(_root.gameObject);", StringComparison.Ordinal));
        }

        /// <summary>A place for a finger is an Image without a picture, so none may stay when the card goes. And what the empty places for items show is there.</summary>
        [Test]
        public void NothingOverTheFightIsWithoutAPicture()
        {
            var surface = new Places();
            var card = new LiveScreen(StageCard.Make(PaperMenu.Config, PaperMenu.Words, "s1_1", 0), Way.Fade);
            card.Build(surface, OpeningDesk.Look, PaperMenu.Glasses[1].Glass);
            TakeAway(card);
            Assert.AreEqual(0, surface.Count, "places for a finger that are left");
            var pictures = Directory.GetFiles(Path.Combine(PaperMenu.Repo, "client/Assets"), "*.png", SearchOption.AllDirectories).Where(f => f.Replace('\\', '/').Contains("/Resources/Looks/Plain/Pictures/"))
                .Select(f => Path.GetFileNameWithoutExtension(f)).ToHashSet();
            var words = new FightWords(PaperMenu.Words, PaperMenu.Config);
            CollectionAssert.Contains(pictures, "card-waiting");
            foreach (var unit in PaperMenu.Config.Tables.UnitTable.All)
                for (var row = 0; row < unit.Slots.Count; row++)
                    Assert.IsTrue(words.PlaceOf(unit.Id, row) is { } place && pictures.Contains("icon_" + place.Icon), unit.Id + " " + row);
        }

        /// <summary>Where a screen of the kit takes a finger.</summary>
        private sealed class Places : IKitSurface
        {
            private readonly Dictionary<string, Box> _at = new();
            public int Count => _at.Count;
            public bool Takes(float x, float y) => _at.Values.Any(b => x >= b.X && x < b.Right && y >= b.Y && y < b.Bottom);
            public void Touch(string part, Box place, Hand hand) => _at.Add(part, place);
            public void LetThrough() => _at.Clear();
            public void Vanish() { }
            public void Hold(string part, IKitSurface before, string was) { }
            public float ListAt { get; set; }
            public void List(Box window, float height) { }
            public void Put(string part, Box box, IReadOnlyList<Piece> pieces, bool inList) { }
            public void Move(string part, Box box) { }
            public void Alter(string part, Piece piece) { }
            public void Pose(string part, Game.UiKit.Pose pose) { }
            public void Light(string part, Box place) { }
            public IReadOnlyList<Box> InkOf(Piece piece) => Array.Empty<Box>();
            public void ShowWords(bool on) { }
            public void Dispose() { }
        }
    }
}
