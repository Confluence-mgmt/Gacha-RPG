using System.Collections.Concurrent;
using System.Text;
using Game.Contracts;
using Game.Server.Rooms;

namespace Game.RoomBots;

/// <summary>Where a phone was when the fight ended.</summary>
public enum PhoneEnd
{
    /// <summary>It never came so far. Whoever left the lobby stays here, and has nothing to say.</summary>
    Nowhere,
    There,
    /// <summary>Out of the connection. It came back after the end, or never.</summary>
    Away,
    /// <summary>Left on purpose.</summary>
    Left,
}

/// <summary>What one phone saw.</summary>
public sealed class PhoneFacts(BotPlan plan)
{
    public BotPlan Plan { get; } = plan;

    public PhoneEnd State { get; set; }

    /// <summary>The result, live or from GetLastRoomFight.</summary>
    public RoomOutcome? Heard { get; set; }

    /// <summary>The last tick and the state after it, as this phone worked them out itself.</summary>
    public (int Tick, ulong Hash)? End { get; set; }

    /// <summary>Hashes of the server that were the same here.</summary>
    public int Hashes;

    /// <summary>How many had to come: one with each full second of the fight that this phone saw live. Who is back only for the last moment has none, and is judged by the end.</summary>
    public int HashesDue;

    /// <summary>The player closed the app in front of the results, so the server holds the seat for a while.</summary>
    public bool MaySit { get; set; }

    /// <summary>Not one is allowed.</summary>
    public ConcurrentQueue<string> Wrong { get; } = [];

    /// <summary>What an honest app could not get over.</summary>
    public string? GaveUp { get; set; }

    public int Taps;

    /// <summary>How often each code came as the answer to a tap.</summary>
    public ConcurrentDictionary<string, int> Refused { get; } = [];

    /// <summary>Connections that ended without being planned.</summary>
    public ConcurrentQueue<string> Dropped { get; } = [];

    public int CameBack;
}

/// <param name="Result">Null: open.</param>
public sealed record SavedEnd(Guid Fight, string? Result, int? Ticks, ulong? Hash);

public sealed class RoomFacts(RoomPlan plan)
{
    public RoomPlan Plan { get; } = plan;

    public PhoneFacts[] Phones { get; } = [.. plan.Bots.Select(bot => new PhoneFacts(bot))];

    public Guid? Fight { get; set; }

    /// <summary>Why there was no fight, or why the script of the room broke off.</summary>
    public string? Why { get; set; }

    /// <summary>What the database says, after the run.</summary>
    public SavedEnd? Saved { get; set; }

    /// <summary>How often the server was too full to open it. It is tried again, like a player does.</summary>
    public int Full { get; set; }

    public double Seconds { get; set; }
}

/// <summary>What the server and the database still have when all is over. All 0 and empty, but <see cref="Seen"/> and <see cref="Grown"/>.</summary>
public sealed record Leftover
{
    public int Rooms { get; init; }
    public int Phones { get; init; }
    public int Fights { get; init; }
    public long OpenInDatabase { get; init; }
    public long FightersInDatabase { get; init; }

    /// <summary>Rooms, fights and phones that somebody still holds after a full collection.</summary>
    public string[] StillInMemory { get; init; } = [];

    /// <summary>The thread of each may still remember one room that is over. Why that is no fault: README.md.</summary>
    public int Loops { get; init; }

    /// <summary>What nothing explains.</summary>
    public int Held => StillInMemory.CountBy(name => name).Sum(kind => Math.Max(0, kind.Value - (kind.Key is nameof(LiveRoom) or nameof(RaidRoom) ? Loops : 0)));

    /// <summary>How many of them were watched. None is no proof.</summary>
    public int Seen { get; init; }

    /// <summary>Bytes of the heap after a full collection, more than before the first room.</summary>
    public long Grown { get; init; }

    /// <summary>Rooms had been played before the first measurement of the heap.</summary>
    public bool WasWarm { get; init; } = true;

    /// <summary>Lines of the server's log that are errors, after its start: that names what the config does not have yet.</summary>
    public int Errors { get; init; }

    public override string ToString() => $"{Rooms} rooms, {Phones} phones, {Fights} fights on the server; {OpenInDatabase} open fights and {FightersInDatabase} fighters in the database; "
        + $"{StillInMemory.Length} of {Seen} watched things still in memory{(StillInMemory.Length == 0 ? "" : " (" + string.Join(", ", StillInMemory.CountBy(name => name).Select(kind => $"{kind.Value} {kind.Key}")) + ")")}; "
        + $"heap {Grown / 1e6:+0.0;-0.0} MB; {Errors} errors in the log";
}

