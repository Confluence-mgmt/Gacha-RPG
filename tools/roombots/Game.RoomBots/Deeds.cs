using Game.Sim;

namespace Game.RoomBots;

/// <summary>One tap as the phone sent it, and what the server said to it.</summary>
/// <param name="Seen">The tick on the screen.</param>
public sealed class TapFact(int seen, int unit, InputAction action, int target)
{
    private int _yes, _no;

    public int Seen { get; } = seen;

    public (int Unit, InputAction Action, int Target) What { get; } = (unit, action, target);

    /// <summary>"It counts", at least once.</summary>
    public bool IsAccepted => Volatile.Read(ref _yes) > 0;

    /// <summary>Sent twice with one id, and both times "it counts".</summary>
    public bool IsRepeated => Volatile.Read(ref _yes) > 1;

    /// <summary>The server said no, and never yes. Neither is also possible: then nobody knows.</summary>
    public bool IsRefused => !IsAccepted && Volatile.Read(ref _no) > 0;

    public void Answer(string? no) => Interlocked.Increment(ref no is null ? ref _yes : ref _no);
}

/// <summary>A time without a connection that the plan wanted.</summary>
/// <param name="From">The tick on the screen. -1: before the fight.</param>
public sealed record Absence(int From, Gone How)
{
    /// <summary>The tick on the screen when the last message before it reached the server. Null: nobody knows. The time of 13.4 counts from there at the earliest.</summary>
    public int? Heard { get; init; }

    /// <summary>The fight that the server showed on the way back was at this tick. Null: it never came back into it.</summary>
    public int? Back { get; set; }
}

/// <summary>What was played, as one phone heard it.</summary>
/// <param name="Tick">Up to here.</param>
/// <param name="IsWhole">This phone saw the end.</param>
/// <param name="Units">Who sat where, and with which auto settings it began.</param>
public sealed record Played(int Tick, bool IsWhole, IReadOnlyList<BattleInput> Inputs, (int Seat, int Unit, AutoMode[] Auto)[] Units);

/// <summary>
/// Section 13.4 against the inputs that everybody got: does each tap count once, does nothing count that nobody tapped, and does auto come and go when it should? Pure, and it asks the rules of the server for
/// nothing: the numbers here are those of the spec.
/// </summary>
public sealed class Deeds
{
    /// <summary>13.4: "after 3 seconds".</summary>
    private const int AutoAfter = 3 * SimInfo.TicksPerSecond;

    /// <summary>
    /// So much later is still in time. The screen is behind the server by the line, and the server hears of the loss when its question stays without an answer: at the most 3 s after the last sign of life, so just as the time is
    /// over. What is left is the line (0.2 s one way, 1 s with two losses in a row) and a busy machine.
    /// </summary>
    private const int AutoSlack = 3 * SimInfo.TicksPerSecond;

    /// <summary>And so much sooner.</summary>
    private const int AutoEarly = LifeSigns.ClocksMs * SimInfo.TicksPerSecond / 1_000;

    /// <summary>The phone hears of the ticks every third one, and auto takes over in the next. The answer to "I leave" comes behind all ticks that the server had played.</summary>
    private const int LeaveSlack = 5;

    /// <summary>The server lets in what was tapped up to a second ago, and it counts in the tick after that.</summary>
    private const int TapWithin = SimInfo.TicksPerSecond + 1;

    /// <summary>A tap so short before the end, a loss or the leaving may come too late, and that is nobody's fault.</summary>
    private const int Clear = 2 * SimInfo.TicksPerSecond;

    private readonly List<string> _wrong = [];
    private readonly Played _played;

    public Deeds(RoomFacts room)
    {
        // The phone that knows most. Whether all know the same is for the hashes to say.
        if (room.Phones.Where(phone => phone.Played is not null).MaxBy(phone => (phone.Played!.IsWhole, phone.Played.Tick)) is not { } best)
        {
            _played = new(0, false, [], []);
            return;
        }
        _played = best.Played!;
        foreach (var phone in room.Phones.Where(phone => phone.Seat >= 0)) Look(phone);
    }

