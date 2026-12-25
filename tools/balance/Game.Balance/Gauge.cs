using Game.Sim;

namespace Game.Balance;

/// <summary>Where the gauge of the units comes from. In one tick, from the events of the sim and the generators that pay in it.</summary>
public static class GaugeSources
{
    public readonly record struct Payment(int Source, int Target, long Amount);

    /// <summary>The generators that pay in the next tick. Asked before it, because one may end in it.</summary>
    public static List<Payment> PaymentsAfter(BattleState state)
    {
        var payments = new List<Payment>();
        for (var u = 0; u < state.PlayerCount; u++)
        {
            var list = state.Units[u].Gauge.Generators;
            for (var i = 0; i < list.Count; i++)
                if (list[i].Counts && Ticks.PaysSecond(state.Tick + 1, list[i].StartTick, list[i].Until)) payments.Add(new(list[i].Source, u, list[i].Effect.Amount));
        }

        return payments;
    }

    /// <summary>
    /// Orbs and gifts, in 1/1000. A gift and the payment of a generator are the same event; payments come last in a tick, so the last ones
    /// are taken for them. What a unit pays is no gain, and what it gets back because an action did not come to be is none either.
    /// </summary>
    public static (long Orbs, long Gifts) Count(IReadOnlyList<BattleEvent> events, List<Payment> payments)
    {
        long orbs = 0, gifts = 0;
        for (var i = events.Count - 1; i >= 0; i--)
        {
            var e = events[i];
            if (e.Type == BattleEventType.EtherDropped) orbs += e.Amount;
            if (e.Type != BattleEventType.GaugeChanged || e.Amount <= 0 || IsRefund(events, i)) continue;
            var paid = payments.FindIndex(p => p.Source == e.Source && p.Target == e.Target && e.Amount <= p.Amount);
            if (paid >= 0) payments.RemoveAt(paid);
            else gifts += e.Amount;
        }

        return (orbs, gifts);
    }

    // It stands right before the end of the action, and a unit gives it to itself.
    private static bool IsRefund(IReadOnlyList<BattleEvent> events, int i) =>
        i + 1 < events.Count && events[i + 1].Type == BattleEventType.ActionCancelled && events[i].Source == events[i].Target && events[i + 1].Source == events[i].Source;
}
