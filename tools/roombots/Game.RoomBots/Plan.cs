using System.Text;
using Game.Sim;

namespace Game.RoomBots;

/// <summary>How a connection is lost: the phone closes it, or nothing comes from it any more and nobody is told.</summary>
public enum Gone { HangsUp, FallsSilent }

/// <param name="At">The tick on the screen of this phone.</param>
/// <param name="BackAfterMs">Null: never.</param>
public sealed record Trouble(int At, Gone How, int? BackAfterMs);

/// <param name="IsTwice">The app hears no answer for a moment and sends it again, with the same id.</param>
public sealed record PlannedTap(int Tick, int Unit, InputAction Action, int Target, bool IsTwice = false);

/// <summary>One player: the line, and what goes wrong in which tick of the fight.</summary>
/// <param name="LeavesAt">On purpose, in this tick.</param>
/// <param name="FirstUnit">Where the list of units begins.</param>
public sealed record BotPlan(
    int Number, LinePlan Line, bool IsIdle, int? LeavesAt, Trouble[] Troubles, bool LeavesLobby, bool FallsOutInCountdown, int CountdownBackAfterMs, int FirstUnit, ulong Seed)
{
    /// <summary>Auto is off for skills and Arts from the start. Only then a takeover has something to switch.</summary>
    public bool IsByHand => Taps().FirstOrDefault() is { Tick: 1, Action: InputAction.SetAuto };

    /// <summary>One about every second, as long as anybody asks. Slower or faster is another player.</summary>
    /// <remarks>Unit is a number from 0 on, for whoever brings more than one.</remarks>
    public IEnumerable<PlannedTap> Taps()
    {
        if (IsIdle) yield break;
        var (dice, again) = (new Dice(Seed, 2), new Dice(Seed, 3));
        var most = dice.Between(SimInfo.TicksPerSecond, 3 * SimInfo.TicksPerSecond);
        // Half of them play by hand. On auto a skill is used as soon as it is ready, and a tap would change nothing.
        var start = 0;
        if (dice.Chance(Mix.ByHand))
        {
            for (var unit = 0; unit < 4; unit++) yield return new(1 + unit, unit, InputAction.SetAuto, Auto(AutoSlot.Skill, AutoMode.Off));
            for (var unit = 0; unit < 4; unit++) yield return new(5 + unit, unit, InputAction.SetAuto, Auto(AutoSlot.Arts, AutoMode.Off));
            start = 8;
        }
        for (var tick = start; ;)
        {
            tick += dice.Between(1, most);
            var action = dice.Below(100) switch
            {
                < 40 => InputAction.Skill,
                < 55 => InputAction.Arts,
                < 62 => InputAction.TrueArts,
                < 65 => InputAction.SuperArts,
                < 73 => InputAction.Equip1,
                < 81 => InputAction.Equip2,
                < 89 => InputAction.Equip3,
                < 97 => InputAction.SetAuto,
                _ => InputAction.SetAutoArts,
            };
            var target = action switch
            {
                InputAction.SetAuto => Auto((AutoSlot)dice.Below(AutoState.Slots), (AutoMode)dice.Below(3)),
                InputAction.SetAutoArts => BattleInput.SetAutoArts(0, 0, 0, (AutoArts)dice.Below(3)).TargetSlot,
                _ => dice.Below(4) == 0 ? dice.Below(3) : BattleInput.AnyTarget,
            };
            yield return new(tick, dice.Below(4), action, target, again.Chance(Mix.TapTwice));
        }

        static int Auto(AutoSlot slot, AutoMode mode) => BattleInput.SetAuto(0, 0, 0, slot, mode).TargetSlot;
    }
}

/// <param name="Number">With the seed of the run this is all that is needed to have the same room again.</param>
public sealed record RoomPlan(ulong Seed, int Number, BotPlan[] Bots)
{
    /// <summary>Everybody who begins the fight leaves it on purpose. Only this keeps a room out of the 95%, and it is known before it opens.</summary>
    public bool IsLeftOut => Bots.All(bot => bot.LeavesLobby || bot.LeavesAt is not null);

    public override string ToString()
    {
        var text = new StringBuilder($"seed {Seed} room {Number}{(IsLeftOut ? ", everybody leaves" : "")}");
        foreach (var bot in Bots)
        {
            text.Append($"\n  {(bot.Number == 0 ? "host " : "guest")} {bot.Number}: {bot.Line.DelayMs}+{bot.Line.JitterMs} ms, loss {bot.Line.LossBp / 100.0:F1}%, from unit {bot.FirstUnit}");
            if (bot.IsIdle) text.Append(", never taps");
            if (bot.LeavesLobby) text.Append(", leaves the lobby");
            if (bot.FallsOutInCountdown) text.Append($", out in the countdown for {bot.CountdownBackAfterMs} ms");
            foreach (var trouble in bot.Troubles) text.Append($", {trouble.How} at {trouble.At} {(trouble.BackAfterMs is { } ms ? $"for {ms} ms" : "for good")}");
            if (bot.LeavesAt is { } at) text.Append($", leaves at {at}");
            if (!bot.IsIdle) text.Append($", taps {string.Join(' ', bot.Taps().Take(5).Select(tap => $"{tap.Tick}:{tap.Action}"))}");
        }
        return text.ToString();
    }
}

