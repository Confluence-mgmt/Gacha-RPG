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

        /// <summary>A row, and the left edges of its two cells.</summary>
        private const float RowHigh = 166, RowStep = 176, CellWide = 424, FreeX = 24, PaidX = 632, Middle = 540;

        /// <summary>The picture of the season, the plate with the step one is on, and the heads of the columns. A low phone has no room for the picture.</summary>
        private const float HeadStarts = 496, PictureHigh = 176, NowHigh = 182, HeadsHigh = 84, Gap = 8;

        private readonly PassWatch _watch;
        private int? _page;

        public PassPage(PassWatch watch) => _watch = watch;

        private PassSeasonInfo? Season => _watch.Info?.Season;
        private int Reached => Season is { } s ? Math.Min(s.Steps.Length, s.Points / Math.Max(1, s.PointsPerStep)) : 0;
        private float HeadEnds => HeadStarts + (Desk.IsLow ? 0 : PictureHigh + Gap) + NowHigh + Gap + HeadsHigh + Gap;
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
        public override string? Main => _watch.Ready > 0 ? Desk.Words.Text(TextIds.ClaimAll) : null;

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part(ToMissions, "second-button", "top", 690, 375, 260, 104, e => (e.Text, e.Tint) = (words.Text(TextIds.Missions), "heal"));
            var info = _watch.Info;
            if (info == null)
            {
                for (var i = 0; i < OnAPage; i++) yield return Make.Part("Coming " + i, "list-row", "list", 24, 930 + RowStep * i, 1032, RowHigh, e => (e.Text, e.State) = ("", State.Loading));
                yield break;
            }
            var y = 560f;
            if (info.Season is { } season)
            {
                yield return Make.Part(How, "icon-button", "top", 962, 375, 104, 104, e => e.Icon = "info");
                foreach (var e in Head(season)) yield return e;
                y = HeadEnds;
            }
            if (info.Earlier.Length > 0)
            {
                yield return Make.Part(Waits, "list-row", "list", 24, y, 1032, RowHigh, e =>
                    (e.Form, e.Tint, e.Icon, e.Text, e.Text2) = ("still", "heal", Things.Icon(info.Earlier[0].Item), words.Text(TextIds.Earlier), words.Text(TextIds.EarlierAbout)));
                y += RowStep;
            }
            if (info.Season == null)
                yield return Make.Part("None", "empty-state", "list", 60, y + 40, 960, 460, e => (e.Icon, e.Text, e.Text2) =
                    ("clock", words.Text(TextIds.None), info.NextStartsAtMs == 0 ? words.Text(TextIds.NoneAbout) : words.Text(TextIds.NextBegins, ("time", Desk.Left(info.NextStartsAtMs)))));
            else
                for (var i = Page * OnAPage; i < Math.Min(info.Season.Steps.Length, (Page + 1) * OnAPage); i++, y += RowStep)
                    foreach (var e in Row(info.Season, i, y)) yield return e;
            yield return Make.Room("Above", "bottom", 1892 - 8); // no row lies under Back and Claim all
        }

        /// <summary>The season with its time, the step one is on, the next prize, and the heads of the two columns.</summary>
        private IEnumerable<Element> Head(PassSeasonInfo season)
        {
            var words = Desk.Words;
            var name = words.HasText(TextIds.Season + "." + season.Id) ? words.Text(TextIds.Season + "." + season.Id) : words.Text(TextIds.Season);
            var left = words.Text(TextIds.Left, ("time", Desk.Left(season.EndsAtMs)));
            var y = HeadStarts;
            if (!Desk.IsLow)
            {
                yield return Make.Part("Season", "banner-card", "top", 8, y, 1064, PictureHigh, e => (e.Form, e.Role, e.Text, e.Art, e.Held) = ("place", "title", name, BannerArt.Sky, true));
                yield return Make.Part("Season/Hero", "art", "top", 700, y + 8, 114, 162, e => (e.Art, e.Held) = (BannerArt.Hero("u05"), true));
                y += PictureHigh + Gap;
            }
            var (reached, steps) = (Reached, season.Steps.Length);
            var (done, all) = (season.Points - reached * season.PointsPerStep, reached >= steps);
            yield return Make.Part("Now", "list-row", "top", 8, y, 1064, NowHigh, e => e.Form = "still");
            // How long it lasts, in the quiet color: it is there to plan with, not to push.
            yield return Make.Part("Left", "timer-flag", "top", Desk.IsLow ? 214 : 836, Desk.IsLow ? y + 16 : HeadStarts + 18, 216, 54, e => (e.Text, e.Tint) = (left, "button"));
            yield return Make.Part("Now/Plate", "name-plate", "top", 28, y + 16, 166, NowHigh - 32, e => e.Tint = "chosen");
            yield return Make.Text("Now/Step", "top", 36, y + 28, 150, 44, words.Text(TextIds.YourStep), "label", "center");
            yield return Make.Text("Now/Number", "top", 36, y + 68, 150, 84, Written.Number(reached), "title", "center");
            yield return Make.Text("Now/Points", "top", 214, y + (Desk.IsLow ? 72 : 36), 420, 50, all ? words.Text(TextIds.AllReached) : words.Text(TextIds.ToNext, ("done", done), ("goal", season.PointsPerStep), ("step", reached + 1)), "label");
            yield return Make.Part("Now/Bar", "progress-bar", "top", 214, y + (Desk.IsLow ? 126 : 96), 420, 32, e => e.Value = all ? 1 : (float)done / season.PointsPerStep);
            if (Prize(season) is { } prize)
            {
                var gift = season.Steps[prize].Free;
                yield return Make.Part("Prize", "art", "top", 672, y + 11, 160, 160, e => e.Art = "icon_" + Things.Icon(gift.Item));
                yield return Make.Text("Prize/Next", "top", 838, y + 20, 218, 44, words.Text(TextIds.NextPrize), "label");
                yield return Make.Text("Prize/Count", "top", 838, y + 60, 218, 66, words.Text(TextIds.Count, ("count", Written.Number(gift.Count))), "section");
                yield return Make.Text("Prize/Step", "top", 838, y + 124, 218, 44, words.Text(TextIds.Step, ("step", prize + 1)), "quiet");
            }
            y += NowHigh + Gap;
            yield return Make.Part(Before, "icon-button", "top", 8, y, 84, 84, e => (e.Icon, e.Tint) = ("before", Page > 0 ? null : "off"));
            yield return Make.Part(Next, "icon-button", "top", 988, y, 84, 84, e => (e.Icon, e.Tint) = ("next", Page < Pages - 1 ? null : "off"));
            yield return Make.Part("FreeHead", "name-plate", "top", 104, y + 6, 344, 72, e => (e.Text, e.Role) = (words.Text(TextIds.Free), "section"));
            yield return Make.Part(PaidHead, "name-plate", "top", 632, y + 6, 344, 72, e => (e.Text, e.Role) = (words.Text(TextIds.Paid), "section"));
            if (!season.HasPaidRow)
            {
                yield return Make.Part(PaidHead + "/Lock", "art", "top", 650, y + 16, 52, 52, e => e.Art = "icon_lock");
                yield return Make.Part(PaidInfo, "art", "top", 906, y + 16, 52, 52, e => (e.Art, e.HitNumbers) = ("icon_info", new[] { 632, y + 1, 344, 82 }));
            }
            yield return Make.Text("Pages", "top", 452, y + 16, 176, 52, words.Text(TextIds.Pages, ("from", Page * OnAPage + 1), ("to", Math.Min(steps, (Page + 1) * OnAPage))), "label", "center");
        }

        /// <summary>The next crystals of the free row, or when none are ahead the next thing there. Null: everything is reached.</summary>
        private static int? Prize(PassSeasonInfo season)
        {
            var ahead = Enumerable.Range(0, season.Steps.Length).Where(i => season.Steps[i].FreeState == PassRewardState.Ahead).ToArray();
            return ahead.Length == 0 ? (int?)null : ahead.Cast<int?>().FirstOrDefault(i => season.Steps[i!.Value].Free.Item == "crystals") ?? ahead[0];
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

        /// <summary>The thing, how many, and either its name, its button or that it was taken.</summary>
        private IEnumerable<Element> Cell(string row, int number, float x, float y, ItemCount gift, PassRewardState state)
        {
            var words = Desk.Words;
            var id = row + number;
            yield return Make.Part(id, "list-row", "list", x, y, CellWide, RowHigh, e =>
                (e.Form, e.Swipe, e.Tint) = ("still", Turn, state == PassRewardState.Ready ? "heal" : state == PassRewardState.Taken ? "off" : "panel"));
            yield return Make.Part(id + "/Thing", "art", "list", x + 16, y + 18, 130, 130, e =>
            {
                e.Art = "icon_" + Things.Icon(gift.Item);
                if (Things.Tint(gift.Item) is var tint && tint.StartsWith("element_", StringComparison.Ordinal)) e.Tint = tint;
            });
            yield return Make.Text(id + "/Count", "list", x + 162, y + 14, 246, 54, words.Text(TextIds.Count, ("count", Written.Number(gift.Count))), "number");
            if (state == PassRewardState.Ready)
                yield return Make.Part(ClaimOne + id, "main-button", "list", x + 162, y + 66, 244, 92, e => e.Text = words.Text(TextIds.Claim));
            else
                yield return Make.Text(id + "/Name", "list", x + 162, y + 70, 246, 84, state == PassRewardState.Taken ? words.Text(TextIds.Taken) : Things.Name(words, gift.Item), "quiet", "left", true);
            if (state == PassRewardState.Taken) yield return Make.Part(id + "/Sign", "art", "list", x + 92, y + 90, 64, 64, e => e.Art = "icon_tick");
            if (state == PassRewardState.Closed) yield return Make.Part(id + "/Sign", "art", "list", x + 100, y + 94, 56, 56, e => e.Art = "icon_lock");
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
