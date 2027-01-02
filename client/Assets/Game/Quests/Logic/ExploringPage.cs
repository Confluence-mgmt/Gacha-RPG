using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;
using Element = Game.UiKit.Element;

namespace Game.Quests
{
    /// <summary>What there is beside the story, on four tabs of banners. The page keeps its tab and its place in the list while the player is away.</summary>
    public sealed class ExploringPage : MenuPage
    {
        private const string TabPrefix = "Pages/", EventPrefix = "Event/", DailyPrefix = "Daily/", GiantPrefix = "Giant/";
        private const string Events = "events", Giants = "giants", Material = "material", Training = "training";
        private const float First = 512, Step = 273;

        private static readonly string[] Tabs = { Events, Giants, Material, Training };

        /// <summary>Clouds of this sky, behind tabs and banners: how long one needs from one side to the other in milliseconds, where it was at the start as a part of that way, and its place as drawn.</summary>
        private static readonly (string Id, float Lasts, float Begins, float Y, float Width)[] Clouds = { ("Cloud/1", 70_000, .35f, -165, 620), ("Cloud/2", 52_000, .8f, 560, 760), ("Cloud/3", 61_000, .2f, 1120, 700), ("Cloud/4", 47_000, .6f, 1620, 820) };

        /// <summary>From beyond the left side to beyond the right one, on a tablet too.</summary>
        private const float CloudsFrom = -1000, CloudsWay = 2300;

        private double _passed;

        private string _tab = Events;
        private EventInfo[]? _events;
        private bool _led, _stands, _chosen;

        public override MenuFoot Foot => MenuFoot.Quests;
        public override Way Way => Way.Fade;
        public override bool HasBack => false;
        public override string? Title => Desk.Words.Text(TextIds.Exploring);
        public override string? LeadsTo => MenuFrame.LeadOr(Desk, "Raid"); // a new player has no raid yet, and always the story
        public override float MostStretch => 1.9f / Math.Max(1, Desk.Look.LetterScale); // higher ones would cut what one knows their pictures by (BannerArt.MainParts)

        public override async Task LoadAsync()
        {
            var events = await Desk.Server.Service<IShopsService>().GetEvents();
            _events = events.Events;
            // Nobody begins on an empty tab while another one has something. Once he has chosen one himself, or was led to one, it stays.
            if (!_chosen && Desk.Player.Loaded)
            {
                _chosen = true;
                if (!Has(_tab)) _tab = Tabs.FirstOrDefault(Has) ?? _tab;
            }
            Show();
            // An offer on Home leads to its own event. Once: the way back from there ends here.
            if (_led || !Stands || !(With is string id) || _events.All(e => e.Id != id)) return;
            _led = true;
            Tapped(EventPrefix + id);
        }

        /// <summary>One that is newer than the words of this app is "An event". Nobody ever reads an id.</summary>
        public static string NameOf(MenuDesk desk, EventInfo it) => desk.Words.HasName("event." + it.Id) ? desk.Words.Name("event." + it.Id) : desk.Words.Text(TextIds.EventUnknown);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            // Whoever looks for a material is led to its daily stage or giant: the page opens on the tab that has it.
            if (!_stands && Desk.Player.Loaded)
            {
                _stands = true;
                if (With is string led && Tabs.FirstOrDefault(t => Banners(t)?.Any(b => b.Id == DailyPrefix + led || b.Id == GiantPrefix + led) == true) is { } his) (_tab, _chosen) = (his, true);
            }
            foreach (var c in Clouds) yield return Cloud(c);
            for (var i = 0; i < Tabs.Length; i++)
            {
                var tab = Tabs[i];
                yield return Make.Part(TabPrefix + tab, "tab", "top", 4 + 269 * i, 376, 264, 96, e =>
                {
                    e.Text = words.Text(TextIds.Tab + tab);
                    if (tab == _tab) e.State = State.Selected;
                    var many = Banners(tab)?.Count(b => !b.IsShut) ?? 0;
                    if (many > 0) e.Mark = Written.Number(many);
                });
            }
            var banners = Banners(_tab);
            if (banners == null)
            {
                for (var i = 0; i < 5; i++) yield return Make.Part("Coming " + i, "banner-card", "list", 57, First + Step * i, 971, 234, e => (e.Text, e.State) = ("", State.Loading));
                yield break;
            }
            if (banners.Count == 0) yield return Make.Text("None", "list", 80, 745, 920, 110, words.Text(TextIds.TabNone + _tab), "number", "center", true);
            var pictures = BannerArt.Apart(banners.Select(b => b.Art));
            for (var i = 0; i < banners.Count; i++)
            {
                var (b, art) = (banners[i], pictures[i]);
                yield return Make.Part(b.Id, "banner-card", "list", 57, First + Step * i, 971, 234, e =>
                {
                    (e.Form, e.Text, e.Tag, e.Art) = ("place", b.Name, words.Text(b.Kind), art);
                    (e.Role, e.Icon, e.Text3) = (BannerArt.NameIn(b.Element), b.Hero, b.Line);
                    e.Runs = b.UntilMs > 0;
                    if (b.UntilMs > 0) e.Text2 = words.Text(TextIds.Left, ("time", Desk.Left(b.UntilMs)));
                    if (b.IsShut) (e.Tint, e.Tag) = ("off", words.Text(TextIds.Closed)); // a tap says why
                });
            }
        }

