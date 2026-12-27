using System.Collections.Concurrent;
using System.Text;
using Game.Contracts;
using Game.Server.Rooms;
using Game.Sim;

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

    /// <summary>The last tick, the state after it and who has won, as this phone worked them out itself.</summary>
    public (int Tick, ulong Hash, BattleOutcome Outcome)? End { get; set; }

    public Guid Player { get; set; }

    /// <summary>In the fight. -1: it never saw one.</summary>
    public int Seat { get; set; } = -1;

    /// <summary>With what the fight began, for whoever wants to play it again.</summary>
    public RoomFightInfo? Info { get; set; }

    /// <summary>Everything that this phone was told of the fight.</summary>
    public Played? Played { get; set; }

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

    public ConcurrentQueue<TapFact> Taps { get; } = [];

    /// <summary>How often each code came as the answer to a tap.</summary>
    public ConcurrentDictionary<string, int> Refused { get; } = [];

    /// <summary>Connections that ended without being planned.</summary>
    public ConcurrentQueue<string> Dropped { get; } = [];

    /// <summary>Those that the plan ended, one after the other.</summary>
    public List<Absence> Absences { get; } = [];

    /// <summary>When the line itself let nothing through for about 3 seconds or more.</summary>
    public ConcurrentQueue<Hole> Holes { get; } = [];

    /// <summary>On purpose: the ticks on the screen when the player said so, and when the server had heard it.</summary>
    public (int Asked, int Answered)? Leaves { get; set; }

    public int CameBack;
}

public sealed class RoomFacts(RoomPlan plan)
{
    public RoomPlan Plan { get; } = plan;

    public PhoneFacts[] Phones { get; } = [.. plan.Bots.Select(bot => new PhoneFacts(bot))];

    public Guid? Fight { get; set; }

    /// <summary>Why there was no fight, or why the script of the room broke off.</summary>
    public string? Why { get; set; }

    /// <summary>What the database says, after the run.</summary>
    public SavedFight? Saved { get; set; }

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

    /// <summary>
    /// Whether rooms were played before the first look at the heap. Without them the growth is that of a server that just begins: compiled code, pools, connections. It says nothing about rooms, so then nobody judges it.
    /// </summary>
    public bool IsWarm { get; init; }

    /// <summary>Lines of the server's log that are errors, after its start: that names what the config does not have yet.</summary>
    public int Errors { get; init; }

    public override string ToString() => $"{Rooms} rooms, {Phones} phones, {Fights} fights on the server; {OpenInDatabase} open fights and {FightersInDatabase} fighters in the database; "
        + $"{StillInMemory.Length} of {Seen} watched things still in memory{(StillInMemory.Length == 0 ? "" : " (" + string.Join(", ", StillInMemory.CountBy(name => name).Select(kind => $"{kind.Value} {kind.Key}")) + ")")}; "
        + $"heap {Grown / 1e6:+0.0;-0.0} MB{(IsWarm ? "" : ", not judged: the server was cold")}; {Errors} errors in the log";
}

public sealed record Finding(bool IsGood, string Text)
{
    public override string ToString() => $"{(IsGood ? "good" : "BAD ")}  {Text}";
}

/// <param name="Suspects">The rooms with something wrong in what was played: <see cref="Crowd"/> writes down everything about them.</param>
public sealed record Verdict(Finding Finish, Finding Truth, Finding Deeds, Finding Lines, Finding Pay, Finding Leftover, int Counted, int Finished, IReadOnlyList<RoomFacts> Suspects)
{
    public bool IsGood => Finish.IsGood && Truth.IsGood && Deeds.IsGood && Lines.IsGood && Pay.IsGood && Leftover.IsGood;

    /// <summary>What there was to judge, over all rooms.</summary>
    public required Deeds[] Seen { get; init; }

    public override string ToString() => $"finish    {Finish}\ntruth     {Truth}\ndeeds     {Deeds}\nlines     {Lines}\npay       {Pay}\nleftover  {Leftover}";
}

/// <summary>The words of README.md as code. It was there before the first measurement.</summary>
public static class Judge
{
    /// <summary>Done when, 1.</summary>
    public const double LeastFinished = 0.95;

    /// <summary>For what a server fills once: pools, compiled code, caches.</summary>
    private const long HeapOnce = 2_000_000;

