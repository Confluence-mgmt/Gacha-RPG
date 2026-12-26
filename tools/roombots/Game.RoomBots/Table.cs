using System.Text;

namespace Game.RoomBots;

/// <summary>What a run has to say, for people. REPORT.md is made of these.</summary>
public static class Table
{
    /// <summary>A core that is always full has no time for a bad moment. As RoomSettings.BusyFromMs has it: half of it stays free.</summary>
    private const double Usable = 0.5;

    public static string Of(Outcome run)
    {
        var (order, text) = (run.Order, new StringBuilder());
        var phones = run.Rooms.SelectMany(room => room.Phones).ToArray();
        var perRoom = run.Server.Ran / Math.Max(1, run.Fought);
        Line("run", $"seed {order.Seed}, {run.Rooms.Count} rooms of {order.Raid.Id}, {order.AtOnce} at once, {run.Seconds:F0} s. At the most {run.MostRooms} rooms and {run.MostPhones} phones");
        Line("server", $"{run.Host.Cores} cores, {run.Host.Loops} loops, {run.Server.Ran:F1} s of a core for {run.Fought:F0} s of fights: {perRoom * 1000:F1} ms a second and room, so {Usable / perRoom:F0} rooms on half a core, {1 / perRoom:F0} on a full one");
        Line("memory", $"{run.HeapBefore / 1e6:F1} MB before and {run.HeapAfter / 1e6:F1} MB after all rooms, collected, and {run.FreeBuffers / 1e6:F1} MB of free network buffers; the process had {run.MostResident / 1e6:F0} MB at the most"
            + (run.Weighed is { Rooms: > 0 } weighed ? $"; with {weighed.Rooms} rooms and {weighed.Phones} phones open {weighed.Heap / 1e6:F1} MB more, {weighed.Heap / 1e3 / weighed.Rooms:F0} kB a room" : ""));
        Line("rounds", $"{run.Rounds}, {run.RoundsOver:P2} later than 66; the fullest loop worked {run.Host.LoopBusy:P1} of the time");
        Line("witness", $"{run.Witness}, from question to answer");
        Line("machine", $"threads of the server were ready and got no core for {run.Server.Waited:F1} s; cores in use: server {run.Server.Ran / run.Seconds:F2}, database {run.Database / run.Seconds:F2}, bots {run.Bots / run.Seconds:F2}, all others {run.Others / run.Seconds:F2} of {Environment.ProcessorCount}");
        Line("bots", $"their timers were late: {run.BotsLate}");
        Line("fights", $"{string.Join(", ", run.Rooms.CountBy(room => room.Saved?.Result ?? "none").Select(kind => $"{kind.Value} {kind.Key}"))}, {run.Fought / Math.Max(1, run.Rooms.Count(room => room.Saved is not null)):F0} s each. The longest rooms: {string.Join(", ", run.Rooms.OrderByDescending(room => room.Seconds).Take(3).Select(room => $"{room.Plan.Number} with {room.Seconds:F0} s"))}");
        Line("phones", $"{phones.Length}: {string.Join(", ", phones.CountBy(phone => phone.State).Select(kind => $"{kind.Value} {kind.Key}"))} at the end; came back {phones.Sum(phone => phone.CameBack)} times");
        var dropped = phones.SelectMany(phone => phone.Dropped).ToArray();
        var good = phones.Where(phone => phone.Plan.Line.LossBp < 250).Sum(phone => phone.Dropped.Count);
        Line("dropped", $"{dropped.Length} connections without a plan{(dropped.Length == 0 ? "" : $", {good} of them with less than 2.5% loss, such as {string.Join("; ", dropped.Take(5))}")}; the server was too full {run.Rooms.Sum(room => room.Full)} times");
        var refused = phones.SelectMany(phone => phone.Refused).GroupBy(one => one.Key).Select(kind => $"{kind.Sum(one => one.Value)} {kind.Key}").ToArray();
        Line("taps", $"{phones.Sum(phone => phone.Taps)}, refused: {(refused.Length == 0 ? "none" : string.Join(", ", refused))}");
        Line("pay", Pay.IsChecked ? "checked" : "not looked at: T-050 part 2");
        text.Append(run.Verdict);
        return text.ToString();

        void Line(string name, string what) => text.AppendLine($"{name,-9} {what}");
    }
}
