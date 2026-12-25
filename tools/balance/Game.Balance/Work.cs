using Game.Sim;

namespace Game.Balance;

/// <summary>
/// What a tick costs a server, in the unit of ReplayCostTests: how many numbers the hasher of the sim takes in the same time. A clock
/// would give another table on every machine, so this counts what is in the tick instead. The four prices come from the clock once: 20,000
/// ticks of twelve fights with 5 to 14 units, each the best of 40 tries (2026-12-25). The average of a fight is right within 3%, a
/// single tick within about a third. After a large change of the sim they need measuring again.
/// </summary>
public static class Work
{
    private const int Tick = 206;
    private const int Unit = 190;
    private const int Effect = 16;
    private const int Event = 70;

    public static int Of(Battle battle)
    {
        int units = 0, effects = 0;
        foreach (var unit in battle.State.Units)
        {
            if (!unit.Present) continue;
            units++;
            effects += unit.Status.Running.Count + unit.Gauge.Generators.Count;
        }

        return Of(units, effects, battle.Events.Count);
    }

    public static int Of(int units, int effects, int events) => Tick + Unit * units + Effect * effects + Event * events;
}
