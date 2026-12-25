using Game.Sim;

namespace Game.Balance;

/// <summary>What a tick costs a server.</summary>
public static class Work
{
    public static int Of(Battle battle)
    {
        int units = 0, running = 0;
        foreach (var unit in battle.State.Units)
        {
            if (!unit.Present) continue;
            units++;
            running += unit.Status.Running.Count + unit.Gauge.Generators.Count;
        }

        return units + running + battle.Events.Count;
    }
}
