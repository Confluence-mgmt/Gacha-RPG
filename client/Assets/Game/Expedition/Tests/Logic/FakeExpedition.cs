using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Net.Tests;

namespace Game.Expedition.Tests
{
    /// <summary>Behind the three calls of the expedition, with the rules of the real server: ExpeditionService. A test changes what it needs.</summary>
    public sealed class FakeExpedition
    {
        public const long Hour = 3_600_000;

        private readonly FakePlayer _player;

        public FakeExpedition(FakePlayer player)
        {
            _player = player;
            player.Server
                .Read("IExpeditionService/GetExpedition", Page)
                .Change<SendHeroesRequest, ExpeditionInfo>("IExpeditionService/SendHeroes", Send)
                .Change<OpenChestRequest, OpenChestReply>("IExpeditionService/OpenChest", Open);
        }

        /// <summary>As config/expedition.json has them.</summary>
        public List<ExpeditionPlaceInfo> Places { get; } = new List<ExpeditionPlaceInfo>
        {
            Place("gate", "s1_3", 1, 2, ("gold", 300), ("xp_small", 3)),
            Place("harbor", "s1_10", 2, 6, ("gold", 1500), ("xp_big", 4)),
            Place("tree", "s2_10", 3, 12, ("gold", 4000), ("xp_big", 12), ("enhance_small", 2)),
        };

        public ExpeditionPlaceInfo this[string id] => Places.Single(p => p.Id == id);

        /// <summary>They left so many hours ago.</summary>
        public void Away(string place, double hours, params long[] units)
        {
            var left = _player.Server.TimeMs - (long)(hours * Hour);
            this[place].Journey = new JourneyInfo { LeftAtMs = left, BackAtMs = left + this[place].AwayMs, UnitIds = units, Units = units.Select(id => _player.Units.Single(u => u.Id == id).Unit).ToArray() };
        }

        private static ExpeditionPlaceInfo Place(string id, string after, int heroes, int hours, params (string, long)[] chest) =>
            new ExpeditionPlaceInfo { Id = id, After = after, Open = true, Heroes = heroes, AwayMs = hours * Hour, Chest = FakePlayer.Goods(chest) };

        private ExpeditionInfo Page() => new ExpeditionInfo
        {
            NowMs = _player.Server.TimeMs,
            // A copy: what the app holds does not change under it.
            Places = Places.Select(p => new ExpeditionPlaceInfo { Id = p.Id, After = p.After, Open = p.Open, Heroes = p.Heroes, AwayMs = p.AwayMs, Chest = p.Chest, Journey = p.Journey }).ToArray(),
        };

        private ExpeditionInfo Send(SendHeroesRequest request)
        {
            var place = this[request.Place];
            if (!place.Open) throw FakeServer.Refused(ExpeditionErrorCodes.Locked);
            if (place.Journey != null) throw FakeServer.Refused(ExpeditionErrorCodes.Taken);
            if (Places.Any(p => p.Journey != null && p.Journey.BackAtMs > _player.Server.TimeMs && p.Journey.UnitIds.Intersect(request.UnitIds).Any())) throw FakeServer.Refused(ExpeditionErrorCodes.HeroAway);
            if (request.UnitIds.Length != place.Heroes || request.UnitIds.Distinct().Count() != place.Heroes) throw new InvalidOperationException("the app sent the wrong number of heroes");
            Away(request.Place, 0, request.UnitIds);
            return Page();
        }

        private OpenChestReply Open(OpenChestRequest request)
        {
            var place = this[request.Place];
            if (place.Journey == null) throw FakeServer.Refused(ExpeditionErrorCodes.NoChest);
            if (_player.Server.TimeMs < place.Journey.BackAtMs) throw FakeServer.Refused(ExpeditionErrorCodes.NotBack);
            place.Journey = null;
            return new OpenChestReply { Received = _player.Got(place.Chest), Expedition = Page() };
        }
    }
}
