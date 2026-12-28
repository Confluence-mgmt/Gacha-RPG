using Game.Config;
using Game.Sim;

namespace Game.Balance;

/// <summary>What became of the abilities of one slot of one unit: Skill and the three kinds of Arts, without basic attacks and items.</summary>
public sealed record Use
{
    public int Begun { get; set; }
    /// <summary>Hits that all the begun ones should have had, and those that never came.</summary>
    public int Hits { get; set; }
    public int LostHits { get; set; }
    /// <summary>Begun with something besides damage, and how often that never came, by reason.</summary>
    public int WithEffects { get; set; }
    public int LostToFall { get; set; }
    public int LostToStun { get; set; }
    /// <summary>Nobody was left to strike: the wave was over.</summary>
    public int LostToNobody { get; set; }
}

/// <summary>Counts in every tick of a fight what the units of the player begin and what is cut off (ruling R92).</summary>
public sealed class UseCounter(int players)
{
    private readonly (int Serial, ActionConfig? Action, int NextHit, bool EffectsDone)[] _before = new (int, ActionConfig?, int, bool)[players];

    public Dictionary<(int Unit, ActionSlot Slot), Use> Uses { get; } = [];
    public long[] Damage { get; } = new long[players];

    public void After(BattleState state, IReadOnlyList<BattleEvent> events)
    {
        foreach (var e in events)
        {
            if (e.Source < 0 || e.Source >= players) continue;
            var unit = state.Units[e.Source];
            if (e.Type == BattleEventType.Hit) Damage[e.Source] += e.Amount;
            else if (e.Type == BattleEventType.ActionStarted && Counts((ActionSlot)e.Kind))
            {
                var action = unit.Config.ActionIn((ActionSlot)e.Kind)!;
                var use = Of(e.Source, action.Slot);
                use.Begun++;
                use.Hits += action.Hits.Length;
                if (Brings(action)) use.WithEffects++;
                _before[e.Source] = (e.ActionSerial, action, 0, false);
            }
            else if (e.Type == BattleEventType.ActionCancelled && _before[e.Source] is { Action: { } cut } was && was.Serial == e.ActionSerial)
            {
                // The state keeps how far it came: a cancel changes nothing but the phase, and only the next action starts anew.
                var (next, done) = unit.Action.Serial == e.ActionSerial ? (unit.Action.NextHit, unit.Action.EffectsDone) : (was.NextHit, was.EffectsDone);
                var use = Of(e.Source, cut.Slot);
                use.LostHits += cut.Hits.Length - next;
                if (Brings(cut) && !(cut.Hits.Length > 0 ? next == cut.Hits.Length : done))
                {
                    if (e.Kind == (int)CancelReason.Down) use.LostToFall++;
                    else if (e.Kind == (int)CancelReason.CannotAct) use.LostToStun++;
                    else use.LostToNobody++;
                }

                _before[e.Source] = default;
            }
        }

        for (var i = 0; i < players; i++)
            if (_before[i].Action != null && state.Units[i].Action.Serial == _before[i].Serial)
                _before[i] = _before[i] with { NextHit = state.Units[i].Action.NextHit, EffectsDone = state.Units[i].Action.EffectsDone };
    }

    private Use Of(int unit, ActionSlot slot) => Uses.TryGetValue((unit, slot), out var use) ? use : Uses[(unit, slot)] = new();

    private static bool Counts(ActionSlot slot) => slot is ActionSlot.Skill or ActionSlot.Arts or ActionSlot.TrueArts or ActionSlot.SuperArts;

    private static bool Brings(ActionConfig action) => action.Effects.Length > 0 || action.Hits.Any(hit => hit.Effects.Length > 0);

    /// <summary>One line for each unit and slot of each fight of the player who counts.</summary>
    public static string Table(GameConfig config, Party party, IEnumerable<StageReport> reports) => Text.Table(
        ["stage, player, ability", "uses a fight", "hits lost", "bring nothing", "fell", "stunned", "wave over", "damage of the team"],
        reports.Where(r => r.Style != Style.Auto && !Report.IsLower(r)).SelectMany(r =>
        {
            var units = party.UnitsAt(r.PartyLevel);
            double all = Math.Max(1, r.Fights.Sum(f => f.Damage.Sum()));
            return r.Fights.SelectMany(f => f.Uses).GroupBy(u => u.Key, u => u.Value).OrderBy(g => g.Key.Unit).ThenBy(g => g.Key.Slot).Select(g =>
            {
                int with = Math.Max(1, g.Sum(u => u.WithEffects)), fell = g.Sum(u => u.LostToFall), stunned = g.Sum(u => u.LostToStun), nobody = g.Sum(u => u.LostToNobody);
                return (string[])
                [
                    $"{r.Stage.Id}, {r.Style}, {units[g.Key.Unit].Unit} {g.Key.Slot}", Text.One((double)g.Sum(u => u.Begun) / r.Fights.Count),
                    Share(g.Sum(u => u.LostHits), g.Sum(u => u.Hits)), Share(fell + stunned + nobody, with), Share(fell, with), Share(stunned, with), Share(nobody, with),
                    Share(r.Fights.Sum(f => f.Damage[g.Key.Unit]), all),
                ];
            });
        }));

    private static string Share(double part, double whole) => Text.Percent(Math.Round(1_000 * part / Math.Max(1, whole)) * 10);
}
