using System;
using Game.BattleView;
using Game.Motion;
using Game.Sim;
using static Game.Impact.ImpactRows;
using ActionSlot = Game.Sim.ActionSlot;

namespace Game.Impact
{
    /// <summary>
    /// Zoom, dark and flood as the score sheet of an ability has them (ticket T-161). Only for the player's own Arts and above, one at a time: who begins while another one leads
    /// has none at all, and does not get it later either. The rules are those of the film (tools/motion/play.py, frame).
    /// </summary>
    public sealed class SheetCamera
    {
        /// <summary>However much a sheet and a blow ask for together.</summary>
        public const float MostMore = .35f;

        /// <summary>The heaviest blow throws the camera at the enemy, as in the film ("big"): so much, there within so many seconds, and gone by itself.</summary>
        public const float Punch = .13f, PunchIn = .03f, PunchGoes = 6, PunchHigh = .32f;

        /// <summary>A dark is there at the latest after so long: a slow one is still a turn of the light when the great blow comes a second later (ruling R85).</summary>
        private const float ComesIn = .05f;

        /// <summary>So long after the first cut of a Skill its dark begins, and so long it takes.</summary>
        private const float AfterACut = .04f, WithACut = .2f;

        /// <summary>So many seconds from one ability to the next, or back when one is cut off.</summary>
        public const float Changes = .2f;

        /// <summary>The flood of the film is made of rushing lines. Lines that fast flicker in each place, so here they stand (ImpactPicture.Rush), and this is their mean color.</summary>
        public const float FloodRed = .88f, FloodGreen = .45f, FloodBlue = .13f;

        /// <summary>
        /// Whoever strikes a giant with an ability is seen as in the film (T-179): the giant stands here, from the middle of the glass and from the foot of the field, and the way there takes so many
        /// seconds. A basic attack moves nothing: they follow each other without an end, and the heroes in the rows at the front would be behind the cards for the whole fight.
        /// </summary>
        public const float GiantFromTheMiddle = -178, GiantAboveTheFoot = 165, Frames = .2f;

        private const float PunchLasts = 1;

        private readonly Fight _fight;
        private readonly MotionShow _motion;
        private readonly BodyShow _bodies;
        private readonly int _player;
        private readonly SheetPlay?[] _known; // the last Arts of each that was seen here
        private readonly double[] _ticks;
        private (float X, float Y)[] _places = new (float, float)[16];
        private bool[] _isPlaced = new bool[16];
        private SheetPlay? _shades; // whose dark lies over the field
        private int _leader = -1, _punched = -1;
        private double _punchAt = double.NegativeInfinity;
        private FieldView _lag;
        private float _lagAge = Changes;
        private float _framed, _framedBefore, _aside, _down;

        public SheetCamera(Fight fight, MotionShow motion, BodyShow bodies, int player)
        {
            (_fight, _motion, _bodies, _player) = (fight, motion, bodies, player);
            (_known, _ticks) = (new SheetPlay?[fight.Figures.Count], new double[fight.Figures.Count]);
        }

        public FieldView View { get; private set; }

        /// <summary>So far aside the whole field is shown, beside what <see cref="View"/> does.</summary>
        public FieldView Frame => new FieldView(0, -_aside * Smooth(_framed), -_down * Smooth(_framed));

        /// <summary>Whose sheet moves the camera. Below 0: nobody's.</summary>
        public int Leader => _leader;

        /// <summary>He still strikes, or his dark is still to be seen: until then nobody else darkens the field.</summary>
        public bool IsDarkening { get; private set; }

        /// <summary>The dark is that of a Skill: the field is still to be seen.</summary>
        public bool IsASkill { get; private set; }

        /// <summary>Before anything asks for the view.</summary>
        /// <param name="isStill">No camera moves (Comfort).</param>
        public void Follow(float seconds, bool isStill, FieldLayout layout)
        {
            var isOther = Choose();
            var play = _leader < 0 ? null : _motion.Of(_leader);
            _shades = play != null && (!play.IsFinished || HasVeil(play)) ? play : Skill();
            IsASkill = _shades != null && _shades != play;
            IsDarkening = _shades != null && _fight.Moment.Kind != MomentKind.Between;
            if (isStill)
            {
                (View, _lag, _lagAge) = (default, default, Changes);
                (_framed, _framedBefore, _bodies.Room) = (0, 0, 0);
                return;
            }
            LookAtTheGiant(seconds, layout);
            var wanted = play == null || _fight.Moment.Kind == MomentKind.Between ? default : Look(play, layout);
            wanted += Blow(layout);
            if (wanted.More > MostMore) wanted = wanted.Times(MostMore / wanted.More);
            if (isOther) (_lag, _lagAge) = (View - wanted, 0);
            else if (!_fight.Clock.IsHeld) _lagAge = Math.Min(Changes, _lagAge + seconds);
            View = _lagAge < Changes ? wanted + _lag.Times(1 - Smooth(_lagAge / Changes)) : wanted;
        }

