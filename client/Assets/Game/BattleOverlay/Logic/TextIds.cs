namespace Game.BattleOverlay
{
    /// <summary>Every text of the overlay, by its id in strings/text.en.json and strings/text/battle.en.json. A test looks up all of them.</summary>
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
        public const string Skill = "units.skill";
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
        public const string Chance = "battle.item.chance";
        public const string AndMore = "battle.item.and_more";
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
        public const string Break = "battle.what.break";
        public const string Spend = "battle.what.spend";
        public const string Cooldown = "battle.what.cooldown";

        /// <summary>What a unit reads about itself now.</summary>
        public const string StanceNow = "battle.what.stance_now";
        public const string TakesHits = "battle.what.takes_hits";
        public const string Stat = "battle.what.stat";
        public const string BasisAttack = "battle.basis.attack";
        public const string BasisTargetHealth = "battle.basis.target_health";
        public const string BasisOwnHealth = "battle.basis.own_health";

        // Of strings/text/battle.en.json: how a sentence about an effect is put together (EffectWords).
        public const string HitsLine = "battle.item.hits_line";
        public const string HitsAll = "battle.item.hits_all";
        public const string Ground = "battle.item.ground";
        public const string From = "battle.item.from";
        public const string InThisBlow = "battle.item.in_this_blow";
        public const string Time = "battle.item.time";
        public const string UntilHealed = "battle.item.until_healed";
        public const string Asks = "battle.item.asks";
        public const string Only = "battle.item.only";
        public const string On = "battle.item.on";
        public const string OnOnce = "battle.item.on_once";
        public const string WhoOf = "battle.who.";
        public const string WhoHitMany = "battle.who.hit_many";
        public const string WhoFallen = "battle.who.ally_fallen";
        public const string WhoAllFallen = "battle.who.allies_fallen";
        public const string WhoWeakest = "battle.who.ally_weakest";
        public const string EachSecond = "battle.what.each_second";
        public const string More = "battle.what.more";
        public const string ShareOf = "battle.what.share_of";
        public const string Health = "battle.what.health";
        public const string HowMuch = "battle.how.percent";
        public const string ByDamage = "battle.how.by_damage";
        public const string AddsUp = "battle.how.adds_up";
        public const string AddsUpTo = "battle.how.adds_up_to";
        public const string WhileYou = "battle.if.while_you";
        public const string WhileThey = "battle.if.while_they";
        public const string IfYou = "battle.if.you";
        public const string IfTarget = "battle.if.target";
        public const string IfThey = "battle.if.they";
        public const string Against = "battle.if.against";
        public const string IfCritical = "battle.if.critical";
        public const string IfFirstUse = "battle.if.first_use";
        public const string IfIgnited = "battle.if.ignited";
        public const string IfIgnitedMore = "battle.if.ignited_more";
        public const string IsAtLeast = "battle.is.at_least";
        public const string IsAbove = "battle.is.above";
        public const string IsAtMost = "battle.is.at_most";
        public const string IsUnder = "battle.is.under";
        public const string IsWell = "battle.is.no_ailment";
        public const string IsBroken = "battle.is.broken";
        public const string IsAiling = "battle.is.ailing";
        public const string IsAilingFrom = "battle.is.ailing_from";

        public const string Choose = "battle.item.choose";
        public const string IsReplaced = "battle.item.is_replaced";
        public const string NotTogether = "battle.item.not_together";
        public const string To = "battle.item.to";
        public const string LiftsYou = "battle.item.lifts_you";
        public const string AilsYou = "battle.item.ails_you";
        public const string IfYouAfter = "battle.if.you_after";
        public const string WhoFellOrWeakest = "battle.who.ally_fell_or_weakest";
        public const string WhoFell = "battle.who.ally_fell";
        public const string WhoOneFallen = "battle.who.one_fallen";
        public const string WhoOthersFallen = "battle.who.others_fallen";
        public const string You = "battle.who.you";
        public const string CoverFor = "battle.does.cover";
        public const string GoFor = "battle.does.taunt";
        public const string Brings = "battle.does.revive";
        public const string Pushes = "battle.does.push";
        public const string Arrive = "battle.does.break_bar";
        public const string ItemsReady = "battle.does.items_ready";
        public const string Stance = "battle.does.stance";
        public const string StanceUp = "battle.does.stance_up";
        public const string AsMuchAs = "battle.how.as_much_as";
        public const string AllAt = "battle.how.all_at";
        public const string MostEach = "battle.how.most_each";
        public const string WhileIgnited = "battle.if.while_ignited";
        public const string WhileIgnitedMore = "battle.if.while_ignited_more";
        public const string IsFull = "battle.is.full";
        public const string IsNotFull = "battle.is.not_full";

        /// <summary>With a StatKind behind it. All that begin so have a second one with ".one" behind it, for when only one does it.</summary>
        public const string DoesOf = "battle.does.";

        /// <summary>The same who, as the ones who do it. With what stands behind battle.who.</summary>
        public const string SubjectOf = "battle.subject.";

        public const string Chain = "battle.chain";
        public const string ChainBonus = "battle.chain_bonus";
        public const string ChainMost = "battle.chain_most";
        public const string ChainOver = "battle.chain_over";

        /// <summary>Of strings/text/arena.en.json: how the place is called everywhere else too.</summary>
        public const string Arena = "arena.title";

        /// <summary>With the name of a Game.Sim.StatusKind or StatKind behind it.</summary>
        public const string StateOf = "battle.state.";
        public const string StatOf = "battle.stat.";

        /// <summary>With a kind of item behind it: what belongs in an empty place.</summary>
        public const string PlaceOf = "battle.place.";

        /// <summary>With the name of a Game.Sim.Moment behind it.</summary>
        public const string WhenOf = "battle.when.";

        /// <summary>Of strings/text/units.en.json, with a race behind it: they are called the same everywhere.</summary>
        public const string RaceOf = "units.race.";
    }
}
