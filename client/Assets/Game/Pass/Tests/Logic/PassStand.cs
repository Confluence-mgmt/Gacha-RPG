using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Home;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.UiKit;
using Grpc.Core;

namespace Game.Pass.Tests
{
    /// <summary>What the server answers about the pass, with the steps of config/pass.json. It keeps to the same rules: each reward once, and nothing of the paid row.</summary>
    public sealed class FakePass
    {
        public const long Day = 86_400_000;
        private readonly FakePlayer _player;
        private readonly HashSet<(int Step, bool Paid)> _taken = new HashSet<(int, bool)>();

        public FakePass(FakePlayer player)
        {
            _player = player;
            EndsAtMs = player.Server.TimeMs + 19 * Day + 60_000;
            player.Server
                .Read("IPassService/GetPass", () => IsAway ? throw new RpcException(new Status(StatusCode.Unavailable, "away")) : Info())
                .Change<ClaimPassRewardRequest, PassReply>("IPassService/ClaimPassReward", r =>
                {
                    Asked.Add(r);
                    if (r.Season != Season) throw FakeServer.Refused(ErrorCodes.NotFound);
                    return Give(StateOf(r.Step, r.Paid) switch
                    {
                        PassRewardState.Ready => new[] { (r.Step, r.Paid) },
                        PassRewardState.Taken => throw FakeServer.Refused(PassErrorCodes.Taken),
                        PassRewardState.Closed => throw FakeServer.Refused(PassErrorCodes.PaidRowClosed),
                        _ => throw FakeServer.Refused(PassErrorCodes.NotReached),
                    });
                })
                .Change<ClaimAllPassRewardsRequest, PassReply>("IPassService/ClaimAllPassRewards", r =>
                {
                    var ready = Ready().ToArray();
                    if (ready.Length == 0 && Earlier.Length == 0) throw FakeServer.Refused(PassErrorCodes.NothingToClaim);
                    return Give(ready, all: true);
                });
        }

        public string? Season { get; set; } = "pass_01";
        public int Points { get; set; }
        public bool HasPaidRow { get; set; }
        public long EndsAtMs { get; set; }
        public long NextStartsAtMs { get; set; }
        public ItemCount[] Earlier { get; set; } = Array.Empty<ItemCount>();
        public bool IsAway { get; set; }
        public List<ClaimPassRewardRequest> Asked { get; } = new List<ClaimPassRewardRequest>();

        private static Game.Config.PassContent Content => PaperMenu.Config.Pass!;
        public static int PerStep => Content.Rules.PointsPerStep;

        /// <summary>Taken before the test begins.</summary>
        public void HasTaken(int upTo)
        {
            for (var step = 1; step <= upTo; step++) _taken.Add((step, false));
        }

        public void HasTaken(int step, bool paid) => _taken.Add((step, paid));

        private PassRewardState StateOf(int step, bool paid) => _taken.Contains((step, paid)) ? PassRewardState.Taken : paid && !HasPaidRow ? PassRewardState.Closed
            : step * PerStep <= Points ? PassRewardState.Ready : PassRewardState.Ahead;

        private IEnumerable<(int Step, bool Paid)> Ready() => Season == null ? Array.Empty<(int, bool)>()
            : Enumerable.Range(1, Content.Steps.Count).SelectMany(step => new[] { (step, false), (step, true) }).Where(one => StateOf(one.step, one.Item2) == PassRewardState.Ready);

        private PassReply Give((int Step, bool Paid)[] places, bool all = false)
        {
            var things = places.Select(p => p.Paid ? Content.Steps[p.Step - 1].Paid : Content.Steps[p.Step - 1].Free).Select(r => (Id: r.Id!, Count: (long)r.Count));
            if (all) things = things.Concat(Earlier.Select(e => (e.Item, e.Count)));
            var lines = things.GroupBy(t => t.Id).Select(g => new ReceivedLine { As = ReceivedAs.Goods, Id = g.Key, Count = g.Sum(t => t.Count) }).ToArray();
            foreach (var place in places) _taken.Add(place);
            if (all) Earlier = Array.Empty<ItemCount>();
            foreach (var line in lines) _player.Wallet[line.Id] = (_player.Wallet.TryGetValue(line.Id, out var held) ? held : 0) + line.Count;
            return new PassReply
            {
                Received = new Received { Lines = lines, Balances = new Balances { CrystalsFree = _player.Wallet.TryGetValue("crystals", out var crystals) ? crystals : 0, Items = lines.Where(l => l.Id != "crystals").Select(l => new ItemCount { Item = l.Id, Count = _player.Wallet[l.Id] }).ToArray() } },
                Now = Info(),
            };
        }

        private PassInfo Info() => new PassInfo
        {
            NowMs = _player.Server.TimeMs,
            NextStartsAtMs = NextStartsAtMs,
            Earlier = Earlier,
            Season = Season == null ? null : new PassSeasonInfo
            {
                Id = Season,
                StartsAtMs = EndsAtMs - 28 * Day,
                EndsAtMs = EndsAtMs,
                Points = Points,
                PointsPerStep = PerStep,
                HasPaidRow = HasPaidRow,
                PointsDaily = Content.Rules.PointsPerMission.Daily,
                PointsWeekly = Content.Rules.PointsPerMission.Weekly,
                PointsOnce = Content.Rules.PointsPerMission.Once,
                Steps = Content.Steps.Select((step, i) => new PassStepInfo
                {
                    Free = new ItemCount { Item = step.Free.Id!, Count = step.Free.Count },
                    FreeState = StateOf(i + 1, false),
                    Paid = new ItemCount { Item = step.Paid.Id!, Count = step.Paid.Count },
                    PaidState = StateOf(i + 1, true),
                }).ToArray(),
            },
        };
    }

    /// <summary>Home with the button of the pass, as on a phone: the watch looks with every picture.</summary>
    public sealed class PassStand : IDisposable
    {
        /// <summary>Of others, so that Home and the tabs look as they do.</summary>
        private static readonly string[] Others = { "Units", "Equip", "Shop", "Summon", "Menu", "Quests", "Arena", "Exploring", "Town", "Join", "Raid", "News" };

        public PassStand(Glass? glass = null)
        {
            Watch = new PassWatch(() => 0);
            Menu = new PaperMenu(glass ?? PaperMenu.Glasses[0].Glass, HomePlaces.All().Append(PassPlaces.Pass(Watch)).Concat(Others.Select(id => new MenuPlace(id, _ => { }))).ToArray());
            Server = new FakePass(Menu.Player);
        }

        public PaperMenu Menu { get; }
        public FakePass Server { get; }
        public PassWatch Watch { get; }

        public PassStand Start()
        {
            Menu.Start();
            Pass(1000);
            return this;
        }

        public void Pass(float milliseconds)
        {
            for (var left = milliseconds; left > 0; left -= 50)
            {
                Menu.Pass(Math.Min(50, left));
                Watch.Tick(Math.Min(50, left), Menu.Desk);
            }
        }

        public bool Tap(string id)
        {
            var took = Menu.Tap(id);
            Pass(700);
            return took;
        }

        /// <summary>The numbers of the steps that stand there.</summary>
        public string Steps() => string.Join(" ", Enumerable.Range(1, 100).Where(i => Menu.Has("Number/" + i)));

        public void Dispose() => Menu.Dispose();
    }
}
