using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu.Tests;
using Game.Net.Tests;

namespace Game.Units.Tests
{
    /// <summary>
    /// The calls of the unit screens behind the stand-in player, with rules that a test can work out in its head: a level is 100 XP, a break costs
    /// one stone and 1,000 gold. The form of every answer, and what is refused, is that of the real server.
    /// </summary>
    public static class FakeGrowth
    {
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FakePlayer, object> Ascends = new System.Runtime.CompilerServices.ConditionalWeakTable<FakePlayer, object>();

        /// <summary>At the launch Awakened is the end (T-143). On this server it is not.</summary>
        public static void OpenAscension(this FakePlayer player) => Ascends.Add(player, player);

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FakePlayer, object> Launch = new System.Runtime.CompilerServices.ConditionalWeakTable<FakePlayer, object>();

        /// <summary>Waking costs what growth.json says: embers and the fragments of this hero, or many embers. Else the stand-in has prices of its own.</summary>
        public static void WakesAsAtLaunch(this FakePlayer player) => Launch.Add(player, player);

        private static PriceInfo[] AwakenWays(FakePlayer player, UnitInfo unit, StatsInfo after)
        {
            var step = PaperMenu.Config.Tables.GrowthStepTable.All.Single(s => s.Id == "awaken");
            var fragment = PaperMenu.Config.Tables.UnitTable.FindById(unit.Unit).Fragment!;
            return new[] { step.Costs }.Concat(step.OrCosts)
                .Select(way => Price(player, after, way.GroupBy(c => c.OfUnit ? fragment : c.Id).Select(g => (g.Key, (long)g.Sum(c => c.Count))).ToArray())).ToArray();
        }

        public static readonly int[] Caps = { 40, 60, 70, 90, 120 };
        private static readonly (string Item, int Xp)[] Xp = { ("xp_small", 10), ("xp_big", 100), ("xp_fire", 150), ("xp_water", 80) };
        private static readonly (string Item, StatsInfo Adds)[] Boosts = { ("boost_hp", new StatsInfo { Hp = 10 }), ("boost_atk", new StatsInfo { Atk = 5 }), ("boost_def", new StatsInfo { Def = 5 }) };

        public static FakePlayer WithUnits(this FakePlayer player)
        {
            player.Growth = u => Info(player, u);
            player.Server
                .Read<LevelUpRequest, GrowthPreview>("IGrowthService/GetLevelUpPreview", r => Preview(player, r, p => LevelUp(p, r)))
                .Read<EvolveRequest, GrowthPreview>("IGrowthService/GetEvolvePreview", r => Preview(player, r, p => Tier(p, r, r.Way, TierCall.Evolve)))
                .Read<AwakenRequest, GrowthPreview>("IGrowthService/GetAwakenPreview", r => Preview(player, r, p => Tier(p, r, r.Way, TierCall.Awaken)))
                .Read<AscendRequest, GrowthPreview>("IGrowthService/GetAscendPreview", r => Preview(player, r, p => Tier(p, r, r.Way, TierCall.Ascend)))
                .Read<LimitBreakRequest, GrowthPreview>("IGrowthService/GetLimitBreakPreview", r => Preview(player, r, p => Break(p, r)))
                .Read<BoostRequest, GrowthPreview>("IGrowthService/GetBoostPreview", r => Preview(player, r, p => Boost(p, r)))
                .Change<LevelUpRequest, GrowthReply>("IGrowthService/LevelUp", r => Step(player, r, p => LevelUp(p, r)))
                .Change<EvolveRequest, GrowthReply>("IGrowthService/Evolve", r => Step(player, r, p => Tier(p, r, r.Way, TierCall.Evolve)))
                .Change<AwakenRequest, GrowthReply>("IGrowthService/Awaken", r => Step(player, r, p => Tier(p, r, r.Way, TierCall.Awaken)))
                .Change<AscendRequest, GrowthReply>("IGrowthService/Ascend", r => Step(player, r, p => Tier(p, r, r.Way, TierCall.Ascend)))
                .Change<LimitBreakRequest, GrowthReply>("IGrowthService/LimitBreak", r => Step(player, r, p => Break(p, r)))
                .Change<BoostRequest, GrowthReply>("IGrowthService/Boost", r => Step(player, r, p => Boost(p, r)))
                .Change<LockUnitRequest, LockReply>("IBoxService/LockUnit", r =>
                {
                    Find(player, r.UnitId).Locked = r.Locked;
                    return new LockReply { Id = r.UnitId, Locked = r.Locked };
                })
                .Change<SaveTeamRequest, TeamInfo>("IBoxService/SaveTeam", r =>
                {
                    var units = r.Units.Where(u => u != 0).Select(u => Find(player, u).Unit).ToArray();
                    if (units.Distinct().Count() < units.Length) throw FakeServer.Refused(BoxErrorCodes.TeamSameUnit);
                    var team = new TeamInfo { Number = r.Number, Units = r.Units };
                    player.Teams.RemoveAll(t => t.Number == r.Number);
                    player.Teams.Add(team);
                    return team;
                });
            return player;
        }

