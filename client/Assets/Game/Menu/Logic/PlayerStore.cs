using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Net;

namespace Game.Menu
{
    /// <summary>
    /// What the server last said about the player, for the frame and for every page. Nothing here is worked out by the app, except
    /// how much energy has come since: that is only for the eye. Every answer that brings something goes in with Take.
    /// </summary>
    public sealed class PlayerStore
    {
        public const string Gold = "gold";

        private readonly GameConnection _server;
        private readonly Dictionary<string, long> _goods = new Dictionary<string, long>(StringComparer.Ordinal);
        private readonly Dictionary<long, UnitInfo> _units = new Dictionary<long, UnitInfo>();
        private readonly Dictionary<long, ItemInfo> _items = new Dictionary<long, ItemInfo>();
        private Task? _loading;
        private bool _asks, _again, _opened;

        public PlayerStore(GameConnection server) => _server = server;

        /// <summary>After each answer that changed something.</summary>
        public event Action? Changed;

        /// <summary>Everything below was there once. Until then pages show the shapes of what will come.</summary>
        public bool Loaded { get; private set; }

        /// <summary>A question for all of it is on its way.</summary>
        public bool IsAsking => _asks;

        public RankProgress Rank { get; private set; } = new RankProgress();
        /// <summary>The own name, and when another one can be chosen. How to show it: PlayerNames.</summary>
        public MyNameReply Name { get; private set; } = new MyNameReply();
        public long CrystalsPaid { get; private set; }
        public long CrystalsFree { get; private set; }
        /// <summary>Spent before their purchase was paid back. While it is above zero there are no crystals, and new ones pay this first.</summary>
        public long CrystalsOwed { get; private set; }
        public long Crystals => CrystalsPaid + CrystalsFree;
        public DailyInfo Daily { get; private set; } = new DailyInfo();

        /// <summary>Places, teams and how much mail waits. Units and pieces of equipment: Units and Items, they go on with each answer.</summary>
        public GetBoxReply Box { get; private set; } = new GetBoxReply();
        public GetSwitchesReply Switches { get; private set; } = new GetSwitchesReply();
        public ProgressInfo Progress { get; private set; } = new ProgressInfo();
        public IReadOnlyCollection<UnitInfo> Units => _units.Values;
        public IReadOnlyCollection<ItemInfo> Items => _items.Values;

        /// <summary>Currencies and materials that the player has more than zero of.</summary>
        public IEnumerable<KeyValuePair<string, long>> Goods => _goods.Where(g => g.Value > 0);

        /// <summary>By its id in the config. crystals: paid and free together.</summary>
        public long Count(string item) => item == "crystals" ? Crystals : _goods.TryGetValue(item, out var count) ? count : 0;

        public UnitInfo? Unit(long id) => _units.TryGetValue(id, out var unit) ? unit : null;

        /// <summary>The units of the first team, in order. Without a team the first unit there is.</summary>
        public IReadOnlyList<UnitInfo> Team
        {
            get
            {
                var team = Box.Teams.OrderBy(t => t.Number).FirstOrDefault()?.Units.Select(Unit).Where(u => u != null).Select(u => u!).ToArray();
                return team?.Length > 0 ? team : _units.Values.OrderBy(u => u.Id).Take(1).ToArray();
            }
        }

        /// <summary>Asks for everything: at the start, when the app comes back, after a battle. A second one while it runs makes it ask once more.</summary>
        public Task LoadAsync()
        {
            if (!_asks) return _loading = LoadInTurnAsync();
            _again = true;
            return _loading ?? Task.CompletedTask;
        }

        /// <summary>How much energy there is by now, how much fits, and when the next point comes. Null: none comes.</summary>
        public (int Points, int Cap, TimeSpan? Next) EnergyAt(DateTimeOffset now)
        {
            var e = Daily.Energy;
            if (e.NextPointAtMs == 0 || e.Points >= e.Cap || e.MsForOnePoint <= 0) return (e.Points, e.Cap, null);
            var late = now.ToUnixTimeMilliseconds() - e.NextPointAtMs;
            var points = late < 0 ? e.Points : (int)Math.Min(e.Cap, e.Points + 1 + late / e.MsForOnePoint);
            if (points >= e.Cap) return (points, e.Cap, null);
            var next = e.NextPointAtMs + (points - e.Points) * (long)e.MsForOnePoint;
            return (points, e.Cap, TimeSpan.FromMilliseconds(next - now.ToUnixTimeMilliseconds()));
        }

        /// <summary>What a call gave: it is in the box, in the mail or counted.</summary>
        public void Take(Received received)
        {
            Merge(received.Balances);
            foreach (var line in received.Lines)
            {
                if (line.Unit != null) _units[line.Unit.Id] = line.Unit;
                if (line.Item != null) _items[line.Item.Id] = line.Item;
                if (line.MailId != 0) Box.MailWaiting++;
            }
            Say();
        }

