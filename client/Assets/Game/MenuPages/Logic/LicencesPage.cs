using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Game.Menu;
using Game.UiKit;

namespace Game.MenuPages
{
    /// <summary>What others have made and the app uses, with the maker and the licence. A tap opens the whole text.</summary>
    public sealed class LicencesPage : MenuPage
    {
        /// <summary>A text file out of Resources, by its path. Set in MenuPagesFeature, by a test in the test.</summary>
        public static Func<string, string>? Read { get; set; }

        internal static string File(string path) => (Read ?? throw new InvalidOperationException("nobody said where the texts are"))(path);

        private const string Row = "Licence/";
        private const float Top = 563, About = 150;
        private Licence[] _all = Array.Empty<Licence>();

        public override string? Title => Desk.Words.Text(TextIds.Licences);

        public override Task LoadAsync()
        {
            if (_all.Length == 0) _all = Licence.All(File);
            Show();
            return Task.CompletedTask;
        }

        public override IEnumerable<Element> Parts()
        {
            yield return Make.Part("About", "panel", "list", 60, Top, 960, About, e => e.Text2 = Desk.Words.Text(TextIds.LicencesAbout));
            for (var i = 0; i < _all.Length; i++)
            {
                var one = _all[i];
                yield return Make.Part(Row + i, "list-row", "list", 60, Top + About + 20 + 166 * i, 960, 150, e => (e.Means, e.Text, e.Text2) = (one.Name, one.Name, one.By + ", " + one.Kind));
            }
        }

        public override void Tapped(string id)
        {
            if (id.StartsWith(Row, StringComparison.Ordinal)) Desk.Go(new LicencePage(_all[int.Parse(id.Substring(Row.Length), CultureInfo.InvariantCulture)]));
        }
    }

    /// <summary>The texts of one licence, a few paragraphs at a time: some are as long as a small book.</summary>
    public sealed class LicencePage : MenuPage
    {
        private const string Words = "quiet";
        private const float Top = 563, Wide = 896;
        private readonly Licence _licence;
        private IReadOnlyList<string[]> _pages = Array.Empty<string[]>();
        private int _at;

        public LicencePage(Licence licence) => _licence = licence;

        public override string? Title => Desk.Words.Text(TextIds.Licences);
        public override string? TitleCount => _pages.Count < 2 ? null : (_at + 1) + "/" + _pages.Count;

        public override Task LoadAsync()
        {
            if (_pages.Count == 0) _pages = Licence.Pages(_licence.Texts.Select(LicencesPage.File));
            Show();
            return Task.CompletedTask;
        }

        public override IEnumerable<Element> Parts()
        {
            var shown = _pages.Count == 0 ? Array.Empty<string>() : _pages[_at];
            var size = Desk.Look.Role(Words).Size;
            var highs = shown.Select(p => WordRoom.High(p, Wide, size)).ToArray();
            yield return Make.Part("Paper", "panel", "list", 60, Top, 960, 120 + highs.Sum(h => h + 24), e => e.Text = _licence.Name);
            var y = Top + 112;
            for (var i = 0; i < shown.Length; i++)
            {
                yield return Make.Text("Text/" + _at + "/" + i, "list", 92, y, Wide, highs[i], shown[i], Words, "left", true);
                y += highs[i] + 24;
            }
            if (_pages.Count < 2) yield break;
            // Earlier at the left and next at the right, together at the right edge. Where nothing is earlier there is no arrow, and "next" keeps its place.
            if (_at > 0) yield return Make.Part("Earlier", "icon-button", "over", 430, 1896, 124, 124, e => e.Icon = "before");
            yield return Make.Part(MenuFrame.Main, "main-button", "over", 570, 1892, 480, 132, e =>
            {
                e.Text = Desk.Words.Text(TextIds.NextPage);
                if (_at + 1 >= _pages.Count) e.Tint = "off";
            });
        }

        public override void Tapped(string id)
        {
            var to = id == MenuFrame.Main ? _at + 1 : id == "Earlier" ? _at - 1 : _at;
            if (to == _at || to < 0 || to >= _pages.Count) return;
            _at = to;
            Show();
            Desk.ToTop(this);
        }
    }
}