        /// <summary>The stand-in player, only to try a step out: what it changes is a copy.</summary>
        private sealed class Try
        {
            public Try(FakePlayer player, UnitInfo unit) => (Player, Unit) = (player, unit);
            public FakePlayer Player { get; }
            public UnitInfo Unit { get; }
            public List<ItemCount> Pays { get; } = new List<ItemCount>();
            public List<ItemCount> Gets { get; } = new List<ItemCount>();
            public List<UsedDuplicate> Duplicates { get; } = new List<UsedDuplicate>();
        }

        private sealed class No : Exception
        {
            public No(string code) => Code = code;
            public string Code { get; }
        }

        public static UnitInfo Copy(UnitInfo u) => new UnitInfo
        {
            Id = u.Id,
            Unit = u.Unit,
            Tier = u.Tier,
            Level = u.Level,
            Xp = u.Xp,
            Breaks = u.Breaks,
            Luck = u.Luck,
            BoostHp = u.BoostHp,
            BoostAtk = u.BoostAtk,
            BoostDef = u.BoostDef,
            Locked = u.Locked,
        };

        public static StatsInfo Stats(UnitInfo u, int tier) => new StatsInfo
        {
            Hp = 1000 + 50 * u.Level + 500 * tier + 100 * u.Breaks + u.BoostHp,
            Atk = 500 + 40 * u.Level + 300 * tier + 50 * u.Breaks + u.BoostAtk,
            Def = 300 + 20 * u.Level + 200 * tier + 30 * u.Breaks + u.BoostDef,
        };

        public static GrowthInfo Info(FakePlayer player, UnitInfo unit)
        {
            var u = Copy(unit);
            var room = 100 + 20 * u.Breaks;
            var cap = Caps[u.Tier];
            var most = u.Tier == 4 ? 7 : 5;
            var info = new GrowthInfo
            {
                Unit = u,
                Stats = Stats(u, u.Tier),
                LevelCap = cap,
                XpToNextLevel = u.Level >= cap ? 0 : 100 - u.Xp,
                XpFromItems = Math.Max(0, (Math.Min(90, cap) - u.Level) * 100 - u.Xp),
                MaxBreaks = most,
                MaxLuck = 99,
                BoostRoom = new StatsInfo { Hp = room, Atk = room, Def = room },
                TokensForDuplicate = u.Tier == 4 && u.Breaks == 7 ? 2 : 0,
                MostAtOnce = u.Tier == 4 && u.Breaks == 7 ? 5 : Math.Min(5, most - u.Breaks),
                XpItems = Xp.Select(x => new XpItemInfo { Item = x.Item, Xp = x.Xp, Have = player.Wallet.GetValueOrDefault(x.Item) }).ToArray(),
                BoostItems = Boosts.Select(b => new BoostItemInfo { Item = b.Item, Adds = b.Adds, Have = player.Wallet.GetValueOrDefault(b.Item) }).ToArray(),
                Stone = u.Breaks >= most ? null : Price(player, Stats(new UnitInfo { Level = u.Level, Breaks = u.Breaks + 1 }, u.Tier), ("break_stone", 1), ("gold", 1000)),
            };
            var after = Stats(u, u.Tier + 1);
            if (u.Tier < 3) info.NextTier = new TierStep { Call = TierCall.Evolve, Level = cap, Ways = new[] { Price(player, after, ("medium_light", 10), ("gold", 20_000)) } };
            if (u.Tier == 3 && Ascends.TryGetValue(player, out _)) info.NextTier = new TierStep { Call = TierCall.Ascend, Level = cap, Ways = new[] { Price(player, after, ("giant_dark_fragment", 20), ("raid_core", 5), ("gold", 100_000)) } };
            if (u.Tier == 2) info.NextTier = new TierStep { Call = TierCall.Awaken, Level = cap, Ways = Launch.TryGetValue(player, out _) ? AwakenWays(player, u, after) : new[] { Price(player, after, ("soul", 50), ("gold", 50_000)), Price(player, after, ("dupe_token", 3), ("soul", 10), ("gold", 50_000)) } };
            info.Seen = Mark(info, Array.Empty<UnitInfo>());
            return info;
        }

