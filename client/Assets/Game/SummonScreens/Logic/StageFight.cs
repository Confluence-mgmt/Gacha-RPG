using System;
using System.Linq;
using Game.BattleView;
using Game.Config;
using Game.Effects;
using Game.Impact;
using Game.Motion;
using Game.Sim;
using Game.Sim.FromConfig;
using ActionSlot = Game.Sim.ActionSlot;
using EffectConfig = Game.Sim.EffectConfig;
using Element = Game.Sim.Element;
using GameConfig = Game.Config.GameConfig;

namespace Game.SummonScreens
{
    /// <summary>
    /// The small stage of a banner: a real fight of one hero with score sheets against a giant who stands, takes everything and never falls. So each move is the one of
    /// the battle, to the last spark, with its camera, its dark and the limits of its light (R85), and nothing here knows a hero by name. Whoever draws it: StageGlass.
    /// </summary>
    public sealed class StageFight
    {
        /// <summary>The field that is seen, in units of the canvas: as wide as a phone, as high as the stage of the banner.</summary>
        public const float Wide = 1080, High = BannerView.StageHigh;

        /// <summary>So long the two stand there before the next move, and no move takes longer than that, whatever goes wrong. In seconds.</summary>
        public const float Rests = .5f, Longest = 12;

        private const float Picture = 1f / 30;

        private (ActionSlot Slot, MotionAction Action, InputAction Tap) _move;
        private bool _tapped, _began;
        private float _since, _rests;

        private StageFight(GameConfig config, ImpactRules rules, string unit, MotionSheets sheets, PaintedBook? book, Func<Element, string?> standIn, Action<string> say)
        {
            var (setup, boss) = Setup(config, unit);
            Fight = new Fight(RulesFromConfig.Make(config), setup, 1, new[] { unit, boss }, config.Combat.Auto.SoloSpeeds);
            Layout = Field(Wide, High);
            MotionSheets? Of(string id) => id == unit ? sheets : null;
            Motion = new MotionShow(Fight, config, Of, say);
            Bodies = new BodyShow(Fight, Motion, Of);
            Bodies.Fit(Layout, 1);
            Effects = new EffectShow(Fight, new EffectBook(Fight, _ => null, standIn, say));
            if (book != null) Effects.Painted = new PaintedShow(Fight, Motion, Bodies, book);
            // The cut-in belongs to whoever brings one for the stage (StageFigures.CutIn), before the move and not inside it.
            Show = new ImpactShow(Fight, rules, config.Combat.CutIn, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off }, 0, Effects);
            Show.Follow(Motion, Bodies);
            Show.Fit(Layout);
            Fight.SkipMoment();
            // He walks up to the giant before anybody looks.
            for (var t = 0f; t < 3; t += Picture) Pass(Picture);
        }

        public Fight Fight { get; }

        /// <summary>The field that is seen. Painted fire ends where it ends, so it has to be as large as the glass: <see cref="Fit"/>.</summary>
        public FieldLayout Layout { get; private set; }
        public MotionShow Motion { get; }
        public BodyShow Bodies { get; }
        public EffectShow Effects { get; }
        public ImpactShow Show { get; }
        public Figure Hero => Fight.Figures[0];
        public Figure Giant => Fight.Figures[1];

        /// <param name="book">The painted effects. Null: the small shapes.</param>
        /// <param name="standIn">The list of effects of an element, as EffectPainter.StandIn.</param>
        /// <returns>Null: this config has no giant, no such hero or nothing about hits.</returns>
        public static StageFight? Of(GameConfig config, string unit, MotionSheets sheets, PaintedBook? book, Func<Element, string?> standIn, Action<string> say) =>
            config.Impact is { } rules && config.Tables.UnitTable.TryFindById(unit, out _) && config.Tables.StageTable.TryFindById(FightOrder.TestStage, out _) ? new StageFight(config, rules, unit, sheets, book, standIn, say) : null;

        private (float Wide, float High) _glass;

        /// <summary>
        /// So much of the glass lies below the field, behind the buttons of his abilities: the camera comes close, and his feet would be behind them. The place and the dark go on there (FieldLayout.GoesOnBelow).
        /// </summary>
        public const float BehindTheButtons = 60;

        /// <summary>
        /// The stage is as high as the glass leaves room for it, and a tablet shows more to both sides. Until T-276 the field stayed 983 high, and on a tall phone every large fire ended there in a straight line.
        /// True: it has another size now.
        /// </summary>
        /// <param name="high">Of the glass. The field ends <see cref="BehindTheButtons"/> above its lower edge.</param>
        public bool Fit(float wide, float high)
        {
            if (_glass == (wide, high)) return false;
            _glass = (wide, high);
            Layout = Field(wide, high - BehindTheButtons);
            Bodies.Fit(Layout, 1);
            Show.Fit(Layout);
            return true;
        }

