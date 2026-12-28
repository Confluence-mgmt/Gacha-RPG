using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Game.Sim;
using Game.Strings;

namespace Game.BattleOverlay
{
    /// <summary>
    /// What an ability does, in one sentence for each effect. "You" is the unit whose ability it is. Each word has to be what the sim does with these rules: FightWordsTests.AllTheSchemaAllows
    /// plays every effect that the schema allows and compares. What does nothing has no sentence.
    /// </summary>
    internal sealed class EffectWords
    {
        private readonly StringTable _table;
        private readonly BattleConfig _rules;

        public EffectWords(StringTable table, BattleConfig rules) => (_table, _rules) = (table, rules);

        public IEnumerable<string> Lines(ActionConfig action)
        {
            var power = action.Hits.Sum(h => h.RateBp);
            var blow = action.Area.Shape switch { AreaShape.Single => TextIds.HitsOne, AreaShape.Line => TextIds.HitsLine, AreaShape.All => TextIds.HitsAll, _ => TextIds.HitsMany };
            if (power > 0) yield return OnTheGround(action, Text(blow, ("percent", Percent(power)), ("type", Text(action.DamageType == DamageType.Physical ? TextIds.Physical : TextIds.Magic))));
            foreach (var bonus in action.Bonuses)
                if (Gives(bonus) && CountsFor(bonus.StatKind, action)) yield return Line(bonus, TextIds.WhoSelf, isForThisBlow: true);
            var breaks = action.Hits.Sum(h => h.BreakDamage);
            if (breaks > 0) yield return Text(TextIds.ItemBreak, ("amount", Number(breaks)));
            var hits = action.Area.Shape == AreaShape.Single ? TextIds.WhoHit : TextIds.WhoHitMany;
            foreach (var effect in action.Effects.Concat(action.Hits.SelectMany(h => h.Effects)))
                if (Gives(effect)) yield return Line(effect, Who(effect, hits, TextIds.WhoAlly));
        }

        /// <summary>What comes by itself. Nobody chooses an ally then.</summary>
        public IEnumerable<string> Lines(MomentConfig moment)
        {
            foreach (var effect in moment.Effects)
                if (Gives(effect)) yield return Text(moment.OncePerFight ? TextIds.OnOnce : TextIds.On, ("when", Text(TextIds.WhenOf + moment.When)), ("line", Line(effect, Who(effect, TextIds.WhoHit, TextIds.WhoWeakest))));
        }

        /// <summary>What it is, without for whom and how long.</summary>
        public string What(EffectConfig effect)
        {
            switch (effect.Kind)
            {
                case EffectKind.Ailment: return Text(TextIds.StateOf + effect.StatusKind);
                case EffectKind.StatBuff: return Stat(effect.StatKind, effect.RateBp, effect.MostAtHealthBp);
                case EffectKind.Barrier: return Of(effect, TextIds.Barrier, TextIds.BarrierOf, SimInfo.FullBp);
                case EffectKind.Heal: return EachSecond(effect, Of(effect, TextIds.Heal, TextIds.HealOf, _rules.Status.HealingBp));
                case EffectKind.Cover: return Text(TextIds.Cover);
                case EffectKind.Taunt: return Text(TextIds.Taunt);
                case EffectKind.Cleanse: return Text(TextIds.Cleanse);
                case EffectKind.GaugeGift: return Text(TextIds.Gauge, ("amount", Points(effect.Amount)));
                case EffectKind.GaugePerSecond: return Text(TextIds.GaugeSecond, ("amount", Points(effect.Amount)));
                case EffectKind.Push: return Text(TextIds.Push);
                case EffectKind.BreakDamage: return Text(TextIds.Break, ("amount", Number(effect.Amount)));
                case EffectKind.Revive: return Text(TextIds.Revive, ("percent", Percent(effect.RateBp)));
                case EffectKind.SpendHealth:
                case EffectKind.Drain:
                    return EachSecond(effect, Text(TextIds.Spend, ("what", IsShare(effect) ? Text(TextIds.ShareOf, ("percent", Percent(effect.RateBp)), ("basis", Basis(effect))) : Health(effect.Amount))));
                case EffectKind.ItemsReady: return Text(TextIds.ItemsReady);
                case EffectKind.CooldownCut: return Text(TextIds.Cooldown, ("seconds", Seconds(effect.Amount)));
                case EffectKind.BreakBarCut: return Text(TextIds.BreakBar, ("percent", Percent(effect.RateBp)));
                case EffectKind.Stance: return Text(TextIds.Stance);
                case EffectKind.StanceUp: return Text(TextIds.StanceUp);
                default: throw new ArgumentOutOfRangeException(nameof(effect), effect.Kind, "nobody has written what it does");
            }
        }