    public IReadOnlyList<string> Wrong => _wrong;

    /// <summary>Taps that nothing kept from counting, and how many of them the server did not take.</summary>
    public int InTheClear { get; private set; }

    public int Refused { get; private set; }

    /// <summary>Taps that were sent twice, accepted twice, and there once.</summary>
    public int Repeated { get; private set; }

    /// <summary>Auto had something to switch on after a loss, did it in time, and all was as before when the player came back.</summary>
    public int TakenOver { get; private set; }

    public int Restored { get; private set; }

    /// <summary>
    /// After a hang-up, and sooner than 3 seconds behind it. That is no fault by itself: the time counts from the last sign of life, and a phone on a bad line can have been silent for two seconds before it hangs up. When
    /// it is more than now and then, the server does not wait. Sooner than 3 seconds behind the last message that got through is a fault each time, however the phone was lost: <see cref="Absence.Heard"/>.
    /// </summary>
    public int Early { get; private set; }

    /// <summary>Auto took over although the connection was there, because the line had let nothing through for 3 seconds, and all was as before afterwards. Only a <see cref="Hole"/> that the line itself saw is a reason.</summary>
    public int WhileSilent { get; private set; }

    /// <summary>All of them after a hang-up.</summary>
    public int AfterHangUp { get; private set; }

    /// <summary>The same for whoever left.</summary>
    public int TakenOverFromLeaver { get; private set; }

