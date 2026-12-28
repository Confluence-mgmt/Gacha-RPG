namespace Game.Config.Validator;

/// <summary>
/// What a team can take off a cooldown with cooldown_cut (T-128). If units could empty each other's cooldowns, their skills would never stop.
/// </summary>
internal sealed partial class LinkCheck
{
    /// <summary>So many slots for items a unit has in a fight.</summary>
    private const int ItemsOfAUnit = 3;

    /// <summary>
    /// For every unit the worst team there is: whatever it does itself, and as often as there are others, whoever cuts most for others. In the
    /// time of one skill each does its skill, one kind of Arts and three items once. All that together may be half of the cooldown: then
    /// skills of the same length come at most twice as often as written on average, also when the cuts bring the next cuts sooner. A slow one beside three
    /// fast ones gets their cuts more than once in its time: up to about 2.5 times as often with cooldowns from 10 to 18 s. Where something makes items faster, an
    /// item counts as often as it can be used in that time at the highest speed.
    /// </summary>
    [Check]
    private void Cooldowns()
    {
        foreach (var skill in tables.SkillTable.All.Where(s => s.Kind is ActionKind.Basic or ActionKind.Enemy or ActionKind.Passive && Cut(s, own: true) + Cut(s, own: false) > 0))
            Bad("skills", skill.Id, "cooldown_cut is for a skill, Arts or an item. This comes so often, or from so many at once, that nobody could say what is too much");

        var items = tables.EquipmentTable.All.Select(e => Find(e.Skill)).OfType<Skill>().ToList();
        var units = tables.UnitTable.All;
        if (units.Count == 0) return;
        foreach (var unit in units)
        {
            if (Find(unit.Skill) is not { } skill) continue;
            // The shorter one of the two on this button.
            var cooldown = Find(skill.InStance) is { } other ? Math.Min(skill.CooldownMs, other.CooldownMs) : skill.CooldownMs;
            var (self, mine) = Bring(unit, items, cooldown, own: true);
            var (fromOne, others) = units.Select(u => Bring(u, items, cooldown, own: false)).MaxBy(one => one.Cut);
            var all = self + ((config.Combat.Battle.UnitsPerParty - 1) * fromOne);
            if (2 * all > cooldown && all > 0)
                Bad("units", unit.Id, $"in the worst team {all} ms come off the {cooldown} ms of its skill, more than half of it: from {string.Join(", ", mine.Concat(others).Distinct())}. At most {cooldown / 2} ms are allowed");
        }
    }

    /// <summary>The most that one unit cuts in the time of one skill, and with which rows.</summary>
    /// <param name="time">The cooldown of that skill.</param>
    private (long Cut, IReadOnlyList<string> From) Bring(Unit unit, IReadOnlyList<Skill> items, int time, bool own)
    {
        long One(Skill? s) => s == null ? 0 : Cut(s, own);
        // In its state another one may be on the same button.
        IEnumerable<Skill?> Both(string? id) => [Find(id), Find(Find(id)?.InStance)];
        var skill = Both(unit.Skill).MaxBy(One);
        var arts = new[] { unit.Arts, unit.TrueArts, unit.SuperArts }.SelectMany(Both).MaxBy(One);
        long OfItem(Skill? s) => s == null ? 0 : One(s) * Uses(s, time);
        var item = items.MaxBy(OfItem);
        return (One(skill) + One(arts) + (ItemsOfAUnit * OfItem(item)), [.. new[] { skill, arts, item }.Where(s => One(s) > 0).Select(s => $"{s!.Id} ({string.Join(", ", s.Effects.Where(IsCut).Select(a => a.Effect).Distinct())})")]);
    }

    /// <summary>How often an item can be used in that time. Once, as long as nothing makes it faster (T-132).</summary>
    private long Uses(Skill item, int time)
    {
        var fastest = tables.EffectTable.All.Any(e => e.Kind == EffectKind.EquipmentSpeedUp) ? config.Combat.Actions.EquipmentSpeedUpMaxBp ?? 0 : 0;
        if (fastest == 0 || item.CooldownMs <= 0) return 1;
        var (passes, whole) = ((long)time * (Whole + fastest), (long)item.CooldownMs * Whole);
        return Math.Max(1, (passes + whole - 1) / whole);
    }

    /// <summary>What one use takes off one unit: itself, or another one.</summary>
    private long Cut(Skill skill, bool own) => skill.Effects
        .Where(a => a.Target != (own ? EffectTarget.OtherAllies : EffectTarget.Self))
        .Where(IsCut).Sum(a => (long)(tables.EffectTable.FindById(a.Effect).CooldownMs ?? 0));

    private bool IsCut(AppliedEffect applied) => tables.EffectTable.TryFindById(applied.Effect, out var effect) && effect.Kind == EffectKind.CooldownCut;

    private Skill? Find(string? id) => id != null && tables.SkillTable.TryFindById(id, out var skill) ? skill : null;
}
