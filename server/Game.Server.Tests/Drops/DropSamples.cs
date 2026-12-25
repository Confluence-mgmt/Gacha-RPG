using Game.Server.Drops;

namespace Game.Server.Tests.Drops;

/// <summary>The numbers of the spec, until they are in /config, and sources of numbers that a test can foresee.</summary>
internal static class DropSamples
{
    public const string Nothing = "nothing";
    public const string Main = "main_sword";

    public static LuckRules Luck { get; } = new()
    {
        ChancePerLuckBp = 100,
        SureFrom = null,
        Steps = [new(100, 2), new(120, 3), new(140, 4), new(160, 5), new(180, 6), new(200, 7), new(250, 8), new(300, 9)],
        HostCounts = 300,
        GuestCounts = 100,
        MostGuests = 3,
        RoomSlots = 15,
        Caps = [new(Stars: 3, Summoned: 60, Farmed: 60), new(4, 80, 80), new(5, 300, 120)],
        StartLowest = 1,
        StartHighest = 5,
        PerGem = 1,
    };

    public static DropTable<string> Boss { get; } = new("boss_test",
    [
        new(Nothing, 5_549), new(Main, 200, Main: true), new("stone_small", 3_000), new("stone_big", 1_250), new("ticket", 1),
    ]);

    public static DropTable<string> Lucky { get; } = new("luck_test", [new("gem", 7_500), new("soul", 2_500)]);

    public static StageDrops<string> Stage { get; } = new([Boss], Lucky, Luck, mainAfterClears: 20);

    /// <summary>Always this number. A smaller limit gets its highest number.</summary>
    public static Func<int, int> Always(int number) => limit => Math.Min(number, limit - 1);

    /// <summary>These numbers, one after the other. Asking for more than there are fails.</summary>
    public static Func<int, int> InTurn(params int[] numbers)
    {
        var next = 0;
        return limit =>
        {
            var number = numbers[next++];
            Assert.InRange(number, 0, limit - 1);
            return number;
        };
    }
}
