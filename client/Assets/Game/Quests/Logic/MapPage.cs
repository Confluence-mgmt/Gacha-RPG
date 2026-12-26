using System;
using System.Collections.Generic;
using System.Linq;
using Game.Menu;
using Game.UiKit;

namespace Game.Quests
{
    /// <summary>
    /// The world: an emblem with its number and place for each chapter of the config, the newest furthest up, clouds over what is not
    /// open. A finger moves it up and down; when it is large, a swipe moves it aside. The land is a stand-in until T-076 paints one.
    /// </summary>
    public sealed class MapPage : MenuPage
    {
        private const string Emblem = "Chapter/", Moved = "Map";
        private const float Large = 1.5f, Step = 620, Top = 430;

        /// <summary>Where the emblems stand from left to right, one chapter after the other.</summary>
        private static readonly float[] Across = { 330, 720, 400, 640 };
        private static readonly string[] Icons = { "burn", "horn", "heal", "lantern", "guard", "summon" };

        private bool _large;
        private int _aside;

        public override MenuFoot Foot => MenuFoot.Quests;
        public override Way Way => Way.Fade;
        public override bool HasBack => false;
        public override string? Ground => null;

        public override IEnumerable<Element> Parts()
        {
            var chapters = Stages.Chapters(Desk);
            var scale = _large ? Large : 1;
            var height = Math.Max(2340, Top + Step * chapters.Length) * scale;
            yield return Make.Part("Sea", "art", "fill", 0, 0, 1080, 2340, e => (e.Art, e.Tint) = ("ground", "element_water"));
            yield return Make.Room("Head", "top", 0);
            // Something for the finger everywhere, also where there is only water.
            yield return Make.Part("Water", "art", "list", 0, 0, 1080, height, e => (e.Art, e.Tint, e.HitNumbers, e.Swipe) = ("ground", "element_water", new[] { 0f, 0, 1080, height }, Moved));
            Box At(int i, float x, float y, float width, float high)
            {
                var middle = (Across[i % Across.Length] + x) * scale - (scale - 1) * 540 + (_large ? -270 * _aside : 0);
                var down = (Top + Step * (chapters.Length - 1 - i) + y) * scale;
                return new Box(middle - width * scale / 2, down - high * scale / 2, width * scale, high * scale);
            }
            Element Land(string id, string tint, Box box, string art = "disc_flat") => Make.Part(id, "art", "list", box.X, box.Y, box.Width, box.Height, e => (e.Art, e.Tint) = (art, tint));
            for (var i = chapters.Length - 1; i >= 0; i--)
            {
                var name = "Land/" + chapters[i] + "/";
                yield return Land(name + "shore", "bone", At(i, 0, 30, 640, 420));
                yield return Land(name + "coast", "bone", At(i, 170, 130, 420, 300));
                yield return Land(name + "green", "element_earth", At(i, 0, 26, 600, 384));
                yield return Land(name + "south", "element_earth", At(i, 168, 128, 384, 268));
                yield return Land(name + "hill", "heal", At(i, -90, -40, 300, 170));
            }
            for (var i = chapters.Length - 1; i >= 0; i--)
            {
                var chapter = chapters[i];
                var standing = !Desk.Player.Loaded ? Standing.Closed : Stages.StandingOf(Desk, Stages.Of(Desk, chapter));
                var middle = At(i, 0, 0, 0, 0);
                if (Desk.Player.Loaded && standing == Standing.Closed)
                {
                    var cloud = "Cloud/" + chapter + "/";
                    yield return Land(cloud + "1", "paper", At(i, -180, 10, 330, 190));
                    yield return Land(cloud + "2", "paper", At(i, 180, 40, 380, 210));
                    yield return Land(cloud + "3", "paper", At(i, 20, -70, 420, 230));
                    yield return Land(cloud + "4", "paper", At(i, 60, 110, 460, 190));
                }
                yield return Make.Part(Emblem + chapter, "icon-button", "list", middle.X - 95, middle.Y - 95, 190, 190, e =>
                {
                    (e.Form, e.Icon, e.Text, e.Swipe) = ("round", Icons[i % Icons.Length], Desk.Words.Text(TextIds.Chapter, ("chapter", chapter)), Moved);
                    if (!Desk.Player.Loaded) e.State = State.Loading;
                    else if (standing == Standing.Closed) e.Tint = "off"; // a tap says why
                    else if (Stages.Flag(standing) is { } flag) (e.Flag, e.FlagTint) = (Desk.Words.Text(flag.Text), flag.Tint);
                });
                yield return Make.Part(Emblem + chapter + "/Name", "name-plate", "list", middle.X - 190, middle.Y + 104, 380, 58, e => e.Text = ChapterPage.NameOf(Desk, chapter));
            }
            yield return Make.Part("Larger", "icon-button", "over", 26, 1779, 96, 96, e => (e.Icon, e.State) = ("plus", _large ? State.Disabled : State.Normal));
            yield return Make.Part("Smaller", "icon-button", "over", 26, 1881, 96, 96, e => (e.Icon, e.State) = ("minus", _large ? State.Normal : State.Disabled));
        }

        public override void Swiped(string name, int way)
        {
            if (!_large) return;
            _aside = Math.Max(-1, Math.Min(1, _aside + way));
            Show();
        }

        public override void Tapped(string id)
        {
            if (id == "Larger" || id == "Smaller")
            {
                (_large, _aside) = (id == "Larger", 0);
                Show();
            }
            if (!id.StartsWith(Emblem, StringComparison.Ordinal) || !Desk.Player.Loaded) return;
            var chapter = int.Parse(id.Substring(Emblem.Length));
            var stages = Stages.Of(Desk, chapter).ToArray();
            if (Stages.StandingOf(Desk, stages) != Standing.Closed) Desk.Go(new ChapterPage(new Spot(chapter)));
            else ChapterPage.TellClosed(Desk, stages[0].Story!.After);
        }
    }
}
