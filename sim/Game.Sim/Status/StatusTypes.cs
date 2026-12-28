using System;

namespace Game.Sim
{
    /// <summary>Status numbers of the whole game: default durations and strengths, the boss's stun resistance.</summary>
    public sealed record StatusRules
    {
        private static readonly StatusSpec NotSet = new StatusSpec();

        /// <summary>One entry for each kind.</summary>
        public StatusSpec[] Effects { get; init; } = Array.Empty<StatusSpec>();

        /// <summary>After one of these lands on a boss, the boss resists the same one for a while. Nobody can lock it for ever.</summary>
        public StatusKind[] BossResists { get; init; } = Array.Empty<StatusKind>();

        /// <summary>Added with each landing of the same one within the time, which starts again. 100% at most (ruling R40).</summary>
        public int BossSameStunResistBp { get; init; }
        public int BossSameStunResistTicks { get; init; }

        /// <summary>What is left of each heal in this fight, for both sides. An Arena fight is given less than all of it. Not for a Revive or a Continue.</summary>
        public int HealingBp { get; init; } = SimInfo.FullBp;

        /// <summary>What one action can give back at most by StatKind.HealByDamage, as a share of the most health of the unit. 0: nothing gives anything back.</summary>
        public int HealByDamageMaxBp { get; init; }

        public StatusSpec Of(StatusKind kind)
        {
            foreach (StatusSpec spec in Effects)
                if (spec.Kind == kind) return spec;
            return NotSet;
        }
    }

    /// <summary>What one status effect does. Stopping actions is not here: the flow asks StatusState for stuns, Seal and Curse.</summary>
    public sealed record StatusSpec
    {
        public StatusKind Kind { get; init; }

        /// <summary>For effects that name no duration. <see cref="SimInfo.Forever"/>: until it is cleansed.</summary>
        public int DurationTicks { get; init; }

        /// <summary>False: the resistance of the unit does not count. The boss rule still does.</summary>
        public bool UnitsCanResist { get; init; }

        /// <summary>Damage each second, as a share of the target's health and of the caster's attack.</summary>
        public int MaxHealthPerSecondBp { get; init; }
        public int CasterAttackPerSecondBp { get; init; }

        /// <summary>Above 0: on a boss it takes the place of the two above.</summary>
        public int BossCasterAttackPerSecondBp { get; init; }

        /// <summary>Blind: the share of hits that miss.</summary>
        public int MissBp { get; init; }

        /// <summary>Disease: what is left of a heal.</summary>
        public int HealingReceivedBp { get; init; }

        /// <summary>Bleed: added to the "damage taken" bucket. The first entry is level 1.</summary>
        public int[] DamageTakenByLevelBp { get; init; } = Array.Empty<int>();
    }

    /// <summary>One effect that runs on a unit: ailment, buff, barrier, cover, taunt or healing each second.</summary>
    public struct RunningEffect : IHashed
    {
        public EffectConfig Effect;

        /// <summary>Index of the unit that gave it.</summary>
        public int Source;

        /// <summary>Seconds are counted from here. Refreshing does not move it.</summary>
        public int StartTick;
        public int Until;
        public int Level;

        /// <summary>Fixed when it was given: damage or healing each second, the total of a barrier. Of a buff that grows: what it is worth since the last step 8.</summary>
        public long Amount;

        /// <summary>What a barrier can still take. At 0 it ends in step 8.</summary>
        public long Left;

        /// <summary>For the events: how long it was given for.</summary>
        public int Length;

        /// <summary>A larger rival counts now: a passive and a timed one of the same group do not add. It does nothing until then.</summary>
        public bool Waits;

        /// <summary>A buff that asks about its giver, and the answer is no since the last step 8. It does nothing until then, and nobody waits for it.</summary>
        public bool Off;

        /// <summary>For a StatBuff: how much it raises its stat by now.</summary>
        public readonly long BonusBp => Effect.MostAtHealthBp > 0 ? Amount : Effect.RateBp;

        public readonly bool IsForever => Until == SimInfo.Forever;

        public readonly void AddTo(ref StateHasher hash)
        {
            hash.Add(Effect?.Id ?? 0);
            hash.Add(Source);
            hash.Add(StartTick);
            hash.Add(Until);
            hash.Add(Level);
            hash.Add(Amount);
            hash.Add(Left);
            hash.Add(Length);
            hash.Add(Waits ? 1 : 0, Off ? 1 : 0);
            // Two entries of one row can differ in nothing else.
            Effect?.OnlyIf?.AddTo(ref hash);
        }
    }

    /// <summary>Written by the status module only.</summary>
    public sealed class StatusState : IHashed
    {
        private const int Stuns = (1 << (int)StatusKind.Paralysis) | (1 << (int)StatusKind.Freeze) | (1 << (int)StatusKind.Faint);

        private readonly int[] _resistsUntil = new int[Kinds];
        private readonly int[] _resistBp = new int[Kinds];

        public const int Kinds = (int)StatusKind.Bleed + 1;

        /// <summary>
        /// Everything on the unit, oldest first. The fields below and UnitState.Stats are made from it. While the unit is down
        /// they are empty, and the effects that survive its fall wait in here.
        /// </summary>
        public readonly RefList<RunningEffect> Running = new RefList<RunningEffect>();

        /// <summary>One bit for each StatusKind that is on the unit now. Read it with <see cref="Has"/>.</summary>
        public int ActiveMask;

        /// <summary>What all barriers that count can still take together. One that waits for a larger one is not in it.</summary>
        public long Barrier;

        /// <summary>Enemies go for it first.</summary>
        public bool IsTaunting;

        /// <summary>One bit for each StatKind of a buff that counts only against some enemies. It is not in UnitState.Stats: <see cref="StatsAgainst"/> adds it.</summary>
        public long Against;

        /// <summary>A boss resists this stun before this tick, because it was hit by one.</summary>
        public int ResistsUntil(StatusKind kind) => _resistsUntil[(int)kind];
        public long StunResistBp(StatusKind kind, int tick) => tick < ResistsUntil(kind) ? _resistBp[(int)kind] : 0;

        /// <summary>For the status module: this stun has landed on a boss.</summary>
        public void RaiseStunResist(StatusKind kind, int tick, StatusRules rules)
        {
            _resistBp[(int)kind] = (int)Math.Min(SimInfo.FullBp, StunResistBp(kind, tick) + rules.BossSameStunResistBp);
            _resistsUntil[(int)kind] = Ticks.After(tick, rules.BossSameStunResistTicks);
        }

        public bool Has(StatusKind kind) => (ActiveMask & (1 << (int)kind)) != 0;

        /// <summary>Paralysis, Freeze or Faint: cannot act.</summary>
        public bool IsStunned => (ActiveMask & Stuns) != 0;

        /// <summary>Any status effect at all. Generators of the category NoAilment ask for this.</summary>
        public bool HasAilment => ActiveMask != 0;

        /// <summary>Switches one status on or off. For the status module, and for tests of the others.</summary>
        public void Set(StatusKind kind, bool active)
        {
            int bit = 1 << (int)kind;
            ActiveMask = active ? ActiveMask | bit : ActiveMask & ~bit;
        }

        public void AddTo(ref StateHasher hash)
        {
            hash.Add(ActiveMask);
            hash.Add(Barrier);
            hash.Add(IsTaunting);
            // Only where it says something, so that every fight from before it was there keeps its hash.
            if (Against != 0) hash.Add(Against);
            hash.AddAll(Running);
            foreach (int tick in _resistsUntil) hash.Add(tick);
            foreach (int bp in _resistBp) hash.Add(bp);
        }
    }
}