/// <summary>How often what happens, in percent. README.md has the same in words: change both.</summary>
public static class Mix
{
    public const int Four = 55, Three = 20, Two = 20;
    public const int Idle = 10, ByHand = 50, Leaves = 10, LosesConnection = 30, Twice = 25, Silent = 50, BackAtOnce = 40, BackLater = 45, LeavesLobby = 5, OutInCountdown = 5, TapTwice = 20;
}

public static class Plan
{
    /// <summary>Units in the box of each bot.</summary>
    private const int Party = 4;

    /// <param name="length">About how many ticks a fight of this raid takes, so that most of what is planned also happens.</param>
    public static RoomPlan Of(ulong seed, int number, int length)
    {
        var dice = new Dice(seed, (ulong)number + 1);
        var size = dice.Below(100) switch { < Mix.Four => 4, < Mix.Four + Mix.Three => 3, < Mix.Four + Mix.Three + Mix.Two => 2, _ => 1 };
        var bots = new BotPlan[size];
        for (var i = 0; i < size; i++) bots[i] = Bot(new(dice.Long(), 1), i, length);
        // One at a time in the lobby, and somebody has to stay.
        var quits = size > 1 && dice.Chance(Mix.LeavesLobby * size) ? dice.Below(size) : -1;
        // Friends who play together bring different ones: four of the healer would fight for minutes against anything.
        var first = dice.Below(Party);
        for (var i = 0; i < size; i++) bots[i] = bots[i] with { LeavesLobby = i == quits, FirstUnit = (first + (i == 0 ? 0 : i + Party - size)) % Party }; // 13.1: a host of three brings two
        return new(seed, number, bots);
    }

    /// <summary>
    /// The same crowd, but in some rooms the host does what section 13.4 is about, early and on a good line: in 20 rooms the dice bring that once or twice, and a slow machine can make it none. In the rooms 0, 2 and 4 they lose the
    /// connection and come back when auto has taken over, in 6, 8 and 10 they leave.
    /// </summary>
    public static RoomPlan ForCheck(ulong seed, int number, int length)
    {
        var plan = Of(seed, number, length);
        if (number is not (0 or 2 or 4 or 6 or 8 or 10)) return plan;
        var host = plan.Bots[0] with { Line = plan.Bots[0].Line with { DelayMs = 20, JitterMs = 10, LossBp = 0 }, IsIdle = false, LeavesLobby = false, FallsOutInCountdown = false };
        while (!host.IsByHand) host = host with { Seed = host.Seed + 1 };
        host = number < 6 ? host with { LeavesAt = null, Troubles = [new(20, number == 0 ? Gone.FallsSilent : Gone.HangsUp, 3_500)] } : host with { LeavesAt = 40, Troubles = [] };
        return plan with { Bots = [host, .. plan.Bots[1..]] };
    }

    private static BotPlan Bot(Dice dice, int number, int length)
    {
        var line = new LinePlan(dice.Between(10, 150), dice.Between(0, 40), dice.Between(0, 500), dice.Long());
        int? leaves = dice.Chance(Mix.Leaves) ? dice.Between(length / 10, length * 8 / 10) : null;
        var troubles = new List<Trouble>();
        if (dice.Chance(Mix.LosesConnection))
        {
            // Before the leaving, if there is one: whoever has left is not there to fall out.
            var last = leaves ?? length * 9 / 10;
            var first = dice.Between(1, Math.Max(1, last / 2));
            troubles.Add(new(first, How(), Back()));
            if (troubles[0].BackAfterMs is not null && dice.Chance(Mix.Twice)) troubles.Add(new(dice.Between(first + 1, Math.Max(first + 1, last - 1)), How(), Back()));
        }
        var isOut = dice.Chance(Mix.OutInCountdown);
        return new(number, line, dice.Chance(Mix.Idle), leaves, [.. troubles.Where(trouble => trouble.At < (leaves ?? int.MaxValue))], false, isOut, dice.Between(300, Math.Clamp(length * 25, 300, 8_000)), 0, dice.Long());

        Gone How() => dice.Chance(Mix.Silent) ? Gone.FallsSilent : Gone.HangsUp;

        // The auto rules take over after three seconds. At the most three quarters of the fight, so that somebody is back in a short one too.
        int? Back() => dice.Below(100) switch { < Mix.BackAtOnce => dice.Between(200, 2_500), < Mix.BackAtOnce + Mix.BackLater => dice.Between(3_500, Math.Clamp(length * 25, 3_500, 15_000)), _ => null };
    }
}

/// <summary>The dice of the sim: the same on every machine and in every version of .NET, which System.Random does not promise.</summary>
public sealed class Dice(ulong seed, ulong stream)
{
    private Pcg32 _dice = new(seed, stream);

    public int Below(int bound) => _dice.NextBelow(bound);

    /// <summary>Both can come.</summary>
    public int Between(int least, int most) => least + _dice.NextBelow(most - least + 1);

    public bool Chance(int percent) => _dice.NextBelow(100) < percent;

    public ulong Long() => ((ulong)_dice.NextUInt() << 32) | _dice.NextUInt();
}
