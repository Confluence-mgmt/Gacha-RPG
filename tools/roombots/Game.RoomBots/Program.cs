using System.Globalization;
using Game.RoomBots;

if (args is [Host.Argument, .. var rest]) return await Host.RunAsync(rest);
if (args is [Witness.Argument, var address]) return await Witness.RunAsync(address);

const string Help = """
    Bots play raid rooms over the real hub. README.md says what is counted.

      --check          the run of the check instead, 20 short rooms. As the first option
      --rooms N        how many rooms (20)
      --at-once N      how many of them at one time (as many as --rooms)
      --seed N         another crowd (51)
      --room N         only this room of the crowd, as it was, and its plan
      --raid ID        bots_boss, the fight of the game (without this), bots_short, which is lost, or bots_easy, which is won. Given twice: the rooms take turns
      --cores N        cores for the server (all)
      --pace MS        from one opening to the next (100)
      --weigh          collect once when all rooms are open, to see what a room weighs. It stops the server for a moment
      --set NAME=VALUE a setting of the server, such as Rooms__RoomsPerLoop=1000
      --hold S         keep the server so many seconds at the end, for whoever wants to look into its memory
      --folder PATH    for the log of the server, and what was played in a room with a fault (a new one in /tmp)
    """;

var order = new Order { Raids = [], Rooms = 20, AtOnce = 0, Say = text => Console.WriteLine($"{DateTime.UtcNow:HH:mm:ss} {text}") };
for (var i = 0; i < args.Length; i++)
{
    string Value() => ++i < args.Length ? args[i] : throw new ArgumentException($"{args[i - 1]} needs a value");
    int Number() => int.Parse(Value(), CultureInfo.InvariantCulture);
    switch (args[i])
    {
        case "--check": order = Order.Check with { Say = order.Say, AtOnce = 0 }; break;
        case "--rooms": order = order with { Rooms = Number() }; break;
        case "--at-once": order = order with { AtOnce = Number() }; break;
        case "--seed": order = order with { Seed = ulong.Parse(Value(), CultureInfo.InvariantCulture) }; break;
        case "--room": order = order with { Only = Number() }; break;
        case "--raid": order = order with { Raids = [.. order.Raids, Value() is var id && Array.Find(Content.All, raid => raid.Id == id) is { } raid ? raid : throw new ArgumentException($"no raid {id}")] }; break;
        case "--cores": order = order with { Cores = Number() }; break;
        case "--pace": order = order with { PaceMs = Number() }; break;
        case "--weigh": order = order with { Weigh = true }; break;
        case "--set": order = order with { Settings = [.. order.Settings, Value().Split('=', 2) is [var name, var value] ? (name, value) : throw new ArgumentException("--set NAME=VALUE")] }; break;
        case "--hold": order = order with { HoldS = Number() }; break;
        case "--folder": order = order with { Folder = Path.GetFullPath(Value()) }; break; // the server has another folder to start from
        default: Console.WriteLine(Help); return args[i] == "--help" ? 0 : 2;
    }
}
if (order.Raids.Length == 0) order = order with { Raids = [Content.Boss] };
if (order.Raids.Contains(Content.Boss) && order.Raids.Contains(Content.Short)) throw new ArgumentException("bots_short has a time limit that the boss would have too");
if (order.AtOnce == 0) order = order with { AtOnce = order.Rooms };
if (order.Only is null && order.HoldMs is null) order = order with { WarmUp = Math.Min(order.AtOnce, order.Rooms) };
if (order.Folder == "") order = order with { Folder = Directory.CreateTempSubdirectory("T-051-roombots-").FullName };
if (order.Only is { } only) Console.WriteLine(Plan.Of(order.Seed, only, order.RaidOf(only).Ticks));

var outcome = await Crowd.RunAsync(order);
Console.WriteLine(Table.Of(outcome));
return outcome.Verdict.IsGood ? 0 : 1;