        private static PriceInfo Price(FakePlayer player, StatsInfo after, params (string Item, long Count)[] needs) => new PriceInfo
        {
            StatsAfter = after,
            Needs = needs.Select(n => new NeedInfo { Item = n.Item, Count = n.Count, Have = player.Wallet.GetValueOrDefault(n.Item), Missing = Math.Max(0, n.Count - player.Wallet.GetValueOrDefault(n.Item)) }).ToArray(),
        };

        private static string Mark(GrowthInfo g, IEnumerable<UnitInfo> others)
        {
            string Say(UnitInfo? u) => u == null ? "" : string.Join(".", u.Id, u.Tier, u.Level, u.Xp, u.Breaks, u.Luck, u.BoostHp, u.BoostAtk, u.BoostDef);
            return Say(g.Unit) + "|" + string.Join("|", others.Select(Say));
        }

        private static UnitInfo Find(FakePlayer player, long id) => player.Units.SingleOrDefault(u => u.Id == id) ?? throw FakeServer.Refused(ErrorCodes.NotFound);

        private static long[] Ids(LimitBreakRequest r) => r.DuplicateId != 0 ? new[] { r.DuplicateId } : r.Duplicates;

        private static IEnumerable<UnitInfo> Others(FakePlayer player, IGrowthRequest request) => request is LimitBreakRequest b ? Ids(b).SelectMany(id => player.Units.Where(u => u.Id == id)) : Array.Empty<UnitInfo>();

        private static GrowthPreview Preview(FakePlayer player, IGrowthRequest request, Action<Try> step)
        {
            var now = Info(player, Find(player, request.UnitId));
            var preview = new GrowthPreview { Now = now, Seen = Mark(now, Others(player, request)) };
            var it = new Try(player, Copy(now.Unit));
            try { step(it); }
            catch (No no)
            {
                preview.Refused = no.Code;
                return preview;
            }
            preview.Missing = Missing(player, it);
            if (preview.Missing.Length > 0) preview.Refused = WalletErrorCodes.NotEnough;
            else preview.After = new GrowthReply { Now = Info(player, it.Unit), StatsBefore = now.Stats, Used = it.Pays.ToArray(), Duplicate = it.Duplicates.FirstOrDefault(), Duplicates = it.Duplicates.ToArray() };
            return preview;
        }

        private static ItemCount[] Missing(FakePlayer player, Try it) => it.Pays
            .Select(p => new ItemCount { Item = p.Item, Count = p.Count - player.Wallet.GetValueOrDefault(p.Item) }).Where(p => p.Count > 0).ToArray();

        private static GrowthReply Step(FakePlayer player, IGrowthRequest request, Action<Try> step)
        {
            var now = Info(player, Find(player, request.UnitId));
            Exception Refuse(string code, ItemCount[]? missing = null) => FakeServer.Refused(code, GrowthRefused.Trailer, new GrowthRefused { Now = now, Missing = missing ?? Array.Empty<ItemCount>() });
            if (request.Seen != Mark(now, Others(player, request))) throw Refuse(GrowthErrorCodes.Changed);
            var it = new Try(player, Copy(now.Unit));
            try { step(it); }
            catch (No no) { throw Refuse(no.Code); }
            if (Missing(player, it) is { Length: > 0 } missing) throw Refuse(WalletErrorCodes.NotEnough, missing);
            player.Pay(it.Pays.ToArray());
            var got = player.Got(it.Gets.ToArray());
            got.Balances = player.Now(it.Pays.Concat(it.Gets).Select(i => i.Item));
            player.Units.RemoveAll(u => it.Duplicates.Any(d => d.Unit.Id == u.Id));
            player.Units[player.Units.FindIndex(u => u.Id == it.Unit.Id)] = it.Unit;
            return new GrowthReply { Now = Info(player, it.Unit), StatsBefore = now.Stats, Used = it.Pays.ToArray(), Received = got, Duplicate = it.Duplicates.FirstOrDefault(), Duplicates = it.Duplicates.ToArray() };
        }

        private static void LevelUp(Try it, LevelUpRequest request)
        {
            var now = Info(it.Player, it.Unit);
            if (request.Items.Length < 1 || request.Items.Any(i => i.Count < 1)) throw new No(GrowthErrorCodes.BadCount);
            if (now.XpToNextLevel == 0) throw new No(GrowthErrorCodes.LevelCap);
            if (now.XpFromItems == 0) throw new No(GrowthErrorCodes.OnlyBattles);
            long left = now.XpFromItems;
            foreach (var line in request.Items)
            {
                var one = Xp.FirstOrDefault(x => x.Item == line.Item).Xp;
                if (one == 0) throw new No(GrowthErrorCodes.UnknownItem);
                var used = Math.Min(line.Count, (left + one - 1) / one);
                if (used > 0) it.Pays.Add(new ItemCount { Item = line.Item, Count = used });
                var xp = Math.Min(left, used * one);
                left -= xp;
                var all = it.Unit.Xp + xp;
                it.Unit.Level += (int)(all / 100);
                it.Unit.Xp = (int)(all % 100);
            }
            if (it.Unit.Level >= Caps[it.Unit.Tier]) it.Unit.Xp = 0;
        }

