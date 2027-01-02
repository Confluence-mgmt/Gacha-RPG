using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.App;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.SummonScreens
{
    /// <summary>
    /// All banners that are open, one below the other, the first one twice as high, each with its end above it. Measures:
    /// docs/REFERENCE_TOUR.md, "Summon"; README.md has where they were read.
    /// </summary>
    public sealed class SummonPage : MenuPage
    {
        private const string Card = "Banner/";
        private readonly PullMemory _memory;
        private BannerInfo[]? _banners;

        /// <summary>A pull from before waits until nothing is in front.</summary>
        private bool _later;
        private bool _led;

        /// <summary>The ends that the server was asked about when they came.</summary>
        private readonly HashSet<(string, long)> _asked = new HashSet<(string, long)>();

        public SummonPage(PullMemory memory) => _memory = memory;

        public override string? Title => Desk.Words.Text(TextIds.Title);
        public override float MostStretch => 1; // it uses the room itself
        public override string? Ground => BrightGround;
        public override Track? Music => Track.Summon;

        /// <summary>The tabs lead away from here, as in the recording.</summary>
        public override bool HasBack => false;

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            if (_banners is { Length: 0 })
            {
                yield return Make.Part("None", "empty-state", "list", 60, 640, 960, 460, e => (e.Icon, e.Text, e.Text2) = ("summon", words.Text(TextIds.NoneTitle), words.Text(TextIds.None)));
                yield break;
            }
            var pictures = Pictures(Desk, _banners ?? Array.Empty<BannerInfo>());
            for (var i = 0; i < (_banners?.Length ?? 3); i++)
            {
                var first = i == 0;
                float x = first ? 60 : 32, y = first ? 595 : 1110 + 325 * (i - 1), width = first ? 968 : 1016, height = first ? 440 : 255;
                var info = _banners?[i];
                var hero = info?.Featured is { } id && Things.IsUnit(id) ? id : null;
                yield return Make.Part(info == null ? "Coming " + i : Card + info.Id, "banner-card", "list", x, y, width, height, e =>
                {
                    if (info == null)
                    {
                        (e.Text, e.State) = ("", State.Loading);
                        return;
                    }
                    // He stands before it, cut out at the hip, larger than the card is high. What the next summon can bring stands right below his name.
                    (e.Form, e.Text, e.Tag, e.Art, e.Icon) = ("place", Say.Banner(Desk, info), Say.Kind(Desk, info.Kind), pictures[i], BannerArt.Hero(hero));
                    e.Role = BannerArt.NameIn(hero == null ? null : Things.ElementOf(Desk.Config, hero));
                    if (!Say.IsOver(Desk, info)) e.Text3 = Say.OnTheCard(Desk, info);
                    if (Say.IsOver(Desk, info)) e.State = State.Disabled;
                    if (info.Choice.Ready) e.Flag = words.Text(TextIds.Choose);
                });
                // Somebody whose painting cannot be cut out is there with head and shoulders.
                if (hero != null && BannerArt.Hero(hero) == null)
                    yield return Make.Part("Figure/" + info!.Id, "art", "list", x + width - height - 30, y + 14, height - 28, height - 28, e => e.Art = Things.Bust(hero));
                // The end stands over the right corner of its picture, on the edge of the smaller ones, as in the reference.
                yield return Make.Text("Ends/" + (info?.Id ?? "Coming " + i), "list", 440, first ? y - 46 : y - 26, first ? 588 : 608, 44, info == null ? null : Say.Ends(Desk, info), "label", "right");
            }
        }

        /// <summary>
        /// One picture for each banner, and never the same twice: behind a hero the place of his element, the portal for the one that is always there, weapons for equipment. Where two want the
        /// same, the later one gets another of our places.
        /// </summary>
        public static string[] Pictures(MenuDesk desk, IReadOnlyList<BannerInfo> banners)
        {
            var used = new HashSet<string>(StringComparer.Ordinal);
            return banners.Select(b => new[] { Wants(desk, b) }.Concat(Others).First(used.Add)).ToArray();
        }

        private static string Wants(MenuDesk desk, BannerInfo info) =>
            info.Kind == SummonKind.Equipment ? BannerArt.OfDaily("d_gear") : info.Featured is { } id && Things.IsUnit(id) ? BannerArt.OfDaily("d_evolve_" + Things.ElementOf(desk.Config, id)) : "stage_gate";

        /// <summary>Places without anybody in them.</summary>
        private static readonly string[] Others = new[] { BannerArt.Sky, BannerArt.Event }.Concat(from chapter in Enumerable.Range(1, 3) from place in Enumerable.Range(1, 5) select BannerArt.OfPlace(chapter, place)).ToArray();

        public override async Task LoadAsync()
        {
            var reply = await Desk.Server.Service<ISummonService>().GetBanners();
            _banners = reply.Banners;
            Show();
            if (await PullsBefore.ShowAsync(this, Desk, _memory)) _later = true;
            // An offer on Home leads to its own banner. Once: the way back from there ends here.
            else if (!_led && Desk.PopUp == null && Stands && _banners.FirstOrDefault(b => b.Id == With as string) is { } led)
            {
                _led = true;
                Desk.Go(new BannerView(_memory, led));
            }
        }

        public override void Tapped(string id)
        {
            if (id.StartsWith(Card, StringComparison.Ordinal) && _banners?.FirstOrDefault(b => b.Id == id.Substring(Card.Length)) is { } info) Desk.Go(new BannerView(_memory, info));
        }

        /// <summary>A banner may end while the player looks at it. Then the server is asked once what there is now.</summary>
        public override void Tick(float milliseconds)
        {
            if (_later && Desk.PopUp == null && !Desk.Busy && Stands)
            {
                _later = false;
                Desk.Load(this);
            }
            var ended = false;
            foreach (var b in _banners ?? Array.Empty<BannerInfo>())
                if (Say.IsOver(Desk, b) && _asked.Add((b.Id, b.EndsAtMs))) ended = true;
            if (!ended) return;
            Show();
            Desk.Load(this);
        }
    }
}
