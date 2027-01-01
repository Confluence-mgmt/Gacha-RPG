using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Menu;
using Game.Sim;
using Game.UiKit;
using Element = Game.UiKit.Element;

namespace Game.BattleOverlay
{
    /// <summary>
    /// One of the four cards under the field. The face fills it, bright when the skill can be used and dark while it charges. The frame round it is
    /// the Arts gauge (<see cref="GaugeFrame"/>), and at each full level its word breaks out over the top (docs/REFERENCE_TOUR.md).
    /// </summary>
    public sealed class CardPanel
    {
        /// <summary>Under this share of its health a unit is in danger.</summary>
        public const float Low = 0.25f;

        private const float Edge = 10, FaceHigh = 161, Lift = 8, Drop = 8, Shake = 9, ShakeSeconds = 0.3f, TrailWaits = 0.3f, TrailShare = 0.6f, Shaded = 0.45f, FallenShade = 0.7f, BurnSeconds = 7.2f, BurnFades = 0.35f, FlareSeconds = 0.6f, BlazeSeconds = 3.2f;
        private const string Nobody = "card_nobody";

        // The emblem of what can be paid, for each level: the light round it, its plate, what glows in the plate, the word.
        private static readonly string[] BlazeTints = { "danger", "support", "crystal" }, Plates = { "gauge_word_1", "gauge_word_2", "gauge_word_3" }, CoreTints = { "main", "main", "crystal" }, WordColors = { "chosen", "new", "crystal" };
        private static readonly string[] BurnTints = { "danger", "magic", "crystal" }, GaugeTints = { "main", "danger", "crystal" };

        private readonly Figure _figure;
        private readonly FightWords _words;
        private readonly string _fallen;
        private readonly SignRow _signs;
        private readonly Mark _plate, _face, _band, _word, _health, _healthFill, _lost, _skillFill, _skill, _skillReady, _burn, _flare, _alarm, _blaze, _core, _coreToo;
        private float _trail, _trailWaits, _shook = float.PositiveInfinity, _burnt = float.PositiveInfinity, _flared = float.PositiveInfinity;
        private float _shown = -1;
        private bool _flares;
        private int _was = 3; // no flare for what is there when the fight begins