    /// <summary>A room with its fight and phones is many times that.</summary>
    private const long HeapPerRoom = 10_000;

    /// <summary>
    /// Of the taps that nothing kept from counting (<see cref="Deeds.InTheClear"/>). A tap is too late when the screen is more than a second behind: two or more losses in a row on a line with up to 5%, so
    /// about one in a hundred. A busy machine makes it more. One in ten is what a player would feel.
    /// </summary>
    public const double MostRefused = 0.10;

    /// <summary>One hole in one line takes all taps with it that the player makes in it, some ten with those sent twice. In 20 rooms with 170 taps that alone would be the limit, and it is no fault.</summary>
    private const int RefusedOnce = 10;

    /// <summary>Of the takeovers after a hang-up, and one more: <see cref="Deeds.Early"/>. The silence of 2 seconds that it needs comes about as rarely as the breaks below.</summary>
    private const double MostEarly = 0.10;

    /// <summary>
    /// Times that auto takes over because the line lets nothing through for 3 seconds, and the connection stays (<see cref="Deeds.WhileSilent"/>), for each phone and minute of a fight. It needs three losses in a row. With
    /// about 12 messages a second and between 0 and 5% loss that is 720 x 0.05^3 / 4 = 0.02 a minute. Five times that is still a bad line, more is a server that does not wait.
    /// </summary>
    public const double MostSilences = 0.1;

    /// <summary>So that a run of a few minutes is not red by bad luck: the 20 rooms of the check have 4 minutes, and there it would be 0 or 1.</summary>
    private const int SilencesOnce = 5;

    /// <summary>
    /// Connections that nobody planned, for each phone and minute of a fight. The server gives a phone up after 10 seconds of silence (T-088; before that it was 2 to 3, and this limit was that of the silences above). The line of
    /// the bots makes such a hole only with five losses in a row: 0.05^5 of 720 a minute are far below 0.001. The limit leaves room for a busy machine and none for a server that cuts phones off as before: 0.04 with 4 to 5% loss.
    /// </summary>
    public const double MostBreaks = 0.02;

    /// <summary>
    /// The 20 rooms of the check have 4 minutes, and beside them the lobbies and the ways back, which are not in the minutes. With the limit of 2 seconds that was 0 or 1 break a run on a full machine. One break for each phone is 60.
    /// </summary>
    private const int BreaksOnce = 2;

    private const int MostNamed = 10;

