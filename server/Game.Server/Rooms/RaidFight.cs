using System.Runtime.InteropServices;
using Game.Contracts;
using Game.Sim;

namespace Game.Server.Rooms;

/// <summary>One tap as the phone sends it. The seat is not in it: that comes from the session.</summary>
/// <param name="Id">New for each tap, the same when it is sent again, for example after a lost connection.</param>
/// <param name="SeenTick">The tick on the player's screen at the tap. The server decides in which tick it counts: the next one.</param>
/// <param name="Unit">Place of the unit among the four, from 0.</param>
/// <param name="Target">As in <see cref="BattleInput.TargetSlot"/>.</param>
public readonly record struct Tap(Guid Id, int SeenTick, int Unit, InputAction Action, int Target = BattleInput.AnyTarget);

/// <summary>
/// The fight of a room: the real battle, and before it the door for inputs. Each phone plays the same battle from the setup, the
/// seed and <see cref="Log"/>. Everything that the server does itself, such as switching a unit to auto, is an input in that log
/// too, so a phone needs no second way to learn of it. Pure rules, time is counted in ticks. Not safe for threads.
/// </summary>
public sealed class RaidFight
{
    private readonly RoomRules _rules;
    private readonly Battle _battle;
    private readonly BattleSetup _setup;
    private readonly Hand[] _hands;
    private readonly List<BattleInput> _next = [];
    private readonly List<BattleInput> _log = [];
    private readonly List<BattleInput> _restores = [];
    private readonly long[] _health;
    private bool _abandoned;

    /// <param name="setup">Made with <see cref="Battles.Replay.Begin"/>, from the config with which the room began.</param>
    public RaidFight(RoomRules rules, BattleConfig config, BattleSetup setup, ulong seed)
    {
        (_rules, _setup, Seed) = (rules, setup, seed);
        _battle = Battle.Create(config, setup, seed);
        _health = new long[_battle.State.Units.Length];
        _hands = [.. setup.Players.Select(unit => unit.PlayerSlot).Distinct().Select(seat => new Hand(seat, rules.InputsAtOnce * SimInfo.TicksPerSecond))];
    }

    public ulong Seed { get; }

    public int Tick => _battle.State.Tick;

    public ulong Hash => _battle.StateHash();

    /// <summary>For reading only.</summary>
    public BattleState State => _battle.State;

    public bool IsOver => _abandoned || _battle.State.Outcome != BattleOutcome.Running;

    public bool IsWon => _battle.State.Outcome == BattleOutcome.Victory;

    /// <summary>All inputs so far, in the order in which they were played. With the setup, the seed and Tick this is the whole state.</summary>
    public IReadOnlyList<BattleInput> Log => _log;

    /// <summary>Whether a tap of this seat was let in, once at least. What the server did for it does not count.</summary>
    public bool Acted(int seat) => Of(seat).Acted;

    public bool HasLeft(int seat) => Of(seat).Left;

    /// <summary>
    /// What the enemies have lost by the units of this seat, until the end or until it left. Whether the player did it or auto does not
    /// matter. A blow counts no more than the enemy had left, else the last one would decide a ranking by chance.
    /// </summary>
    public long DamageOf(int seat) => Of(seat).Damage;

    /// <summary>What each of these did best. Whoever left gets no praise, and what they and the borrowed units did counts for the whole.</summary>
    public IReadOnlyDictionary<int, Praise> PraiseOf(IEnumerable<int> seats) =>
        Praises.Of(_hands.ToDictionary(hand => hand.Seat, hand => hand.Did), [.. seats.Where(seat => !HasLeft(seat))]);

