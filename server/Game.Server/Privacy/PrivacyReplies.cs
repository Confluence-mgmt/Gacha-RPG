using Game.Contracts;

namespace Game.Server.Privacy;

/// <summary>From the rules to what the app reads. Only copies, and never a word about another player.</summary>
internal static class PrivacyReplies
{
    public const int PartBytes = 256 * 1024;

    private static readonly (PrivacyDoor Door, Feature Feature)[] Doors =
    [
        (PrivacyDoor.Linking, Feature.Linking), (PrivacyDoor.Friends, Feature.Friends), (PrivacyDoor.Guild, Feature.Guild),
        (PrivacyDoor.CoopWithStrangers, Feature.CoopWithStrangers), (PrivacyDoor.Purchase, Feature.Purchase),
        (PrivacyDoor.PaidPull, Feature.PaidPull), (PrivacyDoor.ChatSigns, Feature.ChatSigns), (PrivacyDoor.NameChoice, Feature.NameChoice),
    ];

    public static PrivacyInfo Info(PrivacyRules rules, Who who, SpendingState spending, StoredExport? export, DateTimeOffset now)
    {
        var last = export != null && rules.Terms.ExportEvery is { } every && now < export.MadeAt + every ? Export(export, every) : null;
        return new()
        {
            NowMs = now.ToUnixTimeMilliseconds(),
            AgeAnswered = who.Age.Answer != null,
            Band = who.Age.Answer == null ? null : Band(who.Age.Band),
            Doors = [.. Doors.Select(door => Door(door.Door, rules.Access.Ask(door.Feature, who, now)))],
            Spending = Spending(rules.Spending.Look(spending, now), rules.Terms.RaiseWait),
            Deletion = Deletion(who.Deletion),
            Export = last,
            AgeRefused = rules.Age == null ? PrivacyErrorCodes.Closed : null,
            ExportRefused = rules.Terms.ExportEvery == null ? PrivacyErrorCodes.Closed : last != null ? PrivacyErrorCodes.ExportTooSoon : null,
        };
    }

    public static DeletionInfo Deletion(DeletionState state) => new()
    {
        IsRunning = state.IsRunning,
        EndsAtMs = state.EndsAt?.ToUnixTimeMilliseconds() ?? 0,
        LatestAtMs = state.LatestAt?.ToUnixTimeMilliseconds() ?? 0,
        CanTakeBack = state.IsRunning && !state.IsFinal,
        IsDone = state.IsDone,
    };

    public static DeletionWarningInfo Warning(DeletionWarning warning, string? refused, DeletionState running) => new()
    {
        Choice = (DeletionChoice)warning.Way,
        PaidCrystals = warning.Loses.PaidCrystals,
        FreeCrystals = warning.Loses.FreeCrystals,
        CardDays = warning.Loses.CardDays,
        OpenPayments = warning.Loses.OpenPayments,
        LeadsGuild = warning.Loses.LeadsGuild,
        Ticket = warning.Loses.Ticket,
        KnowsTicket = true,
        WaitMs = refused == PrivacyErrorCodes.Closed ? 0 : (long)warning.Wait.TotalMilliseconds, // the config has none
        Refused = refused,
        Running = Deletion(running),
    };

    /// <summary>What the phone says it has shown. It is only compared, so nonsense is simply another warning.</summary>
    /// <param name="now">
    /// What would be lost. An app from before the ticket sends the warning back without it, and it would be another one for ever. To delete an account must
    /// always be possible, on an old phone too, and that app says that everything is lost.
    /// </param>
    public static DeletionWarning? Seen(DeletionWarningInfo? seen, Losses now) => seen == null ? null : new(
        (DeletionWay)seen.Choice, new(seen.PaidCrystals, seen.FreeCrystals, seen.CardDays, seen.OpenPayments, seen.LeadsGuild, seen.KnowsTicket ? seen.Ticket : now.Ticket),
        Math.Abs((double)seen.WaitMs) < TimeSpan.MaxValue.TotalMilliseconds / 2 ? TimeSpan.FromMilliseconds(seen.WaitMs) : TimeSpan.MinValue);

    public static ExportInfo Export(StoredExport export, TimeSpan every) => new()
    {
        Id = export.Id,
        MadeAtMs = export.MadeAt.ToUnixTimeMilliseconds(),
        Bytes = export.Bytes,
        Parts = checked((int)((export.Bytes + PartBytes - 1) / PartBytes)),
        NextAtMs = (export.MadeAt + every).ToUnixTimeMilliseconds(),
    };

    /// <summary>The numbers are the same on both sides. A test holds them together.</summary>
    public static PlayerAgeBand Band(AgeBand band) => (PlayerAgeBand)band;

    private static DoorInfo Door(PrivacyDoor door, AccessTable.Answer answer) => new()
    {
        Door = door,
        IsOpen = answer.OwnSideIsOpen,
        Why = answer.OwnSideIsOpen ? DoorReason.None : answer.Refused switch
        {
            AccessRefusal.Closed => DoorReason.Closed,
            AccessRefusal.Age => DoorReason.Age,
            AccessRefusal.Region => DoorReason.Country,
            AccessRefusal.AccountLeaves => DoorReason.AccountLeaves,
            var other => throw new InvalidOperationException($"A door that is closed because of {other}"),
        },
    };

    private static SpendingInfo Spending(SpendingNow now, TimeSpan? raiseWait) => new()
    {
        LimitCents = now.Limit,
        UsedCents = now.Used,
        LeftCents = now.Left,
        RaiseWaits = now.Raise != null,
        RaiseToCents = now.Raise?.To,
        RaiseAtMs = now.Raise?.From.ToUnixTimeMilliseconds() ?? 0,
        NextMonthAtMs = now.NextMonthAt.ToUnixTimeMilliseconds(),
        RaiseRefused = raiseWait == null ? PrivacyErrorCodes.Closed : null,
        WaitingCents = now.Waiting,
        RaiseWaitMs = (long)(raiseWait?.TotalMilliseconds ?? 0),
    };
}