        private FieldLayout Field(float wide, float high) => new FieldLayout(wide, high + FieldLayout.ControlsHeight, 0, Fight.Rules.Movement.FieldWidthMilli, Fight.Rules.Movement.FieldDepthMilli);

        /// <summary>skill, arts, true_arts, super_arts. False: he has no sheet for it.</summary>
        /// <param name="atOnce">A finger asked for it: what he is doing now ends unseen, and he does not stand there first.</param>
        public bool Play(string action, bool atOnce = false)
        {
            var move = action switch
            {
                "skill" => (ActionSlot.Skill, MotionAction.Skill, InputAction.Skill),
                "arts" => (ActionSlot.Arts, MotionAction.Arts, InputAction.Arts),
                "true_arts" => (ActionSlot.TrueArts, MotionAction.TrueArts, InputAction.TrueArts),
                "super_arts" => (ActionSlot.SuperArts, MotionAction.SuperArts, InputAction.SuperArts),
                _ => default,
            };
            if (Hero.Unit.Config.Actions.All(a => a.Slot != move.Item1) || move.Item1 == ActionSlot.Basic) return false;
            // The sim lets nobody begin anything in the middle of something else.
            for (var t = 0f; atOnce && t < Longest && Motion.Of(0)?.Action is { } now && now == _move.Action; t += Picture) Pass(Picture);
            (_move, _tapped, _began, _since, _rests) = (move, false, false, atOnce ? Rests : 0, 0);
            return true;
        }

        /// <summary>True when the move is over, and what burnt with it.</summary>
        public bool Advance(float seconds)
        {
            _since += seconds;
            if (!_tapped && _since >= Rests)
            {
                _tapped = true;
                Fight.Press(new BattleInput(0, 0, 0, _move.Tap));
            }
            Pass(seconds);
            var plays = Motion.Of(0)?.Action == _move.Action;
            _began |= plays;
            if (_began && !plays) _rests += seconds;
            return _rests >= Rests || _since > Longest;
        }

        public void Stop()
        {
            Show.Stop();
            Bodies.Stop();
            Motion.Stop();
        }

        private void Pass(float seconds)
        {
            Fight.Pass(seconds);
            Show.Draw(seconds);
            while (Show.TakeSound(out _)) { } // the pages have no sounds of a fight
        }

        private static (BattleSetup Setup, string Boss) Setup(GameConfig config, string id)
        {
            var unit = config.Tables.UnitTable.FindById(id);
            var hero = new PlayerUnit
            {
                UnitId = id,
                MaxHealth = unit.Stats90.Hp,
                Attack = unit.Stats90.Atk,
                Defense = unit.Stats90.Def,
                Equipment = unit.Slots.Select(_ => (string?)null).ToArray(),
                Auto = new AutoSetup { Modes = Enumerable.Repeat(AutoMode.Off, AutoState.Slots).ToArray() },
            };
            var whole = SetupFromConfig.Make(config, FightOrder.TestStage, new[] { hero });
            var waves = config.Tables.StageTable.FindById(FightOrder.TestStage).Waves;
            var (wave, at) = whole.Waves.SelectMany((w, i) => w.Enemies.Select((e, k) => (Enemy: e, Wave: i, At: k))).Where(e => e.Enemy.Unit.IsBoss).Select(e => (e.Wave, e.At)).First();
            var (giant, spawn) = (whole.Waves[wave].Enemies[at], waves[wave].Enemies[at]);
            var setup = new BattleSetup
            {
                // Everything is free for him and nobody strikes back. No passives: they would count as something that happened.
                Players = whole.Players.Select(p => p with
                {
                    Unit = p.Unit with { Passives = Array.Empty<EffectConfig>(), Actions = p.Unit.Actions.Where(a => a.Slot != ActionSlot.Basic).Select(a => a with { GaugeCostMilli = 0, CooldownTicks = 0 }).ToArray() },
                }).ToArray(),
                Waves = new[] { new WaveSetup { Enemies = new[] { giant with { Unit = giant.Unit with { MaxHealth = 1_000_000_000_000, Passives = Array.Empty<EffectConfig>(), Actions = Array.Empty<ActionConfig>() } } } } },
            };
            return (setup, spawn.Boss == null ? spawn.Enemy! : config.Tables.BossTable.FindById(spawn.Boss).Enemy);
        }
    }
}