        internal CardPanel(Sheet sheet, Element element, Box box, Figure figure, FightWords words, IReadOnlyList<UnitState> all, BattleConfig rules)
        {
            _figure = figure;
            _words = words;
            _fallen = words[TextIds.Fallen];
            var kind = figure.Unit.Config.Element;
            // Built with everything on it. What does not count now is switched off, not taken away. Of the kit's own card only the plate: that knows where a finger hits it.
            Group = sheet.Add(element.Id, box);
            foreach (var piece in Parts.Build(element, box, sheet.Look))
                if (piece.Id == element.Id) Group.Add(piece);
            _plate = Group[""];
            _plate.Picture = "card";
            var face = new Box(box.X + Edge, box.Y + Edge, box.Width - 2 * Edge, FaceHigh); // a little under the frame
            _face = Group.Picture("/Face", face, FaceOf(figure.Id), "");
            // A flare over the whole card, and then its edge glows. The face and the health can be read all the while.
            _burn = Group.Picture("/Burn", box.Grown(-3), "edge_chosen", "danger");
            _flare = Group.Picture("/Flare", box.Grown(-4), "card_ready", "danger");
            _blaze = Group.Picture("/Blaze", new Box(box.X - 5, box.Y - 24, box.Width + 10, 72), "band", "danger");
            Gauge = new GaugeFrame(Group, box);
            var band = new Box(box.X + 2, box.Y - 19, box.Width - 4, 60);
            _band = Group.Picture("/Word", band, "band", "ready", "mark");
            _core = Group.Picture("/Core", new Box(box.X + 24, band.Y + 12, 130, band.Height - 24), "band", "main");
            _coreToo = Group.Picture("/Core 2", new Box(box.Right - 154, band.Y + 12, 130, band.Height - 24), "band", "main");
            _word = Group.Word("/Word/Text", band.Grown(-2), "button");
            // Two and two at the left, the fifth and after it "+n" at the right: between them the collar stays free.
            float low = face.Bottom - SignRow.High - 1, high = low - SignRow.High - 1, second = face.X + SignRow.Wide + .5f, fifth = face.Right - 2 * SignRow.Wide - .5f;
            _signs = new SignRow(Group, new[] { (face.X, high), (second, high), (face.X, low), (second, low), (fifth, low) }, new Box(face.Right - 38, low, 38, SignRow.Wide), 9, figure.Unit, all, rules);
            _alarm = Group.Picture("/Alarm", new Box(face.Right - 46, high, 44, 44), "icon_heart", "low", "box");
            // Under the face: the element, the health in italics over its bar, and the skill with its word.
            float left = face.X + 8, right = face.Right - 8, wide = right - left;
            string gem = "element_" + (kind == Sim.Element.Neutral ? "light" : kind.ToString().ToLowerInvariant()), painted = gem + "-" + gem;
            Group.Picture("/Element", new Box(left - 2, face.Bottom + 1, 38, 38), sheet.Look.Has(painted) ? painted : gem, sheet.Look.Has(painted) ? "" : gem, "mark").On = kind != Sim.Element.Neutral;
            _health = Group.Word("/Health", new Box(left + 44, face.Bottom, wide - 46, 38), "health", "right");
            (_healthFill, _lost) = Bar("/HealthBar", new Box(left, face.Bottom + 38, wide, 18), "health");
            var word = new Box(left + 2, face.Bottom + 56, 66, 28);
            _skill = Group.Word("/Skill", word, "small", "left", words[TextIds.Skill]);
            (_skillFill, _) = Bar("/SkillBar", new Box(word.Right + 4, word.MiddleY - 6, right - word.Right - 4, 14), "skill");
            _skillReady = Group.Picture("/Skill/Ready", new Box(right - 27, word.MiddleY - 15, 30, 30), "icon_tick", "chosen", "box");
            _trail = figure.HealthShare;
        }

        public Group Group { get; }

        /// <summary>The Arts gauge: the frame of the card.</summary>
        public GaugeFrame Gauge { get; }

        /// <summary>The face of a hero cut for his card, from the hair to the chin (Preview~/cards.mjs). Who is not painted yet is a shadow.</summary>
        public static string FaceOf(string unit) => HeroArt.Painted.Contains(unit) ? "card_" + unit : Nobody;

        private (Mark Fill, Mark Lost) Bar(string name, Box box, string tint)
        {
            Group.Picture(name, box, "bar", "edge", "box");
            var inside = box.Grown(-3);
            var lost = Group.Picture(name + "/Lost", inside, "bar_fill", "lost");
            lost.On = false;
            return (Group.Picture(name + "/Fill", inside, "bar_fill", tint), lost);
        }

        /// <summary>One, two or three Arts can be paid now.</summary>
        public int Level { get; private set; }
        public bool IsLow { get; private set; }
        public bool IsDead { get; private set; }

        /// <summary>The skill goes off with a tap.</summary>
        public bool IsReady { get; private set; }

        public void Refuse() => _shook = 0;

