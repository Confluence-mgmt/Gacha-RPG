namespace Game.Server.Wallet;

/// <summary>The crystals of one player and what is owed. Nobody has both. No database in here.</summary>
internal readonly record struct Crystals(long Paid, long Free, long Owed)
{
    public static Crystals Of(IReadOnlyDictionary<string, long> rows) => new(
        rows.GetValueOrDefault(WalletItems.CrystalsPaid), rows.GetValueOrDefault(WalletItems.CrystalsFree), rows.GetValueOrDefault(WalletItems.CrystalsOwed));

    /// <summary>Bought ones go first, then free ones, and the rest is owed.</summary>
    public Crystals TakeBack(long count)
    {
        var paid = Math.Min(count, Paid);
        var free = Math.Min(count - paid, Free);
        return new(Paid - paid, Free - free, Owed + (count - paid - free));
    }

    /// <summary>What is there pays what is owed.</summary>
    public Crystals PayDebt() => Owed == 0 ? this : (this with { Owed = 0 }).TakeBack(Owed);

    /// <summary>
    /// Everything that ever happened to the crystals, played again from the beginning, without what is undone. Spending takes free
    /// ones first, so it is not enough to add up: what was spent after a refund would have cost other crystals without it.
    /// </summary>
    /// <param name="entries">From the ledger, in the order in which they happened.</param>
    /// <param name="takenBack">In the same order: the last entry before it, and how many.</param>
    public static Crystals Replay(IEnumerable<CrystalEntry> entries, IEnumerable<(long After, long Count)> takenBack)
    {
        var now = default(Crystals);
        var taken = new Queue<(long After, long Count)>(takenBack);
        foreach (var entry in entries)
        {
            TakeUpTo(entry.Id);
            now = entry.Change < 0 ? now.Spend(-entry.Change)
                : (entry.IsPaid ? now with { Paid = now.Paid + entry.Change } : now with { Free = now.Free + entry.Change }).PayDebt();
        }
        TakeUpTo(long.MaxValue);
        return now;

        void TakeUpTo(long next)
        {
            while (taken.TryPeek(out var first) && first.After < next) now = now.TakeBack(taken.Dequeue().Count);
        }
    }

    private Crystals Spend(long count)
    {
        var free = Math.Min(count, Free);
        return Paid >= count - free ? this with { Free = Free - free, Paid = Paid - (count - free) }
            : throw new InvalidOperationException("The ledger of the crystals spends more than there was");
    }
}

/// <summary>A line of the ledger. A price that took both kinds has two, and played one after the other they are the same price.</summary>
internal readonly record struct CrystalEntry(long Id, bool IsPaid, long Change);
