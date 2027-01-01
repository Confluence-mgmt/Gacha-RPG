using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.Pass
{
    /// <summary>
    /// The pass: where the player stands, the next prize in large, and the steps with the free reward at the left and the paid one at the right, five on a page.
    /// It opens on the page where something happens. Nothing here sells the paid row: it can be seen, and a tap says so.
    /// </summary>
    public sealed class PassPage : MenuPage
    {
        public const int OnAPage = 5;

        private const string FreeCell = "Free/", PaidCell = "Paid/", ClaimOne = "Claim/", Before = "Before", Next = "Next", Turn = "Steps", How = "How", ToMissions = "ToMissions", PaidHead = "PaidHead", PaidInfo = "PaidInfo", Waits = "Waits";

        /// <summary>The left edges of the two cells of a row, and the way between them.</summary>
        private const float CellWide = 424, FreeX = 24, PaidX = 632, Middle = 540;

        private const float HeadStarts = 496, HeadsHigh = 84, Gap = 8, HeroWide = 462, HeroHigh = 420;

        /// <summary>So that all five steps of a page are seen at once, also on a low phone.</summary>
        private float RowStep => Desk.IsLow ? 159 : 176;
        private float RowHigh => RowStep - Gap;
        private float PictureHigh => Desk.IsLow ? 220 : 366;

        private readonly PassWatch _watch;
        private int? _page;

        public PassPage(PassWatch watch) => _watch = watch;

        private PassSeasonInfo? Season => _watch.Info?.Season;
        private int Reached => Season is { } s ? Math.Min(s.Steps.Length, s.Points / Math.Max(1, s.PointsPerStep)) : 0;
        private float HeadEnds => HeadStarts + PictureHigh + Gap + HeadsHigh + Gap;
        private int Pages => Season is { } s ? (s.Steps.Length + OnAPage - 1) / OnAPage : 0;

        /// <summary>The page with the first reward that waits, else the one with the step that comes next.</summary>
        private int Page
        {
            get
            {
                if (_page is { } chosen) return Math.Min(chosen, Math.Max(0, Pages - 1));
                var ready = Array.FindIndex(Season!.Steps, s => s.FreeState == PassRewardState.Ready || s.PaidState == PassRewardState.Ready);
                return (ready >= 0 ? ready : Math.Min(Reached, Season.Steps.Length - 1)) / OnAPage;
            }
        }

        public override string? Title => Desk.Words.Text(TextIds.Title);
        public override string? Ground => BannerArt.Quiet;

        /// <summary>The five steps of a page end with a whole row, and that one is to be read.</summary>
        public override float SoftAtRest => 8;
        public override string? Main => _watch.Ready > 0 ? Desk.Words.Text(TextIds.ClaimAll) : null;

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part(ToMissions, "second-button", "top", 690, 375, 260, 104, e => (e.Text, e.Tint) = (words.Text(TextIds.Missions), "heal"));
            var info = _watch.Info;
            if (info == null)
            {
                for (var i = 0; i < OnAPage; i++) yield return Make.Part("Coming " + i, "list-row", "list", 24, 560 + RowStep * i, 1032, RowHigh, e => (e.Text, e.State) = ("", State.Loading));
                yield break;
            }
            if (info.Season is { } season)
            {
                yield return Make.Part(How, "icon-button", "top", 962, 375, 104, 104, e => e.Icon = "info");
                foreach (var e in Head(season)) yield return e;
            }
            else
                foreach (var e in Scene(words.Text(TextIds.None), info.NextStartsAtMs == 0 ? words.Text(TextIds.NoneAbout) : words.Text(TextIds.NextBegins, ("time", Desk.Left(info.NextStartsAtMs)))))
                    yield return e;
            var y = info.Season == null ? HeadStarts + PictureHigh + 2 * Gap : HeadEnds;
            if (info.Earlier.Length > 0)
            {
                yield return Make.Part(Waits, "list-row", "list", 24, y, 1032, RowHigh, e =>
                    (e.Form, e.Tint, e.Icon, e.Text, e.Text2) = ("still", "heal", Things.Icon(info.Earlier[0].Item), words.Text(TextIds.Earlier), Named(info.Earlier)));
                y += RowStep;
            }
            if (info.Season != null)
                for (var i = Page * OnAPage; i < Math.Min(info.Season.Steps.Length, (Page + 1) * OnAPage); i++, y += RowStep)
                    foreach (var e in Row(info.Season, i, y)) yield return e;
            yield return Make.Room("Above", "bottom", 1892 - 8); // no row lies under Back and Claim all
        }

        /// <summary>The picture of the season with who waits there, and one line of words or what the page puts on it.</summary>
        private IEnumerable<Element> Scene(string name, string? about = null)
        {
            var (y, high) = (HeadStarts, PictureHigh);
            yield return Make.Part("Season", "banner-card", "top", 8, y, 1064, high, e => (e.Form, e.Art, e.Held) = ("place", "stage_gate", true));
            var tall = high - 12;
            yield return Make.Part("Season/Hero", "art", "top", 826 - tall * HeroWide / HeroHigh, y + 6, tall * HeroWide / HeroHigh, tall, e => (e.Art, e.Held) = (BannerArt.Hero("u05"), true));
            yield return Make.Text("Season/Name", "top", 32, y + 10, 470, 62, name, "section");
            if (about != null) yield return Make.Text("Season/About", "top", 32, y + 84, 440, 100, about, "label", "left", true);
        }

        /// <summary>The season with its time, the step one is on, the next prize, and the heads of the two columns.</summary>
        private IEnumerable<Element> Head(PassSeasonInfo season)
        {
            var words = Desk.Words;
            var name = words.HasText(TextIds.Season + "." + season.Id) ? words.Text(TextIds.Season + "." + season.Id) : words.Text(TextIds.Season);
            foreach (var e in Scene(name)) yield return e;
            var y = HeadStarts;
            var (reached, steps) = (Reached, season.Steps.Length);
            var (done, all) = (season.Points - reached * season.PointsPerStep, reached >= steps);
            // A low phone has the same things, closer together.
            var (flag, plate, points) = Desk.IsLow ? (new Box(196, y + 74, 216, 50), new Box(24, y + 74, 156, 134), y + 130) : (new Box(32, y + 84, 216, 54), new Box(28, y + 166, 172, 176), y + 190);
            // How long it lasts, in the quiet blue: it is there to plan with, not to push.
            yield return Make.Part("Left", "timer-flag", "top", flag.X, flag.Y, flag.Width, flag.Height, e => (e.Text, e.Tint) = (words.Text(TextIds.Left, ("time", Desk.Left(season.EndsAtMs))), "button"));
            yield return Make.Part("Now/Plate", "name-plate", "top", plate.X, plate.Y, plate.Width, plate.Height, e => e.Tint = "chosen");
            yield return Make.Text("Now/Step", "top", plate.X + 8, plate.Y + plate.Height / 2 - 58, plate.Width - 16, 42, words.Text(TextIds.YourStep), "label", "center");
            yield return Make.Text("Now/Number", "top", plate.X + 8, plate.Y + plate.Height / 2 - 20, plate.Width - 16, 78, Written.Number(reached), "title", "center");
            yield return Make.Text("Now/Points", "top", plate.Right + 16, points, 300, 46, all ? words.Text(TextIds.AllReached) : words.Text(TextIds.ToNext, ("done", done), ("goal", season.PointsPerStep), ("step", reached + 1)), "label");
            yield return Make.Part("Now/Bar", "progress-bar", "top", plate.Right + 16, points + 52, 280, 28, e => e.Value = all ? 1 : (float)done / season.PointsPerStep);

            var prize = Prize(season);
            var gift = season.Steps[prize].Free;
            var (top, tall) = (y + 14, PictureHigh - 28);
            var picture = Math.Min(200, tall - 126);
            yield return Make.Part("Prize", "panel", "top", 826, top, 230, tall);
            yield return Make.Text("Prize/Next", "top", 834, top + 8, 214, 42, words.Text(all ? TextIds.LastPrize : TextIds.NextPrize), "label", "center");
            yield return Make.Part("Prize/Thing", "art", "top", 941 - picture / 2, top + 50 + (tall - 126 - picture) / 2, picture, picture, e => e.Art = "icon_" + Things.Icon(gift.Item));
            yield return Make.Text("Prize/Count", "top", 834, top + tall - 78, 214, 40, Named(gift), "small", "center");
            yield return Make.Text("Prize/Step", "top", 834, top + tall - 42, 214, 36, words.Text(TextIds.Step, ("step", prize + 1)), "smallQuiet", "center");

            y += PictureHigh + Gap;
            yield return Make.Part("FreeHead", "name-plate", "top", FreeX, y + 4, 310, 76, e => (e.Text, e.Role) = (words.Text(TextIds.Free), "section"));
            // The arrows stand beside what they turn.
            yield return Make.Part(Before, "icon-button", "top", 348, y, 84, 84, e => (e.Icon, e.Tint) = ("before", Page > 0 ? null : "off"));
            yield return Make.Text("Pages", "top", 440, y + 16, 200, 52, words.Text(TextIds.Pages, ("from", Page * OnAPage + 1), ("to", Math.Min(steps, (Page + 1) * OnAPage))), "label", "center");
            yield return Make.Part(Next, "icon-button", "top", 648, y, 84, 84, e => (e.Icon, e.Tint) = ("next", Page < Pages - 1 ? null : "off"));
            yield return Make.Part(PaidHead, "name-plate", "top", 746, y + 4, 310, 76, e => (e.Text, e.Role) = (season.HasPaidRow ? words.Text(TextIds.Paid) : null, "section"));
            if (season.HasPaidRow) yield break;
            yield return Make.Part(PaidHead + "/Lock", "art", "top", 766, y + 16, 52, 52, e => e.Art = "icon_lock");
            yield return Make.Text(PaidHead + "/Name", "top", 824, y + 5, 160, 40, words.Text(TextIds.Paid), "number", "center");
            yield return Make.Text(PaidHead + "/Why", "top", 824, y + 40, 160, 32, words.Text(TextIds.NotForSale), "small", "center");
            yield return Make.Part(PaidInfo, "art", "top", 986, y + 18, 48, 48, e => (e.Art, e.HitNumbers) = ("icon_info", new[] { 746, y + 1, 310, 82 }));
        }

        private string Named(ItemCount gift) => Desk.Words.Text(TextIds.Thing, ("name", Things.Name(Desk.Words, gift.Item)), ("count", Written.Number(gift.Count)));

        /// <summary>The first two by name, and how many more.</summary>
        private string Named(ItemCount[] gifts)
        {
            var named = string.Join(", ", gifts.Take(2).Select(Named));
            return gifts.Length > 2 ? Desk.Words.Text(TextIds.ThingsMore, ("things", named), ("count", gifts.Length - 2)) : named;
        }

        /// <summary>The next crystals of the free row, or when none are ahead the next thing there. When everything is reached: the last one.</summary>
        private static int Prize(PassSeasonInfo season)
        {
            var ahead = Enumerable.Range(0, season.Steps.Length).Where(i => season.Steps[i].FreeState == PassRewardState.Ahead).ToArray();
            return ahead.Where(i => season.Steps[i].Free.Item == "crystals").Concat(ahead).DefaultIfEmpty(season.Steps.Length - 1).First();
        }

        private IEnumerable<Element> Row(PassSeasonInfo season, int index, float y)
        {
            var (step, number, reached) = (season.Steps[index], index + 1, index < Reached);
            // The way from step to step, lit as far as the player is.
            yield return Make.Part("Way/" + number, "art", "list", Middle - 7, y - (RowStep - RowHigh), 14, RowStep, e => (e.Art, e.Tint) = ("ground", reached ? "progress" : "well"));
            yield return Make.Part("Number/" + number, "name-plate", "list", Middle - 62, y + RowHigh / 2 - 40, 124, 80, e => (e.Text, e.Role, e.Tint) = (Written.Number(number), "number", reached ? "chosen" : "well"));
            foreach (var e in Cell(FreeCell, number, FreeX, y, step.Free, step.FreeState)) yield return e;
            foreach (var e in Cell(PaidCell, number, PaidX, y, step.Paid, step.PaidState)) yield return e;
        }

        /// <summary>The thing with how many at its foot, its name, and below that what is with it: its button, that it was taken, or a lock.</summary>
        private IEnumerable<Element> Cell(string row, int number, float x, float y, ItemCount gift, PassRewardState state)
        {
            var words = Desk.Words;
            var id = row + number;
            var (size, second) = (RowHigh - 40, y + RowHigh - 100);
            yield return Make.Part(id, "list-row", "list", x, y, CellWide, RowHigh, e =>
                (e.Form, e.Swipe, e.Tint) = ("still", Turn, state == PassRewardState.Ready ? "heal" : state == PassRewardState.Taken ? "off" : "panel"));
            yield return Make.Part(id + "/Thing", "art", "list", x + 76 - size / 2, y + 10, size, size, e =>
            {
                e.Art = "icon_" + Things.Icon(gift.Item);
                if (Things.Tint(gift.Item) is var tint && tint.StartsWith("element_", StringComparison.Ordinal)) e.Tint = tint;
            });
            yield return Make.Text(id + "/Count", "list", x + 8, y + RowHigh - 52, 138, 46, words.Text(TextIds.Count, ("count", Written.Number(gift.Count))), "number", "center");
            yield return Make.Text(id + "/Name", "list", x + 154, state == PassRewardState.Ahead ? y + RowHigh / 2 - 22 : y + 10, 256, 44, Things.Name(words, gift.Item), "label");
            if (state == PassRewardState.Ready) yield return Make.Part(ClaimOne + id, "main-button", "list", x + 154, second, 254, 92, e => e.Text = words.Text(TextIds.Claim));
            if (state == PassRewardState.Taken)
            {
                yield return Make.Part(id + "/Sign", "art", "list", x + 154, second + 16, 60, 60, e => e.Art = "icon_tick");
                yield return Make.Text(id + "/Taken", "list", x + 224, second + 22, 186, 48, words.Text(TextIds.Taken), "quiet");
            }
            if (state == PassRewardState.Closed) yield return Make.Part(id + "/Sign", "art", "list", x + 154, second + 18, 56, 56, e => e.Art = "icon_lock");
        }

        public override async Task LoadAsync()
        {
            _watch.Take(Desk, await Desk.Server.Service<IPassService>().GetPass());
            Show();
        }

        public override void Swiped(string name, int way) => TurnPage(way);

        public override void Tapped(string id)
        {
            var words = Desk.Words;
            if (id == Before || id == Next) TurnPage(id == Next ? 1 : -1);
            else if (id == ToMissions) Desk.Go(PassPlaces.Missions);
            else if (id == How && Season is { } s)
                Desk.Open(new MessagePopUp(words.Text(TextIds.HowTitle), words.Text(TextIds.How, ("daily", s.PointsDaily), ("weekly", s.PointsWeekly), ("once", s.PointsOnce)), words.Text(Menu.TextIds.Close)));
            else if (id == PaidInfo) Desk.Open(new MessagePopUp(words.Text(TextIds.PaidTitle), words.Text(TextIds.PaidAbout), words.Text(Menu.TextIds.Close)));
            else if (id == MenuFrame.Main)
                _ = Desk.ChangeAsync(new ClaimAllPassRewardsRequest { RequestId = Guid.NewGuid() }, (server, r) => server.Service<IPassService>().ClaimAllPassRewards(r), reply => Got(reply, ReadyHere()), Refused);
            else if (id.StartsWith(ClaimOne, StringComparison.Ordinal) && Season is { } season && id.Substring(ClaimOne.Length) is var cell && int.TryParse(cell.Substring(cell.IndexOf('/') + 1), out var step))
                _ = Desk.ChangeAsync(new ClaimPassRewardRequest { RequestId = Guid.NewGuid(), Season = season.Id, Step = step, Paid = cell.StartsWith(PaidCell, StringComparison.Ordinal) },
                    (server, r) => server.Service<IPassService>().ClaimPassReward(r), reply => Got(reply, new[] { cell }), Refused);
        }

        private string[] ReadyHere() => Season == null ? new[] { Waits } : Enumerable.Range(Page * OnAPage, OnAPage).Where(i => i < Season.Steps.Length)
            .SelectMany(i => new[] { (Id: FreeCell + (i + 1), State: Season.Steps[i].FreeState), (Id: PaidCell + (i + 1), State: Season.Steps[i].PaidState) })
            .Where(c => c.State == PassRewardState.Ready).Select(c => c.Id).Append(Waits).ToArray();

        /// <summary>The page stays where the player is: what he took is seen there.</summary>
        private void Got(PassReply reply, string[] from)
        {
            if (Season != null) _page = Page;
            Desk.Fly(reply.Received, from);
            Desk.Player.Take(reply.Received);
            _watch.Take(Desk, reply.Now);
            Show();
        }

        /// <summary>Another phone was quicker, or the season is over: what is shown here is old. The frame says why.</summary>
        private bool Refused(Grpc.Core.RpcException fault)
        {
            Desk.Load(this);
            return false;
        }

        private void TurnPage(int way)
        {
            if (Season == null) return;
            var to = Page + way;
            if (to < 0 || to >= Pages) return;
            _page = to;
            Desk.ToTop(this);
            Show();
        }
    }
}