        /// <param name="hands">What the fingers have chosen so far. Null: nobody plays this card here.</param>
        /// <param name="burns">The seconds that count for a burning card.</param>
        /// <param name="now">On a real clock: what pulses does not stop with the fight.</param>
        /// <param name="guard">The one of the fight. When it says no, the card burns without its flare.</param>
        internal void Draw(float seconds, float burns, float now, Hands? hands, Gestures? gestures, int column, float tick, float calm, FlashGuard guard)
        {
            var unit = _figure.Unit;
            var share = _figure.HealthShare;
            IsDead = !unit.Alive || unit.Health <= 0;
            IsLow = !IsDead && share < Low;
            Level = IsDead ? 0 : Readiness.ArtsLevel(unit);
            var skill = unit.Config.ActionIn(ActionSlot.Skill);
            var charged = IsDead || skill == null ? 0 : Charged(unit.Action.ReadyAt(ActionSlot.Skill), skill.CooldownTicks, tick);
            IsReady = charged >= 1 && !IsDead && !unit.Status.Has(StatusKind.Seal) && unit.CanAct;

            _plate.Tint = IsDead ? "off" : IsLow ? "danger" : "edge";
            _alarm.On = IsLow;
            if (IsLow) _alarm.Alpha = .6f + .4f * Wave(now, .8f);
            _health.Say(unit.Health);
            _health.WordColor = IsLow ? "low" : "";
            _healthFill.Fill(share);
            _healthFill.Tint = IsLow ? "danger" : "health";
            Trail(share, seconds);
            _skillFill.Fill(charged);
            _signs.Draw(tick, !IsDead);
            Gauge.Draw(Level, ToTheNext(unit, Level), IsDead, calm, now + column * .7f);
            // A level is full: once, and only if the fight has not flashed enough. Less light than this is no flash.
            if (Level > _was) Flare(GaugeTints[Level - 1], calm, guard);
            _was = Level;
            Answer(hands?.CallsOf(column) ?? 0, hands?.LevelOf(column) ?? 0, seconds, calm, guard);

            var chosen = hands?.LevelOf(column) ?? 0;
            var pull = gestures?.PullOf(column) ?? 0;
            if (pull >= Gestures.FlickFrom) chosen = Math.Min(Math.Max(1, Level), chosen + 1);
            var word = IsDead ? 0 : chosen > 0 && Level > 0 ? chosen : Level;
            _band.On = _word.On = word > 0 || IsDead;
            _blaze.On = _core.On = _coreToo.On = word > 0;
            if (IsDead)
            {
                _band.Picture = "band";
                _band.Tint = "shade"; // the band is painted white, and "off" on it is too bright for a word
                _word.Say(_fallen);
                _word.WordColor = "offText";
            }
            else if (word > 0)
            {
                _band.Picture = Plates[word - 1];
                _band.Tint = chosen > 0 ? "new" : "";
                _word.Say(_words.Arts[word - 1]);
                _word.WordColor = WordColors[word - 1];
                Blaze(word, calm < 1 ? 0 : now + column * .7f);
            }

            Burn(unit, burns, calm, guard);
            _skillReady.On = IsReady;
            _skill.WordColor = IsReady ? "chosen" : "quiet";
            _skillFill.Tint = IsReady ? "progress" : "skill"; // the gold is that of the frame
            _face.Tint = IsDead ? "off" : IsReady ? "" : "faded";
            var down = gestures != null && gestures.IsDown(new TouchPlace(PlaceKind.Card, column));
            _shook += seconds;
            Group.X = _shook < ShakeSeconds ? (float)Math.Sin(_shook / ShakeSeconds * Math.PI * 4) * Shake * (1 - _shook / ShakeSeconds) : 0;
            var rises = IsDead ? Drop : (Level > 0 ? -Lift : 0) - Math.Min(44, pull * .4f);
            Group.Y += (rises - Group.Y) * Math.Min(1, seconds * 18);
            if (Math.Abs(rises - Group.Y) < .3f) Group.Y = rises;
            Group.Scale = _popped < PopSeconds ? 1 + (PopLarge * (1 - (_popped / PopSeconds)) * (1 - (_popped / PopSeconds))) : down && pull <= 0 ? .96f : 1;
            var dragging = hands != null && hands.Dragged.Kind == PlaceKind.Item && !hands.Takes(column);
            Group.Dark = IsDead ? FallenShade : dragging ? Shaded : 0;
        }

        /// <summary>How far a wait is over, 0 to 1.</summary>
        internal static float Charged(int readyAt, int all, float tick)
        {
            if (tick >= readyAt || all <= 0) return 1;
            if (readyAt == SimInfo.Forever || all == SimInfo.Forever) return 0;
            return Math.Max(0, 1 - (readyAt - tick) / all);
        }

