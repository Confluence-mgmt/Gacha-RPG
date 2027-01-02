using System;
using System.Collections.Generic;
using System.Linq;
using Game.Menu;
using Game.UiKit;

namespace Game.Quests
{
    /// <summary>
    /// The world: an emblem with its number and place for each chapter of the config, the newest furthest up, clouds over what is not
    /// open. A finger moves it up and down; when it is large, a swipe moves it aside. Each chapter has the island of its story (docs/CAMPAIGN.md); from the fourth on they come again until theirs are painted.
    /// </summary>
    public sealed class MapPage : MenuPage
    {
        private const string Emblem = "Chapter/", Moved = "Map";
        private const float Large = 1.5f, Step = 620, Top = 430;

        /// <summary>Where the emblems stand from left to right, one chapter after the other.</summary>
        private static readonly float[] Across = { 400, 690, 420, 650 };
        private static readonly string[] Icons = { "element_fire", "element_water", "element_earth", "element_light", "element_dark" };
        private static readonly string[] Lands = { "land", "land2", "land3" };

        private bool _large;
        private int _aside;

        /// <summary>A swipe lets it glide there, as the map of the recording does in every direction.</summary>
        private const float Glide = 300;
        private float _from, _gone = Glide;

        /// <summary>How far aside it is now: quick at first, and with a soft end.</summary>
        private float Aside => _aside + (_from - _aside) * (float)Math.Pow(1 - _gone / Glide, 3);

        public override MenuFoot Foot => MenuFoot.Quests;
        public override Way Way => Way.Fade;
        public override bool HasBack => false;
        public override string? Ground => null;

        public override IEnumerable<Element> Parts()
        {
            var chapters = Stages.Chapters(Desk);
            var scale = _large ? Large : 1;
            var height = Math.Max(2340, Top + Step * chapters.Length) * scale;
            yield return Make.Part("Sea", "art", "fill", 0, 0, 1080, 2340, e => (e.Art, e.Form) = ("sea", "cover"));
            yield return Make.Room("Head", "top", 0);
            // Something for the finger everywhere, also where there is no island. The clouds below stand still: a picture that moves along would end at the edges of a tablet.
            yield return Make.Part("Water", "art", "list", 0, 0, 1080, height, e => (e.Art, e.HitNumbers, e.Swipe) = ("clear", new[] { 0f, 0, 1080, height }, Moved));
            Box At(int i, float x, float y, float width, float high)
            {
                var middle = (Across[i % Across.Length] + x) * scale - (scale - 1) * 540 + (_large ? -270 * Aside : 0);
                var down = (Top + Step * (chapters.Length - 1 - i) + y) * scale;
                return new Box(middle - width * scale / 2, down - high * scale / 2, width * scale, high * scale);
            }
            Element Picture(string id, string art, Box box) => Make.Part(id, "art", "list", box.X, box.Y, box.Width, box.Height, e => e.Art = art);
            for (var i = chapters.Length - 1; i >= 0; i--)
            {
                yield return Picture("Land/" + chapters[i], Lands[i % Lands.Length], At(i, 0, -33, 760, 546));
            }
            for (var i = chapters.Length - 1; i >= 0; i--)
            {
                var chapter = chapters[i];
                var standing = !Desk.Player.Loaded ? Standing.Closed : Stages.StandingOf(Desk, Stages.Of(Desk, chapter));
                var middle = At(i, 0, 0, 0, 0);
                if (Desk.Player.Loaded && standing == Standing.Closed)
                {
                    var cloud = "Cloud/" + chapter + "/";
                    yield return Picture(cloud + "1", "cloud", At(i, -170, 60, 480, 260));
                    yield return Picture(cloud + "2", "cloud", At(i, 190, 90, 520, 282));
                    yield return Picture(cloud + "3", "cloud", At(i, 10, -150, 640, 347));
                    yield return Picture(cloud + "4", "cloud", At(i, 40, 190, 440, 238));
                }
                yield return Make.Part(Emblem + chapter, "icon-button", "list", middle.X - 95, middle.Y - 95, 190, 190, e =>
                {
                    (e.Means, e.Form, e.Icon, e.Text, e.Swipe) = (chapter.ToString(), "round", Icons[i % Icons.Length], Desk.Words.Text(TextIds.Chapter, ("chapter", chapter)), Moved);
                    if (!Desk.Player.Loaded) e.State = State.Loading;
                    else if (standing == Standing.Closed) e.Tint = "off"; // a tap says why
                    else if (Stages.Flag(standing) is { } flag) (e.Flag, e.FlagTint) = (Desk.Words.Text(flag.Text), flag.Tint);
                });
                yield return Make.Part(Emblem + chapter + "/Name", "name-plate", "list", middle.X - 190, middle.Y + 104, 380, 58, e => e.Text = ChapterPage.NameOf(Desk, chapter));
            }
            // A finger needs 124, so they share the room between them and reach further outwards. The lock stands over the edge.
            yield return Make.Part("Larger", "icon-button", "over", 26, 1775, 96, 96, e => (e.Icon, e.State, e.HitNumbers) = ("plus", _large ? State.Disabled : State.Normal, new[] { 12f, 1754, 124, 124 }));
            yield return Make.Part("Smaller", "icon-button", "over", 26, 1885, 96, 96, e => (e.Icon, e.State, e.HitNumbers) = ("minus", _large ? State.Normal : State.Disabled, new[] { 12f, 1878, 124, 124 }));
        }

        public override void Swiped(string name, int way)
        {
            if (!_large) return;
            var to = Math.Max(-1, Math.Min(1, _aside + way));
            if (to == _aside) return;
            (_from, _aside, _gone) = (Aside, to, 0); // from where it is, also in the middle of the way
        }

        /// <summary>Only what lies on the water moves, and nothing is built for it.</summary>
        public override void Tick(float milliseconds)
        {
            if (_gone >= Glide) return;
            _gone = Math.Min(Glide, _gone + milliseconds);
            foreach (var part in Parts().Where(p => p.At == Placing.List)) Change(part);
        }

        public override void Tapped(string id)
        {
            if (id == "Larger" || id == "Smaller")
            {
                (_large, _aside, _gone) = (id == "Larger", 0, Glide);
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
