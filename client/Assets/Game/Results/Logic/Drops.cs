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

        /// <summary>A hero, crystals, or equipment of the highest rank: its chest waits for the others, and its moment is longer.</summary>
        public static bool IsRare(DropThing thing, GameConfig config) => thing.Kind == DropKind.Unit || thing.Id == "crystals"
            || thing.Kind == DropKind.Equipment && config.Tables.EquipmentTable.TryFindById(thing.Id, out var row) && row.Stars >= config.Tables.EquipmentTable.All.Max(e => e.Stars);

        private static long Dropped(FinishBattleReply reply, string id) => reply.Loot == null ? 0 : reply.Loot.Own.Concat(reply.Loot.Luck).Where(t => t.Id == id).Sum(t => (long)t.Count);
    }
}
