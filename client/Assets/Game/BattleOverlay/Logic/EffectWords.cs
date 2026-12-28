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
            var hits = action.Area.Shape == AreaShape.Single ? TextIds.WhoHit : TextIds.WhoHitMany;
            // Those of the blow all add up.
            foreach (var bonus in action.Bonuses)
                if (Gives(bonus) && CountsFor(bonus.StatKind, action)) yield return Line(bonus, TextIds.WhoSelf, isForThisBlow: true);
            var breaks = action.Hits.Sum(h => h.BreakDamage);
            if (breaks > 0) yield return Text(TextIds.ItemBreak, ("amount", Number(breaks)));
            foreach (var line in Together(action.Effects.Concat(action.Hits.SelectMany(h => h.Effects)), (e, _) => Who(e, hits, TextIds.WhoAlly, TextIds.WhoFallen, TextIds.WhoAllFallen))) yield return line;
        }

        /// <summary>
        /// What comes by itself. Nobody chooses an ally then: a revive is for the one who fell, and what comes after it finds him standing. If it is not sure that he stands, or that he may get it, it is for
        /// him or else for the weakest one.
        /// </summary>
        public IEnumerable<string> Lines(MomentConfig moment)
        {
            var isAlly = moment.When == Moment.AllyFell;
            string Whom(EffectConfig effect, IReadOnlyList<EffectConfig> before) => Who(effect, TextIds.WhoHit, !isAlly || !before.Any(b => b.Kind == EffectKind.Revive) ? TextIds.WhoWeakest
                    : before.Any(IsSureRevive) && effect.OnlyElement == null && effect.OnlyRace == null ? TextIds.WhoFell : TextIds.WhoFellOrWeakest,
                isAlly ? TextIds.WhoFell : TextIds.WhoOneFallen, moment.When == Moment.SelfFell ? TextIds.WhoOthersFallen : TextIds.WhoAllFallen);
            foreach (var line in Together(moment.Effects, Whom)) yield return Text(moment.OncePerFight ? TextIds.OnOnce : TextIds.On, ("when", Text(TextIds.WhenOf + moment.When)), ("line", line));
        }

        private static bool IsSureRevive(EffectConfig effect) =>
            effect.Kind == EffectKind.Revive && effect.ChanceBp >= SimInfo.FullBp && effect.OnlyElement == null && effect.OnlyRace == null && effect.Stage == 0;

        /// <summary>
        /// A sentence for each that gives something, in the order in which they come. Of two bonuses of one kind that do not add up the later one takes the place of the other, also a weaker one (ruling
        /// R39): where it always does, the first has no sentence, and where it may, the sentence says so.
        /// </summary>
        private IEnumerable<string> Together(IEnumerable<EffectConfig> effects, Func<EffectConfig, IReadOnlyList<EffectConfig>, string> who)
        {
            var all = effects.Where(Gives).ToArray();
            for (var i = 0; i < all.Length; i++)
            {
                var effect = all[i];
                var later = all.Skip(i + 1).Where(l => TakesThePlace(l, effect) && Meet(l, effect)).ToArray();
                if (later.Any(l => AlwaysMeets(l, effect))) continue;
                var before = all.Take(i).ToArray();
                yield return Line(effect, who(effect, before), false, before.Any(b => MayTurn(b, effect.OnlyIf)),
                    later.Length > 0 ? Text(TextIds.IsReplaced) : null, before.Any(e => IsSameGauge(e, effect) && Meet(e, effect)) ? Text(TextIds.NotTogether) : null);
            }
        }

        /// <summary>The same question as Game.Sim's StatusModule.Replaces, for two that come from one giver.</summary>
        private static bool TakesThePlace(EffectConfig later, EffectConfig effect) =>
            later.Kind == effect.Kind && !effect.CanStack && !later.CanStack && later.StatKind == effect.StatKind && later.MostAtHealthBp > 0 == effect.MostAtHealthBp > 0 && Equals(later.OnlyIf, effect.OnlyIf)
            // What comes at once is over at once: it takes no place and has none to lose.
            && effect.DurationTicks > 0 && later.DurationTicks > 0 && (effect.Kind == EffectKind.StatBuff || effect.Kind == EffectKind.Barrier || effect.Kind == EffectKind.Heal || effect.Kind == EffectKind.Drain);

        /// <summary>One that comes before may change the health or the ailments of the giver, and with them the answer to a question about himself that is asked after it. What waits for a critical hit comes last.</summary>
        private static bool MayTurn(EffectConfig before, EffectCondition? asked)
        {
            if (asked == null || before.OnlyIf?.Kind == ConditionKind.Critical || !(before.Target == EffectTarget.Self || before.Target == EffectTarget.AllAllies || before.Target == EffectTarget.LowestHealthAlly)) return false;
            if (asked.Kind == ConditionKind.NoAilment) return before.Kind == EffectKind.Ailment || before.Kind == EffectKind.Cleanse;
            return (asked.Kind == ConditionKind.OwnHealthUnder || asked.Kind == ConditionKind.OwnHealthAtLeast) && ((before.Kind == EffectKind.Heal && before.DurationTicks == 0) || before.Kind == EffectKind.SpendHealth);
        }

        /// <summary>Of one category only one fills the gauge at a time.</summary>
        private static bool IsSameGauge(EffectConfig a, EffectConfig b) =>
            a.Kind == EffectKind.GaugePerSecond && b.Kind == EffectKind.GaugePerSecond && a.GaugeCategory == b.GaugeCategory && a.GaugeCategory != GaugeCategory.Independent;

        private static bool IsForFoes(EffectConfig effect) => effect.Target == EffectTarget.HitTarget || effect.Target == EffectTarget.AllEnemies;

        /// <summary>Is there anybody who may get both?</summary>
        private static bool Meet(EffectConfig a, EffectConfig b) => IsForFoes(a) == IsForFoes(b)
            && !(a.Target == EffectTarget.Self && b.Target == EffectTarget.OtherAllies) && !(b.Target == EffectTarget.Self && a.Target == EffectTarget.OtherAllies);

        /// <summary>Does everybody who gets the first one get the later one too?</summary>
        private static bool AlwaysMeets(EffectConfig later, EffectConfig effect) => later.ChanceBp >= SimInfo.FullBp && later.Stage <= effect.Stage
            && (later.OnlyElement == null || later.OnlyElement == effect.OnlyElement) && (later.OnlyRace == null || later.OnlyRace == effect.OnlyRace)
            // Two calls for the weakest ally find the same one only if they may take the same ones.
            && (effect.Target != EffectTarget.LowestHealthAlly || later.Target != effect.Target || (later.OnlyElement == effect.OnlyElement && later.OnlyRace == effect.OnlyRace))
            && (later.Target == effect.Target || later.Target == EffectTarget.AllAllies || later.Target == EffectTarget.AllEnemies);

        /// <summary>What it is, without for whom and how long. Those that are no thing one has are in <see cref="Core"/> only.</summary>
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
                case EffectKind.BreakDamage: return Text(TextIds.Break, ("amount", Number(effect.Amount)));
                case EffectKind.SpendHealth:
                case EffectKind.Drain:
                    return EachSecond(effect, Text(TextIds.Spend, ("what", IsShare(effect) ? Text(TextIds.ShareOf, ("percent", Percent(effect.RateBp)), ("basis", Basis(effect))) : Health(effect.Amount))));
                case EffectKind.CooldownCut: return Text(TextIds.Cooldown, ("seconds", Seconds(effect.Amount)));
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

        /// <param name="isAfter">What comes before it may change the answer to its question.</param>
        /// <param name="buts">What else has to be known, or null.</param>
        private string Line(EffectConfig effect, string who, bool isForThisBlow = false, bool isAfter = false, params string?[] buts)
        {
            var line = Core(effect, who, isForThisBlow);
            if (isForThisBlow) line = Text(TextIds.InThisBlow, ("what", line));
            var ticks = effect.Kind == EffectKind.Ailment && effect.DurationTicks == 0 ? _rules.Status.Of(effect.StatusKind).DurationTicks : Lasts(effect.Kind) ? effect.DurationTicks : 0;
            if (ticks == SimInfo.Forever) line = effect.Kind == EffectKind.Ailment ? Text(TextIds.UntilHealed, ("line", line)) : line;
            else if (ticks > 0) line = Text(TextIds.Time, ("line", line), ("seconds", Seconds(ticks)));
            line = Asks(Asks(Asks(line, WhileTheyAre(effect)), Question(effect, isAfter)), Stage(effect));
            if (IsAskedAnew(effect)) line = Asks(line, Text(effect.Kind == EffectKind.Heal ? TextIds.LiftsYou : TextIds.AilsYou));
            foreach (var but in buts) line = Asks(line, but);
            return string.Join(". ", Notes(effect, who, isForThisBlow).Prepend(line));
        }

        /// <summary>How much and how often, each a short sentence of its own behind the first one.</summary>
        private IEnumerable<string> Notes(EffectConfig effect, string who, bool isForThisBlow)
        {
            if (effect.MostAtHealthBp > 0) yield return Text(TextIds.AllAt, ("health", Percent(effect.MostAtHealthBp)));
            if (effect.StatKind == StatKind.HealByDamage) yield return Text(TextIds.MostEach, ("most", Percent(Healed(_rules.Status.HealByDamageMaxBp))));
            if (!isForThisBlow && AddsUp(effect)) yield return effect.MaxStacks > 0 && effect.Kind != EffectKind.GaugePerSecond ? Text(TextIds.AddsUpTo, ("most", effect.MaxStacks)) : Text(TextIds.AddsUp);
            if (effect.ChanceBp < SimInfo.FullBp) yield return Text(TextIds.Chance, ("percent", Percent(effect.ChanceBp)));
            if (who == TextIds.WhoAlly || who == TextIds.WhoFallen) yield return Text(TextIds.Choose);
        }

        /// <summary>One without an end goes with the state. Any other is asked once, when it comes, and then has its own time.</summary>
        private string? Stage(EffectConfig effect)
        {
            if (effect.Stage <= 0) return null;
            var isWhile = effect.DurationTicks == SimInfo.Forever && effect.Kind != EffectKind.Ailment;
            return effect.Stage == 1 ? Text(isWhile ? TextIds.WhileIgnited : TextIds.IfIgnited) : Text(isWhile ? TextIds.WhileIgnitedMore : TextIds.IfIgnitedMore, ("stage", effect.Stage));
        }

        /// <summary>Who gets what. Most are "this for them". Where that is no English, they are the ones who do it.</summary>
        private string Core(EffectConfig effect, string who, bool isForThisBlow)
        {
            string whom = Only(Text(who), effect), subject = Only(Text(TextIds.SubjectOf + who.Substring(TextIds.WhoOf.Length)), effect);
            string Does(string id, params (string Key, object? Value)[] values) => Text(id + (IsOne(who) ? ".one" : ""), values.Append(("who", (object?)subject)).ToArray());
            switch (effect.Kind)
            {
                case EffectKind.Cover: return Text(TextIds.CoverFor, ("who", whom));
                case EffectKind.Taunt: return Text(TextIds.GoFor, ("who", who == TextIds.WhoSelf ? Only(Text(TextIds.You), effect) : whom));
                case EffectKind.Cleanse: return Text(TextIds.From, ("what", What(effect)), ("who", whom));
                case EffectKind.Revive: return Text(TextIds.Brings, ("who", whom), ("percent", Percent(effect.RateBp)));
                case EffectKind.Push: return Text(TextIds.Pushes, ("who", whom));
                case EffectKind.BreakBarCut: return Does(TextIds.Arrive, ("percent", Percent(effect.RateBp)));
                // These are for oneself only.
                case EffectKind.ItemsReady: return Does(TextIds.ItemsReady);
                case EffectKind.Stance: return Does(TextIds.Stance);
                case EffectKind.StanceUp: return Does(TextIds.StanceUp);
                case EffectKind.SpendHealth:
                case EffectKind.Drain: return whom == Text(who) ? What(effect) : ForThem(What(effect));
                // How many wounds more, not which one it will be.
                case EffectKind.Ailment when HasLevels(effect.StatusKind): return ForThem(Text(TextIds.More, ("what", What(effect)), ("amount", Math.Max(1, effect.Level))));
                case EffectKind.StatBuff when IsDone(effect.StatKind):
                    var isHeal = effect.StatKind == StatKind.HealByDamage;
                    var how = Text(TextIds.HowMuch, ("percent", Percent(isHeal ? Healed(effect.RateBp) : effect.RateBp)));
                    if (effect.MostAtHealthBp > 0) how = Text(TextIds.AsMuchAs, ("how", how));
                    return Does(TextIds.DoesOf + effect.StatKind, ("how", how));
                case EffectKind.BreakDamage: return Text(TextIds.To, ("what", What(effect)), ("who", whom));
                default: return ForThem(What(effect));
            }

            // In a blow it is for whoever strikes, so that is said only when not everybody gets it.
            string ForThem(string what) => isForThisBlow && whom == Text(who) ? what : Text(TextIds.For, ("what", what), ("who", whom));
        }

        private static bool IsDone(StatKind stat) =>
            stat == StatKind.DamageTakenUp || stat == StatKind.DamageTakenDown || stat == StatKind.BreakDamageTakenUp || stat == StatKind.IgnoreDefense || stat == StatKind.HealByDamage;

        /// <summary>"You" and "all" take, "one" takes.</summary>
        private static bool IsOne(string who) => who == TextIds.WhoHit || who == TextIds.WhoHitMany || who == TextIds.WhoAlly || who == TextIds.WhoWeakest || who == TextIds.WhoFell || who == TextIds.WhoFellOrWeakest;

        /// <summary>
        /// The sim asks again for each of a team, in the order of their places, and what the one who gives it got himself may have changed the answer: a heal that lifts him, or an ailment. A bonus asks
        /// all the time, so nothing of it is lost.
        /// </summary>
        private static bool IsAskedAnew(EffectConfig effect) => effect.Target == EffectTarget.AllAllies && effect.OnlyIf is { } condition
            && ((effect.Kind == EffectKind.Heal && effect.DurationTicks == 0 && condition.Kind == ConditionKind.OwnHealthUnder) || (effect.Kind == EffectKind.Ailment && condition.Kind == ConditionKind.NoAilment));

        /// <summary>The element and the race that it is for, if it names them: "all allies (Fire Humans only)".</summary>
        private string Only(string whom, EffectConfig effect)
        {
            var element = effect.OnlyElement is { } e ? _table.Name("element." + e.ToString().ToLowerInvariant()) : null;
            var race = effect.OnlyRace is { } r ? Text(TextIds.RaceOf + r.ToString().ToLowerInvariant()) : null;
            return element == null && race == null ? whom : Text(TextIds.Only, ("who", whom), ("only", string.Join(" ", new[] { element, race }.Where(o => o != null))));
        }

        /// <param name="hits">For whoever is hit. Then for one ally, for one who has fallen, and for all who have.</param>
        private static string Who(EffectConfig effect, string hits, string ally, string fallen, string allFallen)
        {
            var calls = effect.Kind == EffectKind.Revive;
            switch (effect.Target)
            {
                case EffectTarget.HitTarget: return hits;
                case EffectTarget.Self: return TextIds.WhoSelf;
                case EffectTarget.LowestHealthAlly: return calls ? fallen : ally;
                case EffectTarget.AllEnemies: return TextIds.WhoEnemies;
                // Nobody stands before himself, and nobody calls himself back.
                case EffectTarget.AllAllies when effect.Kind != EffectKind.Cover: return calls ? allFallen : TextIds.WhoAllies;
                default: return calls ? allFallen : TextIds.WhoOthers;
            }
        }

        // ---- When it comes

        private string Asks(string line, string? question) => question == null ? line : Text(TextIds.Asks, ("line", line), ("question", question));

        /// <summary>The sim asks a bonus that asks about its giver all the time, one for the own side for each enemy, and everything else once (Game.Sim.EffectCondition).</summary>
        private string? Question(EffectConfig effect, bool isAfter = false)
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
            return Text(!Signs.AsksAboutEnemy(condition) ? isBonus ? TextIds.WhileYou : isAfter ? TextIds.IfYouAfter : TextIds.IfYou
                : effect.Target == EffectTarget.HitTarget || effect.Target == EffectTarget.AllEnemies ? TextIds.IfThey
                : isBonus ? TextIds.Against : TextIds.IfTarget, ("state", state));
        }

        /// <summary>Two categories of the gauge ask whoever has it, second by second.</summary>
        private string? WhileTheyAre(EffectConfig effect) => effect.Kind != EffectKind.GaugePerSecond ? null
            : effect.GaugeCategory == GaugeCategory.Hp50 ? Text(TextIds.WhileThey, ("state", AtLeast(_rules.Gauge.Hp50ThresholdBp)))
            : effect.GaugeCategory == GaugeCategory.NoAilment ? Text(TextIds.WhileThey, ("state", Text(TextIds.IsWell))) : null;

        /// <summary>"At half health or less" stands in the config as "under 5001".</summary>
        private string Under(int bp) => bp == SimInfo.FullBp ? Text(TextIds.IsNotFull) : bp > 1 && bp % 100 == 1 ? Text(TextIds.IsAtMost, ("percent", Percent(bp - 1))) : Text(TextIds.IsUnder, ("percent", Percent(bp)));

        private string AtLeast(int bp) => bp == SimInfo.FullBp ? Text(TextIds.IsFull) : bp > 1 && bp % 100 == 1 ? Text(TextIds.IsAbove, ("percent", Percent(bp - 1))) : Text(TextIds.IsAtLeast, ("percent", Percent(bp)));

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
            var how = Text(TextIds.HowMuch, ("percent", Percent(bp)));
            if (mostAtHealthBp > 0) how = Text(TextIds.AsMuchAs, ("how", how));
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
        internal static string Percent(long bp) => Written(bp / 100m);
        private static string Number(long value) => Written(value);
        private static string Written(decimal value) => value.ToString("#,0.##", CultureInfo.InvariantCulture);

        /// <summary>The config counts in tenths.</summary>
        internal static string Seconds(long ticks) => ((decimal)ticks / SimInfo.TicksPerSecond).ToString("#,0.#", CultureInfo.InvariantCulture);
    }
}
