using System;
using System.Collections.Generic;
using Game.BattleView;
using Game.Sim;

namespace Game.Effects
{
    /// <summary>
    /// The effects of the attacks: which ones run, since when and where. It reads the fight and never touches it. What begins before a hit
    /// comes from the pictures of the figure, what belongs to a hit comes in the tick in which the fight says so. All of it runs on the clock
    /// of the fight, so twice as fast at 2x, but the light over the field: that runs on a real clock, for eyes do not care about 2x.
    /// </summary>
    public sealed class EffectShow
    {
        /// <summary>How long the light over the field lasts, in seconds.</summary>
        public const float ScreenSeconds = .42f;

        /// <summary>The most quads in one picture, for the buffers.</summary>
        public const int MostUnder = 13000, MostOver = 5000;

        /// <summary>
        /// How much of the glass changes by a tenth or more when an effect of size 1 is on somebody of full height, in square units, measured on
        /// four grounds from dark to bright: before the hit, and on the target with the floor under him. In the order of the elements.
        /// </summary>
        public static float AreaOf(Element element, bool isBefore) => (isBefore ? Before : OnHit)[(int)element];

        private static readonly float[] Before = { 0, 44_000, 47_000, 23_000, 47_000, 33_000 }, OnHit = { 0, 100_000, 90_000, 125_000, 150_000, 145_000 };

        private const int MostRuns = 48;

        /// <summary>
        /// How large the lightest blow of an ability is drawn, when the pictures know one hit and the fight has many. The heaviest one is as large
        /// as it is written.
        /// </summary>
        private const float Lightest = .55f;
        private const float ImpactTicks = 12, GlowTicks = 26, FloorTicks = 24, SprayTicks = 9, GrowsIn = 4, Small = .7f;

        private static readonly EffectCue[] Greats = Array.ConvertAll((Element[])Enum.GetValues(typeof(Element)), e => new EffectCue(EffectId.Spray(e).As(EffectLayer.Great), 0, 0, 0, -1, 0, 0, 0));
        private static readonly EffectCue[] Sprays = Array.ConvertAll((Element[])Enum.GetValues(typeof(Element)), e => new EffectCue(EffectId.Spray(e), 0, 0, 0, -1, 0, 0, 0));

        private readonly Fight _fight;
        private readonly FlashGuard _guard;
        private readonly EffectBook _book;
        private readonly Run[] _runs = new Run[MostRuns];
        private readonly double[] _since;
        private readonly Pose[] _pose;
        private readonly int[] _next;
        private readonly EffectPen _pen;
        private int _nextRun;
        private double _litAt = double.NaN;
        private uint _dice = 1;
        private Run _screen;
        private double _screenAt = double.NegativeInfinity;
        private EffectPlace _screenPlace;
        private FieldLayout? _screenLayout, _layout;

        public EffectShow(Fight fight, EffectBook book)
        {
            _fight = fight;
            _guard = fight.Flashes;
            _book = book;
            var count = fight.Figures.Count;
            (_since, _pose, _next) = (new double[count], new Pose[count], new int[count]);
            for (var i = 0; i < count; i++) _since[i] = double.NaN;
            _pen = new EffectPen(Under, Over);
        }

        /// <summary>What lies on the floor and behind the figures.</summary>
        public EffectSheet Under { get; } = new EffectSheet(MostUnder);

        /// <summary>What lies over them.</summary>
        public EffectSheet Over { get; } = new EffectSheet(MostOver);

        internal Fight Fight => _fight;

        /// <summary>Whose phone this is, by BattleInput.PlayerSlot: his heroes have the painted fire.</summary>
        public int Player { get; set; }

        /// <summary>The painted effects of whoever plays a score sheet. Null: nobody does, or not yet.</summary>
        public PaintedShow? Painted { get; set; }

        /// <summary>Light over the whole field was there in the last picture.</summary>
        public bool HasScreen { get; private set; }

        /// <summary>How many hits came with a light that the guard gave, all of one tick as one.</summary>
        public int Shone { get; private set; }

