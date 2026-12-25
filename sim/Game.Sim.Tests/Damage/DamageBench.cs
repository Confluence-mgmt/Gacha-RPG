namespace Game.Sim.Tests
{
    /// <summary>One attacker, one target, one hit. Change what matters, then ask for the damage.</summary>
    internal sealed class DamageBench
    {
        public DamageBench(
            long attack = 5_000, long defense = 0, DamageRules? rules = null, int contentBp = SimInfo.FullBp,
            Element sourceElement = Element.Neutral, Element targetElement = Element.Neutral, Race targetRace = Race.Human)
        {
            UnitConfig source = Kit.Unit with { Attack = attack, Element = sourceElement };
            UnitConfig target = Kit.Boss with { Defense = defense, Element = targetElement, Race = targetRace };
            BattleSetup setup = Kit.Setup(new[] { source }, target);
            setup = setup with { Players = new[] { setup.Players[0] with { ContentBp = contentBp } } };
            Context = Kit.Context(
                Kit.Fakes(damage: new DamageModule()), setup, Kit.Config with { Damage = rules ?? DamageTestRules.Spec });
        }

        public BattleContext Context { get; }
        public UnitState Source => Context.State.Units[0];
        public UnitState Target => Context.State.Units[1];
        public ActionConfig Action { get; set; } = Kit.Action(ActionSlot.Skill);
        public long AttackMilli => Context.Modules.Damage.AttackPowerMilli(Context, Source);
        public long Damage => Hit().Amount;

        public DamageBench With(StatKind kind, long bp)
        {
            Source.Stats[kind] = bp;
            return this;
        }

        public DamageBench Against(StatKind kind, long bp)
        {
            Target.Stats[kind] = bp;
            return this;
        }

        public DamageBench Uses(ActionSlot slot, long rateBp = SimInfo.FullBp, Element element = Element.Neutral, DamageType type = DamageType.Physical)
        {
            Action = Kit.Action(slot) with { Element = element, DamageType = type, Hits = new[] { new HitConfig { RateBp = rateBp } } };
            return this;
        }

        public DamageBench Break()
        {
            Target.Break.IsBroken = true;
            return this;
        }

        public DamageResult Hit() => Context.Modules.Damage.Calculate(Context, Source, Target, Action, Action.Hits[0]);
    }
}
