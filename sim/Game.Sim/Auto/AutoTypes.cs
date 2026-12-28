using System;

namespace Game.Sim
{
    /// <summary>
    /// When auto play uses a slot by itself. BossOnly: while a living boss is in the field. For a rule On and BossOnly are the
    /// same; Off stops rules too.
    /// The order differs from Game.Config.AutoSetting: translate by name, never by number.
    /// </summary>
    public enum AutoMode { BossOnly, On, Off }

    /// <summary>Arts stands for all three kinds of Arts.</summary>
    public enum AutoSlot { Skill, Arts, Equip1, Equip2, Equip3 }

    /// <summary>Which of the three Arts auto play uses and saves gauge for. One the unit cannot use stands for the next lower one,
    /// and with nothing lower for the next higher one.</summary>
    public enum AutoArts { Arts, TrueArts, SuperArts }

    /// <summary>"Under" is less than, not equal. "Any ally" counts the unit itself, but nobody who has fallen.
    /// The words that <see cref="ConditionKind"/> has too mean the same there. New ones only at the end: players store the numbers.</summary>
    public enum AutoCondition { EnemyBroken, BossOrbsAtLeast, OwnHealthUnder, AnyAllyHealthUnder, OwnGaugeAtLeast, WaveIs, EnemiesAtLeast, OwnHealthAtLeast, EnemyHasStatus }

    /// <summary>
    /// "If this, do that." A slot that has a rule is used by its rules only, no longer as soon as it is ready. A rule for any
    /// of the three Arts does that for all three.
    /// </summary>
    public sealed record AutoRule
    {
        public AutoCondition Condition { get; init; }

        /// <summary>Orbs, basis points of health, 1/1000 of gauge, wave from 1, or number of enemies. For EnemyHasStatus: <see cref="StatusValue"/>.</summary>
        public long Value { get; init; }

        /// <summary>Skill, one of the Arts or an item. The basic attack comes by itself.</summary>
        public ActionSlot Action { get; init; }

        /// <summary>A status and its least level in one number, because a rule is stored and sent with one: 902 is Bleed, level 2.</summary>
        public static long StatusValue(StatusKind kind, int level) => ((long)kind * LevelsInValue) + level;

        private const int LevelsInValue = 100;

        internal StatusKind Status => (StatusKind)(Value / LevelsInValue);
        internal int Level => (int)(Value % LevelsInValue);
    }

    /// <summary>The settings a unit comes with.</summary>
    public sealed record AutoSetup
    {
        /// <summary>By AutoSlot. A slot that is missing here is on AutoRules.NewUnitMode.</summary>
        public AutoMode[] Modes { get; init; } = Array.Empty<AutoMode>();

        /// <summary>Null: AutoRules.NewUnitArts.</summary>
        public AutoArts? Arts { get; init; }

        /// <summary>The top rule that matches and whose action can start now wins. One of the Arts that lacks only gauge holds back
        /// the Arts rules below it, so that the gauge is saved. More than AutoRules allows: no battle.</summary>
        public AutoRule[] Rules { get; init; } = Array.Empty<AutoRule>();
    }

    /// <summary>Auto numbers of the whole game: how many rules a unit may have, and how a new one starts.</summary>
    public sealed record AutoRules
    {
        public int MaxRulesPerUnit { get; init; }
        public AutoMode NewUnitMode { get; init; }
        public AutoArts NewUnitArts { get; init; }
    }

    /// <summary>Written by the auto module only. More fields of its own may follow.</summary>
    public sealed class AutoState : IHashed
    {
        public const int Slots = (int)AutoSlot.Equip3 + 1;

        private readonly AutoMode[] _modes = new AutoMode[Slots];

        public AutoArts Arts;

        /// <summary>Stands for the rules of the unit, which never change. With it the very first hash differs when they do.</summary>
        public ulong RulesHash;

        public AutoMode this[AutoSlot slot]
        {
            get => _modes[(int)slot];
            set => _modes[(int)slot] = value;
        }

        public void AddTo(ref StateHasher hash)
        {
            foreach (AutoMode mode in _modes) hash.Add((int)mode);
            hash.Add((int)Arts);
            hash.Add(unchecked((long)RulesHash));
        }
    }
}
