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
            for (var i = 0; i < (_banners?.Length ?? 3); i++)
            {
                var first = i == 0;
                float x = first ? 60 : 32, y = first ? 595 : 1110 + 325 * (i - 1);
                var info = _banners?[i];
                yield return Make.Part(info == null ? "Coming " + i : Card + info.Id, "banner-card", "list", x, y, first ? 968 : 1016, first ? 440 : 255, e =>
                {
                    if (info == null)
                    {
                        (e.Text, e.State) = ("", State.Loading);
                        return;
                    }
                    (e.Text, e.Tag, e.Art) = (Say.Banner(Desk, info), Say.Kind(Desk, info.Kind), "stage_gate");
                    if (Say.IsOver(Desk, info)) e.State = State.Disabled;
                    if (info.Choice.Ready) e.Flag = words.Text(TextIds.Choose);
                });
                // The end stands over the right corner of its picture, on the edge of the smaller ones, as in the reference.
                yield return Make.Text("Ends/" + (info?.Id ?? "Coming " + i), "list", 440, first ? y - 46 : y - 26, first ? 588 : 608, 44, info == null ? null : Say.Ends(Desk, info), "label", "right");
                if (info?.Featured is { } id && Things.IsUnit(id))
                {
                    // He stands before the portal that is painted at the right of the card: a large one whole, a small one as a face.
                    var (wide, high) = first ? (270f, 405f) : (180f, 180f);
                    yield return Make.Part("Figure/" + info.Id, "art", "list", x + (first ? 760 : 795) - wide / 2, y + 12, wide, high, e => e.Art = first ? Things.Figure(id) : Things.Face(id));
                }
            }
        }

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