        /// <summary>So many changes of the whole glass stay free, whatever begins now: for something greater that comes within a second.</summary>
        public int Keeps { get; set; }

        /// <summary>
        /// The order of what lies over whoever is struck and behind whoever works on an Arts (T-258). Impact says whom that is; the painted fire may have to lie lower still.
        /// </summary>
        public int Front { get; set; } = int.MaxValue;

        /// <summary>The same for the one who draws: FigurePlace.Sorting.</summary>
        public int Between => Math.Min(Front, Painted is { HasBetween: true } painted ? painted.Between : int.MaxValue);

        /// <summary>
        /// Who has the glass: the large painted fire of his Arts is on it. What the others do stays small for so long, and their own large light goes (T-264). Below 0: nobody. All of it changes by steps, in ticks.
        /// </summary>
        public int Big { get; set; } = -1;

        /// <summary>
        /// A large picture comes before the field, and the fight stands still behind it: what burns there goes, 1 is all of it. What goes does not come again, for light that came back later
        /// would be one more flash. Only the painted fire of a sheet that plays on is there again with it.
        /// </summary>
        public float Hush
        {
            get => _hush;
            set
            {
                _hush = value;
                if (_hush < 1) return;
                for (var i = 0; i < _runs.Length; i++) if (_runs[i].At <= _fight.Clock.Time) _runs[i].Lasts = 0;
            }
        }

        private float _hush;

        /// <summary>Whoever will have the glass burns already, and the great moment of another one comes before: then the painted fire is so much weaker. It changes by steps too.</summary>
        public bool BigWaits { get; set; }

        private const float WhileItWaits = .45f;
        private float _waits;

        public const float StepsBack = 6;
        private const float BesideTheBig = .55f;
        private float _bigness;
        private double _bigAt;
        private int _bigWas = -1;

        /// <summary>Whoever strikes next has a score sheet: that says how large his fire is, and the turns of the light are planned for it (ruling R107).</summary>
        public bool HasOwnFilm { private get; set; }

        /// <summary>So wide is the large shape of an Arts of each level, the lowest first, as parts of the glass.</summary>
        public static float WidthOf(ActionSlot slot) => slot switch { ActionSlot.Arts => .72f, ActionSlot.TrueArts => .87f, ActionSlot.SuperArts => 1.04f, _ => 0 };

        // It comes with the heaviest blow alone: that one is to be the largest. And when several are as heavy, at most so often, in ticks.
        private const float GreatAgain = 9;

        /// <summary>How strong the newest one is, the two before it, and those that are older still: the eye follows one at a time, and a phone shall not fill what nobody sees. And how long that takes, in ticks.</summary>
        private static readonly float[] ByAge = { 1, .6f, .3f, .1f, 0 };
        private const float Yields = 3;

        /// <summary>What a hit brings along, so that the plain sparks and lights of a hit can stay away.</summary>
        public (bool OnTarget, bool Floor, bool Screen) Of(int source, ActionSlot slot, int hit)
        {
            (bool OnTarget, bool Floor, bool Screen) has = default;
            if (source < 0 || !IsShown(slot)) return has;
            var cues = _book.Of(source, Poses.Of(slot, 0));
            foreach (var cue in cues)
            {
                if (cue.Hit != HitOf(cues, hit)) continue;
                has.OnTarget |= cue.Id.Layer == EffectLayer.Impact;
                has.Floor |= cue.Id.Layer == EffectLayer.Floor;
                has.Screen |= cue.Id.Layer == EffectLayer.Screen;
            }
            return has;
        }