        /// <summary>The same for one that runs: what is left of a barrier, which wound it is, how far a bonus has grown, how much each second brings, and against whom it counts.</summary>
        public string Now(in RunningEffect running)
        {
            var effect = running.Effect;
            switch (effect.Kind)
            {
                case EffectKind.Barrier: return Amount(Text(TextIds.Barrier), running.Left);
                case EffectKind.Heal: return EachSecond(effect, Amount(Text(TextIds.Heal), running.Amount));
                case EffectKind.Drain: return EachSecond(effect, Text(TextIds.Spend, ("what", Health(running.Amount))));
                case EffectKind.Ailment: return HasLevels(effect.StatusKind) ? Amount(What(effect), running.Level) : What(effect);
                case EffectKind.StatBuff:
                    var stat = Stat(effect.StatKind, running.BonusBp, 0);
                    return Signs.IsAgainst(effect) ? Asks(stat, Question(effect)) : stat;
                default: return What(effect);
            }
        }

        /// <summary>For a generator: it pays only while whoever has it is well.</summary>
        public string Now(EffectConfig generator) => Asks(What(generator), WhileTheyAre(generator));

        private string Line(EffectConfig effect, string who, bool isForThisBlow = false)
        {
            var what = effect.Kind == EffectKind.Cover ? Text(TextIds.CoverFor) : What(effect);
            // How many wounds more, not which one it will be.
            if (effect.Kind == EffectKind.Ailment && HasLevels(effect.StatusKind)) what = Text(TextIds.More, ("what", what), ("amount", Math.Max(1, effect.Level)));
            if (!isForThisBlow && AddsUp(effect)) what = effect.MaxStacks > 0 && effect.Kind != EffectKind.GaugePerSecond ? Text(TextIds.AddsUpTo, ("what", what), ("most", effect.MaxStacks)) : Text(TextIds.AddsUp, ("what", what));
            if (effect.ChanceBp < SimInfo.FullBp) what = Text(TextIds.Chance, ("what", what), ("percent", Percent(effect.ChanceBp)));
            var isPrice = effect.Kind == EffectKind.SpendHealth || effect.Kind == EffectKind.Drain;
            string whom = Text(who), only = Only(whom, effect);
            // Both are for oneself, so that is said only when not everybody gets it.
            var line = (isPrice || isForThisBlow) && only == whom ? what
                : Text(effect.Kind switch { EffectKind.Taunt => TextIds.To, EffectKind.Cleanse => TextIds.From, _ => TextIds.For }, ("what", what), ("who", only));
            if (isForThisBlow) line = Text(TextIds.InThisBlow, ("what", line));
            var ticks = effect.Kind == EffectKind.Ailment && effect.DurationTicks == 0 ? _rules.Status.Of(effect.StatusKind).DurationTicks : Lasts(effect.Kind) ? effect.DurationTicks : 0;
            if (ticks == SimInfo.Forever) line = effect.Kind == EffectKind.Ailment ? Text(TextIds.UntilHealed, ("line", line)) : line;
            else if (ticks > 0) line = Text(TextIds.Time, ("line", line), ("seconds", Seconds(ticks)));
            line = Asks(Asks(line, WhileTheyAre(effect)), Question(effect));
            return effect.Stage <= 0 ? line : Asks(line, effect.Stage == 1 ? Text(TextIds.IfIgnited) : Text(TextIds.IfIgnitedMore, ("stage", effect.Stage)));
        }

        /// <summary>The element and the race that it is for, if it names them.</summary>
        private string Only(string whom, EffectConfig effect)
        {
            if (effect.OnlyElement is { } element) whom = Text(TextIds.Only, ("who", whom), ("only", _table.Name("element." + element.ToString().ToLowerInvariant())));
            return effect.OnlyRace is { } race ? Text(TextIds.Only, ("who", whom), ("only", Text(TextIds.RaceOf + race.ToString().ToLowerInvariant()))) : whom;
        }

        private static string Who(EffectConfig effect, string hits, string ally)
        {
            var fallen = effect.Kind == EffectKind.Revive;
            switch (effect.Target)
            {
                case EffectTarget.HitTarget: return hits;
                case EffectTarget.Self: return TextIds.WhoSelf;
                case EffectTarget.LowestHealthAlly: return fallen ? TextIds.WhoFallen : ally;
                case EffectTarget.AllEnemies: return TextIds.WhoEnemies;
                // Nobody stands before himself, and nobody calls himself back.
                case EffectTarget.AllAllies when effect.Kind != EffectKind.Cover: return fallen ? TextIds.WhoAllFallen : TextIds.WhoAllies;
                default: return fallen ? TextIds.WhoAllFallen : TextIds.WhoOthers;
            }
        }

