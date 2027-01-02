using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Contracts;

namespace Game.Results
{
    /// <summary>What a fight brought, as its pages show it.</summary>
    internal static class Drops
    {
        /// <summary>
        /// The goods of an event. They come from no list of drops: the server gives them for the energy of any fight while an event runs, so they stand in Received alone (T-238). What waits in the mail
        /// is not his yet.
        /// </summary>
        public static DropThing[] OfEvents(FinishBattleReply reply, GameConfig config)
        {
            bool IsOfEvent(string id) => config.Tables.CurrencyTable.TryFindById(id, out var row) && row.Kind == CurrencyKind.Event;
            return reply.Received.Lines.Where(l => l.As == ReceivedAs.Goods && IsOfEvent(l.Id)).GroupBy(l => l.Id)
                .Select(g => new DropThing { Kind = DropKind.Currency, Id = g.Key, Count = (int)Math.Min(int.MaxValue, g.Sum(l => l.Count) - Dropped(reply, g.Key)) }).Where(t => t.Count > 0).ToArray();
        }

        /// <summary>What has a chest in the upper row: the goods of an event are the first, so that no room is too small for them.</summary>
        public static DropThing[] Own(FinishBattleReply reply, GameConfig config) => OfEvents(reply, config).Concat(reply.Loot?.Own ?? Array.Empty<DropThing>()).ToArray();

        /// <summary>
        /// What the win brought beside the drops: for the first win of this stage, and for its goals. The first page counts it into "Gold earned", so the page of the drops has to name it, or two pages say two
        /// numbers (the robot saw 2,500 and then 1,000 after 1-5). Only from what the server says he gave: Received without the drops and the goods of an event.
        /// </summary>
        public static DropThing[] Beside(FinishBattleReply reply, GameConfig config)
        {
            var events = OfEvents(reply, config);
            return reply.Received.Lines.Where(l => l.As == ReceivedAs.Goods).GroupBy(l => l.Id)
                .Select(g => new DropThing
                {
                    Kind = config.Tables.CurrencyTable.TryFindById(g.Key, out _) ? DropKind.Currency : DropKind.Material,
                    Id = g.Key,
                    Count = (int)Math.Min(int.MaxValue, g.Sum(l => l.Count) - Dropped(reply, g.Key) - events.Where(e => e.Id == g.Key).Sum(e => (long)e.Count)),
                }).Where(t => t.Count > 0).ToArray();
        }

        /// <summary>All that the config promises for the first win is there: no goal ever gives so much of it (DropsPageTests).</summary>
        public static bool HasFirst(DropThing[] beside, GameConfig config, string stage) =>
            config.Tables.StageTable.TryFindById(stage, out var row) && row.Story is { First: { Count: > 0 } first } && first.All(r => beside.Any(b => b.Id == r.Id && b.Count >= r.Count));

        /// <summary>The same, as two groups: what the config promises for the first win, and the rest, which is for the goals. A thing that both give stands in both, each with its own part.</summary>
        public static (DropThing[] First, DropThing[] Goals) Groups(DropThing[] beside, GameConfig config, string stage)
        {
            if (!HasFirst(beside, config, stage)) return (Array.Empty<DropThing>(), beside);
            var promised = config.Tables.StageTable.FindById(stage).Story!.First;
            int Promised(string id) => promised.Where(r => r.Id == id).Sum(r => r.Count);
            DropThing[] With(Func<DropThing, int> count) => beside.Select(b => new DropThing { Kind = b.Kind, Id = b.Id, Count = count(b) }).Where(t => t.Count > 0).ToArray();
            return (With(b => Promised(b.Id)), With(b => b.Count - Promised(b.Id)));
        }

        /// <summary>A hero, crystals, or equipment of the highest rank: its chest waits for the others, and its moment is longer.</summary>
        public static bool IsRare(DropThing thing, GameConfig config) => thing.Kind == DropKind.Unit || thing.Id == "crystals"
            || thing.Kind == DropKind.Equipment && config.Tables.EquipmentTable.TryFindById(thing.Id, out var row) && row.Stars >= config.Tables.EquipmentTable.All.Max(e => e.Stars);

        private static long Dropped(FinishBattleReply reply, string id) => reply.Loot == null ? 0 : reply.Loot.Own.Concat(reply.Loot.Luck).Where(t => t.Id == id).Sum(t => (long)t.Count);
    }
}
