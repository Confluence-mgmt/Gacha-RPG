using System;

namespace Game.Sim
{
    /// <summary>
    /// One unit. The parts that belong to a module are written by that module alone; everybody may read them. That is how
    /// the modules see each other: the gauge reads Health, the boss gauge reads Status, damage reads Stats and Break.
    /// </summary>
    public sealed class UnitState : IHashed
    {
        public UnitState(int index, Side side, int slot, int wave, UnitSetup setup, bool isOfTeam)
        {
            IsOfTeam = isOfTeam;
            Index = index;
            Side = side;
            Slot = slot;
            Wave = wave;
            Setup = setup;
            Alive = true;
            MaxHealth = setup.Unit.MaxHealth;
            Health = MaxHealth;
            Stats = new StatSheet(setup.Unit.BaseStats);
            Action = new ActionState();
            Movement = new MovementState();
            Gauge = new GaugeState();
            Break = new BreakState();
            Status = new StatusState();
            Auto = new AutoState();
            Moments = new MomentState();
            Stance = new StanceState();
            Actions = new ActionTable(setup.Unit);
        }

        // Fixed for the whole battle.
        public int Index { get; }
        public Side Side { get; }

        /// <summary>A unit of a player, on either side: it plays by its auto settings, and there are orbs for it. False: an enemy of a stage.</summary>
        public bool IsOfTeam { get; }
        public int Slot { get; }

        /// <summary>The wave it comes in. 0 for players, who are there from the start.</summary>
        public int Wave { get; }
        public UnitSetup Setup { get; }
        public UnitConfig Config => Setup.Unit;

        /// <summary>The actions of Config by their slots. The steps ask for one hundreds of times in a tick.</summary>
        internal ActionTable Actions { get; }

        // Written by the flow (steps 5, 6, 10, 11).
        /// <summary>In the field now, alive or not. False for enemies of other waves.</summary>
        public bool Present;

        /// <summary>Changes only in step 10. At 0 health a unit is still Alive until then, but no longer Targetable.</summary>
        public bool Alive;
        public long Health;
        public long MaxHealth;

        /// <summary>Above 0: step 10 brings it back with this much health.</summary>
        public long ReviveHealth;

        /// <summary>The tick it came into the field.</summary>
        public int SpawnTick;

        // Written by the status module: base values plus running buffs.
        public StatSheet Stats { get; }

        // Written by the module of the same name (Action: by the flow).
        public ActionState Action { get; }
        public MovementState Movement { get; }
        public GaugeState Gauge { get; }
        public BreakState Break { get; }
        public StatusState Status { get; }
        public AutoState Auto { get; }

        // Written by the flow (steps 6 and 10).
        public MomentState Moments { get; }

        // Written by the flow (steps 6, 8 and 10).
        public StanceState Stance { get; }

        /// <summary>What this slot does now. In its state a unit may have another action in it.</summary>
        public ActionConfig? ActionIn(ActionSlot slot) => (Stance.Stage > 0 ? Actions.In(slot, true) : null) ?? Actions.In(slot);

        /// <summary>The action that Action speaks of. It stays what it was when it began, also when the state begins or ends in the middle of it.</summary>
        public ActionConfig? RunningAction => Actions.In(Action.Slot, Action.InStance);

        /// <summary>Here, alive and above 0 health: can be hit, healed, chosen, and counts as a living ally.</summary>
        public bool Targetable => Present && Alive && Health > 0;

        /// <summary>Not stopped by a stun or by being Broken. Seal, Curse, cost and cooldown: IActions.Check.</summary>
        public bool CanAct => Targetable && !Status.IsStunned && !Break.IsBroken;

        /// <summary>True on every 30th tick since it came. For what a unit gains each second by itself. An effect that
        /// pays each second counts from its own start: Ticks.PaysSecond.</summary>
        public bool IsSecond(int tick) => tick > SpawnTick && (tick - SpawnTick) % SimInfo.TicksPerSecond == 0;

        /// <summary>Takes health away, down to 0. The unit falls in step 10. Returns what was really lost.</summary>
        public long LoseHealth(long amount)
        {
            long lost = Math.Min(Math.Max(0, amount), Health);
            Health -= lost;
            return lost;
        }

        public void AddTo(ref StateHasher hash)
        {
            hash.AddEach(Present ? 1 : 0, Alive ? 1 : 0, Health, MaxHealth);
            hash.Add(ReviveHealth);
            hash.Add(SpawnTick);
            Stats.AddTo(ref hash);
            Action.AddTo(ref hash);
            Movement.AddTo(ref hash);
            Gauge.AddTo(ref hash);
            Break.AddTo(ref hash);
            Status.AddTo(ref hash);
            Auto.AddTo(ref hash);
            Moments.AddTo(ref hash);
            Stance.AddTo(ref hash);
        }
    }
}
