namespace Game.BattleOverlay
{
    /// <summary>Every text of the overlay, by its id in strings/text.en.json. A test looks up all of them.</summary>
    public static class TextIds
    {
        public const string Speed = "battle.speed_short";
        public const string Opening = "battle.opening";
        public const string Start = "battle.start";
        public const string Last = "battle.last";
        public const string Victory = "battle.victory";
        public const string Defeat = "battle.defeat";
        public const string BrokenNow = "battle.break_now";
        public const string Miss = "battle.miss";
        public const string Weak = "battle.weak";
        public const string Resisted = "battle.resisted";
        public const string NoEffect = "battle.no_effect";
        public const string Critical = "battle.critical";
        public const string SuperCritical = "battle.super_critical";
        public const string Fallen = "battle.fallen";
        public const string RuleWhileBroken = "battle.rule.while_broken";
        public const string RuleOnlyPhysical = "battle.rule.only_physical";
        public const string RuleOnlyMagic = "battle.rule.only_magic";
        public const string RuleWeak = "battle.rule.weak";
        public const string RuleImmune = "battle.rule.immune";
        public const string FallenLine = "battle.fallen_line";
        public const string Continue = "battle.continue";
        public const string ContinueFree = "battle.continue_free";
        public const string ContinueGoals = "battle.continue_goals";
        public const string ContinueFailed = "battle.continue_failed";
        public const string ContinueLate = "battle.continue_late";
        public const string Menu = "battle.menu";
        public const string NoEffects = "battle.no_effects";
        public const string ItemWait = "battle.item.wait";
        public const string HitsOne = "battle.item.hits_one";
        public const string HitsMany = "battle.item.hits_many";
        public const string ItemBreak = "battle.item.break";
        public const string For = "battle.item.for";
        public const string ForTime = "battle.item.for_time";
        public const string Chance = "battle.item.chance";
        public const string TimeLeft = "battle.item.time_left";
        public const string Physical = "battle.type.physical";
        public const string Magic = "battle.type.magic";
        public const string WhoHit = "battle.who.hit";
        public const string WhoSelf = "battle.who.self";
        public const string WhoAllies = "battle.who.allies";
        public const string WhoOthers = "battle.who.others";
        public const string WhoAlly = "battle.who.ally";
        public const string WhoEnemies = "battle.who.enemies";
        public const string Barrier = "battle.what.barrier";
        public const string BarrierOf = "battle.what.barrier_of";
        public const string Heal = "battle.what.heal";
        public const string HealOf = "battle.what.heal_of";
        public const string Amount = "battle.what.amount";
        public const string Cover = "battle.what.cover";
        public const string Taunt = "battle.what.taunt";
        public const string Cleanse = "battle.what.cleanse";
        public const string Gauge = "battle.what.gauge";
        public const string GaugeSecond = "battle.what.gauge_second";
        public const string Push = "battle.what.push";
        public const string Break = "battle.what.break";
        public const string Revive = "battle.what.revive";
        public const string Spend = "battle.what.spend";
        public const string Cooldown = "battle.what.cooldown";
        public const string ItemsReady = "battle.what.items_ready";
        public const string BreakBar = "battle.what.break_bar";
        public const string Stance = "battle.what.stance";
        public const string StanceUp = "battle.what.stance_up";

        /// <summary>What a unit reads about itself now.</summary>
        public const string StanceNow = "battle.what.stance_now";
        public const string TakesHits = "battle.what.takes_hits";
        public const string Stat = "battle.what.stat";
        public const string BasisAttack = "battle.basis.attack";
        public const string BasisTargetHealth = "battle.basis.target_health";
        public const string BasisOwnHealth = "battle.basis.own_health";

        /// <summary>Of strings/text/arena.en.json: how the place is called everywhere else too.</summary>
        public const string Arena = "arena.title";

        /// <summary>With the name of a Game.Sim.StatusKind or StatKind behind it.</summary>
        public const string StateOf = "battle.state.";
        public const string StatOf = "battle.stat.";
    }
}