        /// <summary>How much of what the next Arts asks beyond the last one is there. 1: it knows no other.</summary>
        private static float ToTheNext(UnitState unit, int level)
        {
            if (level >= 3 || unit.Config.ActionIn(Readiness.Arts(level + 1)) is not { } next) return 1;
            var spent = level > 0 ? unit.Config.ActionIn(Readiness.Arts(level))!.GaugeCostMilli : 0;
            return next.GaugeCostMilli <= spent ? 1 : Math.Min(1, (float)(unit.Gauge.Milli - spent) / (next.GaugeCostMilli - spent));
        }

        /// <summary>The part that was just lost stays for a moment, and then runs out.</summary>
        private void Trail(float share, float seconds)
        {
            if (share < _shown) _trailWaits = TrailWaits;
            _shown = share;
            _trailWaits -= seconds;
            if (_trail < share) _trail = share;
            else if (_trailWaits <= 0) _trail = Math.Max(share, _trail - seconds * TrailShare);
            _lost.Fill(_trail > share ? _trail : 0);
        }

        /// <summary>
        /// It swells, and light goes to and fro behind the word. Only how solid they are changes: a place that changes costs the whole canvas. So slow that no place gets brighter twice in a second: it may burn for a
        /// whole fight, on four cards, beside all other light. For a player who wants no flashes it stands still.
        /// </summary>
        /// <summary>A flick counted: in this very picture his card jumps at the finger, and shines if there is room for a light.</summary>
        private void Answer(int calls, int level, float seconds, float calm, FlashGuard guard)
        {
            if (calls == _calls)
            {
                _popped += seconds;
                return;
            }
            (_calls, _popped) = (calls, 0);
            if (level > 0) Flare(GaugeTints[level - 1], calm, guard);
        }

        private const float PopSeconds = .18f, PopLarge = .07f;
        private float _popped = PopSeconds;
        private int _calls;

        private void Blaze(int level, float now)
        {
            var swell = Wave(now, BlazeSeconds);
            _blaze.Tint = BlazeTints[level - 1];
            _blaze.Alpha = .7f + .3f * swell;
            _core.Tint = _coreToo.Tint = CoreTints[level - 1];
            _core.Alpha = .15f + .75f * swell;
            _coreToo.Alpha = .9f - .75f * swell;
        }

        /// <summary>The card burns while its Arts works and for some seconds after it, red, and violet at the higher levels.</summary>
        private void Burn(UnitState unit, float seconds, float calm, FlashGuard guard)
        {
            var slot = unit.Action.Slot;
            if (unit.Action.Phase == ActionPhase.Performing && slot >= ActionSlot.Arts && slot <= ActionSlot.SuperArts)
            {
                if (_burnt > 0) Flare(BurnTints[slot - ActionSlot.Arts], calm, guard);
                _burnt = _flared = 0;
                _burn.Tint = BurnTints[slot - ActionSlot.Arts];
            }
            else _burnt += seconds;
            _burn.On = _burnt < BurnSeconds && !IsDead;
            _burn.Alpha = calm * Math.Min(1, (BurnSeconds - _burnt) / BurnFades);
            _flare.On = _flares && _flared < FlareSeconds && !IsDead;
            _flare.Alpha = .75f * calm * (1 - Math.Min(1, _flared / FlareSeconds));
            _flared += seconds;
        }

        /// <summary>Once for each Arts and each full level. Less light than this is no flash, and a hit counts more than a card.</summary>
        private void Flare(string tint, float calm, FlashGuard guard)
        {
            (_flared, _flare.Tint) = (0, tint);
            _flares = calm < 1 || guard.Ask(guard.PerSecond - 1);
        }

        /// <summary>Up and down again within so many seconds, 0 to 1.</summary>
        internal static float Wave(float now, float seconds) => .5f - .5f * (float)Math.Cos(now / seconds * 2 * Math.PI);

        /// <summary>A short beat once each second.</summary>
        internal static float Beat(float now)
        {
            var part = now - (float)Math.Floor(now);
            return part < .3f ? (float)Math.Sin(part / .3f * Math.PI) : 0;
        }
    }
}