public sealed record Finding(bool IsGood, string Text)
{
    public override string ToString() => $"{(IsGood ? "good" : "BAD ")}  {Text}";
}

public sealed record Verdict(Finding Finish, Finding Truth, Finding Leftover, int Counted, int Finished)
{
    public bool IsGood => Finish.IsGood && Truth.IsGood && Leftover.IsGood;

    public override string ToString() => $"finish    {Finish}\ntruth     {Truth}\nleftover  {Leftover}";
}

/// <summary>The words of README.md as code. It was there before the first measurement.</summary>
public static class Judge
{
    /// <summary>Done when, 1.</summary>
    public const double LeastFinished = 0.95;

    /// <summary>For what a server fills once: pools, caches. The second number is for one that had no rooms before the first measurement, so that all of the once is in it.</summary>
    private const long HeapOnce = 2_000_000, HeapOnceCold = 5_000_000;

    /// <summary>A room with its fight and phones is many times that.</summary>
    private const long HeapPerRoom = 10_000;

    private const int MostNamed = 10;

    public static Verdict Of(IReadOnlyList<RoomFacts> rooms, Leftover left)
    {
        var counted = rooms.Where(room => !room.Plan.IsLeftOut).ToArray();
        var unfinished = counted.Select(room => (room.Plan.Number, Why: WhyNotFinished(room))).Where(room => room.Why is not null).ToArray();
        var finished = counted.Length - unfinished.Length;
        var wrong = rooms.SelectMany(room => WhatIsWrong(room).Select(what => (room.Plan.Number, Why: (string?)what))).ToArray();
        return new(
            new(counted.Length > 0 && finished >= LeastFinished * counted.Length, $"{finished} of {counted.Length} rooms finished, {rooms.Count - counted.Length} left out by plan{Named(unfinished)}"),
            new(rooms.Count > 0 && wrong.Length == 0, $"{rooms.Sum(room => room.Phones.Sum(phone => (long)phone.Hashes))} hashes were the same on phone and server, {wrong.Length} things wrong{Named(wrong)}"),
            new(left is { Rooms: 0, Phones: 0, Fights: 0, OpenInDatabase: 0, FightersInDatabase: 0, Held: 0, Seen: > 0, Errors: 0 } && left.Grown <= (left.WasWarm ? HeapOnce : HeapOnceCold) + (HeapPerRoom * rooms.Count), left.ToString()),
            counted.Length, finished);
    }

    /// <returns>Null: it did.</returns>
    public static string? WhyNotFinished(RoomFacts room)
    {
        if (room.Why is { } why) return why;
        if (room.Fight is not null && room.Saved is null && Array.Find(room.Phones, phone => phone.GaveUp is not null) is { } broken) return $"phone {broken.Plan.Number} gave up: {broken.GaveUp}";
        if (room.Fight is null || room.Saved is not { } saved) return "there was no fight";
        if (saved.Result is not ("won" or "lost")) return $"the fight is {saved.Result ?? "still open"}";
        var end = saved.Result == "won" ? RoomOutcome.Won : RoomOutcome.Lost;
        foreach (var phone in room.Phones)
        {
            var name = $"phone {phone.Plan.Number}";
            if (phone.GaveUp is { } gaveUp) return $"{name} gave up: {gaveUp}";
            if (phone.State == PhoneEnd.There && phone.Heard is null) return $"{name} was there and heard no result";
            if (phone.Heard is { } heard && heard != end) return $"{name} heard {heard}, and it is {saved.Result}";
        }
        return null;
    }

    private static IEnumerable<string> WhatIsWrong(RoomFacts room)
    {
        foreach (var phone in room.Phones)
        {
            var name = $"phone {phone.Plan.Number}";
            foreach (var what in phone.Wrong) yield return $"{name}: {what}";
            if (room.Saved is not { Result: "won" or "lost" } saved) continue;
            if (phone.State == PhoneEnd.There && phone.Heard is not null && phone.End is null) yield return $"{name} heard the result and has no end of its own";
            if (phone is { State: PhoneEnd.There, Hashes: 0, HashesDue: > 0 }) yield return $"{name} compared nothing";
            if (phone.End is { } end && (end.Tick != saved.Ticks || end.Hash != saved.Hash)) yield return $"{name} ended at tick {end.Tick} with {end.Hash:x16}, the server at {saved.Ticks} with {saved.Hash:x16}";
        }
    }

    private static string Named(IReadOnlyCollection<(int Room, string? Why)> all)
    {
        var text = new StringBuilder();
        foreach (var (room, why) in all.Take(MostNamed)) text.Append($"\n            room {room}: {why}");
        if (all.Count > MostNamed) text.Append($"\n            and {all.Count - MostNamed} more");
        return text.ToString();
    }
}
