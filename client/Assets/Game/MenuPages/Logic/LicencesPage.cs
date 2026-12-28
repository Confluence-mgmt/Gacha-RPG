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

        /// <summary>The list ends here, over Back and the main button.</summary>
        private const float AboveBack = 1880;

        /// <summary>Nothing that is read or tapped lies under Back, and a line shows where the list ends.</summary>
        internal static IEnumerable<Element> EndOfList()
        {
            // Darker step by step, so that a row cut in two looks like one that goes on.
            for (var i = 0; i < 5; i++) yield return Make.Part("Fade/" + i, "art", "over", 60, AboveBack - 45 + 9 * i, 960, 45 - 9 * i, e => (e.Art, e.Tint) = ("bone", "scrim"));
            yield return Make.Part("Above", "art", "bottom", 60, AboveBack, 960, 4, e => (e.Art, e.Tint) = ("line", "edge"));
        }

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
                yield return Make.Part(Row + i, "list-row", "list", 60, Top + About + 20 + 166 * i, 960, 150, e => (e.Icon, e.Text, e.Text2) = (SignOf(one), one.Name, one.By + ", " + one.Kind));
            }
            foreach (var e in EndOfList()) yield return e;
        }

        /// <summary>Letters to read, or a part of the machine.</summary>
        private static string SignOf(Licence one) => one.Covers[0].StartsWith("font:", StringComparison.Ordinal) ? "book" : "chest";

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
        public override string? Main => _pages.Count < 2 ? null : Desk.Words.Text(TextIds.NextPage);
        public override bool MainReady => _at + 1 < _pages.Count;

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
            foreach (var e in LicencesPage.EndOfList()) yield return e;
            if (_pages.Count > 1) yield return Make.Part("Earlier", "icon-button", "over", 850, 1896, 124, 124, e =>
            {
                e.Icon = "before";
                if (_at == 0) e.State = State.Disabled;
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