        /// <summary>A hit of the fight.</summary>
        /// <param name="isLit">The guard allows a small light. Without it the shapes come softly, and nothing in them is white.</param>
        /// <param name="isLarge">It allows one over a large part of the glass. Without it, or without room in this place, the effect is small.</param>
        /// <param name="hasScreen">Then the light over the whole field comes too, one for all hits of a moment.</param>
        /// <param name="now">On a real clock, in seconds.</param>
        /// <param name="weight">How heavy this blow is beside the heaviest one of its ability, 0 to 1.</param>
        /// <returns>False: too much changed in this place already, also for a small one. Nothing comes on the target.</returns>
        public bool Hit(int source, int target, ActionSlot slot, int hit, bool isLit, bool isLarge, bool hasScreen, double now, float weight = 1)
        {
            if (source < 0 || target < 0 || !IsShown(slot)) return false;
            var cues = _book.Of(source, Poses.Of(slot, 0));
            var most = isLarge ? float.PositiveInfinity : Small;
            // The pictures have one hit for all blows of the fight. So a light one is smaller. Art that has them all says by itself how large each is.
            var size = weight < 1 && HitOf(cues, int.MaxValue) + 1 < ActionOf(source, slot)?.Hits.Length ? Lightest + ((1 - Lightest) * (float)Math.Sqrt(weight)) : 1;
            // Together with the light over the field it is one change for the eye, up and down again.
            var comes = hasScreen || AsksOnTarget(cues, HitOf(cues, hit), source, target, size, ref most);
            if (isLit && comes && _litAt != now) (_litAt, Shone) = (now, Shone + 1);
            if (Painted?.Paints(source, slot) == true) return true; // the sheet has its own fire for this blow, at its own time
            // Beside the painted fire of one's own ability that of a friend is smaller, and without the light over the field, which nobody would see there: else a phone has too much to fill (T-239).
            var isOutshone = Painted?.Outshines(source) == true;
            // The heaviest blow of an Arts is painted, and then the small shapes stay away from it as from Kaeda's fire.
            var isGreat = !HasOwnFilm && WidthOf(slot) > 0 && weight >= 1;
            var isPainted = isGreat && Painted?.Strike(source, target, slot, hit) == true;
            if (_fight.Gate.IsSaving && !isGreat) return true; // it is seen by his number, the sparks and how the enemy gives way
            foreach (var cue in cues)
            {
                if (cue.Hit < 0 || cue.Hit != HitOf(cues, hit)) continue;
                if (isPainted) break;
                var layer = cue.Id.Layer;
                if (layer == EffectLayer.Screen)
                {
                    if (!hasScreen || _screenAt == now || isOutshone) continue;
                    _screen = new Run { Id = cue.Id, Source = source, Target = target, Seed = ++_dice, IsLit = true, Lasts = ScreenSeconds, Scale = cue.Id.Scale };
                    _screenAt = now;
                    _screenLayout = null;
                    continue;
                }
                if (!comes) continue;
                var at = _fight.Clock.Time + cue.Ticks;
                // Every blow is seen, but the ground is not lit anew by each of ten: a light one goes on with what burns there already.
                if (size < 1 && layer != EffectLayer.Impact && Burns(layer, source, target, at)) continue;
                Start(cue, source, target, at, layer == EffectLayer.Impact ? ImpactTicks : layer == EffectLayer.Floor ? FloorTicks : GlowTicks, isLit, Math.Min(cue.Id.Scale, most) * size * (isOutshone ? Small : 1));
            }
            // Its heaviest blow always has it. Without room for a light it comes with two fifths of it, and that is no flash: the last gate looks at it as at everything.
            if (isGreat && !isPainted) Spread(cues, HitOf(cues, hit), source, target, WidthOf(slot), isLit && comes && isLarge);
            return comes;
        }

        /// <summary>The large shape of an Arts, if there is room for it: a large part of the glass changes with it.</summary>
        private void Spread(EffectCue[] cues, int hit, int source, int target, float wide, bool isLit)
        {
            var time = _fight.Clock.Time;
            foreach (ref readonly var run in _runs.AsSpan())
                if (run.Wide >= wide && run.Lasts > 0 && run.Source == source && time < run.At + GreatAgain && time >= run.At) return;
            foreach (var cue in cues)
            {
                if (cue.Hit != hit || cue.Id.Layer != EffectLayer.Impact) continue;
                Start(Greats[(int)cue.Id.Element], source, target, time, (EffectMoves.GreatGrows + EffectMoves.GreatStays + EffectMoves.GreatGoes) * SimInfo.TicksPerSecond / 1000, isLit, 1);
                _runs[(_nextRun + _runs.Length - 1) % _runs.Length].Wide = wide;
                return;
            }
        }