    /// <summary>A tap comes in. Null: it counts in the next tick, or has already counted. Else the code why not.</summary>
    public string? Offer(int seat, in Tap tap)
    {
        if (IsOver) return RoomsErrorCodes.NoFight;
        var hand = Of(seat);
        if (hand.Left) return RoomsErrorCodes.Left;
        if (hand.LostAt is not null) return RoomsErrorCodes.NotInRoom; // the last word of a connection that is gone
        if (tap.Id == Guid.Empty || !IsAllowed(tap)) return ErrorCodes.BadRequest;
        if (tap.Unit < 0 || tap.Unit >= _setup.Players.Length || _setup.Players[tap.Unit].PlayerSlot != seat) return RoomsErrorCodes.NotYourUnit;
        if (tap.SeenTick > Tick) return RoomsErrorCodes.InputAhead;
        if (tap.SeenTick < Tick - Ticks(_rules.MostLagMs)) return RoomsErrorCodes.InputLate;
        // Ids are kept as long as a repeat can pass the line above.
        while (hand.Seen.TryPeek(out var oldest) && oldest.Tick < Tick - Ticks(_rules.MostLagMs)) hand.Seen.Dequeue();
        foreach (var (id, _) in hand.Seen)
            if (id == tap.Id) return null;
        if (hand.Tokens < SimInfo.TicksPerSecond) return ErrorCodes.TooManyRequests;
        hand.Tokens -= SimInfo.TicksPerSecond;
        hand.Seen.Enqueue((tap.Id, Tick));
        hand.Acted = true;
        _next.Add(new BattleInput(Tick + 1, seat, _setup.Players[tap.Unit].UnitSlot, tap.Action, tap.Target));
        return null;
    }

    /// <summary>The connection is gone. After a while the auto rules take over.</summary>
    /// <param name="agoMs">For a loss from before the fight.</param>
    public void Lost(int seat, long agoMs = 0)
    {
        if (Of(seat) is { Left: false, LostAt: null } hand) hand.LostAt = Tick - Ticks((int)Math.Min(agoMs, _rules.AutoAfterMs));
    }

    /// <summary>The player is there again and finds the auto settings as they were.</summary>
    public void Back(int seat)
    {
        var hand = Of(seat);
        if (hand.Left) return;
        (hand.LostAt, hand.OnAuto) = (null, false);
        _restores.AddRange(hand.Before);
        hand.Before.Clear();
    }

    /// <summary>On purpose and for good. Auto takes over at once. When all have left there is nobody to fight for.
    /// After the last tick there is nothing to leave, and whoever has won has won.</summary>
    public void Leave(int seat)
    {
        if (IsOver) return;
        Of(seat).Left = true;
        _next.RemoveAll(input => input.PlayerSlot == seat); // else it could switch auto off again behind the takeover
        _abandoned = Array.TrueForAll(_hands, hand => hand.Left);
    }

    /// <summary>Plays one tick.</summary>
    /// <returns>The inputs of this tick, for the phones. Good until the next call.</returns>
    public ReadOnlySpan<BattleInput> Step()
    {
        if (IsOver) return default;
        var first = _log.Count;
        var tick = Tick + 1;
        // A restore comes first: a tap that the player made after coming back is newer.
        foreach (var old in _restores) _log.Add(new BattleInput(tick, old.PlayerSlot, old.UnitSlot, old.Action, old.TargetSlot));
        foreach (var hand in _hands)
        {
            // By how much the tokens fill up in one tick, in 1/30 of an input.
            hand.Tokens = Math.Min(hand.Tokens + _rules.InputsPerSecond, _rules.InputsAtOnce * SimInfo.TicksPerSecond);
            if (hand.OnAuto || !(hand.Left || (hand.LostAt is { } lost && Tick - lost >= Ticks(_rules.AutoAfterMs)))) continue;
            // The settings from before are only coming back in this very tick. One tick later the takeover can read them.
            if (_restores.Exists(old => old.PlayerSlot == hand.Seat)) continue;
            hand.OnAuto = true;
            TakeOver(hand, tick);
        }
        _log.AddRange(_next);
        _restores.Clear();
        _next.Clear();
        var inputs = CollectionsMarshal.AsSpan(_log)[first..];
        for (var i = 0; i < _health.Length; i++) _health[i] = _battle.State.Units[i].Health;
        _battle.Step(inputs);
        Count();
        return inputs;
    }

