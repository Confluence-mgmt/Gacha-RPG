namespace Game.Sim.FromConfig
{
    /// <summary>
    /// One number for everything a fight begins with: the rules, both teams with every number, action, item and setting, and the
    /// seed. If the server and the app have the same one, they begin the same fight. Written out and not read by reflection,
    /// because Unity may strip what nobody calls. BattleFingerprintTests changes every property, so a new one cannot be forgotten.
    /// </summary>
    public static class BattleFingerprint
    {
        private const int Nothing = -1;

        public static ulong Of(BattleConfig rules, BattleSetup setup, ulong seed)
        {
            var hash = new StateHasher();
            hash.Add(unchecked((long)seed));
            Add(ref hash, rules);
            hash.Add(setup.Players.Length);
            foreach (UnitSetup unit in setup.Players) Add(ref hash, unit);
            hash.Add(setup.Waves.Length);
            foreach (WaveSetup wave in setup.Waves)
            {
                hash.Add(wave.Enemies.Length);
                foreach (UnitSetup unit in wave.Enemies) Add(ref hash, unit);
                // Only where it says something, so that every fight from before it was there keeps its number.
                if (wave.IsTeam) hash.Add(wave.IsTeam);
            }
            return hash.Value;
        }

        private static void Add(ref StateHasher hash, UnitSetup unit)
        {
            Add(ref hash, unit.Unit);
            hash.Add(unit.PlayerSlot);
            hash.Add(unit.UnitSlot);
            hash.Add(unit.StartX);
            hash.Add(unit.StartY);
            hash.Add(unit.ContentBp);
            hash.Add(unit.Auto.Modes.Length);
            foreach (AutoMode mode in unit.Auto.Modes) hash.Add((int)mode);
            hash.Add(unit.Auto.Arts is { } arts ? (int)arts : Nothing);
            hash.Add(unit.Auto.Rules.Length);
            foreach (AutoRule rule in unit.Auto.Rules)
            {
                hash.Add((int)rule.Condition);
                hash.Add(rule.Value);
                hash.Add((int)rule.Action);
            }
        }

        private static void Add(ref StateHasher hash, UnitConfig unit)
        {
            hash.Add(unit.Id);
            hash.Add((int)unit.Element);
            hash.Add((int)unit.Race);
            hash.Add((int)unit.Tier);
            hash.Add(unit.IsBoss);
            hash.Add(unit.MaxHealth);
            hash.Add(unit.Attack);
            hash.Add(unit.Defense);
            hash.Add(unit.BaseStats.Length);
            foreach (StatValue stat in unit.BaseStats)
            {
                hash.Add((int)stat.Kind);
                hash.Add(stat.Bp);
            }
            hash.Add((int)unit.Movement.Style);
            hash.Add(unit.Movement.SpeedMilli);
            hash.Add(unit.Movement.HalfWidthMilli);
            hash.Add(unit.Break.BarMax);
            hash.Add(unit.Break.OrbTicks);
            hash.Add(unit.Break.DamageOnlyWhileBroken);
            hash.Add(unit.Break.DamageOnlyFrom is { } type ? (int)type : Nothing);
            hash.Add(unit.Actions.Length);
            foreach (ActionConfig action in unit.Actions) Add(ref hash, action);
            Add(ref hash, unit.Passives);
            // Only where it says something, so that every fight from before it was there keeps its number.
            if (unit.Moments.Length == 0) return;
            hash.Add(unit.Moments.Length);
            foreach (MomentConfig moment in unit.Moments)
            {
                hash.Add((int)moment.When);
                hash.Add(moment.OncePerFight);
                Add(ref hash, moment.Effects);
            }
        }

        private static void Add(ref StateHasher hash, ActionConfig action)
        {
            hash.Add(action.Id);
            hash.Add((int)action.Slot);
            hash.Add((int)action.Element);
            hash.Add((int)action.DamageType);
            hash.Add(action.GaugeCostMilli);
            hash.Add(action.CooldownTicks);
            hash.Add(action.DurationTicks);
            hash.Add(action.ReachMilli);
            hash.Add((int)action.Area.Shape);
            hash.Add(action.Area.WidthMilli);
            hash.Add(action.Area.DepthMilli);
            hash.Add(action.Area.IsGround);
            hash.Add(action.Hits.Length);
            foreach (HitConfig hit in action.Hits)
            {
                hash.Add(hit.AtTick);
                hash.Add(hit.RateBp);
                hash.Add(hit.BreakDamage);
                Add(ref hash, hit.Effects);
            }
            Add(ref hash, action.Effects);
            hash.Add(action.EffectsAtTick);
            // Only where it says something, so that every fight from before it was there keeps its number.
            if (action.OnlyRevives) hash.Add(action.OnlyRevives);
            if (action.InStance) hash.Add(2);
            if (action.ItemType != ItemType.None) hash.Add(2 + (int)action.ItemType);
            if (action.Bonuses.Length == 0) return;
            hash.Add(Nothing);
            Add(ref hash, action.Bonuses);
        }

        private static void Add(ref StateHasher hash, EffectConfig[] effects)
        {
            hash.Add(effects.Length);
            foreach (EffectConfig effect in effects)
            {
                hash.Add(effect.Id);
                hash.Add((int)effect.Kind);
                hash.Add((int)effect.Target);
                hash.Add(effect.OnlyElement is { } element ? (int)element : Nothing);
                hash.Add(effect.OnlyRace is { } race ? (int)race : Nothing);
                hash.Add(effect.ChanceBp);
                hash.Add(effect.DurationTicks);
                hash.Add(effect.Amount);
                hash.Add(effect.RateBp);
                hash.Add((int)effect.Basis);
                hash.Add(effect.Level);
                hash.Add((int)effect.StatusKind);
                hash.Add((int)effect.StatKind);
                hash.Add((int)effect.GaugeCategory);
                hash.Add(effect.CanStack);
                hash.Add(effect.StackGroup);
                // Only where it says something, so that every fight from before it was there keeps its number.
                // The mark is no stage and no id, so a question is never taken for one of them.
                if (effect.OnlyIf is { } question)
                {
                    hash.Add(-2);
                    question.AddTo(ref hash);
                }
                // The same.
                if (effect.Stage != 0) hash.Add(effect.Stage);
                if (effect.MostAtHealthBp != 0) hash.Add(1, effect.MostAtHealthBp);
                if (effect.MaxStacks != 0) hash.Add(2, effect.MaxStacks);
            }
        }

        private static void Add(ref StateHasher hash, BattleConfig rules)
        {
            MovementRules movement = rules.Movement;
            hash.Add(movement.FieldWidthMilli);
            hash.Add(movement.FieldDepthMilli);
            hash.Add(movement.DepthMatters);
            hash.Add(movement.MeleeReachMilli);
            hash.Add(movement.RangedHoldMinMilli);
            hash.Add(movement.RangedHoldMaxMilli);
            hash.Add(movement.LineAreaDepthMilli);
            hash.Add(movement.FloatIgnoresGroundAreas);
            hash.Add(movement.PushRecoverTicks);

            DamageRules damage = rules.Damage;
            hash.Add(damage.AttackScale);
            hash.Add(damage.AttackHalf);
            hash.Add(damage.DefenseHalf);
            hash.Add(damage.MinimumDamage);
            hash.Add(damage.CriticalBp);
            hash.Add(damage.SuperCriticalBp);
            hash.Add(damage.CriticalIgnoresDefense);
            hash.Add(damage.CriticalChanceMinBp);
            hash.Add(damage.CriticalChanceMaxBp);
            hash.Add(damage.CriticalDamageUpAdds);
            hash.Add(damage.CriticalDamageUpOnSuper);
            hash.Add(damage.ArtsDamageUpSlots.Length);
            foreach (ActionSlot slot in damage.ArtsDamageUpSlots) hash.Add((int)slot);
            hash.Add((int)damage.KillerBucket);
            hash.Add(damage.BrokenBp);
            hash.Add(damage.ElementAdvantageBp);
            hash.Add(damage.ElementDisadvantageBp);
            hash.Add(damage.ElementNeutralBp);
            hash.Add(damage.ElementBeats.Length);
            foreach (ElementPair pair in damage.ElementBeats)
            {
                hash.Add((int)pair.Attacker);
                hash.Add((int)pair.Target);
            }

            GaugeRules gauge = rules.Gauge;
            hash.Add(gauge.MaxMilli);
            hash.Add(gauge.MaxAwakenedMilli);
            hash.Add(gauge.MaxAscendedMilli);
            hash.Add(gauge.Hp50ThresholdBp);
            hash.Add(gauge.OrbMilli);
            hash.Add(gauge.PowerPerOrbBp);
            hash.Add(gauge.MaxOrbsPerAction);
            hash.Add(gauge.BrokenTargetsDrop);

            BreakRules breaks = rules.Break;
            hash.Add(breaks.BrokenTicks);
            hash.Add(breaks.OrbsToCast);
            hash.Add(breaks.OrbTicks);
            hash.Add(breaks.WarningTicks);
            hash.Add(breaks.BrokenCancelsCast);
            Add(ref hash, breaks.CastCancelledBy);

            StatusRules status = rules.Status;
            hash.Add(status.Effects.Length);
            foreach (StatusSpec spec in status.Effects)
            {
                hash.Add((int)spec.Kind);
                hash.Add(spec.DurationTicks);
                hash.Add(spec.UnitsCanResist);
                hash.Add(spec.MaxHealthPerSecondBp);
                hash.Add(spec.CasterAttackPerSecondBp);
                hash.Add(spec.BossCasterAttackPerSecondBp);
                hash.Add(spec.MissBp);
                hash.Add(spec.HealingReceivedBp);
                hash.Add(spec.DamageTakenByLevelBp.Length);
                foreach (int bp in spec.DamageTakenByLevelBp) hash.Add(bp);
            }
            Add(ref hash, status.BossResists);
            hash.Add(status.BossSameStunResistBp);
            hash.Add(status.BossSameStunResistTicks);
            // Only where it says something, so that every fight from before it was there keeps its number.
            if (status.HealingBp != SimInfo.FullBp) hash.Add(status.HealingBp);
            if (status.HealByDamageMaxBp != 0) hash.Add(1, status.HealByDamageMaxBp);

            hash.Add(rules.Auto.MaxRulesPerUnit);
            hash.Add((int)rules.Auto.NewUnitMode);
            hash.Add((int)rules.Auto.NewUnitArts);

            FlowRules flow = rules.Flow;
            hash.Add(flow.TimeLimitTicks);
            hash.Add(flow.SkillsReadyAtWaveStart);
            hash.Add(flow.SkillCancelsBasic);
            hash.Add(flow.ContinueHealBp);
            hash.Add(flow.ContinueFailsBonusGoals);
            hash.Add(flow.ArtsChainTicks);
            hash.Add(flow.ArtsChainStepBp);
            hash.Add(flow.ArtsChainMaxBp);
            // The same.
            if (flow.ItemSpeedUpMaxBp != 0) hash.Add(flow.ItemSpeedUpMaxBp);
        }

        private static void Add(ref StateHasher hash, StatusKind[] kinds)
        {
            hash.Add(kinds.Length);
            foreach (StatusKind kind in kinds) hash.Add((int)kind);
        }
    }
}