        /// <summary>He has lit it there already, and less than half of it is over.</summary>
        private bool Burns(EffectLayer layer, int source, int target, double at)
        {
            foreach (ref readonly var run in _runs.AsSpan())
                if (run.Id.Layer == layer && run.Source == source && run.Target == target && run.Lasts > 0 && at < run.At + (run.Lasts / 2)) return true;
            return false;
        }

        private ActionConfig? ActionOf(int source, ActionSlot slot)
        {
            foreach (var action in _fight.Figures[source].Unit.Config.Actions)
                if (action.Slot == slot) return action;
            return null;
        }

        /// <summary>All layers of a hit are one in this place. As large as it is written, or small, or not at all.</summary>
        private bool AsksOnTarget(EffectCue[] cues, int hit, int source, int target, float size, ref float most)
        {
            var scale = 0f;
            var element = Element.Neutral;
            foreach (var cue in cues)
                if (cue.Hit == hit && cue.Id.Layer != EffectLayer.Screen && cue.Id.Scale > scale) (scale, element) = (cue.Id.Scale, cue.Id.Element);
            if (scale == 0) return true;
            if (Asks(source, target, 1, OnHit[(int)element], Math.Min(scale, most) * size, ImpactTicks)) return true;
            var fits = scale > Small && most > Small && Asks(source, target, 1, OnHit[(int)element], Small * size, ImpactTicks);
            most = Small;
            return fits;
        }

        /// <param name="way">How far from the one who does it to the other.</param>
        private bool Asks(int source, int target, float way, float area, float scale, float ticks)
        {
            if (_layout == null) return true; // nobody sees it
            FigurePlace from = _fight.PlaceSeen(_layout, _fight.Figures[source]), to = target < 0 ? from : _fight.PlaceSeen(_layout, _fight.Figures[target]);
            var size = (float)Math.Sqrt(area) * scale * Math.Min(1, (way > 0 ? to : from).Height / EffectMoves.FullHeight);
            var middle = LightBox.Around(from.X + ((to.X - from.X) * way), from.FeetY - (from.Height / 2) + ((to.FeetY - (to.Height / 2) - from.FeetY + (from.Height / 2)) * way), size, size);
            return _guard.AskHere(middle, ticks / SimInfo.TicksPerSecond / _fight.Clock.Speed, Keeps);
        }

        /// <summary>A hit without an effect of its own, such as a basic attack.</summary>
        /// <returns>False: it has no element, so nothing flies.</returns>
        public bool Spray(int source, int target, Element element, bool isLit)
        {
            if (source < 0 || target < 0 || element == Element.Neutral) return false;
            if (Painted != null && _fight.Figures[source].Unit.Action is { Phase: ActionPhase.Performing } action && Painted.Paints(source, action.Slot)) return true;
            Start(Sprays[(int)element], source, target, _fight.Clock.Time, SprayTicks, isLit, 1);
            return true;
        }

        /// <summary>For good: light that came back later would be one more flash.</summary>
        public void NoScreen()
        {
            _screenAt = double.NegativeInfinity;
            HasScreen = false;
            Under.DropScreen();
            Over.DropScreen();
        }

        /// <summary>The last gate lets it come with less light.</summary>
        public void Dim(bool screens, float share)
        {
            Under.Dim(screens, share);
            Over.Dim(screens, share);
            if (!screens) Painted?.IsShown(share);
        }

        /// <summary>The last gate held something back: it stays as it was in the picture before.</summary>
        public void Keep(bool screens, bool rest)
        {
            Under.Keep(screens, rest);
            Over.Keep(screens, rest);
            if (rest) Painted?.IsNotShown();
            HasScreen = Under.Screens + Over.Screens > 0;
        }

        /// <summary>The last gate said yes to these, but another picture is asked for before anybody sees them.</summary>
        public void IsLetThrough(LightMap on, LightMap? behind) => Painted?.IsLetThrough(on, behind);

