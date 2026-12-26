using System.Collections.Frozen;

namespace Game.Server.Shops;

/// <summary>
/// What the events of /config do at which moment. No database and no clock in here. An exception means broken content.
/// </summary>
public sealed class EventBook
{
    private readonly EventRules rules;
    private readonly EventPlan[] plans;
    private readonly FrozenDictionary<string, StageFacts> stages;

    /// <param name="stages">Every stage there is.</param>
    /// <param name="now">
    /// An event that is over by then is not compared with the stages and numbers of today, or they could never change again.
    /// What it needs itself, above all for left-over currency, is always checked. ShopBook uses the same moment.
    /// </param>
    /// <exception cref="ArgumentException">The rules, events and stages do not fit together.</exception>
    public EventBook(EventRules rules, IEnumerable<EventPlan> plans, IEnumerable<StageFacts> stages, DateTimeOffset now)
    {
        this.rules = rules;
        LoadedAt = now;
        this.plans = [.. plans.Select(plan => plan with { Start = plan.Start.ToUniversalTime(), End = plan.End.ToUniversalTime(), Stages = [.. plan.Stages] })];
        StageFacts[] all = [.. stages];
        Need(rules.ShopStaysOpen >= TimeSpan.Zero, "the shop closes before the event ends");
        Need(!string.IsNullOrWhiteSpace(rules.Gold), "gold has no name");
        Need(rules.UnitLevels >= 1 && rules.UnitBosses >= 0 && rules.UnitCopies >= 1, "the numbers of a unit event are too low");

        Need(all.All(stage => !string.IsNullOrWhiteSpace(stage.Id) && stage.Energy >= 0 && stage.GoldWorth >= 0), "a stage has no id or a number below 0");
        Need(Unique(all.Select(stage => stage.Id)), "a stage is there twice");
        this.stages = all.ToFrozenDictionary(stage => stage.Id, StringComparer.Ordinal);

        foreach (var plan in this.plans)
        {
            Need(!string.IsNullOrWhiteSpace(plan.Id) && !string.IsNullOrWhiteSpace(plan.Shop) && !string.IsNullOrWhiteSpace(plan.Currency), $"event {plan.Id}: a name is missing");
            Need(plan.Start < plan.End, $"event {plan.Id}: it ends before it starts");
            Need(DateTimeOffset.MaxValue - plan.End >= rules.ShopStaysOpen, $"event {plan.Id}: its end is too late to count");
            Need(plan.Currency != rules.Gold, $"event {plan.Id}: gold is its currency");
            Need(plan.LeftoverGold >= 1, $"event {plan.Id}: what is left over would vanish");
            Need(plan.Stages.All(stage => stage.Currency >= 1), $"event {plan.Id}: a stage gives no currency");
            Need(Unique(plan.Stages.Select(stage => stage.Stage)), $"event {plan.Id}: it has a stage twice");
            if (now < plan.End)
            {
                foreach (var (stage, _, _) in plan.Stages)
                {
                    Need(this.stages.TryGetValue(stage, out var facts), $"event {plan.Id}: stage {stage} is not there");
                    Need(facts?.EventOnly == true, $"event {plan.Id}: stage {stage} is not only for events");
                }
            }
            switch (plan.Template)
            {
                case EventTemplate.Unit:
                    Need(!string.IsNullOrWhiteSpace(plan.Unit), $"event {plan.Id}: a unit event without a unit");
                    Need(plan.CurrencyPerEnergy == 0, $"event {plan.Id}: a unit event gives currency only in its own stages");
                    if (now >= plan.End) break;
                    Need(plan.Stages.Count(stage => !stage.CoopBoss) == rules.UnitLevels, $"event {plan.Id}: it needs {rules.UnitLevels} levels");
                    Need(plan.Stages.Count(stage => stage.CoopBoss) == rules.UnitBosses, $"event {plan.Id}: it needs {rules.UnitBosses} co-op bosses");
                    break;
                case EventTemplate.Collection:
                    Need(plan.CurrencyPerEnergy >= 1, $"event {plan.Id}: a collection event gives no currency");
                    Need(plan.Stages.Count == 0 && plan.Unit == null, $"event {plan.Id}: a collection event has no stages or unit of its own");
                    break;
                default:
                    Need(false, $"event {plan.Id}: there is no such template");
                    break;
            }
        }
        Need(Unique(this.plans.Select(plan => plan.Id)), "an event is there twice");
        Need(Unique(this.plans.Select(plan => plan.Shop)), "two events have the same shop");
        Need(Unique(this.plans.Select(plan => plan.Currency)), "two events have the same currency");

        Need(!this.plans.Any(plan => this.plans.Any(other => other.Unit == plan.Currency)), "the currency of an event is the unit of one");

        static bool Unique(IEnumerable<string> ids) => ids.GroupBy(id => id, StringComparer.Ordinal).All(same => same.Count() == 1);

        static void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException(problem, nameof(plans));
        }
    }

    /// <summary>The moment for which everything was checked.</summary>
    internal DateTimeOffset LoadedAt { get; }

    internal EventRules Rules => rules;

    internal IReadOnlyList<EventPlan> Plans => plans;

    /// <summary>The first moment at which the shop is closed and what is left turns into gold.</summary>
    public DateTimeOffset ShopCloses(EventPlan plan) => plan.End + rules.ShopStaysOpen;

    /// <summary>The events to show: from their first moment until their shop closes.</summary>
    public IReadOnlyList<EventPage> Pages(DateTimeOffset now) =>
        [.. plans.Where(plan => plan.Start <= now && now < ShopCloses(plan)).Select(plan => new EventPage(plan, now < plan.End, ShopCloses(plan)))];

    /// <summary>
    /// Call it when a battle begins, keep the answer with the battle, and give exactly that after a win. So a battle begun in
    /// time counts however long it takes, also when the event is made shorter meanwhile.
    /// </summary>
    /// <param name="paid">The energy that was really paid. What it lacks to all that the stage costs counts for the first win only (ruling R57). Null: all of it counts.</param>
    public EventEntry Enter(string stage, DateTimeOffset now, int? paid = null)
    {
        if (!stages.TryGetValue(stage ?? "", out var facts)) return new(EventRefusal.UnknownStage, []);
        EventPlan[] owners = [.. plans.Where(plan => plan.Stages.Any(own => own.Stage == stage))];
        EventPlan[] running = [.. plans.Where(plan => plan.Start <= now && now < plan.End)];
        if (facts.EventOnly && !owners.Any(running.Contains))
        {
            if (owners.Length == 0) return new(EventRefusal.NoEvent, []);
            DateTimeOffset[] starts = [.. owners.Select(plan => plan.Start).Where(start => start > now)];
            return starts.Length > 0
                ? new(EventRefusal.NotStarted, [], starts.Min()) { WasOn = starts.Length < owners.Length }
                : new(EventRefusal.Over, []);
        }
        return new(null, [.. running.SelectMany(Earns).Where(earning => earning.Gives.Count > 0)]) { OpenThrough = facts.EventOnly ? [.. owners.Where(running.Contains).Select(plan => plan.Id)] : [] };

        IEnumerable<EventEarning> Earns(EventPlan plan)
        {
            var (all, sure) = (CurrencyOf(plan, facts, facts.Energy), CurrencyOf(plan, facts, Math.Clamp(paid ?? facts.Energy, 0, facts.Energy)));
            return [new(plan.Id, new(plan.Currency, sure)), new(plan.Id, new(plan.Currency, all - sure), OnlyFirstWin: true)];
        }
    }

    /// <summary>
    /// Call it before a new config takes the place of the old one. An event that has begun was shown to players, with its end.
    /// Neither the end nor the day when its shop closes may move earlier, only later (ruling R52), and nobody may lose what they
    /// earned. In an emergency the admin page switches the event off.
    /// To run an event again, make a new one with a new id.
    /// </summary>
    /// <exception cref="ArgumentException">The new events break a promise of the old ones.</exception>
    public void CheckFollows(EventBook before, DateTimeOffset now)
    {
        if (rules.Gold != before.rules.Gold && Array.Exists(before.plans, plan => plan.Start <= now))
            throw new ArgumentException("left-over currency would turn into something else than gold was before", nameof(before));
        foreach (var old in before.plans.Where(plan => plan.Start <= now))
        {
            var plan = Array.Find(plans, plan => plan.Id == old.Id);
            // Also long after its end: the left-over currency of a player who was away still needs its price in gold.
            if (plan == null) throw Broken("it has begun and is gone");
            if ((plan.Template, plan.Start, plan.Shop, plan.Currency, plan.Unit) != (old.Template, old.Start, old.Shop, old.Currency, old.Unit))
                throw Broken("it has begun, only its end, stages and amounts may change");
            if (now < old.End && old.Stages.FirstOrDefault(stage => !plan.Stages.Any(other => other.Stage == stage.Stage)) is { } gone) throw Broken($"stage {gone.Stage} was taken out while it runs");
            if (plan.LeftoverGold < old.LeftoverGold) throw Broken("what is left over would be worth less");
            var (closed, closes) = (before.ShopCloses(old), ShopCloses(plan));
            if (closed <= now && closes > now) throw Broken("its shop is closed and would open again");
            if (plan.End < old.End) throw Broken("players have seen its end, which may only move later");
            if (closes < closed) throw Broken("players have seen when its shop closes, which may only move later");

            ArgumentException Broken(string problem) => new($"event {old.Id}: {problem}", nameof(before));
        }
    }

    /// <summary>Every stage in which this event gives currency, and how much.</summary>
    internal IEnumerable<(StageFacts Stage, long Currency)> Sources(EventPlan plan) =>
        stages.Values.Select(stage => (stage, CurrencyOf(plan, stage, stage.Energy))).Where(source => source.Item2 > 0);

    /// <param name="energy">What counts of that of the stage. A stage of the event itself gives its fixed sum, or nothing when it was free.</param>
    private static long CurrencyOf(EventPlan plan, StageFacts stage, int energy) =>
        plan.Template == EventTemplate.Collection ? (long)plan.CurrencyPerEnergy * energy
        : energy > 0 || stage.Energy == 0 ? plan.Stages.FirstOrDefault(own => own.Stage == stage.Id)?.Currency ?? 0
        : 0;
}
