using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.SummonScreens
{
    /// <summary>
    /// All chances of a banner, the guarantee and the counter, one tap away (docs/GACHA_RPG_SPEC.md, 9.4), and beside them all pulls the
    /// player ever made. Every percentage is the text that the server sent: nothing is worked out or rounded here.
    /// </summary>
    public sealed class DetailsPopUp : MenuPopUp
    {
        private const float RowHigh = 58;

        private BannerPage _page;
        // The words at the left, over the whole width when there is no number, and the number at the right.
        private readonly LongList _words = new LongList("Line", 1, new Box(64, 516, 952, 52), 0, RowHigh);
        private readonly LongList _numbers = new LongList("Number", 1, new Box(716, 516, 300, 52), 0, RowHigh);
        private readonly List<long> _before = new List<long> { 0 };
        private (string Left, string? Right, string Role)[]? _lines;
        private GetPullsReply? _pulls;
        private bool _own;

        public DetailsPopUp(BannerPage page) => _page = page;

        /// <summary>The page behind it was asked for anew.</summary>
        internal void Renew(BannerPage page)
        {
            (_page, _lines) = (page, null);
            if (!_own) Show();
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("Panel", "panel", "tall", 28, 492, 1024, 1537);
            yield return Make.Part("Chances", "tab", "top", 50, 396, 330, 96, e => (e.Text, e.State) = (words.Text(TextIds.ChancesTab), _own ? State.Normal : State.Selected));
            yield return Make.Part("Pulls", "tab", "top", 396, 396, 380, 96, e => (e.Text, e.State) = (words.Text(TextIds.PullsTab), _own ? State.Selected : State.Normal));
            (string Left, string? Right, string Role)[]? lines = _own ? OwnPulls() : _lines ??= Chances().ToArray();
            if (lines == null) yield return Make.Part("Coming", "list-row", "list", 48, 516, 984, 160, e => (e.Text, e.State) = ("", State.Loading));
            else
            {
                foreach (var e in _words.Parts(lines.Length, i => Words(lines[i].Left, lines[i].Role, "left"), Pushed)) yield return e;
                foreach (var e in _numbers.Parts(lines.Length, i => Words(lines[i].Right, lines[i].Role == "quiet" ? "quiet" : "number", "right"), Pushed)) yield return e;
            }
            yield return Make.Room("Foot", "bottom", 1870);
            if (_own && _before.Count > 1) yield return Make.Part("Newer", "icon-button", "bottom", 64, 1885, 150, 124, e => e.Icon = "before");
            if (_own && _pulls?.More == true) yield return Make.Part("Older", "icon-button", "bottom", 230, 1885, 150, 124, e => e.Icon = "next");
            yield return Make.Part("Close", "second-button", "bottom", 536, 1881, 480, 132, e => e.Text = words.Text(Menu.TextIds.Close));
        }

        public override async Task LoadAsync()
        {
            if (!_own) return;
            var from = _before[_before.Count - 1];
            var reply = await Desk.Server.Service<ISummonService>().GetPulls(new GetPullsRequest { Before = from });
            if (from != _before[_before.Count - 1]) return; // the player has turned the page meanwhile
            _pulls = reply;
            Show();
        }

        public override void Tapped(string id)
        {
            switch (id)
            {
                case "Close":
                    Desk.Close(this);
                    break;
                case "Chances" when _own:
                    _own = false;
                    Desk.ToTop(this);
                    Show();
                    break;
                case "Pulls" when !_own:
                    _own = true;
                    Turn();
                    break;
                case "Older" when _pulls is { More: true } pulls:
                    _before.Add(pulls.Pulls[pulls.Pulls.Length - 1].Id);
                    Turn();
                    break;
                case "Newer" when _before.Count > 1:
                    _before.RemoveAt(_before.Count - 1);
                    Turn();
                    break;
            }
        }

        /// <summary>A table of many rows walks under the finger instead of standing there as a whole.</summary>
        public override void Tick(float milliseconds)
        {
            foreach (var e in _words.Walked(Pushed)) Change(e);
            foreach (var e in _numbers.Walked(Pushed)) Change(e);
        }

        private void Turn()
        {
            _pulls = null;
            Desk.ToTop(this);
            Show();
            Desk.Load(this);
        }

        private static Element Words(string? text, string role, string align) => Make.Text("", "list", 0, 0, 0, 0, text, role, align);

        private IEnumerable<(string, string?, string)> Chances()
        {
            var words = Desk.Words;
            var info = _page.Info;
            var best = Say.Best(info);
            var tier = best == null ? "" : Say.Best(Desk, info, best);
            var name = info.Featured == null ? "" : Things.Name(words, info.Featured);

            yield return (words.Text(TextIds.NextOne, ("count", info.Next.Pull)), null, "body");
            foreach (var line in Table(info.Next.Tiers)) yield return line;
            if (info.MultiCount > 1)
            {
                // Empty: a guarantee inside of the many. Then that is said, and nothing about the last one.
                if (info.Next.LastOfMulti.Length == 0) yield return (words.Text(TextIds.SureInMany, ("tier", tier), ("count", info.MultiCount)), null, "label");
                else
                {
                    yield return ("", null, "body"); // another table
                    yield return (words.Text(TextIds.LastOfMany, ("tier", tier), ("count", info.MultiCount)), null, "body");
                    foreach (var line in Table(info.Next.LastOfMulti)) yield return line;
                }
            }

            yield return ("", null, "body");
            foreach (var promise in Say.Promises(Desk, info).Skip(1)) yield return (promise, null, "label");
            if (best?.OfBanner == true)
            {
                if (Say.Standard(Desk, info) is { } standard) yield return (standard, null, "label");
                yield return (words.Text(TextIds.NoStronger, ("name", name)), null, "label");
            }
            else if (info.Featured != null && info.FeaturedSharePercent != "") yield return (words.Text(TextIds.FeaturedShare, ("tier", tier), ("percent", info.FeaturedSharePercent), ("name", name)), null, "quiet");
            if (info.Choice.After > 0) yield return (info.Choice.Taken ? words.Text(TextIds.ChoiceTaken) : words.Text(TextIds.ChoiceAt, ("count", info.Choice.After)), null, "quiet");
            if (info.SureAt > 0) yield return (words.Text(TextIds.CarriesOn), null, "quiet");

            // The table is for somebody without the promise. Who holds it has the chances above, and reads that these come after it.
            // With one hero on the banner the promise is one of an older banner, and there is nobody else whom it could keep away.
            if (info.Counters.FeaturedSure && best?.OfBanner != true)
            {
                yield return ("", null, "body");
                yield return (words.Text(TextIds.AfterPromise, ("name", name)), null, "label");
            }
            foreach (var row in _page.Rows)
            {
                yield return ("", null, "body");
                yield return (words.Text(TextIds.FromPull, ("count", row.FromPull)), null, "body");
                foreach (var line in Table(row.Each)) yield return line;
                if (row.LastOfMulti.Length == 0) continue;
                yield return (words.Text(TextIds.FromPullLast, ("count", info.MultiCount)), null, "label");
                foreach (var line in Table(row.LastOfMulti)) yield return line;
            }
        }

        private IEnumerable<(string, string?, string)> Table(TierChance[] tiers)
        {
            foreach (var tier in tiers)
            {
                yield return (Say.Line(Desk, tier, tiers), Say.Percent(Desk, tier.Percent), "label");
                foreach (var item in tier.Items) yield return ("     " + Things.Name(Desk.Words, item.Id), Say.Percent(Desk, item.Percent), "quiet");
            }
        }

        private (string, string?, string)[]? OwnPulls()
        {
            if (_pulls == null) return null;
            if (_pulls.Pulls.Length == 0) return new (string, string?, string)[] { (Desk.Words.Text(TextIds.NoPulls), null, "body") };
            return _pulls.Pulls.Select(p => (Things.Name(Desk.Words, p.Result.Id) + ", " + Say.Tier(Desk, p.Result.Tier), (string?)Say.Ago(Desk, p.AtMs), p.Result.Tier >= SummonTier.Star5 ? "label" : "quiet")).ToArray();
        }
    }
}
