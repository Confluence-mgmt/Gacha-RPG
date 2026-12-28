using System;
using System.Collections.Generic;
using Game.BattleView;
using Game.Menu;
using Game.Sim;
using Game.UiKit;
using Element = Game.UiKit.Element;

namespace Game.BattleOverlay
{
    /// <summary>
    /// One of the four cards under the field. The face is bright when the skill can be used and dark while it charges, the gauge grows along
    /// the top from left to right, and at each full level its word breaks out over the edge (docs/REFERENCE_TOUR.md).
    /// </summary>
    public sealed class CardPanel
    {
        /// <summary>Under this share of its health a unit is in danger.</summary>
        public const float Low = 0.25f;

        private const float Lift = 8, Drop = 8, Shake = 9, ShakeSeconds = 0.3f, TrailWaits = 0.3f, TrailShare = 0.6f, Shaded = 0.45f, FallenShade = 0.7f, BurnSeconds = 7.2f, BurnFades = 0.35f, FlareSeconds = 0.6f, BlazeSeconds = 3.2f;
        private static readonly string[] LevelTints = { "ready", "main", "crystal" };

        // The emblem of what can be paid, for each level: the light round it, its plate, what glows in the plate, the word.
        private static readonly string[] BlazeTints = { "danger", "support", "crystal" }, PlateTints = { "physical", "danger", "magic" }, CoreTints = { "main", "main", "crystal" }, WordColors = { "chosen", "new", "crystal" };
        private static readonly string[] BurnTints = { "danger", "magic", "crystal" };

        private readonly Figure _figure;
        private readonly FightWords _words;
        private readonly string _fallen;
        private readonly SignRow _signs;
        private readonly Mark _plate, _face, _element, _band, _word, _health, _healthFill, _lost, _skillFill, _below, _gauge, _burn, _flare, _alarm, _blaze, _core, _coreToo;
        private readonly Mark[] _rings = new Mark[3];
        private readonly Box[] _ringAt = new Box[3];
        private float _trail, _trailWaits, _shook = float.PositiveInfinity, _burnt = float.PositiveInfinity;
        private float _shown = -1;
        private bool _flares;

        internal CardPanel(Sheet sheet, Element element, Box box, Figure figure, FightWords words, IReadOnlyList<UnitState> all, BattleConfig rules)
        {
            _figure = figure;
            _words = words;
            _fallen = words[TextIds.Fallen];
            var e = element.Copy();
            var kind = figure.Unit.Config.Element;
            e.Icon = kind == Sim.Element.Neutral ? "light" : kind.ToString().ToLowerInvariant();
            e.Art = Things.Face(figure.Id); // his own, and not that of the place
            // Built with everything on it. What does not count now is switched off, not taken away.
            Group = sheet.Add(e, box);
            _plate = Group[""];
            _face = Group["/Face"];
            var face = _face.Drawn;
            // A flare over the whole card, and then its edge glows. The face and the health can be read all the while.
            _burn = Group.Picture("/Burn", box.Grown(-3), "edge_chosen", "danger");
            _flare = Group.Picture("/Flare", box.Grown(-4), "card_ready", "danger");
            Group.PutOver(_burn, _face);
            Group.PutOver(_flare, _face);
            var line = new Box(face.X, box.Y + 42, face.Width, 12);
            Group.Picture("/Gauge", line, "bar", "well");
            _below = Group.Picture("/Gauge/Below", line.Grown(-2), "bar_fill", "ready");
            _gauge = Group.Picture("/Gauge/Fill", line.Grown(-2), "bar_fill", "ready");
            // Two and two at the left, the fifth and after it "+n" at the right: between them the collar stays free.
            float low = face.Bottom - SignRow.High - 1, high = low - SignRow.High - 1, second = face.X + SignRow.Wide + .5f, fifth = face.Right - 2 * SignRow.Wide - .5f;
            _signs = new SignRow(Group, new[] { (face.X, high), (second, high), (face.X, low), (second, low), (fifth, low) }, new Box(face.Right - 38, low, 38, SignRow.Wide), 9, figure.Unit, all, rules);
            _alarm = Group.Picture("/Alarm", new Box(box.Right - 58, high, 48, 48), "icon_heart", "low", "box");
            _element = Group["/Element"];
            _element.On = kind != Sim.Element.Neutral;
            _element.Box = new Box(box.X + 8, face.Bottom + 4, 44, 44);
            _band = Group["/Word"];
            _word = Group["/Word/Text"];
            _blaze = Group.Picture("/Blaze", new Box(box.X - 5, box.Y - 21, box.Width + 10, 86), "band", "danger");
            _core = Group.Picture("/Core", new Box(box.X + 14, _band.Drawn.Y + 7, 130, _band.Drawn.Height - 14), "band", "main");
            _coreToo = Group.Picture("/Core 2", new Box(box.Right - 144, _core.Drawn.Y, 130, _core.Drawn.Height), "band", "main");
            Group.PutOver(_blaze, _flare);
            Group.PutOver(_coreToo, _band);
            Group.PutOver(_core, _band);
            _health = Group["/Health"];
            _healthFill = Group["/HealthBar/Fill"];
            _lost = Group["/HealthBar/Lost"];
            _skillFill = Group["/SkillBar/Fill"];
            for (var i = 0; i < 3; i++)
            {
                _rings[i] = Group["/Ring " + (i + 1)];
                _ringAt[i] = _rings[i].Drawn;
            }
            _trail = figure.HealthShare;
        }

