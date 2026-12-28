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
    /// time of one skill each does its skill, one kind of Arts and three items once. All that together may be half of the cooldown: then no
    /// skill comes more than twice as often as written on average, also when the cuts bring the next cuts sooner.
    /// </summary>
    [Check]
    private void Cooldowns()
    {
        foreach (var skill in tables.SkillTable.All.Where(s => s.Kind is ActionKind.Basic or ActionKind.Enemy or ActionKind.Passive && Cut(s, own: true) + Cut(s, own: false) > 0))
            Bad("skills", skill.Id, "cooldown_cut is for a skill, Arts or an item. This comes so often, or from so many at once, that nobody could say what is too much");

        var items = tables.EquipmentTable.All.Select(e => Find(e.Skill)).OfType<Skill>().ToList();
        var units = tables.UnitTable.All;
        if (units.Count == 0) return;
        var (fromOne, others) = units.Select(u => Bring(u, items, own: false)).MaxBy(one => one.Cut);
        foreach (var unit in units)
        {
            if (Find(unit.Skill) is not { } skill) continue;
            var (self, mine) = Bring(unit, items, own: true);
            // The shorter one of the two on this button.
            var cooldown = Find(skill.InStance) is { } other ? Math.Min(skill.CooldownMs, other.CooldownMs) : skill.CooldownMs;
            var all = self + ((config.Combat.Battle.UnitsPerParty - 1) * fromOne);
            if (2 * all > cooldown && all > 0)
                Bad("units", unit.Id, $"in the worst team {all} ms come off the {cooldown} ms of its skill, more than half of it: from {string.Join(", ", mine.Concat(others).Distinct())}. At most {cooldown / 2} ms are allowed");
        }
    }

    /// <summary>The most that one unit cuts in the time of one skill, and with which rows.</summary>
    private (long Cut, IReadOnlyList<string> From) Bring(Unit unit, IReadOnlyList<Skill> items, bool own)
    {
        long One(Skill? s) => s == null ? 0 : Cut(s, own);
        // In its state another one may be on the same button.
        IEnumerable<Skill?> Both(string? id) => [Find(id), Find(Find(id)?.InStance)];
        var skill = Both(unit.Skill).MaxBy(One);
        var arts = new[] { unit.Arts, unit.TrueArts, unit.SuperArts }.SelectMany(Both).MaxBy(One);
        var item = items.MaxBy(One);
        return (One(skill) + One(arts) + (ItemsOfAUnit * One(item)), [.. new[] { skill, arts, item }.Where(s => One(s) > 0).Select(s => $"{s!.Id} ({string.Join(", ", s.Effects.Where(IsCut).Select(a => a.Effect).Distinct())})")]);
    }

    /// <summary>What one use takes off one unit: itself, or another one.</summary>
    private long Cut(Skill skill, bool own) => skill.Effects
        .Where(a => a.Target != (own ? EffectTarget.OtherAllies : EffectTarget.Self))
        .Where(IsCut).Sum(a => (long)(tables.EffectTable.FindById(a.Effect).CooldownMs ?? 0));

    private bool IsCut(AppliedEffect applied) => tables.EffectTable.TryFindById(applied.Effect, out var effect) && effect.Kind == EffectKind.CooldownCut;

    private Skill? Find(string? id) => id != null && tables.SkillTable.TryFindById(id, out var skill) ? skill : null;
}