        // ---- When it comes

        private string Asks(string line, string? question) => question == null ? line : Text(TextIds.Asks, ("line", line), ("question", question));

        /// <summary>The sim asks a bonus that asks about its giver all the time, one for the own side for each enemy, and everything else once (Game.Sim.EffectCondition).</summary>
        private string? Question(EffectConfig effect)
        {
            if (!(effect.OnlyIf is { } condition)) return null;
            string state;
            switch (condition.Kind)
            {
                case ConditionKind.Critical: return Text(TextIds.IfCritical);
                case ConditionKind.FirstUse: return Text(TextIds.IfFirstUse);
                case ConditionKind.OwnHealthAtLeast: state = AtLeast(condition.ShareBp); break;
                case ConditionKind.OwnHealthUnder:
                case ConditionKind.EnemyHealthUnder: state = Under(condition.ShareBp); break;
                case ConditionKind.NoAilment: state = Text(TextIds.IsWell); break;
                case ConditionKind.EnemyBroken: state = Text(TextIds.IsBroken); break;
                case ConditionKind.EnemyHasStatus:
                    var status = Text(TextIds.StateOf + condition.StatusKind);
                    state = condition.Level > 1 ? Text(TextIds.IsAilingFrom, ("status", status), ("level", condition.Level)) : Text(TextIds.IsAiling, ("status", status));
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(effect), condition.Kind, "nobody has written what it asks");
            }
            var isBonus = effect.Kind == EffectKind.StatBuff;
            return Text(!Signs.AsksAboutEnemy(condition) ? isBonus ? TextIds.WhileYou : TextIds.IfYou
                : effect.Target == EffectTarget.HitTarget || effect.Target == EffectTarget.AllEnemies ? TextIds.IfThey
                : isBonus ? TextIds.Against : TextIds.IfTarget, ("state", state));
        }

        /// <summary>Two categories of the gauge ask whoever has it, second by second.</summary>
        private string? WhileTheyAre(EffectConfig effect) => effect.Kind != EffectKind.GaugePerSecond ? null
            : effect.GaugeCategory == GaugeCategory.Hp50 ? Text(TextIds.WhileThey, ("state", AtLeast(_rules.Gauge.Hp50ThresholdBp)))
            : effect.GaugeCategory == GaugeCategory.NoAilment ? Text(TextIds.WhileThey, ("state", Text(TextIds.IsWell))) : null;

        /// <summary>"At half health or less" stands in the config as "under 5001".</summary>
        private string Under(int bp) => bp > 1 && bp % 100 == 1 ? Text(TextIds.IsAtMost, ("percent", Percent(bp - 1))) : Text(TextIds.IsUnder, ("percent", Percent(bp)));

        private string AtLeast(int bp) => bp > 1 && bp % 100 == 1 ? Text(TextIds.IsAbove, ("percent", Percent(bp - 1))) : Text(TextIds.IsAtLeast, ("percent", Percent(bp)));

        // ---- Whether it comes at all

        /// <summary>A row may name a time for what is over at once, and then nobody reads it.</summary>
        private static bool Lasts(EffectKind kind) => kind == EffectKind.Ailment || kind == EffectKind.StatBuff || kind == EffectKind.Barrier || kind == EffectKind.Cover || kind == EffectKind.Taunt
            || kind == EffectKind.Heal || kind == EffectKind.Drain || kind == EffectKind.GaugePerSecond || kind == EffectKind.Stance;

        /// <summary>A cover of oneself or of an enemy, a second that never is over, a resistance that nobody asks: the config allows them and the sim does nothing.</summary>
        private bool Gives(EffectConfig effect)
        {
            switch (effect.Kind)
            {
                case EffectKind.StatBuff: return effect.RateBp > 0 && Signs.Counts(effect.StatKind, _rules) && (effect.StatKind != StatKind.HealByDamage || _rules.Status.HealByDamageMaxBp > 0);
                case EffectKind.Cover: return effect.Target != EffectTarget.Self && effect.Target != EffectTarget.HitTarget && effect.Target != EffectTarget.AllEnemies;
                case EffectKind.Heal:
                case EffectKind.Drain:
                case EffectKind.GaugePerSecond: return effect.DurationTicks == 0 || effect.DurationTicks >= SimInfo.TicksPerSecond;
                // The bar of a broken one is empty.
                case EffectKind.BreakDamage: return effect.OnlyIf?.Kind != ConditionKind.EnemyBroken;
                default: return true;
            }
        }