        public Group Group { get; }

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

            _plate.Picture = Level > 0 ? "card_ready" : "card";
            _plate.Tint = IsDead ? "off" : IsLow ? "danger" : Level > 0 ? "ready" : "edge";
            _alarm.On = IsLow;
            if (IsLow) _alarm.Alpha = .6f + .4f * Wave(now, .8f);
            _health.Say(unit.Health);
            _health.WordColor = IsLow ? "low" : "";
            _healthFill.Fill(share);
            _healthFill.Tint = IsLow ? "danger" : "health";
            Trail(share, seconds);
            _skillFill.Fill(charged);
            _signs.Draw(tick, !IsDead);
            Gauge(unit);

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
                _band.Picture = word > 1 ? "band_points" : "band";
                _band.Tint = chosen > 0 ? "new" : PlateTints[word - 1];
                _word.Say(_words.Arts[word - 1]);
                _word.WordColor = WordColors[word - 1];
                Blaze(word, calm < 1 ? 0 : now + column * .7f);
            }

            // One ring pulses each second as long as an Arts waits.
            for (var i = 0; i < 3; i++)
            {
                var on = i < Level;
                _rings[i].Picture = on ? "orb_on" : "orb";
                _rings[i].Tint = on ? "ready" : "edge";
                _rings[i].Box = on && i == Level - 1 ? _ringAt[i].Grown((float)Math.Round(5 * Beat(now))) : _ringAt[i];
            }

            Burn(unit, burns, calm, guard);
            _face.Tint = IsDead ? "off" : IsReady ? "" : "faded";
            var down = gestures != null && gestures.IsDown(new TouchPlace(PlaceKind.Card, column));
            _shook += seconds;
            Group.X = _shook < ShakeSeconds ? (float)Math.Sin(_shook / ShakeSeconds * Math.PI * 4) * Shake * (1 - _shook / ShakeSeconds) : 0;
            var rises = IsDead ? Drop : (Level > 0 ? -Lift : 0) - Math.Min(44, pull * .4f);
            Group.Y += (rises - Group.Y) * Math.Min(1, seconds * 18);
            if (Math.Abs(rises - Group.Y) < .3f) Group.Y = rises;
            Group.Scale = down && pull <= 0 ? .96f : 1;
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

        private void Gauge(UnitState unit)
        {
            long spent = 0;
            var level = 0;
            float share = 0;
            for (; level < 3; level++)
            {
                if (unit.Config.ActionIn(Readiness.Arts(level + 1)) is not { } arts) break;
                share = arts.GaugeCostMilli <= spent ? 1 : (float)(unit.Gauge.Milli - spent) / (arts.GaugeCostMilli - spent);
                if (share < 1) break;
                spent = arts.GaugeCostMilli;
            }
            var top = Math.Min(level, 2);
            // Full for good: the last level that the unit knows.
            var isFull = share >= 1 || (level > 0 && unit.Gauge.Milli >= unit.Gauge.MaxMilli);
            _below.On = level > 0;
            if (level > 0) _below.Tint = LevelTints[level - 1];
            _gauge.Fill(isFull && level > 0 ? 0 : share);
            _gauge.Tint = LevelTints[top];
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
                // Once for each Arts. Less light than this is no flash, and a hit counts more than a card.
                if (_burnt > 0) _flares = calm < 1 || guard.Ask(guard.PerSecond - 1);
                _burnt = 0;
                _burn.Tint = _flare.Tint = BurnTints[slot - ActionSlot.Arts];
            }
            else _burnt += seconds;
            _burn.On = _burnt < BurnSeconds && !IsDead;
            _burn.Alpha = calm * Math.Min(1, (BurnSeconds - _burnt) / BurnFades);
            _flare.On = _flares && _burnt < FlareSeconds && !IsDead;
            _flare.Alpha = .75f * calm * (1 - Math.Min(1, _burnt / FlareSeconds));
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
