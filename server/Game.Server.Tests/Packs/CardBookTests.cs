using Game.Server.Packs;

namespace Game.Server.Tests.Packs;

/// <summary>The days of cards against a calendar in which each day is written down by hand.</summary>
public sealed class CardBookTests
{
    private static readonly DateOnly First = new(2026, 12, 25);

    [Fact]
    public void EachDayBelongsToOneCard()
    {
        for (var seed = 0; seed < 300; seed++)
        {
            var random = new Random(seed);
            var cards = new List<Card>();
            var today = First;
            // For each day which card had it, and what was taken of each card.
            var days = new Dictionary<DateOnly, long>();
            for (var step = 0; step < 60; step++)
            {
                switch (random.Next(5))
                {
                    case 0:
                    case 1:
                        // The server never closes, so the days go by one after the other, seen or not.
                        for (var i = random.Next(12); i > 0; i--)
                        {
                            Pass();
                            today = today.AddDays(1);
                        }
                        break;
                    case 2:
                        cards = [.. CardBook.CountTo(cards, today.AddDays(-1))];
                        cards.Add(new(cards.Count + 1, 2, 7, 7, 0, 0, cards.Count == 0 ? today.AddDays(-1) : cards[0].CountedTo));
                        break;
                    case 3 when cards.Count > 0:
                        cards = [.. CardBook.CountTo(cards, today.AddDays(-1))];
                        var one = random.Next(cards.Count);
                        cards[one] = cards[one] with { Kept = random.Next(8) };
                        break;
                    default:
                        if (cards.Count > 0) Pass(); // who has no card has none that the day could be counted for
                        cards = [.. CardBook.CountTo(cards, today.AddDays(-random.Next(3))).Select(card => card with { Given = card.Given + card.Ready })]; // also with a clock that went back
                        cards = [.. CardBook.CountTo(cards, today).Select(card => card with { Given = card.Given + card.Ready })];
                        break;
                }
                var counted = CardBook.CountTo(cards, today);
                Assert.All(counted, card => Assert.True(card.Given <= card.Reached && card.Reached <= card.Days && card.Ready >= 0));
                Assert.True(counted.Sum(card => card.Reached) <= today.DayNumber - First.DayNumber + 1, $"{seed}: more days than there were");
                var seen = CardBook.CountTo(cards, today.AddDays(-1));
                foreach (var card in seen) Assert.Equal(days.Count(day => day.Key < today && day.Value == card.Number), card.Reached - (card.CountedTo == today ? TodayOf(card) : 0));
            }

            void Pass()
            {
                // By hand: the oldest card that still has a day of its own takes this one.
                if (days.ContainsKey(today)) return;
                var next = cards.FirstOrDefault(card => days.Values.Count(number => number == card.Number) < card.Kept);
                days.Add(today, next?.Number ?? 0); // a day that went by without a card never comes again
            }

            int TodayOf(Card card) => days.TryGetValue(today, out var number) && number == card.Number ? 1 : 0;
        }
    }

    [Fact]
    public void NothingComesTwiceAndNothingRunsBack()
    {
        var card = new Card(1, 2, 30, 30, 0, 0, First.AddDays(-1));
        Assert.Equal(1, CardBook.CountTo([card], First)[0].Reached);
        var later = CardBook.CountTo([card], First.AddDays(9));
        Assert.Equal((10, 20, First.AddDays(9)), (later[0].Ready, later[0].ToCome, later[0].CountedTo));
        Assert.Equal(later, CardBook.CountTo(later, First));
        Assert.Equal(later, CardBook.CountTo(later, First.AddDays(9)));
        Assert.Equal((30, 0), CardBook.CountTo(later, DateOnly.MaxValue)[0] is var all ? (all.Ready, all.ToCome) : default);
        Assert.Empty(CardBook.CountTo([], First));
    }
}