    /// <param name="unpaid">What <see cref="Pay"/> has found.</param>
    public static Verdict Of(IReadOnlyList<RoomFacts> rooms, Leftover left, IReadOnlyList<string> unpaid)
    {
        var counted = rooms.Where(room => !room.Plan.IsLeftOut).ToArray();
        var unfinished = counted.Select(room => (room.Plan.Number, Why: WhyNotFinished(room))).Where(room => room.Why is not null).ToArray();
        var finished = counted.Length - unfinished.Length;
        var wrong = rooms.SelectMany(room => WhatIsWrong(room).Select(what => (room.Plan.Number, Why: (string?)what))).ToArray();
        var deeds = rooms.Select(room => new Deeds(room)).ToArray();
        var undone = rooms.Zip(deeds).SelectMany(one => one.Second.Wrong.Select(what => (one.First.Plan.Number, Why: (string?)what))).ToArray();
        var (clear, refused) = (deeds.Sum(one => one.InTheClear), deeds.Sum(one => one.Refused));
        var breaks = rooms.Sum(room => room.Phones.Sum(phone => phone.Dropped.Count));
        var minutes = rooms.Sum(room => (room.Saved?.Ticks ?? 0) * (double)room.Phones.Count(phone => phone.Seat >= 0)) / (60 * SimInfo.TicksPerSecond);
        var (silences, mostSilences) = (deeds.Sum(one => one.WhileSilent), SilencesOnce + (MostSilences * minutes));
        var (early, hungUp) = (deeds.Sum(one => one.Early), deeds.Sum(one => one.AfterHangUp));
        return new(
            new(counted.Length > 0 && finished >= LeastFinished * counted.Length, $"{finished} of {counted.Length} rooms finished, {rooms.Count - counted.Length} left out by plan{Named(unfinished)}"),
            new(rooms.Count > 0 && wrong.Length == 0, $"{rooms.Sum(room => room.Phones.Sum(phone => (long)phone.Hashes))} hashes were the same on phone and server, {wrong.Length} things wrong{Named(wrong)}"),
            new(undone.Length == 0 && refused <= RefusedOnce + (MostRefused * clear) && early <= 1 + (MostEarly * hungUp) && silences <= mostSilences, $"{refused} of {clear} taps in the clear refused, {RefusedOnce + (MostRefused * clear):F0} are allowed; {deeds.Sum(one => one.Repeated)} sent twice counted once; auto took over {deeds.Sum(one => one.TakenOver)} times after a loss, {early} of them early,"
                + $" and {deeds.Sum(one => one.TakenOverFromLeaver)} times after leaving, and gave back {deeds.Sum(one => one.Restored)} times; {silences} times in a hole of the line with the connection there, {mostSilences:F0} are allowed; {undone.Length} things wrong{Named(undone)}"),
            new(breaks <= BreaksOnce + (MostBreaks * minutes), $"{breaks} connections broke without a plan in {minutes:F0} minutes of all phones, {BreaksOnce + (MostBreaks * minutes):F0} are allowed"),
            new(unpaid.Count == 0, $"{unpaid.Count} things wrong{string.Concat(unpaid.Take(MostNamed).Select(what => $"\n            {what}"))}"),
            new(left is { Rooms: 0, Phones: 0, Fights: 0, OpenInDatabase: 0, FightersInDatabase: 0, Held: 0, Seen: > 0, Errors: 0 } && (!left.IsWarm || left.Grown <= HeapOnce + (HeapPerRoom * rooms.Count)), left.ToString()),
            counted.Length, finished, [.. rooms.Where(room => wrong.Concat(undone).Any(one => one.Number == room.Plan.Number))])
        { Seen = deeds };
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
            if (phone.End is { } own && (own.Outcome == BattleOutcome.Victory) != (saved.Result == "won")) yield return $"{name} saw {own.Outcome} on its own screen, and the server says {saved.Result}";
            if (phone is { End.Outcome: BattleOutcome.Running, State: PhoneEnd.There }) yield return $"{name} heard the result in the middle of the fight, at tick {phone.End.Value.Tick}";
            if (phone is { State: PhoneEnd.There, Hashes: 0, HashesDue: > 0 }) yield return $"{name} compared nothing";
            if (phone.End is { } end && (end.Tick != saved.Ticks || end.Hash != saved.Hash)) yield return $"{name} ended at tick {end.Tick} with {end.Hash:x16}, the server at {saved.Ticks} with {saved.Hash:x16}";
            foreach (var what in WhatIsStored(phone, saved)) yield return what;
        }
    }

    /// <summary>What the server wrote about each player, against what the phones know.</summary>
    private static IEnumerable<string> WhatIsStored(PhoneFacts phone, SavedFight saved)
    {
        if (Array.Find(saved.Seats, seat => seat.Player == phone.Player) is not { } seat) yield break;
        var name = $"phone {phone.Plan.Number}";
        // After the last tick there is nothing to leave, and the last ones may not have been on the screen.
        var hasLeft = phone is { State: PhoneEnd.Left, Leaves: { } leaves } && leaves.Answered + 5 < saved.Ticks;
        if (hasLeft && seat.State != "none") yield return $"{name} left in tick {phone.Leaves!.Value.Answered}, and is {seat.State}";
        if (phone.State != PhoneEnd.Left && seat.State != "paid") yield return $"{name} did not leave, and is {seat.State}";
        if (phone.Taps.Any(tap => tap.IsAccepted) && seat.Acted != true) yield return $"{name} tapped, and the server says that it did nothing";
        if (phone.Taps.All(tap => tap.IsRefused) && seat.Acted != false) yield return $"{name} did nothing, and the server says that it tapped";
    }

    private static string Named(IReadOnlyCollection<(int Room, string? Why)> all)
    {
        var text = new StringBuilder();
        foreach (var (room, why) in all.Take(MostNamed)) text.Append($"\n            room {room}: {why}");
        if (all.Count > MostNamed) text.Append($"\n            and {all.Count - MostNamed} more");
        return text.ToString();
    }
}