        /// <summary>The camera had to stay after all, and the last gate has let these through for the one that wanted to come: there they are on the glass.</summary>
        public void StayOnTheGlass(in FieldView was, in FieldView view)
        {
            Under.StayOnTheGlass(was, view);
            Over.StayOnTheGlass(was, view);
        }

        /// <summary>Once for each picture.</summary>
        /// <param name="now">On a real clock, in seconds.</param>
        /// <param name="isCalm">The player wants no flashes: nothing white, and all of it fainter.</param>
        public void Draw(double now, bool isCalm, FieldLayout layout)
        {
            Under.Clear();
            Over.Clear();
            _layout = layout;
            var time = _fight.Clock.Time;
            for (var i = 0; i < _since.Length; i++) Follow(i, time);
            // Light over the field first: the shapes on the one who was hit lie over it.
            var age = (float)(now - _screenAt) / ScreenSeconds;
            HasScreen = age >= 0 && age < 1 && !isCalm;
            if (HasScreen)
            {
                // It stays where the hit was. An edge that went along with somebody who is pushed would be one flash after the other.
                if (_screenLayout != layout) (_screenLayout, _screenPlace) = (layout, PlaceOf(_screen, layout));
                _pen.Begin(_screen.Id, _screen.Seed, 1, 1);
                EffectMoves.Draw(_pen, _screen.Id.Layer, age, _screenPlace, layout);
            }
            if (Big >= 0) _bigWas = Big;
            _bigness = Math.Min(1, Math.Max(0, _bigness + ((Big >= 0 ? 1 : -1) * (float)Math.Max(0, time - _bigAt) / StepsBack)));
            _waits = Math.Min(1, Math.Max(0, _waits + ((BigWaits ? 1 : -1) * (float)Math.Max(0, time - _bigAt) / StepsBack)));
            if (Painted != null) (Painted.Hush, Painted.StepsBack) = (1 - ((1 - _hush) * (1 - (WhileItWaits * _waits))), (_bigWas, 1 - ((1 - _hush) * (1 - _bigness)), _hush));
            _bigAt = time;
            for (var i = 0; i < _runs.Length; i++)
            {
                ref var run = ref _runs[i];
                var part = (float)(time - run.At) / run.Lasts;
                if (run.Lasts <= 0 || part >= 1 || part < 0) continue;
                var isLit = run.IsLit && !isCalm;
                // Many on one target are not brighter than one: else he would be gone in white. The newest is there as it is meant to be, and what was there before it steps back (T-258).
                var share = ShareOf(i, time);
                // Without the light it grows for an eighth of a second, and that is no flash.
                var comes = isLit || !run.Id.ComesWithTheHit ? 1 : Math.Min(1, (float)(time - run.At) / GrowsIn);
                var beside = run.Source == _bigWas ? 0 : _bigness;
                if (run.Wide > 0) share *= 1 - beside;
                share *= 1 - _hush;
                if (share <= 0) continue;
                _pen.Begin(run.Id, run.Seed, (isLit ? 1 : .4f) * comes * share, isLit ? 1 : .1f);
                if (run.Wide > 0) EffectMoves.Great(_pen, (float)(time - run.At) * 1000 / SimInfo.TicksPerSecond, run.Wide * layout.Width, PlaceOf(run, layout));
                else EffectMoves.Draw(_pen, run.Id.Layer, part, PlaceOf(run, layout, 1 - ((1 - BesideTheBig) * beside)), layout);
            }
        }

        /// <summary>
        /// And then the painted fire, when all else that covers the field is known: it comes as strong as there is room for it (PaintedLimit).
        /// </summary>
        /// <param name="behind">The dark and what else lies behind it, <paramref name="on"/> the light in the same place, <paramref name="over"/> what lies before it, all as the last gate sees it.</param>
        public void Paint(double now, bool isCalm, FieldLayout layout, LightMap behind, LightMap on, LightMap over) => Painted?.Draw(now, isCalm, layout, Under, Over, behind, on, over);

