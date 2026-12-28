namespace Game.Config.Validator;

/// <summary>Who has an effect, so that a refusal can name the hero and the ability and not only the row in effects.json (T-176).</summary>
internal sealed partial class LinkCheck
{
    /// <summary>So many are named. One slip in a shared row would fill the screen.</summary>
    private const int NamedHolders = 3;

    private void BadEffect(string id, string reason) => Bad("effects", id, reason + On(id));

    /// <summary>". It is on u05 (u05_p1)". Nothing if nobody has it.</summary>
    private string On(string effect)
    {
        var all = HoldersOf(effect).Distinct(StringComparer.Ordinal).ToList();
        if (all.Count == 0) return "";
        var more = all.Count > NamedHolders ? $" and {all.Count - NamedHolders} more" : "";
        return $". It is on {string.Join(", ", all.Take(NamedHolders))}{more}";
    }

    private IEnumerable<string> HoldersOf(string effect)
    {
        var rows = tables.UnitTable.All.SelectMany(u => ActionsOf(u).Concat(u.Passives).Select(skill => (Who: u.Id, Skill: skill)))
            .Concat(tables.EquipmentTable.All.Select(e => (Who: e.Id, Skill: (string?)e.Skill)))
            .Concat(tables.EnemyTable.All.SelectMany(e => e.Skills.Select(skill => (Who: e.Id, Skill: (string?)skill))))
            .Concat(tables.BossTable.All.Select(b => (Who: b.Id, Skill: (string?)b.BigAttack)));
        return rows.Where(row => Find(row.Skill)?.Effects.Any(applied => applied.Effect == effect) == true).Select(row => $"{row.Who} ({row.Skill})");
    }
}
