using System.Buffers.Binary;
using System.Security.Cryptography;
using Game.Config;
using Game.Contracts;
using Game.Server.AutoSettings;
using Game.Server.Battles;
using Game.Server.Box;
using Game.Server.Configs;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Drops;
using Game.Server.Hosting;
using Game.Server.Shops;
using Game.Server.Social;
using Grpc.Core;
using MessagePack;

namespace Game.Server.Rooms;

/// <summary>Makes a fight out of an order: who may fight together, the units as they are now, and the energy of the host.</summary>
public sealed class RoomStarter(
    ChangeHandler changes, GameConfig config, ServerConfig server, RoomTerms terms, RoomDoor door, RoomStore store, Fighters fighters, IRoomGate gate, RoomSwitch isOn, PlayerGuild guild,
    IPlayerEnergy energy, EventEarnings events, DropBook drops, TimeProvider clock, IUnitAuto autos, ILogger<RoomStarter> log)
{
    /// <summary>The name of the change, and the reason that others see for it. Stored: never rename it.</summary>
    private const string Name = "Rooms.Start";

    /// <summary>What these units are, for the room to show. Refuses what could not fight.</summary>
    public async Task<RoomChoice> LookAsync(Guid player, long[] units, BattleAuto?[] auto, CancellationToken cancel)
    {
        if (units.Length < 1 || units.Length > terms.Rules.Units || (auto.Length != 0 && auto.Length != units.Length)) throw RefusedException.BadRequest();
        if (!Array.TrueForAll(auto, one => Fighters.Allows(config, one))) throw new RefusedException(StatusCode.InvalidArgument, BattleErrorCodes.BadAuto);
        var (found, _) = await store.BoxAsync(player, units, withItems: false, cancel);
        CheckTeam(found, units.Length);
        return new(
            [.. found.Select(unit => new RoomUnit { Unit = unit.Unit, Tier = (int)unit.State.Tier, Level = unit.State.Level })],
            units.Zip(auto.Length == 0 ? await autos.OfAsync(player, units, cancel) : auto).ToDictionary(one => one.First, one => one.Second));
    }

    /// <returns>The fight, paid and written down. Or whoever has to leave the room before there can be one.</returns>
    /// <exception cref="RoomIsOffException">Switched off since the room was opened. Nobody paid anything.</exception>
    /// <exception cref="RefusedException">Nobody paid anything, and the code says why.</exception>
    public async Task<(PaidFight? Fight, Guid? PutOut)> StartAsync(RoomWork.Start start, CancellationToken cancel)
    {
        var (order, auto) = (start.Order, start.Auto);
        if (door.StageOf(order.Raid) is not { } stage) throw Refused(RoomsErrorCodes.RaidClosed);
        if (await door.ApartAsync(order, cancel) is { } putOut) return (null, putOut);
        if (await door.WhyLockedAsync(order.Payer, order.Fighters.Select(fighter => fighter.Player), order.Raid, cancel) is { } locked) throw Refused(locked);
        CheckDrops(stage);
        var owner = door.OwnerOf(order.Raid);
        var rules = owner is null ? null : await owner.RulesAsync(order, cancel);

        var team = new List<BattleUnit>();
        foreach (var fighter in order.Fighters)
        {
            var (units, items) = await store.BoxAsync(fighter.Player, fighter.Units, withItems: true, cancel);
            CheckTeam(units, fighter.Units.Count);
            team.AddRange(units.Select((unit, place) => fighters.Make(config, unit, items, auto.GetValueOrDefault(unit.Id), fighter.Seat, place)));
        }
        team.AddRange(order.Borrowed.Select(one => one.Unit));
        var made = Replay.Begin(config, stage.Id, team, BinaryPrimitives.ReadUInt64LittleEndian(RandomNumberGenerator.GetBytes(sizeof(ulong))));
        var beginning = made with { Rules = terms.With(made.Rules), Setup = rules is null ? made.Setup : rules.Apply(made.Setup) };
        // What the sim cannot play fails here, before anybody pays.
        var fight = new RaidFight(terms.Rules, beginning.Rules, beginning.Setup, beginning.Seed);
        foreach (var one in order.Borrowed) fight.Leave(one.Seat); // nobody taps for it, and auto has it from the first tick on

        // When the connection breaks in the commit nobody knows whether it happened. The same name, day and player again: then it happens
        // once, whatever the first try came to.
        var day = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        try
        {
            await PayAsync();
        }
        catch (Exception e) when (Faults.IsPassing(e))
        {
            await PayAsync();
        }
        return (new(order, stage.Id, server.LiveHash.ToString(), beginning, team, fight) { RaidRules = rules?.Names ?? [] }, null);

        Task<bool> PayAsync() => changes.RunForJobAsync($"{Name}.{order.FightId}", day, order.Payer, async (change, _) =>
        {
            await isOn.CheckAsync(change.Command, stage, change.Cancel);
            await gate.EnterAsync(change, stage);
            if (owner is not null) await owner.BeginAsync(change, order, rules!);
            Guid[] guests = [.. order.Fighters.Select(fighter => fighter.Player).Where(player => player != order.Payer)];
            await RoomStore.HoldAsync(change, guests);
            var paid = await energy.SpendAsync(change, order.FightId, EnergyUse.Battle, stage.Energy);
            await BeginEventsAsync(change, order.FightId, stage, guests);
            await RoomStore.BeginAsync(change, order, stage.Id, server.LiveHash, beginning.Seed, team, beginning.Fingerprint, paid.Points);
            // Who is in which guild now: a win counts for that one (13.6).
            await guild.BeginAsync(change, order.FightId, guests);
            return true;
        }, cancel);
    }

    /// <summary>Before anybody pays for what could not be rolled at the end: they would wait for it for ever.</summary>
    private void CheckDrops(Stage stage)
    {
        try
        {
            _ = drops.RulesOf(config, stage);
        }
        catch (ArgumentException e)
        {
            log.LogCritical(e, "No room can play {Stage}: its drops cannot be rolled", stage.Id);
            throw Refused(RoomsErrorCodes.RaidClosed);
        }
    }

    /// <summary>What a win will give to each of them from the events of now. All the energy of the stage counts for everybody (R57).</summary>
    private async Task BeginEventsAsync(Change change, Guid fight, Stage stage, Guid[] guests)
    {
        try
        {
            await events.BeginAsync(change, fight, stage.Id, guests);
        }
        catch (RefusedException e) when (e.Data[SwitchedOff.Trailer] is byte[] off) // it went off after RoomSwitch had looked
        {
            throw new RoomIsOffException(MessagePackSerializer.Deserialize<SwitchedOff>(off, Wire.Options, CancellationToken.None));
        }
    }

    /// <summary>The same unit twice is not allowed in the team of one player. Two players may each bring theirs.</summary>
    private static void CheckTeam(IReadOnlyList<BoxUnit> units, int count)
    {
        if (units.Count != count) throw Refused(RoomsErrorCodes.ChooseUnits); // one is gone, or never was this player's
        if (units.DistinctBy(unit => unit.Unit).Count() != count) throw Refused(BoxErrorCodes.TeamSameUnit);
    }

    private static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);
}