        /// <summary>This is on the glass now, after the gate.</summary>
        public void Seen(LightMap behind, LightMap on, LightMap over) => Painted?.Seen(behind, on, over);

        /// <summary>The after-images of whoever leaps, laid as Motion has shown them to the gate.</summary>
        public void Shine(LightMap map, FieldLayout layout) => Painted?.Shine(map, layout);

        public void Clear()
        {
            Array.Clear(_runs, 0, _runs.Length);
            for (var i = 0; i < _since.Length; i++) _since[i] = double.NaN;
            _screenAt = double.NegativeInfinity;
            HasScreen = false;
            Under.Clear();
            Over.Clear();
            Painted?.Forget();
        }

        /// <summary>An item has no pictures of its own.</summary>
        private static bool IsShown(ActionSlot slot) => slot != ActionSlot.Basic && (slot < ActionSlot.Equip1 || slot > ActionSlot.Equip3);

        /// <summary>The fight can have more hits than the pictures: then the last of the pictures counts for all that follow.</summary>
        private static int HitOf(EffectCue[] cues, int hit)
        {
            var last = 0;
            foreach (var cue in cues) last = Math.Max(last, cue.Hit);
            return Math.Min(hit, last);
        }

        /// <summary>Starts what begins with a picture of this figure.</summary>
        private void Follow(int index, double time)
        {
            var figure = _fight.Figures[index];
            if (figure.PoseSince != _since[index] || figure.Pose != _pose[index])
            {
                (_since[index], _pose[index], _next[index]) = (figure.PoseSince, figure.Pose, 0);
                // Whoever was stopped in the middle of it does not go on gathering his strength.
                for (var i = 0; i < _runs.Length; i++)
                    if (_runs[i].Source == index && !_runs[i].Id.ComesWithTheHit && _runs[i].At + _runs[i].Lasts > time) _runs[i].Lasts = 0;
            }
            var action = figure.Unit.Action;
            if (action.Phase != ActionPhase.Performing || !IsShown(action.Slot)) return;
            var cues = _book.Of(index, figure.Pose);
            var hits = ActionOf(index, action.Slot)?.Hits;
            for (; _next[index] < cues.Length; _next[index]++)
            {
                var cue = cues[_next[index]];
                if (cue.Hit >= 0) continue;
                if (Painted?.Paints(index, action.Slot) == true || _fight.Gate.IsSaving) continue;
                // It ends in the tick of its blow, wherever the fight has that one: so it begins so much later, or is a little shorter.
                var (from, until) = (cue.Ticks, cue.Until);
                if (cue.Leads >= 0 && cue.Leads < hits?.Length)
                {
                    from = Math.Max(0, cue.Ticks + hits[cue.Leads].AtTick - cue.Due);
                    until = Math.Min(until, hits[cue.Leads].AtTick - from);
                }
                if (time < _since[index] + from) return;
                if (cue.Id.Layer != EffectLayer.Charge && action.Target < 0) continue;
                var (scale, lasts, way) = (cue.Id.Scale, Math.Max(1, until), cue.Id.Layer == EffectLayer.Charge ? 0 : cue.Id.Layer == EffectLayer.Travel ? .5f : 1);
                var area = Before[(int)cue.Id.Element];
                if (Keeps > 0) scale = Math.Min(scale, Small);
                if (!Asks(index, action.Target, way, area, scale, lasts) && !Asks(index, action.Target, way, area, scale = Math.Min(scale, Small), lasts)) continue;
                Start(cue, index, action.Target, _since[index] + from, lasts, true, scale);
            }
        }

        /// <summary>How strong it is beside all of this layer that are newer: on the same target, or anywhere before the hit. All of one moment are one, and share its light.</summary>
        private float ShareOf(int at, double time)
        {
            ref var run = ref _runs[at];
            var (newer, same) = (0f, 0);
            for (var i = 0; i < _runs.Length; i++)
            {
                ref var other = ref _runs[i];
                if (other.Lasts <= 0 || other.At > time || other.At < run.At || other.Id.Layer != run.Id.Layer || (run.Id.ComesWithTheHit && other.Target != run.Target)) continue;
                if (other.At == run.At) same++;
                else if (IsFirstOfItsMoment(i, run)) newer += Math.Min(1, (float)(time - other.At) / Yields);
            }
            var whole = Math.Min(ByAge.Length - 1, (int)newer);
            var next = Math.Min(ByAge.Length - 1, whole + 1);
            return (ByAge[whole] + ((ByAge[next] - ByAge[whole]) * (newer - (int)newer))) / Math.Max(1, same);
        }

