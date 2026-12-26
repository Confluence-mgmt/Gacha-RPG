using System.Globalization;

namespace Game.RoomBots;

/// <summary>What the kernel knows about a process. Nobody has to ask the process, and it does not have to be well.</summary>
/// <param name="Ran">Seconds of a core.</param>
/// <param name="Waited">Seconds in which a thread was ready and got no core, all threads together: how full the machine was, not how good the program is.</param>
/// <param name="Resident">Bytes.</param>
public readonly record struct Usage(double Ran, double Waited, long Resident)
{
    private const double TicksPerSecond = 100; // USER_HZ, the same on every Linux that .NET runs on

    /// <summary>With all its threads that are alive.</summary>
    public static Usage Of(int process)
    {
        var waited = 0.0;
        foreach (var thread in Directory.GetDirectories($"/proc/{process}/task"))
        {
            try
            {
                waited += double.Parse(File.ReadAllText($"{thread}/schedstat").Split(' ')[1], CultureInfo.InvariantCulture) / 1e9;
            }
            catch (Exception e) when (e is IOException or IndexOutOfRangeException)
            {
                // It ended at this moment.
            }
        }
        var stat = Stat(process);
        return new((stat[11] + stat[12]) / TicksPerSecond, waited, stat[21] * Environment.SystemPageSize);
    }

    /// <summary>A process with its children, those that have ended too. For Postgres, which has one for each connection.</summary>
    public static double RanWithChildren(int process)
    {
        var all = Stat(process) is var own ? own[11] + own[12] + own[13] + own[14] : 0;
        foreach (var folder in Directory.GetDirectories("/proc").Where(folder => int.TryParse(Path.GetFileName(folder), out _)))
        {
            try
            {
                var stat = Stat(int.Parse(Path.GetFileName(folder), CultureInfo.InvariantCulture));
                if (stat[1] == process) all += stat[11] + stat[12];
            }
            catch (IOException)
            {
                // It ended at this moment.
            }
        }
        return all / TicksPerSecond;
    }

    /// <summary>Of the whole machine: seconds of all cores that were busy since it started.</summary>
    public static double MachineRan()
    {
        var parts = File.ReadLines("/proc/stat").First().Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(part => double.Parse(part, CultureInfo.InvariantCulture)).ToArray();
        return (parts.Take(8).Sum() - parts[3] - parts[4]) / TicksPerSecond;
    }

    /// <summary>The numbers of /proc/(pid)/stat from its third field on, "man 5 proc". The second one is a name, and may have spaces in it.</summary>
    private static long[] Stat(int process)
    {
        var text = File.ReadAllText($"/proc/{process}/stat");
        return [.. text[(text.LastIndexOf(')') + 2)..].Split(' ').Select((part, place) => place == 0 ? 0 : long.TryParse(part, CultureInfo.InvariantCulture, out var number) ? number : 0)];
    }
}