    private void Look(PhoneFacts phone)
    {
        var name = $"phone {phone.Plan.Number}";
        var all = _played.Inputs.Where(input => input.PlayerSlot == phone.Seat).ToArray();
        var taps = phone.Taps.ToArray();

        // First what the server did in the holes, then the taps: a player can tap in a hole just what auto does there. Where an input can be read in two ways, the server is wrong only when no way explains it.
        var isServers = new bool[all.Length];
        var reading = Read(isServers);
        if (phone.Dropped.IsEmpty)
            foreach (var hole in phone.Holes)
            {
                Takeover? best = null;
                var fewest = reading.Wrong.Count;
                foreach (var takeover in InHole(hole).ToArray())
                {
                    var with = isServers.ToArray();
                    foreach (var i in takeover.Inputs) with[i] = true;
                    var other = Read(with);
                    var count = other.Wrong.Count + takeover.Wrong.Length;
                    if (count < fewest || (count == fewest && best is null)) (best, reading, fewest) = (takeover, other, count);
                }
                if (best is null) continue;
                WhileSilent++;
                foreach (var i in best.Inputs) isServers[i] = true;
                _wrong.AddRange(best.Wrong);
            }
        _wrong.AddRange(reading.Wrong);
        (InTheClear, Refused, Repeated) = (InTheClear + reading.InTheClear, Refused + reading.Refused, Repeated + reading.Repeated);
        if (!phone.Dropped.IsEmpty) return; // nobody can say when the server lost and found this one

        var byServer = all.Where((_, i) => !reading.IsMine[i]).ToArray();
        foreach (var away in phone.Absences) LookAt(away);
        if (phone.Leaves is { } left && left.Answered + LeaveSlack is var since && since <= _played.Tick)
        {
            if (!IsAllOn(since) || !IsAllOn(_played.Tick)) _wrong.Add($"{name}: it left in tick {left.Answered}, and at {since} its units were not on auto");
            else if (Array.Exists(byServer, input => input.Tick >= left.Asked)) TakenOverFromLeaver++;
        }

        // Whose is what, when these are the server's? What nobody can explain is wrong.
        Reading Read(bool[] setAside)
        {
            var (isMine, wrong) = (new bool[all.Length], new List<string>());
            var (clear, refused, repeated) = (0, 0, 0);
            foreach (var tap in taps)
            {
                if (tap.Seen + Clear <= EndOfClear(phone, tap.Seen))
                {
                    clear++;
                    if (!tap.IsAccepted) refused++;
                }
                if (!tap.IsAccepted) continue;
                if (Take(tap)) repeated += tap.IsRepeated ? 1 : 0;
                else if (phone.Dropped.IsEmpty && (_played.IsWhole || tap.Seen + TapWithin <= _played.Tick) && !(phone.Leaves is { } leaves && tap.Seen + TapWithin >= leaves.Asked))
                    wrong.Add($"{name}: {tap.What} of tick {tap.Seen} was accepted and never came back");
            }
            // Nobody knows about these, so each may be there once.
            foreach (var tap in taps.Where(tap => tap is { IsAccepted: false, IsRefused: false })) Take(tap);

            // What is left the server did itself.
            for (var i = 0; i < all.Length; i++)
            {
                if (isMine[i] || setAside[i]) continue;
                if (all[i].Action != InputAction.SetAuto) wrong.Add($"{name}: {all[i].Action} of unit {all[i].UnitSlot} in tick {all[i].Tick}, and nobody tapped that so often");
                else if (phone.Dropped.IsEmpty && WhyNotNow(phone, all[i].Tick) is { } why) wrong.Add($"{name}: the server switched auto in tick {all[i].Tick}, {why}");
            }
            return new(isMine, wrong, clear, refused, repeated);

            bool Take(TapFact tap)
            {
                for (var i = 0; i < all.Length; i++)
                {
                    if (isMine[i] || setAside[i] || all[i].Tick <= tap.Seen || all[i].Tick > tap.Seen + TapWithin || (all[i].UnitSlot, all[i].Action, all[i].TargetSlot) != tap.What) continue;
                    return isMine[i] = true;
                }
                return false;
            }
        }

        void LookAt(Absence away)
        {
            var until = Math.Min(away.Back ?? int.MaxValue, _played.Tick);
            var began = Array.Find(byServer, input => input.Tick > away.From && input.Tick <= until && input.TryReadAuto(out _, out var mode) && mode == AutoMode.On).Tick; // 0: it never did. Else it gives back what was before
            var latest = Math.Max(0, away.From) + AutoAfter + AutoSlack;
            if (latest <= until && !(IsAllOn(latest) && IsAllOn(until))) _wrong.Add($"{name}: lost in tick {away.From}, and at {latest} its units were not on auto");
            else if (began > 0)
            {
                TakenOver++;
                if (away.Heard is >= 0 and var heard && began < heard + AutoAfter - AutoEarly) _wrong.Add($"{name}: lost in tick {away.From}, heard for the last time in {heard}, and auto took over in {began} already");
                if (away is { From: >= 0, How: Gone.HangsUp })
                {
                    AfterHangUp++;
                    if (began <= away.From + AutoAfter) Early++;
                }
            }
            if (began == 0 || away.Back is not { } back || back + 1 > _played.Tick) return;
            var (before, after) = (AutoAt(began - 1), AutoAt(back + 1));
            if (before.Keys.Any(slot => before[slot] != after[slot])) _wrong.Add($"{name}: back in tick {back}, and auto is not as it was before tick {began}");
            else Restored++;
        }

        // Every tick in which auto could have taken over because of this hole: in time, and everything that was not on goes on at once.
        IEnumerable<Takeover> InHole(Hole hole)
        {
            // The screen is behind the server, so for the server the hole can also have begun later. And a new line begins with the old screen, until the fight is shown again.
            var shown = phone.Absences.Where(away => away.From <= hole.From).Select(away => away.Back ?? 0).DefaultIfEmpty(0).Max();
            var (first, last) = (hole.From < 0 ? 0 : hole.From + AutoAfter - AutoEarly, Math.Max(hole.From, shown) + AutoAfter + AutoSlack);
            for (var i = 0; i < all.Length; i++)
            {
                var at = all[i].Tick;
                if (isServers[i] || at < first || at > last || (i > 0 && all[i - 1].Tick == at) || WhyNotNow(phone, at) is null) continue;
                var before = AutoAt(at - 1);
                var off = before.Where(one => one.Value != AutoMode.On).Select(one => one.Key).ToHashSet();
                var took = Enumerable.Range(i, all.Length - i).TakeWhile(j => all[j].Tick == at).Where(j => IsOn(all[j])).ToArray();
                if (took.Length == 0 || took.Length != off.Count || !off.SetEquals(took.Select(j => SlotOf(all[j])))) continue;

                var latest = hole.To is { } to ? Math.Max(at, to) + AutoSlack : int.MaxValue;
                var end = EndOfPresence(at);
                var isOwed = latest <= end;
                // Gone again before that: then on the next way back, as after any loss.
                if (!isOwed && phone.Absences.Find(away => away.From >= at) is { Back: { } back } next && next.From == end) (latest, isOwed) = (back + 1, back + 1 <= _played.Tick);

                // Not before the phone was heard again, and all at once.
                var restored = Array.FindIndex(all, other => other.Tick > Math.Max(at, hole.To ?? 0) && other.Tick <= latest && IsBack(other));
                int[] given = restored < 0 ? [] : [.. Enumerable.Range(restored, all.Length - restored).TakeWhile(j => all[j].Tick == all[restored].Tick).Where(j => IsBack(all[j])).DistinctBy(j => SlotOf(all[j]))];
                yield return new([.. took, .. given], isOwed && given.Length < off.Count ? [$"{name}: silent from tick {hole.From} to {hole.To}, auto took over in {at}, and at {latest} it is not as it was"] : []);

                bool IsBack(BattleInput input) => input.TryReadAuto(out _, out var mode) && off.Contains(SlotOf(input)) && before[SlotOf(input)] == mode;
            }
        }

        // Until then the server owes this player the units.
        int EndOfPresence(int after) => Math.Min(_played.Tick, Math.Min(phone.Leaves?.Asked ?? int.MaxValue, phone.Absences.Where(away => away.From >= after).Select(away => away.From).DefaultIfEmpty(int.MaxValue).Min()));

        static (int Unit, AutoSlot Slot) SlotOf(BattleInput input) => input.TryReadAuto(out var slot, out _) ? (input.UnitSlot, slot) : default;

        static bool IsOn(BattleInput input) => input.TryReadAuto(out _, out var mode) && mode == AutoMode.On;

        bool IsAllOn(int tick) => AutoAt(tick).Values.All(mode => mode == AutoMode.On);

        Dictionary<(int Unit, AutoSlot Slot), AutoMode> AutoAt(int tick)
        {
            var now = _played.Units.Where(unit => unit.Seat == phone.Seat).SelectMany(unit => unit.Auto.Select((mode, slot) => (Slot: (unit.Unit, (AutoSlot)slot), mode))).ToDictionary(one => one.Slot, one => one.mode);
            foreach (var input in all)
                if (input.Tick <= tick && input.TryReadAuto(out var slot, out var mode)) now[(input.UnitSlot, slot)] = mode;
            return now;
        }
    }