        /// <summary>How much there is now of what was paid.</summary>
        public void Take(Balances balances)
        {
            Merge(balances);
            Say();
        }

        public void Take(DailyReply reply)
        {
            Daily = reply.Daily;
            Take(reply.Received);
        }

        public void Take(DailyInfo daily)
        {
            Daily = daily;
            Say();
        }

        public void Take(MyNameReply name)
        {
            Name = name;
            Say();
        }

        /// <summary>A win brought XP, and with a new rank full energy.</summary>
        public void Take(RankEarned earned)
        {
            Rank = earned.After;
            if (earned.Energy != null) Daily.Energy = earned.Energy;
            Say();
        }

        public void Take(ProgressReply reply)
        {
            Progress = reply.Progress;
            Take(reply.Received);
        }

        /// <summary>A unit that a call changed, such as a level.</summary>
        public void Take(UnitInfo unit)
        {
            _units[unit.Id] = unit;
            Say();
        }

        public void Take(ItemInfo item)
        {
            _items[item.Id] = item;
            Say();
        }

        public void Take(TeamInfo team)
        {
            Box.Teams = Box.Teams.Where(t => t.Number != team.Number).Append(team).OrderBy(t => t.Number).ToArray();
            Say();
        }

        /// <summary>Units or pieces that were used up.</summary>
        public void Lose(IEnumerable<long> ids)
        {
            foreach (var id in ids)
            {
                _units.Remove(id);
                _items.Remove(id);
            }
            Say();
        }

        /// <summary>So much mail is left after some was claimed.</summary>
        public void MailClaimed(int count)
        {
            Box.MailWaiting = Math.Max(0, Box.MailWaiting - count);
            Say();
        }

        /// <summary>So much mail was seen just now. The box was asked earlier and may say something else. more: there is still more, so this is the least.</summary>
        public void MailSeen(int count, bool more)
        {
            var waiting = more ? Math.Max(Box.MailWaiting, count + 1) : count;
            if (waiting == Box.MailWaiting) return;
            Box.MailWaiting = waiting;
            Say();
        }

        /// <summary>After a refusal because something is switched off.</summary>
        public async Task LoadSwitchesAsync()
        {
            Switches = await _server.Service<ISwitchesService>().GetSwitches();
            Changed?.Invoke();
        }

        private async Task LoadInTurnAsync()
        {
            _asks = true;
            try
            {
                do
                {
                    _again = false;
                    await LoadOnceAsync();
                }
                while (_again);
            }
            finally { _asks = false; }
        }

        private async Task LoadOnceAsync()
        {
            // Side by side: one after the other they would take six times as long.
            var switches = _server.Service<ISwitchesService>().GetSwitches().ResponseAsync;
            var wallet = _server.Service<IWalletService>().GetWallet().ResponseAsync;
            var rank = _server.Service<IRanksService>().GetRank().ResponseAsync;
            var daily = _server.Service<IDailyService>().GetDaily().ResponseAsync;
            var box = _server.Service<IBoxService>().GetBox().ResponseAsync;
            var name = _server.Service<IPlayerNameService>().GetMyName().ResponseAsync;
            // Once after the login it also writes down what is open, so that it never closes again.
            var progress = _opened ? _server.Service<IProgressService>().GetProgress().ResponseAsync : OpenAsync();
            await Task.WhenAll(switches, wallet, rank, daily, box, name, progress);
            _opened = true;
            if (_again && Loaded) return; // something has changed meanwhile, so nobody sees this one: the next is asked for at once
            Switches = switches.Result;
            _goods.Clear();
            Merge(wallet.Result);
            Rank = rank.Result.Now;
            Daily = daily.Result;
            Box = box.Result;
            Name = name.Result;
            _units.Clear();
            foreach (var unit in Box.Units) _units[unit.Id] = unit;
            _items.Clear();
            foreach (var item in Box.Items) _items[item.Id] = item;
            Progress = progress.Result;
            Loaded = true;
            Changed?.Invoke();
        }

        private async Task<ProgressInfo> OpenAsync() =>
            (await _server.Service<IProgressService>().Open(new OpenProgressRequest { RequestId = Guid.NewGuid() })).Progress;

        /// <summary>An answer that was on its way meanwhile may be older than this one: then everything is asked for again.</summary>
        private void Say()
        {
            if (_asks) _again = true;
            Changed?.Invoke();
        }

        private void Merge(Balances balances)
        {
            CrystalsPaid = balances.CrystalsPaid;
            CrystalsFree = balances.CrystalsFree;
            CrystalsOwed = balances.CrystalsOwed;
            foreach (var item in balances.Items) _goods[item.Item] = item.Count;
        }
    }
}
