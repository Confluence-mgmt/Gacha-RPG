using Game.Sim;

namespace Game.Balance;

/// <summary>How a pair of buttons goes together.</summary>
public enum PlanKind
{
    /// <summary>One after the other, the first one first.</summary>
    InTurn,
    /// <summary>The first one whenever what it brought has ended, else the second.</summary>
    KeepUp,
}

/// <summary>
/// What a hero saves gauge for, in one fight. Whoever plays well finds out in a few tries which button pays, so the tool does the same: <see cref="Of"/> has
/// every button and every pair, <see cref="With"/> what one can do about the moment, and <see cref="Pace"/> takes the quickest.
/// </summary>
/// <param name="Then">The same as First: one button.</param>
/// <param name="Lights">A hero with a state goes into it before anything else.</param>
/// <param name="Careful">A planned button that stuns, heals or protects waits until somebody needs that. Else it is used for its damage.</param>
/// <param name="ForBroken">Nothing is spent before the boss is Broken.</param>
public sealed record Plan(InputAction First, InputAction Then, PlanKind Kind = PlanKind.InTurn, bool Lights = false, bool Careful = false, bool ForBroken = false)
{
    private static readonly InputAction[] Buttons = [InputAction.Arts, InputAction.TrueArts, InputAction.SuperArts];

    public static Plan One(InputAction button) => new(button, button);

    public static bool IsArts(InputAction button) => Buttons.Contains(button);

    public static ActionSlot SlotOf(InputAction button) => ActionSlot.Skill + (int)button;

    /// <summary>Every button that this hero has, and every pair of two. The simple ones come first, and only a quicker one takes their place.</summary>
    public static IEnumerable<Plan> Of(UnitConfig unit, StatusRules ailments)
    {
        var has = Buttons.Where(button => unit.ActionIn(SlotOf(button)) != null).ToList();
        foreach (var button in has) yield return One(button);
        foreach (var (one, two) in has.SelectMany((one, i) => has.Skip(i + 1).Select(two => (one, two))))
        {
            yield return new(one, two);
            if (Lasts(unit.ActionIn(SlotOf(one))!, ailments) > 0) yield return new(one, two, PlanKind.KeepUp);
            if (Lasts(unit.ActionIn(SlotOf(two))!, ailments) > 0) yield return new(two, one, PlanKind.KeepUp);
        }
    }

    /// <summary>The same buttons, each time with one thing more or less about the moment. Only what can make a difference for this hero in this fight.</summary>
    public IEnumerable<Plan> With(UnitConfig unit, bool canBreak)
    {
        if (LightOf(unit) != null) yield return this with { Lights = !Lights };
        if (new[] { First, Then }.Any(button => CarefulPlayer.IsForAMoment(unit.ActionIn(SlotOf(button))!))) yield return this with { Careful = !Careful };
        if (canBreak) yield return this with { ForBroken = !ForBroken };
    }

    /// <summary>For how many ticks the longest thing that it brings is there. 0: nothing that one could keep up.</summary>
    public static int Lasts(ActionConfig action, StatusRules ailments) => action.Effects.Concat(action.Hits.SelectMany(hit => hit.Effects)).Select(effect =>
    {
        var ticks = effect.Kind == EffectKind.Ailment && effect.DurationTicks == 0 ? ailments.Of(effect.StatusKind).DurationTicks : effect.DurationTicks;
        // What never ends, such as a wound, needs no second one to keep it there.
        return ticks == SimInfo.Forever ? 0 : ticks;
    }).DefaultIfEmpty(0).Max();

    /// <summary>The button that brings this hero into his state. Null: he has none.</summary>
    public static InputAction? LightOf(UnitConfig unit) =>
        Buttons.Where(button => unit.ActionIn(SlotOf(button))?.Effects.Any(effect => effect.Kind == EffectKind.Stance) == true).Select(button => (InputAction?)button).FirstOrDefault();

    public override string ToString()
    {
        static string Name(InputAction button) => button switch { InputAction.Arts => "Arts", InputAction.TrueArts => "True", _ => "Super" };
        var text = First == Then ? Name(First) : Kind == PlanKind.InTurn ? $"{Name(First)}+{Name(Then)}" : $"{Name(Then)}, keeps {Name(First)}";
        return text + (Lights ? ", lights" : "") + (Careful ? ", at need" : "") + (ForBroken ? ", if Broken" : "");
    }
}

/// <summary>How far one hero has come in his plan.</summary>
public sealed class PlanMemory(Plan plan, StatusRules ailments)
{
    private bool _second;
    private int _until;
    private int _serial = -1;

    public Plan Plan => plan;

    /// <summary>The button to save for now.</summary>
    public InputAction Next(UnitState unit, int tick)
    {
        if (plan.Lights && unit.Stance.Stage == 0 && Plan.LightOf(unit.Config) is { } light) return light;
        return plan.Kind == PlanKind.KeepUp ? (tick >= _until ? plan.First : plan.Then) : _second ? plan.Then : plan.First;
    }

    /// <summary>Counts what really began: an order may be refused, and whoever is stunned on the way has used nothing.</summary>
    public void Saw(UnitState unit, int tick)
    {
        if (unit.Action.Phase != ActionPhase.Performing || unit.Action.Serial == _serial || unit.RunningAction is not { } action) return;
        if (action.Slot is not (ActionSlot.Arts or ActionSlot.TrueArts or ActionSlot.SuperArts)) return;
        _serial = unit.Action.Serial;
        var isFirst = action.Slot == Plan.SlotOf(plan.First);
        if (isFirst) _until = tick + action.DurationTicks + Plan.Lasts(action, ailments);
        _second = isFirst && plan.First != plan.Then;
    }
}