    /// <param name="Inputs">Which of the inputs the server switched on in a hole, and which of them gave it back.</param>
    private sealed record Takeover(int[] Inputs, string[] Wrong);

    private sealed record Reading(bool[] IsMine, List<string> Wrong, int InTheClear, int Refused, int Repeated);

    /// <summary>The first tick after this one in which a tap could be late.</summary>
    private int EndOfClear(PhoneFacts phone, int seen)
    {
        var end = _played.Tick;
        if (!phone.Dropped.IsEmpty) return 0; // some time or other the line broke. The limit for that is another one
        foreach (var away in phone.Absences.Where(away => away.From >= seen)) end = Math.Min(end, away.From);
        return phone.Leaves is { } leaves ? Math.Min(end, leaves.Asked) : end;
    }

    /// <returns>Null: it was time for it.</returns>
    private static string? WhyNotNow(PhoneFacts phone, int tick)
    {
        if (phone.Leaves is { } leaves && tick > leaves.Asked) return null;
        if (phone.Absences.Exists(away => tick > away.From && (away.Back is not { } back || tick <= back + 1))) return null;
        return phone.Absences.LastOrDefault(away => away.From < tick) is { } last ? $"after the loss in tick {last.From}{(last.Back is { } there ? $" and the way back in {there}" : "")}" : "and the player was there";
    }
}