    /// <summary>
    /// The events of this tick, in the order in which they happened. A blow tells what it was worth, so what was left of the enemy goes
    /// along here. Whoever left gets no damage any more, also not for what burns on.
    /// </summary>
    private void Count()
    {
        var (units, players) = (_battle.State.Units, _battle.State.PlayerCount);
        for (var i = 0; i < _battle.Events.Count; i++)
        {
            var one = _battle.Events[i];
            var by = one.Source >= 0 && one.Source < players ? Of(units[one.Source].Setup.PlayerSlot) : null;
            if (one.Type == BattleEventType.ArtsChained && by is not null) by.Did[(int)RoomPraiseKind.Chaining]++;
            if (one.Target < 0) continue;
            var own = one.Target < players ? Of(units[one.Target].Setup.PlayerSlot) : null; // null: an enemy
            switch (one.Type)
            {
                case BattleEventType.Hit or BattleEventType.DamageOverTime:
                    var lost = Math.Min(one.Amount, _health[one.Target]);
                    _health[one.Target] -= lost;
                    if (own is not null)
                    {
                        own.Did[(int)RoomPraiseKind.Enduring] += lost;
                        if ((one.Flags & HitFlags.Covered) != 0) own.Did[(int)RoomPraiseKind.Covering] += lost;
                    }
                    else if (by is not null)
                    {
                        by.Did[(int)RoomPraiseKind.Damage] += lost;
                        if (!by.Left) by.Damage += lost;
                    }
                    break;
                case BattleEventType.BreakDamaged when own is null && by is not null:
                    by.Did[(int)RoomPraiseKind.Breaking] += one.Amount;
                    break;
                case BattleEventType.HealthSpent:
                    _health[one.Target] -= one.Amount;
                    break;
                case BattleEventType.Healed:
                    _health[one.Target] += one.Amount;
                    if (own is not null && by is not null) by.Did[(int)RoomPraiseKind.Healing] += one.Amount;
                    break;
                case BattleEventType.UnitRevived:
                    _health[one.Target] = one.Amount;
                    break;
            }
        }
    }

    /// <summary>
    /// Every slot of these units to "on". The rules that the player made keep working, they were only silent where a slot was off.
    /// Which Arts to save for stays the player's choice.
    /// </summary>
    private void TakeOver(Hand hand, int tick)
    {
        foreach (var unit in _battle.State.Units.AsSpan(0, _battle.State.PlayerCount))
        {
            if (unit.Setup.PlayerSlot != hand.Seat) continue;
            for (var slot = (AutoSlot)0; (int)slot < AutoState.Slots; slot++)
            {
                if (unit.Auto[slot] == AutoMode.On) continue;
                hand.Before.Add(BattleInput.SetAuto(tick, hand.Seat, unit.Setup.UnitSlot, slot, unit.Auto[slot]));
                _log.Add(BattleInput.SetAuto(tick, hand.Seat, unit.Setup.UnitSlot, slot, AutoMode.On));
            }
        }
    }

    /// <summary>What no app of ours sends. Whether the action can start now is for the sim to say, and it costs nothing if not.</summary>
    private static bool IsAllowed(in Tap tap)
    {
        var input = new BattleInput(0, 0, 0, tap.Action, tap.Target);
        return tap.Action switch
        {
            InputAction.SetAuto => input.TryReadAuto(out _, out _),
            InputAction.SetAutoArts => input.TryReadAutoArts(out _),
            // A raid does not go on after a defeat: going on costs crystals, and nobody paid any.
            InputAction.Continue => false,
            _ => tap.Action >= InputAction.Skill && tap.Action <= InputAction.Equip3 && tap.Target >= BattleInput.AnyTarget,
        };
    }

    private static int Ticks(int milliseconds) => (int)((long)milliseconds * SimInfo.TicksPerSecond / 1000);

    private Hand Of(int seat) => Array.Find(_hands, hand => hand.Seat == seat) ?? throw new ArgumentOutOfRangeException(nameof(seat));

    /// <summary>What the fight remembers of one seat.</summary>
    private sealed class Hand(int seat, int tokens)
    {
        public int Seat { get; } = seat;
        public int? LostAt { get; set; }
        public bool OnAuto { get; set; }
        public bool Left { get; set; }
        public bool Acted { get; set; }
        public long Damage { get; set; }
        /// <summary>By the number of the <see cref="RoomPraiseKind"/>. It goes on when the player has left: the team did it.</summary>
        public long[] Did { get; } = new long[Praises.Kinds];
        /// <summary>1/30 of an input each.</summary>
        public int Tokens { get; set; } = tokens;
        public Queue<(Guid Id, int Tick)> Seen { get; } = [];
        /// <summary>The auto settings from before the takeover.</summary>
        public List<BattleInput> Before { get; } = [];
    }
}