        private static void Boost(Try it, BoostRequest request)
        {
            var one = Boosts.FirstOrDefault(b => b.Item == request.Item).Adds ?? throw new No(GrowthErrorCodes.UnknownItem);
            var room = Info(it.Player, it.Unit).BoostRoom;
            var used = 0;
            while (used < request.Count && (one.Hp > 0 && it.Unit.BoostHp < room.Hp || one.Atk > 0 && it.Unit.BoostAtk < room.Atk || one.Def > 0 && it.Unit.BoostDef < room.Def))
            {
                it.Unit.BoostHp = Math.Min(room.Hp, it.Unit.BoostHp + one.Hp);
                it.Unit.BoostAtk = Math.Min(room.Atk, it.Unit.BoostAtk + one.Atk);
                it.Unit.BoostDef = Math.Min(room.Def, it.Unit.BoostDef + one.Def);
                used++;
            }
            if (used == 0) throw new No(GrowthErrorCodes.BoostsFull);
            it.Pays.Add(new ItemCount { Item = request.Item, Count = used });
        }

        private static void Tier(Try it, IGrowthRequest request, int way, TierCall call)
        {
            var next = Info(it.Player, it.Unit).NextTier ?? throw new No(GrowthErrorCodes.LastTier);
            if (next.Call != call) throw new No(GrowthErrorCodes.WrongTier);
            if (call == TierCall.Awaken && it.Player.Progress.Unlocks.Any(u => u.What == Unlock.Awakening && !u.Open)) throw new No(ProgressErrorCodes.FeatureLocked);
            if (way < 0 || way >= next.Ways.Length) throw new No(GrowthErrorCodes.UnknownWay);
            if (it.Unit.Level < next.Level) throw new No(GrowthErrorCodes.LevelTooLow);
            it.Pays.AddRange(next.Ways[way].Needs.Select(n => new ItemCount { Item = n.Item, Count = n.Count }));
            it.Unit.Tier++;
        }

        /// <summary>As the server since T-087: all of them or none, stones after duplicates, and no more breaks than are left.</summary>
        private static void Break(Try it, LimitBreakRequest request)
        {
            var now = Info(it.Player, it.Unit);
            var (ids, stones, tokens) = (Ids(request), request.With == BreakWith.Stone ? Math.Max(1, request.Stones) : request.Stones, request.With == BreakWith.DuplicateForTokens);
            if (ids.Length + stones is < 1 or > 5) throw new No(GrowthErrorCodes.BadCount);
            if (ids.Distinct().Count() < ids.Length) throw new No(GrowthErrorCodes.SameUnit);
            foreach (var id in ids)
            {
                var other = it.Player.Units.SingleOrDefault(u => u.Id == id) ?? throw new No(GrowthErrorCodes.Changed);
                if (other.Id == it.Unit.Id) throw new No(GrowthErrorCodes.SameUnit);
                if (other.Unit != it.Unit.Unit) throw new No(GrowthErrorCodes.OtherKind);
                if (other.Locked) throw new No(BoxErrorCodes.UnitLocked);
                if (it.Player.Teams.Any(t => t.Units.Contains(other.Id))) throw new No(BoxErrorCodes.UnitInTeam);
                if (it.Player.Items.Any(i => i.WornBy == other.Id)) throw new No(BoxErrorCodes.UnitEquipped);
                var kept = tokens ? 0 : Math.Min(other.Luck, now.MaxLuck - it.Unit.Luck);
                it.Unit.Luck += kept;
                it.Duplicates.Add(new UsedDuplicate { Unit = Copy(other), KeptLuck = kept, LostLuck = other.Luck - kept });
            }
            if (tokens)
            {
                if (now.TokensForDuplicate == 0) throw new No(GrowthErrorCodes.CanStillBreak);
                it.Gets.Add(new ItemCount { Item = "dupe_token", Count = now.TokensForDuplicate * ids.Length });
                return;
            }
            if (ids.Length + stones > now.MaxBreaks - it.Unit.Breaks) throw new No(GrowthErrorCodes.MaxBreaks);
            if (stones > 0) it.Pays.AddRange(now.Stone!.Needs.Select(n => new ItemCount { Item = n.Item, Count = n.Count * stones }));
            it.Unit.Breaks += ids.Length + stones;
        }
    }
}