        /// <summary>So far aside and down the field is shown when the giant stands here.</summary>
        public static (float Aside, float Down) WayOf(in FigurePlace giant, FieldLayout layout) =>
            ((layout.Width / 2) + GiantFromTheMiddle - giant.X, Math.Max(0, layout.FieldHeight - GiantAboveTheFoot - giant.FeetY));

        private void LookAtTheGiant(float seconds, FieldLayout layout)
        {
            var isWanted = false;
            for (var i = 0; i < _known.Length && _fight.Moment.Kind != MomentKind.Between; i++)
            {
                var unit = _fight.Figures[i];
                if (unit.IsEnemy || unit.Unit.Setup.PlayerSlot != _player || !(_motion.Of(i) is { Action: >= MotionAction.Skill and <= MotionAction.SuperArts, Target: >= 0 } play)) continue;
                if (!_fight.Figures[play.Target].IsGiant) continue;
                var giant = _fight.Place(layout, _fight.Figures[play.Target]);
                (_aside, _down) = WayOf(giant, layout);
                isWanted = true;
            }
            _framedBefore = _framed;
            if (!_fight.Clock.IsHeld) _framed = Math.Min(1, Math.Max(0, _framed + ((isWanted ? seconds : -seconds) / Frames)));
            _bodies.Room = _down * Smooth(_framed);
        }

        /// <summary>It could not move in this picture. From here on it catches up.</summary>
        public void StayAt(FieldView view)
        {
            (_lag, _lagAge) = (view - (View - (_lagAge < Changes ? _lag.Times(1 - Smooth(_lagAge / Changes)) : default)), 0);
            (View, _framed) = (view, _framedBefore);
        }

        /// <summary>The heaviest blow of this one has struck that one.</summary>
        public void Strike(int source, int target)
        {
            if (source == _leader) (_punched, _punchAt) = (target, _fight.Clock.Time);
        }

        /// <summary>The glass has another size: no way leads from there to here.</summary>
        public void Forget()
        {
            Array.Clear(_isPlaced, 0, _isPlaced.Length);
            (_lag, _lagAge, View) = (default, Changes, default);
            (_framed, _framedBefore) = (0, 0);
        }

        /// <summary>
        /// All that lies behind the figures, in one: what of the field stays, and what comes, as the film counts. One over the other they are one color, so one layer is enough for the glass.
        /// </summary>
        /// <param name="isWhole">Each as strong as it is going to be, and those that leave already not any more: for whoever plans.</param>
        public (float Stays, float Red, float Green, float Blue) Veil(bool isWhole)
        {
            var all = (Stays: 1f, Red: 0f, Green: 0f, Blue: 0f);
            if (!(_shades is { } play)) return all;
            foreach (var line in play.Sheet.Dark) Lay(line, 1, 1, 1, 1);
            foreach (var line in play.Sheet.Flood) Lay(line, LightLimits.OverTheField, FloodRed, FloodGreen, FloodBlue);
            return all;

            void Lay(VeilLine line, float most, float red, float green, float blue)
            {
                if (!play.Shows(line, out var age) || (isWhole && age >= line.Lasts)) return;
                // The dark of a Skill comes while the first cut goes out: that is one turn of the light, and its great blow has the other one (ruling R107).
                var since = IsASkill ? (float)(play.Seconds - play.Sheet.Hits[0] - AfterACut) / WithACut : 1;
                if (since <= 0) return;
                var much = Math.Min(most, line.Much) * (isWhole ? 1 : Window(age, Math.Min(line.Comes, ComesIn), line) * Smooth(Math.Min(1, since)));
                var color = FilmColor.Read(line.Color);
                all = (all.Stays * (1 - much), (all.Red * (1 - much)) + (FilmColor.PartOf(color, 0) * red * much), (all.Green * (1 - much)) + (FilmColor.PartOf(color, 1) * green * much),
                    (all.Blue * (1 - much)) + (FilmColor.PartOf(color, 2) * blue * much));
            }
        }

        /// <summary>The field rushes past behind whoever leads: a flood is there.</summary>
        public bool IsRushing
        {
            get
            {
                if (_leader < 0 || !(_motion.Of(_leader) is { } play)) return false;
                foreach (var line in play.Sheet.Flood)
                    if (play.Shows(line, out _)) return true;
                return false;
            }
        }

        /// <summary>
        /// The dark of a Skill that strikes a giant, as in the film (T-179). It has no camera, so nobody has to wait for it, and it gives way to whatever else darkens the field.
        /// </summary>
        private SheetPlay? Skill()
        {
            SheetPlay? skill = null;
            for (var i = 0; i < _known.Length; i++)
            {
                var unit = _fight.Figures[i].Unit;
                if (_fight.Figures[i].IsEnemy) continue;
                if (unit.Action.Phase != ActionPhase.None && unit.Action.Slot >= ActionSlot.Arts && unit.Action.Slot <= ActionSlot.SuperArts) return null;
                if (skill == null && unit.Setup.PlayerSlot == _player && _motion.Of(i) is { Action: MotionAction.Skill, Target: >= 0 } play && _fight.Figures[play.Target].IsGiant && HasVeil(play)) skill = play;
            }
            return skill;
        }

