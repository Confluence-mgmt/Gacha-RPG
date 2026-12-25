using System;

namespace Game.Sim
{
    /// <summary>BossOnly is 0, so that a new unit starts on it.</summary>
    public enum AutoMode { BossOnly, On, Off }

    /// <summary>Arts stands for all three kinds of Arts.</summary>
    public enum AutoSlot { Skill, Arts, Equip1, Equip2, Equip3 }

    public enum AutoCondition { EnemyBroken, BossOrbsAtLeast, OwnHealthUnder, AnyAllyHealthUnder, OwnGaugeAtLeast, WaveIs, EnemiesAtLeast }

    /// <summary>"If this, do that."</summary>
    public sealed record AutoRule
    {
        public AutoCondition Condition { get; init; }

        /// <summary>Orbs, basis points of health, 1/1000 of gauge, wave from 1, or number of enemies.</summary>
        public long Value { get; init; }
        public ActionSlot Action { get; init; }
    }

    /// <summary>The settings a unit comes with.</summary>
    public sealed record AutoSetup
    {
        /// <summary>By AutoSlot. A slot that is missing here is on BossOnly.</summary>
        public AutoMode[] Modes { get; init; } = Array.Empty<AutoMode>();

        /// <summary>The top rule that matches wins.</summary>
        public AutoRule[] Rules { get; init; } = Array.Empty<AutoRule>();
    }

    /// <summary>Auto numbers of the whole game: how many rules a unit may have.</summary>
    public sealed record AutoRules
    {
    }

    /// <summary>Written by the auto module only. More fields of its own may follow.</summary>
    public sealed class AutoState : IHashed
    {
        public const int Slots = (int)AutoSlot.Equip3 + 1;

        private readonly AutoMode[] _modes = new AutoMode[Slots];

        public AutoMode this[AutoSlot slot]
        {
            get => _modes[(int)slot];
            set => _modes[(int)slot] = value;
        }

        public void AddTo(ref StateHasher hash)
        {
            foreach (AutoMode mode in _modes) hash.Add((int)mode);
        }
    }
}
