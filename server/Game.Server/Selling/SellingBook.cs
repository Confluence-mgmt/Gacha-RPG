using System.Security.Cryptography;
using System.Text.Json;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Equipment;

namespace Game.Server.Selling;

/// <summary>A sale worked out but not done. The preview shows it, the sale does it, and there is only this one way for both.</summary>
/// <param name="Seen">The mark of all that it touches and shows.</param>
/// <param name="Step">Null when something is blocked.</param>
/// <param name="Items">Those of the list that are there, as they are.</param>
public sealed record SalePlan(string Seen, SellStep? Step, BlockedSale[] Blocked, ItemInfo[] Items)
{
    public string? Refused => Blocked.Length > 0 ? Blocked[0].Refused : null;
}

/// <summary>The rule of selling by hand. No database in here.</summary>
public sealed class SellingBook(SellingTerms terms, EquipmentBook equipment)
{
    /// <param name="ids">As they came from the phone, 1 to SellRequest.Most.</param>
    /// <param name="all">Everything that the player has in the box.</param>
    public SalePlan Plan(IReadOnlyList<long> ids, IReadOnlyList<OwnedItem> all)
    {
        var there = all.ToDictionary(item => item.Id);
        var times = ids.CountBy(id => id).ToDictionary();
        long[] each = [.. ids.Distinct()];
        BlockedSale[] blocked = [.. each.Select(id => new BlockedSale { ItemId = id, Refused = WhyNot(there.GetValueOrDefault(id), times[id]) ?? "" }).Where(line => line.Refused.Length > 0)];
        OwnedItem[] found = [.. each.Select(there.GetValueOrDefault).OfType<OwnedItem>()];

        SellStep? step = null;
        if (blocked.Length == 0)
        {
            var stay = all.Where(item => !times.ContainsKey(item.Id)).Select(item => item.Kind).ToHashSet(StringComparer.Ordinal);
            SellLine[] lines = [.. found.Select(item =>
            {
                var look = equipment.Look(item);
                return new SellLine { Item = look, Gold = terms.GoldFor(look.Stars), Grown = item.State != new ItemState(1, 0), LastOfKind = !stay.Contains(item.Kind) };
            })];
            step = new() { Items = lines, Gold = lines.Sum(line => (long)line.Gold) };
        }
        return new(Mark(new { ids, found, step, blocked }), step, blocked, [.. found.Select(item => item.ToInfo())]);
    }

    private static string? WhyNot(OwnedItem? item, int times) =>
        item is null ? SellingErrorCodes.Gone
        : times > 1 ? SellingErrorCodes.Twice
        : item.Locked ? BoxErrorCodes.ItemLocked
        : item.Worn is not null ? BoxErrorCodes.ItemWorn
        : null;

    /// <summary>As that of EquipmentBook, the way of ETag and If-Match (RFC 9110, 13.1.1). It protects no secret, a wrong one is only refused.</summary>
    private static string Mark<T>(T touched) => Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(touched)).AsSpan(0, 8));
}