        private static bool HasVeil(SheetPlay play)
        {
            foreach (var line in play.Sheet.Dark)
                if (play.Shows(line, out _)) return true;
            foreach (var line in play.Sheet.Flood)
                if (play.Shows(line, out _)) return true;
            return false;
        }

        /// <returns>Another one leads than in the picture before.</returns>
        private bool Choose()
        {
            var before = _leader;
            var isOther = false;
            if (_leader >= 0 && !IsKnown(_leader, _motion.Of(_leader))) (_leader, isOther) = (-1, true);
            for (var i = 0; i < _known.Length; i++)
            {
                var unit = _fight.Figures[i];
                var play = unit.IsEnemy || unit.Unit.Setup.PlayerSlot != _player ? null : _motion.Of(i);
                if (play != null && (play.Action < MotionAction.Arts || play.Action > MotionAction.SuperArts)) play = null;
                if (play != null && !IsKnown(i, play) && (_leader < 0 || (_motion.Of(_leader)?.IsFinished ?? true)))
                {
                    (_leader, isOther) = (i, true);
                    if (_places.Length < play.Sheet.Camera.Length) (_places, _isPlaced) = (new (float, float)[play.Sheet.Camera.Length], new bool[play.Sheet.Camera.Length]);
                    Array.Clear(_isPlaced, 0, _isPlaced.Length);
                }
                (_known[i], _ticks[i]) = (play, play?.Ticks ?? 0);
            }
            return isOther || before != _leader;
        }

        /// <summary>The object is used again for a later action: then its time has begun anew.</summary>
        private bool IsKnown(int figure, SheetPlay? play) => play != null && ReferenceEquals(play, _known[figure]) && play.Ticks >= _ticks[figure];

        private FieldView Look(SheetPlay play, FieldLayout layout)
        {
            FieldView all = default;
            var lines = play.Sheet.Camera;
            for (var i = 0; i < lines.Length; i++)
            {
                if (!play.Shows(lines[i], out var age)) continue;
                // It looks for its place while it comes there, for he may still be on his way. Then it stands, whatever he does.
                if (age <= lines[i].Go || !_isPlaced[i])
                {
                    if (!(PlaceOf(play, lines[i], layout) is { } place)) continue;
                    (_places[i], _isPlaced[i]) = (place, true);
                }
                all += FieldView.Around(_places[i].X, _places[i].Y, (lines[i].Zoom - 1) * Window(age, lines[i].Go, lines[i]));
            }
            return all;
        }

        /// <summary>Never beside the field: around a place in it the picture grows over all of its edges.</summary>
        private (float X, float Y)? PlaceOf(SheetPlay play, CameraLine line, FieldLayout layout)
        {
            var target = play.TargetOf(line);
            var body = _bodies.Of(play.Figure);
            var hero = _fight.PlaceSeen(layout, _fight.Figures[play.Figure]);
            float x = body?.X ?? hero.X, y = body?.Y ?? hero.FeetY;
            if (line.From == Origin.Field) (x, y) = (layout.Width / 2, hero.FeetY);
            var way = 1; // a sheet is written for an enemy on the left
            if (target >= 0)
            {
                var enemy = _fight.PlaceSeen(layout, _fight.Figures[target]);
                // By where he waits, for in the middle of his blow he may be behind the enemy.
                way = _fight.Place(layout, _fight.Figures[play.Figure]).X < enemy.X ? -1 : 1;
                if (line.From == Origin.Enemy) (x, y) = (enemy.X, enemy.FeetY);
            }
            else if (line.From == Origin.Enemy) return null;
            return Inside(x + (way * line.X * BodyShow.Width), y - (line.Y * BodyShow.Width), layout);
        }

        private FieldView Blow(FieldLayout layout)
        {
            var age = (float)(_fight.Clock.Time - _punchAt) / SimInfo.TicksPerSecond;
            if (_leader < 0 || !(age < PunchLasts)) return default;
            var place = _fight.PlaceSeen(layout, _fight.Figures[_punched]);
            var (x, y) = Inside(place.X, place.FeetY - (PunchHigh * BodyShow.Width), layout);
            return FieldView.Around(x, y, Punch * Part(age / PunchIn) * (float)Math.Exp(-age * PunchGoes));
        }

        private static (float X, float Y) Inside(float x, float y, FieldLayout layout) => (Math.Min(layout.Width, Math.Max(0, x)), Math.Min(layout.FieldHeight, Math.Max(0, y)));

        private static float Window(float age, float comes, SheetLine line) =>
            Smooth(age / Math.Max(comes, .001f)) * (1 - Smooth((float)((age - line.Lasts) / Math.Max(line.Leaves, .001))));

        /// <summary>Slow at both ends, as the film moves.</summary>
        internal static float Smooth(float share)
        {
            var part = Part(share);
            return part * part * (3 - (2 * part));
        }
    }
}