        /// <summary>It goes one way, at one pace, and comes back unseen. Nothing grows brighter or darker (R85). For a player who wants less movement it stays where it was.</summary>
        private Element Cloud((string Id, float Lasts, float Begins, float Y, float Width) c) => Make.Part(c.Id, "art", "amid", CloudsFrom + CloudsWay * (float)((c.Begins + _passed / c.Lasts) % 1), c.Y, c.Width, c.Width * 387 / 864, e => (e.Art, e.Held) = (BannerArt.Cloud, true));

        public override void Tick(float milliseconds)
        {
            if (MenuDesk.Still?.Invoke() == true) return;
            _passed += milliseconds;
            foreach (var c in Clouds) Change(Cloud(c));
        }

        public override void Tapped(string id)
        {
            if (id.StartsWith(TabPrefix, StringComparison.Ordinal))
            {
                var tab = id.Substring(TabPrefix.Length);
                _chosen = true;
                if (_tab == tab) return;
                _tab = tab;
                Desk.ToTop(this);
                Show();
            }
            else if (id.StartsWith(EventPrefix, StringComparison.Ordinal))
            {
                var it = _events!.First(e => e.Id == id.Substring(EventPrefix.Length));
                if (OffOf(it) is { } off) Desk.Open(new MessagePopUp(Desk.Words.Text(Menu.TextIds.OffTitle), off.Text, Desk.Words.Text(Menu.TextIds.Close)));
                else Desk.Go(new EventListPage(it));
            }
            else if (id.StartsWith(DailyPrefix, StringComparison.Ordinal)) Desk.Go(new DailyListPage(id.Substring(DailyPrefix.Length)));
            else if (id.StartsWith(GiantPrefix, StringComparison.Ordinal))
            {
                var stage = id.Substring(GiantPrefix.Length);
                if (!QuestPlaces.IsShut(Desk, stage)) Desk.Go(new GiantListPage(stage));
            }
        }

        /// <summary>Something on it can be entered now. A giant that is still shut is none.</summary>
        private bool Has(string tab) => Banners(tab)?.Any(b => !b.IsShut) == true;

        /// <summary>Null: the answer about them is not there yet.</summary>
        private List<Banner>? Banners(string tab)
        {
            if (!Desk.Player.Loaded) return null;
            if (tab == Events) return _events?.Select(e => new Banner(EventPrefix + e.Id, NameOf(Desk, e), TextIds.KindEvent, e.Earning ? e.EndsAtMs : e.ShopClosesAtMs, OffOf(e) != null, BannerArt.OfEvent(e.Id), ElementOf(e.Unit), BannerArt.Hero(e.Unit), Earns(e))).ToList();
            if (tab == Giants) return Stages.Giants(Desk).Select(s => new Banner(GiantPrefix + s.Id, Stages.Name(Desk, s.Id), TextIds.KindGiant, 0, Stages.WhyNot(Desk, s) != null, BannerArt.OfGiant(Stages.ElementOfGiant(Desk, s)), Stages.ElementOfGiant(Desk, s), null, Gives("giant"))).ToList();
            var progress = Desk.Player.Progress;
            return progress.Daily.Where(d => IsTraining(d) == (tab == Training)).GroupBy(d => Stages.KindOf(d.Id))
                .Select(g => new Banner(DailyPrefix + g.Key, Stages.KindName(Desk, g.Key, g.First().Id), TextIds.KindDaily, g.First().Element == null ? 0 : progress.DailyEndsAtMs, false, BannerArt.OfDaily(g.Key), BannerArt.ElementIn(g.Key), BannerArt.HeroOfDaily(g.Key), Gives(g.Key))).ToList();
        }

        /// <summary>What a stage is fought for, by its id or its kind. Null: nobody has words for it.</summary>
        private string? Gives(string kind) => Things.Words(Desk.Words, TextIds.Gives, kind);

        /// <summary>Null when this app has no name for it yet, or when only its shop is still open.</summary>
        private string? Earns(EventInfo it) => it.Earning && it.Stages.Length > 0 ? Desk.Words.Text(TextIds.EventStages) : it.Earning && it.CurrencyPerEnergy > 0 && Desk.Words.HasName("item." + it.Currency) ? Desk.Words.Text(TextIds.EarnShort, ("thing", Things.Name(Desk.Words, it.Currency))) : null;

        private string? ElementOf(string? unit) => string.IsNullOrEmpty(unit) ? null : Things.ElementOf(Desk.Config, unit!);

        /// <summary>What makes units stronger or fills the purse is training: XP and gold. The rest is material.</summary>
        private bool IsTraining(DailyStageInfo stage)
        {
            var row = Stages.Row(Desk, stage.Id);
            if (stage.Element != null || row == null) return false;
            var gets = row.Drops.SelectMany(d => Desk.Config.Tables.DropTable.FindById(d).Entries).Select(e => e.Reward).ToArray();
            return gets.All(r => r.Kind == RewardKind.Nothing || r.Kind == RewardKind.Currency || r.Id!.StartsWith("xp_", StringComparison.Ordinal));
        }

        private SwitchedOff? OffOf(EventInfo it) => Desk.Player.Switches.Off.FirstOrDefault(o => o.Kind == SwitchKinds.Event && o.Name == it.Id);

        private readonly struct Banner
        {
            public Banner(string id, string name, string kind, long untilMs, bool isShut, string art, string? element, string? hero, string? line) =>
                (Id, Name, Kind, UntilMs, IsShut, Art, Element, Hero, Line) = (id, name, kind, untilMs, isShut, art, element, hero, line);

            public string Id { get; }
            public string Name { get; }
            public string Kind { get; }
            public long UntilMs { get; }
            public bool IsShut { get; }
            public string Art { get; }
            public string? Element { get; }
            public string? Hero { get; }
            public string? Line { get; }
        }
    }
}