        /// <summary>Does the damage of this action read it? A bonus for magic is of no use in a blow with a blade.</summary>
        private bool CountsFor(StatKind stat, ActionConfig action)
        {
            if (stat == StatKind.ArtsDamageUp) return _rules.Damage.ArtsDamageUpSlots.Contains(action.Slot);
            if (stat == StatKind.PhysicalDamageUp || stat == StatKind.MagicDamageUp) return stat == StatKinds.DamageUp(action.DamageType);
            return stat < StatKind.NeutralDamageUp || stat > StatKind.DarkDamageUp || stat == StatKinds.DamageUp(action.Element);
        }

        // ---- How much

        private string Stat(StatKind stat, long bp, int mostAtHealthBp)
        {
            var name = Text(TextIds.StatOf + stat);
            // It is there or not.
            if (stat == StatKind.SuperCritical) return name;
            if (stat == StatKind.HealByDamage) bp = Healed(bp);
            var how = mostAtHealthBp > 0 ? Text(TextIds.UpTo, ("percent", Percent(bp)), ("health", Percent(mostAtHealthBp))) : Text(TextIds.HowMuch, ("percent", Percent(bp)));
            if (stat == StatKind.HealByDamage) how = Text(TextIds.ByDamage, ("how", how), ("most", Percent(Healed(_rules.Status.HealByDamageMaxBp))));
            return Text(TextIds.Stat, ("stat", name), ("how", how));
        }

        /// <summary>Is it more with two of them than with one? What is there or not cannot be. The gauge has a category for it and does not look at "stacks".</summary>
        private static bool AddsUp(EffectConfig effect)
        {
            if (effect.Kind == EffectKind.GaugePerSecond) return effect.GaugeCategory == GaugeCategory.Independent;
            return effect.CanStack && effect.DurationTicks > 0 && effect.StatKind != StatKind.SuperCritical
                && (effect.Kind == EffectKind.StatBuff || effect.Kind == EffectKind.Barrier || effect.Kind == EffectKind.Drain || effect.Kind == EffectKind.Heal);
        }

        private bool HasLevels(StatusKind status) => _rules.Status.Of(status).DamageTakenByLevelBp.Length > 0;

        private long Healed(long bp) => bp * _rules.Status.HealingBp / SimInfo.FullBp;

        private static bool IsShare(EffectConfig effect) => effect.Basis != AmountBasis.None && effect.RateBp != 0;

        private string Of(EffectConfig effect, string plain, string share, int partBp) => IsShare(effect)
            ? Text(share, ("percent", Percent(effect.RateBp * partBp / SimInfo.FullBp)), ("basis", Basis(effect)))
            : Amount(Text(plain), effect.Amount * partBp / SimInfo.FullBp);

        private string Basis(EffectConfig effect) => Text(effect.Basis == AmountBasis.SourceAttack ? TextIds.BasisAttack
            : effect.Basis == AmountBasis.TargetMaxHealth && effect.Target != EffectTarget.Self ? TextIds.BasisTargetHealth : TextIds.BasisOwnHealth);

        private string EachSecond(EffectConfig effect, string what) => effect.DurationTicks > 0 ? Text(TextIds.EachSecond, ("what", what)) : what;

        private string OnTheGround(ActionConfig action, string line) => action.Area.IsGround && _rules.Movement.FloatIgnoresGroundAreas ? Text(TextIds.Ground, ("line", line)) : line;

        private string Amount(string what, long amount) => Text(TextIds.Amount, ("what", what), ("amount", Number(amount)));
        private string Health(long amount) => Text(TextIds.Health, ("amount", Number(amount)));

        private string Text(string id, params (string Key, object? Value)[] values) => _table.Text(id, values);

        /// <summary>Gauge points, of which 100 are one Arts.</summary>
        private static string Points(long milli) => Written(milli / 1000m);
        private static string Percent(long bp) => Written(bp / 100m);
        private static string Number(long value) => Written(value);
        private static string Written(decimal value) => value.ToString("#,0.##", CultureInfo.InvariantCulture);

        /// <summary>The config counts in tenths.</summary>
        internal static string Seconds(long ticks) => ((decimal)ticks / SimInfo.TicksPerSecond).ToString("#,0.#", CultureInfo.InvariantCulture);
    }
}