        private bool IsFirstOfItsMoment(int at, in Run beside)
        {
            for (var i = 0; i < at; i++)
                if (_runs[i].Lasts > 0 && _runs[i].At == _runs[at].At && _runs[i].Id.Layer == beside.Id.Layer && (!beside.Id.ComesWithTheHit || _runs[i].Target == beside.Target)) return false;
            return true;
        }

        /// <summary>For tests: how strong each one of this layer is beside the others.</summary>
        public IEnumerable<float> Shares(EffectLayer layer)
        {
            var time = _fight.Clock.Time;
            for (var i = 0; i < _runs.Length; i++)
                if (_runs[i].Lasts > 0 && _runs[i].Id.Layer == layer && time >= _runs[i].At && time < _runs[i].At + _runs[i].Lasts) yield return ShareOf(i, time);
        }

        private void Start(EffectCue cue, int source, int target, double at, float lasts, bool isLit, float scale)
        {
            _runs[_nextRun] = new Run { Id = cue.Id, Source = source, Target = target, At = at, Lasts = lasts, Right = cue.Right, Up = cue.Up, Seed = ++_dice, IsLit = isLit, Scale = scale };
            _nextRun = (_nextRun + 1) % _runs.Length;
        }

        /// <summary>For tests: from whom to whom each one goes that is there now, and between which places.</summary>
        public IEnumerable<(int Source, int Target, float FromX, float ToX)> Places(FieldLayout layout)
        {
            var time = _fight.Clock.Time;
            foreach (var run in _runs)
                if (run.Lasts > 0 && time >= run.At && time < run.At + run.Lasts) yield return (run.Source, run.Target, PlaceOf(run, layout).X, PlaceOf(run, layout).ToX);
        }

        private EffectPlace PlaceOf(in Run run, FieldLayout layout, float size = 1)
        {
            var source = _fight.PlaceSeen(layout, _fight.Figures[run.Source]);
            var target = run.Target < 0 ? source : _fight.PlaceSeen(layout, _fight.Figures[run.Target]);
            // The pictures look to the left. Whoever looks to the right is turned round.
            return new EffectPlace(source.X, source.FeetY, source.Height, source.X + ((source.Flipped ? -run.Right : run.Right) * source.Scale), source.FeetY - (run.Up * source.Scale),
                target.X, target.FeetY, target.Height, run.Scale * size, source.Flipped ? 1 : -1);
        }

        private struct Run
        {
            public EffectId Id;
            public int Source, Target;
            public double At;
            public float Lasts, Right, Up, Scale, Wide;
            public uint Seed;
            public bool IsLit;
        }
    }

    /// <summary>Where an effect happens, in units of the canvas.</summary>
    internal readonly struct EffectPlace
    {
        public EffectPlace(float x, float feet, float high, float handX, float handY, float toX, float toFeet, float toHigh, float scale, int way)
        {
            (X, Feet, High, HandX, HandY) = (x, feet, high, handX, handY);
            (ToX, ToFeet, ToHigh, Scale, Way) = (toX, toFeet, toHigh, scale, way);
        }

        /// <summary>Who does it, and from where on him.</summary>
        public float X { get; }
        public float Feet { get; }
        public float High { get; }
        public float HandX { get; }
        public float HandY { get; }

        /// <summary>Whom it hits.</summary>
        public float ToX { get; }
        public float ToFeet { get; }
        public float ToHigh { get; }
        public float ToY => ToFeet - (ToHigh / 2);
        public float Scale { get; }

        /// <summary>1: to the right, -1: to the left.</summary>
        public int Way { get; }
    }
}
