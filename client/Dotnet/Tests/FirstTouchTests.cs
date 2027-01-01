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
