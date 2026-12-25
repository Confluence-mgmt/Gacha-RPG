namespace Game.Sim
{
    public enum InputAction { Skill, Arts, TrueArts, SuperArts, Equip1, Equip2, Equip3, SetAuto, SetAutoArts, Continue }

    /// <summary>One thing a player did. The list of these, the setup and the seed are a whole replay.</summary>
    public readonly struct BattleInput
    {
        /// <summary>Let the sim choose the target.</summary>
        public const int AnyTarget = -1;

        public BattleInput(int tick, int playerSlot, int unitSlot, InputAction action, int targetSlot = AnyTarget)
        {
            Tick = tick;
            PlayerSlot = playerSlot;
            UnitSlot = unitSlot;
            Action = action;
            TargetSlot = targetSlot;
        }

        /// <summary>The tick it is applied in. The first Step of a battle is tick 1.</summary>
        public int Tick { get; }
        public int PlayerSlot { get; }
        public int UnitSlot { get; }
        public InputAction Action { get; }

        /// <summary>
        /// Slot of an enemy in the present wave, or <see cref="AnyTarget"/>. For an item with an effect on one ally: the slot of
        /// that ally. For SetAuto see <see cref="SetAuto"/>.
        /// </summary>
        public int TargetSlot { get; }

        /// <summary>SetAuto carries its two values in TargetSlot, because an input has these five fields and no more.</summary>
        public static BattleInput SetAuto(int tick, int playerSlot, int unitSlot, AutoSlot slot, AutoMode mode) =>
            new BattleInput(tick, playerSlot, unitSlot, InputAction.SetAuto, ((int)slot * AutoModes) + (int)mode);

        /// <summary>Reads what <see cref="SetAuto"/> packed. False when the number means nothing.</summary>
        public bool TryReadAuto(out AutoSlot slot, out AutoMode mode)
        {
            slot = (AutoSlot)(TargetSlot / AutoModes);
            mode = (AutoMode)(TargetSlot % AutoModes);
            return Action == InputAction.SetAuto && TargetSlot >= 0 && TargetSlot < AutoState.Slots * AutoModes;
        }

        /// <summary>Which of the Arts auto play uses. The choice stands in TargetSlot.</summary>
        public static BattleInput SetAutoArts(int tick, int playerSlot, int unitSlot, AutoArts arts) =>
            new BattleInput(tick, playerSlot, unitSlot, InputAction.SetAutoArts, (int)arts);

        /// <summary>Reads what <see cref="SetAutoArts"/> wrote. False when the number means nothing.</summary>
        public bool TryReadAutoArts(out AutoArts arts)
        {
            arts = (AutoArts)TargetSlot;
            return Action == InputAction.SetAutoArts && arts >= AutoArts.Arts && arts <= AutoArts.SuperArts;
        }

        /// <summary>Goes on after a defeat, in the tick after it. The server takes the crystals before it lets this input in.</summary>
        public static BattleInput Continue(int tick, int playerSlot) => new BattleInput(tick, playerSlot, 0, InputAction.Continue);

        private const int AutoModes = 3;
    }
}
