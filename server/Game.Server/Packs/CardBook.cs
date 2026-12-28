namespace Game.Server.Packs;

/// <summary>One bought card. A day of it comes only when no older card has one for that day.</summary>
/// <param name="Crystals">Each day.</param>
/// <param name="Days">All that were bought.</param>
/// <param name="Kept">Of them still paid for: fewer after a refund.</param>
/// <param name="Reached">So many of its days have come, up to <paramref name="CountedTo"/>.</param>
/// <param name="Given">For so many the player took the crystals.</param>
/// <param name="CountedTo">The last day of the game that was counted.</param>
public sealed record Card(long Number, long Crystals, int Days, int Kept, int Reached, int Given, DateOnly CountedTo)
{
    public int ToCome => Math.Max(0, Kept - Reached);

    /// <summary>So many days are paid for and not taken: those that are ready and those to come.</summary>
    public int Left => Math.Max(0, Kept - Given);

    public int Ready => Math.Max(0, Math.Min(Reached, Kept) - Given);
}

/// <summary>
/// How the days of cards go by. No database and no clock in here. Whatever changes the cards counts them to yesterday first, with the cards
/// as they were, and leaves today to whoever takes the crystals. So each day of the game belongs to one card at most, whatever happens on it.
/// </summary>
public static class CardBook
{
    /// <summary>Never backwards, and a day that was counted is never counted again.</summary>
    /// <param name="cards">All of one player, the oldest first.</param>
    /// <param name="day">Up to and with this one.</param>
    public static IReadOnlyList<Card> CountTo(IReadOnlyList<Card> cards, DateOnly day)
    {
        if (cards.Count == 0) return cards;
        var from = cards.Max(card => card.CountedTo);
        var to = day > from ? day : from;
        var left = to.DayNumber - from.DayNumber;
        var after = new List<Card>(cards.Count);
        foreach (var card in cards)
        {
            var come = Math.Min(left, card.ToCome);
            left -= come;
            after.Add(card with { Reached = card.Reached + come, CountedTo = to });
        }
        return after;
    }
}
