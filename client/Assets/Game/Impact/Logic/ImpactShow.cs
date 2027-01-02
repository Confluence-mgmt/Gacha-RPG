using System;
using System.Collections.Generic;
using Game.App;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Config;
using Game.Effects;
using Game.Motion;
using Game.Sim;
using static Game.Impact.ImpactRows;
using ActionSlot = Game.Sim.ActionSlot;
using DamageType = Game.Sim.DamageType;
using Element = Game.Sim.Element;

namespace Game.Impact
{
    /// <summary>The cut-in that runs.</summary>
    public readonly struct ShownCutIn
    {
        internal ShownCutIn(int unit, ActionSlot level, float time)
        {
            IsOn = true;
            Unit = unit;
            Level = level;
            Time = time;
        }

        public bool IsOn { get; }

        /// <summary>The place in Fight.Figures.</summary>
        public int Unit { get; }
        public ActionSlot Level { get; }

        /// <summary>In seconds, since it began.</summary>
        public float Time { get; }
    }

    /// <summary>
    /// Everything that makes a fight hit hard, without Unity: it reads what happened in each tick and says what to draw and to play. It never
    /// presses anything and changes nothing in the fight; the only thing it does to it is to hold the clock while a cut-in runs (law 3, ruling R6).
    /// </summary>
    public sealed partial class ImpactShow
    {
        private const int MostWaiting = 8, MostSounds = 16;
        private const float Ms = 1000;
        /// <summary>On the way to the next battle BattleView darkens the field and BattleOverlay what lies over it: two layers that are not ours.</summary>
        private const int DarkOfTheWay = 2;
        /// <summary>For the guard: something large that comes and goes is two changes.</summary>
        private const int ComesAndGoes = 2;
        /// <summary>A light over the field falls so long at least, in seconds.</summary>
        private const double MostAlong = .1;

        // A star from this size on is asked for with its place. So much of its picture is light.
        private const int LargeStar = 260;
        private const int StarWithAMiddle = 190; // on the glass, where such a star begins with about three quarters of its size

        // A panel or a figure that is late stays at least so long.
        private const float WorthMs = 250;
        private const float StarFills = .65f;

        // Half dark and then black are one change only when they follow at once. Later a cut-in has come and gone between them.
        private const double MostOneChange = .3;
        private const string Night = "night";

        private readonly Fight _fight;
        private readonly ImpactRules _rules;
        private readonly CutInRules _lengths;
        private readonly HitShow _hits;
        private readonly FlashGuard _guard; // the one of the fight, for the words of the overlay ask it too
        private readonly EffectShow? _effects;
        private readonly bool _holds;
        private readonly int _player;
        private readonly bool[] _struck; // this one's Arts has hit already
        private readonly Called[] _waiting = new Called[MostWaiting];
        private readonly (SoundAsk Ask, double At)[] _sounds = new (SoundAsk, double)[MostSounds];
        private readonly Piece[] _field = new Piece[HitShow.Pieces], _over = new Piece[CutInShow.Pieces];
        private readonly Piece[] _fieldBefore = new Piece[HitShow.Pieces], _overBefore = new Piece[CutInShow.Pieces]; // as the glass has them
        private readonly (StrikeRules Row, int Target, Element Element)[] _bare = new (StrikeRules, int, Element)[MostSounds]; // hits of this picture without plain sparks
        private int _without;
        private readonly LightStrength _strength = new LightStrength();
        private readonly Versions _versions = new Versions();
        private Dice _dice = new Dice(0x6C8E9CF5);
        private string? _rises;
        private float _risen;
        private FieldLayout? _layout;
        private WordPlace _name, _levelWord;
        private Called _now;
        private float _ms, _from, _length, _still, _goodbye;
        private bool _isOn, _isLit, _isStill, _isAsked, _hasRushed, _hasTorn;
        private int _waits, _passes, _asked;
        private double _time, _blackUntil = double.NegativeInfinity;
        private double _shoneAt = double.NegativeInfinity, _deeperAt = double.NegativeInfinity;
        private float _dark, _aim;

        /// <summary>So much of its dark is drawn: a score sheet takes the place away, and here it stays (T-264).</summary>
        private float _drawn = 1;
        private bool _isDeeper;
        private MotionShow? _motion;
        private BodyShow? _bodies;
        private SheetCamera? _camera;
        private StruckShow? _shapes;
        private FieldView _view;
        private float _red = -1, _green, _blue; // of the dark, when a sheet says it
        private bool _hadPanel, _hadBand, _hadFigure, _hasPanel, _hasFigure, _hasBand, _isBandAsked, _isFollowed;
        private double _panelAt = double.NegativeInfinity;
        private ActionSlot _level = ActionSlot.Arts;
        private string _panel = Night;
        private readonly ShowcaseBook?[] _books; // by the place in Fight.Figures
        private Showcase? _painting; // of the cut-in that runs. Null: it has none
        private float _share = 1, _clear;
        private bool _staysFor, _isTheOneBefore; // the painting before is still on the glass: the next one takes its place as soon as the gate has room for it
        private float _late; // so long the light has kept her waiting beyond her time, in ms
        private float _cameAt; // his painting, in his own time

        /// <summary>A painting that had to wait for the one before is seen for so long, also when the next one waits already: less, and nobody knows who it was.</summary>
        private const float LeastSeenMs = 300;

        /// <summary>
        /// And so much longer a painting waits for its light, behind the one before or while the fight goes on very slowly. Then it comes whole, and its name with it: one with less light was gray, and the field shone through it (T-264). Three in a
        /// hundred have no room at all, and then their name does not come either. The fight stands no longer for it than <see cref="EndInTime"/> allows.
        /// </summary>
        private const float LongestWaitMs = 600;
        private WordPlace _nameBefore, _levelBefore;
        private (int Unit, ActionSlot Level) _onTheGlass;
        private bool _came, _stands, _goes, _isGone; // the painting has been seen, and whole, it is on its way out, and it has left before its time

        /// <param name="player">Whose phone this is, by BattleInput.PlayerSlot.</param>
        /// <param name="effects">Null: every hit has the plain sparks.</param>
        public ImpactShow(Fight fight, ImpactRules rules, CutInRules lengths, SeenCutIns seen, int player = 0, EffectShow? effects = null)
        {
            _fight = fight;
            _rules = rules;
            _lengths = lengths;
            Seen = seen;
            _player = player;
            _effects = effects;
            if (effects != null) effects.Player = player;
            _hits = new HitShow(fight, rules);
            _guard = fight.Flashes;
            _guard.Allow(rules.Flashes.PerSecond, rules.Flashes.WholePerSecond);
            _struck = new bool[fight.Figures.Count];
            (_isAhead, _isLate, _cameLate, _aheadAt, _casting) = (new bool[fight.Figures.Count], new bool[fight.Figures.Count], new bool[fight.Figures.Count], new ActionSlot[fight.Figures.Count], new Casting(fight));
            _books = new ShowcaseBook?[fight.Figures.Count];
            var isSolo = true;
            foreach (var figure in fight.Figures) isSolo &= figure.IsEnemy || figure.Unit.Setup.PlayerSlot == player;
            _holds = isSolo ? lengths.PausesSolo : lengths.PausesCoop;
            fight.Ticked += Read;
            fight.Passed += Pass;
            fight.Flies += IsFlying;
        }

        /// <summary>A light of a hit, an effect or a cut-in is on the glass, as the last picture had it. The dark behind the figures is no light.</summary>
        private bool IsFlying()
        {
            if (_isOn || (_effects != null && _effects.Under.Count + _effects.Over.Count > 0)) return true;
            for (var i = BehindTheFigures; i < _field.Length; i++)
                if (_field[i].Alpha > 0) return true;
            foreach (ref readonly var piece in _over.AsSpan())
                if (piece.Alpha > 0) return true;
            return false;
        }

        /// <summary>The score sheets of the fight, as soon as they are there: heroes who have one get their camera, their dark and dark enemies. Without: all as ever.</summary>
        public void Follow(MotionShow motion, BodyShow bodies) =>
            (_motion, _bodies, _casting.Bodies, _camera, _shapes, _hits.Hurries) = (motion, bodies, bodies, new SheetCamera(_fight, motion, bodies, _player), new StruckShow(_fight, motion) { ShadeOf = _casting.ShadeOf }, i => motion.Of(i) is { Sheet: { Ability: { } } });

        /// <summary>The paintings of this hero. A step without one, and a hero who has none, keeps the cut-in that everybody has.</summary>
        public void Hang(string unit, ShowcaseBook book)
        {
            for (var i = 0; i < _books.Length; i++)
                if (_fight.Figures[i].Id == unit && !_fight.Figures[i].IsEnemy) _books[i] = book;
        }

        public SeenCutIns Seen { get; }

        /// <summary>Spec 14.4. The player can change both in the middle of a fight.</summary>
        public bool ReducedFlashes { get; set; }
        public bool ReducedShake { get; set; }

        /// <summary>In the field, the first one lowest. The first lies behind the figures, those of the floor under them, the others over them.</summary>
        public Piece[] Field => _field;
        public const int BehindTheFigures = 2, UnderTheFigures = 6;

        /// <summary>Over the field and under every control.</summary>
        public Piece[] Over => _over;

        /// <summary>Nothing of <see cref="Over"/> may be seen below this: there the controls begin.</summary>
        public float CutInBottom => _layout?.FieldHeight ?? 0;
        public WordPlace Name => _name;
        public WordPlace LevelWord => _levelWord;
        /// <summary>Whose picture and name are on the glass. In a chain it is the one before as long as there is no room for the next one.</summary>
        public (int Unit, ActionSlot Level) OnTheGlass => _onTheGlass;

        public ShownCutIn CutIn => _isOn ? new ShownCutIn(_now.Unit, _now.Level, (_ms - _from) / Ms) : default;

        /// <summary>How far the whole field is from its place, y downward.</summary>
        public float ShakeX => _hits.ShakeX;
        public float ShakeY => _hits.ShakeY;

        /// <summary>1, or more: seen from the focus.</summary>
        public float Zoom => _view.Zoom;
        public float FocusX => (_view - Frame - Near) is { More: > .0001f } view ? view.FocusX : _hits.FocusX;
        /// <summary>Where the light of the last blow lies, also when the camera could not go along yet: the gate kept the view of the blow before.</summary>
        public float StruckX => _hits.FocusX;
        public float FocusY => (_view - Frame - Near) is { More: > .0001f } view ? view.FocusY : _hits.FocusY;

        /// <summary>Where the upper left corner of the field is on the glass, without the shake.</summary>
        public (float X, float Y) Corner => _view.OnGlass(0, 0);

        /// <summary>The dark, the rim and the soft dark of this one, by his place in Fight.Figures.</summary>
        public StruckLook LookOf(int figure) => _shapes?.Of(figure) ?? default;

        /// <summary>From whom, on whom. When the last enemy falls: from nobody (-1), on him.</summary>
        public event Action<StrikeKind, int, int>? Struck;

        /// <summary>The six layers of the elements, or null.</summary>
        internal EffectShow? Effects => _effects;

        /// <summary>Also in the middle of a hit: a phone that is unfolded, a split screen. What lies in the field stays where it belongs.</summary>
        public void Fit(FieldLayout layout)
        {
            if (_layout != null) _hits.Move(_layout, layout);
            if (_layout != null) Move(_fieldBefore, _layout, layout);
            if (_layout != null) Move(_overBefore, _layout, layout);
            _layout = layout;
            _camera?.Forget();
            _fight.Gate.Fit(layout);
            See(Near);
            (_viewBefore, _nearBefore) = (_view, Near);
            _strength.Map.Fit(layout.Width, layout.FieldHeight);
        }

        private static void Move(Piece[] pieces, FieldLayout from, FieldLayout to)
        {
            for (var i = 0; i < pieces.Length; i++) (pieces[i].X, pieces[i].Y) = to.From(from, pieces[i].X, pieces[i].Y);
        }

        /// <summary>One hit. Fights do it by themselves; this is for looking at one.</summary>
        public void Strike(StrikeKind kind, int source, int target, Element element) => Strike(kind, source, target, element, AskFor(kind, 0), default, true, Touch.Steel, 1, 0);

        /// <summary>One Arts begins. Fights do it by themselves; this is for looking at one.</summary>
        public void Call(int unit, ActionSlot level) => Call(unit, level, false);

        /// <param name="isLate">It had no time when it was called. The fight runs until his painting is there, and stands for it only shortly.</param>
        private void Call(int unit, ActionSlot level, bool isLate)
        {
            if (Seen.Mode == CutInMode.Off) return;
            if (!HasTimeFor(_waits + 1))
            {
                _isLate[unit] = true; // as soon as the fight has gone on for a moment (Latecomers)
                return;
            }
            var isMine = _fight.Figures[unit].Unit.Setup.PlayerSlot == _player;
            // My own ones come first. The names of others stand behind them, and the last of those gives way when there is no place left.
            var at = _waits;
            while (isMine && at > 0 && !_waiting[at - 1].IsMine) at--;
            if (at == MostWaiting) return;
            _waits = Math.Min(_waits + 1, MostWaiting);
            Array.Copy(_waiting, at, _waiting, at + 1, _waits - 1 - at);
            _waiting[at] = new Called { Unit = unit, Level = level, IsMine = isMine, IsWhole = isMine || !_lengths.CoopOnlyCasterSeesFull, IsLate = isLate };
            if (_holds && !isLate) _fight.Clock.Set(Hold.CutIn, true);
            // Mine begins with its Arts, whatever somebody else's name is doing.
            if (!_isOn || _goodbye > 0 || (isMine && !_now.IsMine)) Begin();
        }

        /// <summary>
        /// A finger on the field: my cut-in has been seen enough and goes at once, on the way it always goes. That of somebody else is only a name and stays.
        /// </summary>
        public void EndCutIn()
        {
            if (!_isOn || _goodbye > 0 || !_now.IsWhole || (_fight.Clock.Holds & (Hold.Player | Hold.Reading)) != 0) return;
            _length = Math.Min(_length, _hasRushed && !_isFollowed ? _ms + _rules.CutIns.Of(_now.Level).ExitMs : _ms);
            _still = 0;
        }

        /// <summary>Once for each picture, after the fight has passed its time.</summary>
        /// <param name="seconds">On a real clock.</param>
        public void Draw(float seconds)
        {
            var jumped = _passes > 1;
            _passes = 0;
            if (_layout == null || jumped)
            {
                Clear();
                return;
            }
            if (!(seconds > 0)) seconds = 0;
            _time += seconds;
            _seconds += Math.Min(seconds, FightClock.LongestFrame);
            // Together a cut-in can still run when the way to the next battle begins. That one covers the field already.
            if (_isOn && IsOnTheWay)
            {
                (_isOn, _waits, _goodbye) = (false, 0, 0);
                LetGo();
            }
            // The pause button and an open text stop a cut-in too.
            if ((_fight.Clock.Holds & (Hold.Player | Hold.Reading)) == 0) Run(Math.Min(seconds, FightClock.LongestFrame) * Ms);
            // Whoever wants no flashes sees the cut-in and nothing that shines beside it. The fight stands still, so the star of the blow before it would stay in sight.
            if (ReducedFlashes && _isOn && (_fight.Clock.Holds & Hold.CutIn) != 0) _hits.NoStars();
            ClearTheStage(seconds);
            if (_effects != null) _effects.Front = FigurePlace.FirstSorting + _casting.Behind;
            _hits.Draw(_field, _over, CutInShow.FirstShard, _time, ReducedFlashes ? _rules.Comfort.FlashBp / 10_000f : 1, ReducedShake ? _rules.Comfort.ShakeBp / 10_000f : 1, _layout);
            _camera?.Follow(seconds, ReducedShake, _layout);
            MakeRoomForHerFilm(seconds);
            See(Wanted());
            // Whoever plans his light from here on finds it where the glass is going to show it.
            if (_effects != null) _effects.Front = FigurePlace.FirstSorting + _casting.Behind;
            if (_effects != null)
            {
                var burns = WhoBurns();
                var waits = burns >= 0 && IsTheMomentOfAnother(burns);
                (_effects.Big, _effects.BigWaits) = (waits ? -1 : burns, waits);
            }
            _effects?.Draw(_time, ReducedFlashes, _layout);
            KeepApart(seconds);
            if (_isOn && _painting != null)
            {
                if (!_holds) _clear = Math.Min(_clear, OverAllHeads());
                DrawPainting(!_isGone && (_came || _length - _ms >= WorthMs));
            }
            else if (_isOn) CutInShow.Draw(_over, ref _name, ref _levelWord, _ms, _length, _now.Level, _rules.CutIns.Of(_now.Level), _now.Tint, _hasPanel ? _panel : null, _hasFigure, _hasBand, _isFollowed, _isLit, _isStill, _now.IsWhole, _layout);
            else CutInShow.Clear(_over, ref _name, ref _levelWord);
            Darken(seconds);
            // As long as the dark of a sheet is there, also when its ability is over: the rims go with it.
            _shapes?.Draw(seconds, _red >= 0 && !_isFlood && _camera is not { IsASkill: true } ? _dark : 0, ReducedFlashes);
            StayWeak(seconds);
            if (_effects is { Painted: { } })
            {
                ShowThePainted();
                _effects.Paint(_time, ReducedFlashes, _layout, _behind, _with, _before);
            }
            GoThroughTheGate();
            if (_effects is { Painted: { } })
            {
                ShowThePainted();
                _effects.Seen(_behind, _with, _before);
            }
            HideWhoIsBehind();
            GoOnWhileSheWaits();
            CountCutIn();
            Swell(seconds);
        }

        /// <summary>
        /// Alone, the fight stands still behind a cut-in. The fire of the blow before it would hang over the panel, and legs would stand under its bar: so the fire goes before the panel is there, and
        /// the figures with it (T-264). In a fight together nothing waits, and nothing goes.
        /// </summary>
        private void ClearTheStage(float seconds)
        {
            // Only for a picture that is there, or is just coming. While she still waits for her light, and in the stillness after her, the place would be empty: then the figures stand in it.
            var isComing = _ms < _rules.CutIns.Of(_now.Level).StrikeMs + ComesWithinMs && !_isGone;
            var isClear = _holds && _isOn && _now.IsWhole && (isComing || CutInShow.HasPanel(_over) || CutInShow.HasFigure(_over));
            var was = _hush;
            _hush = isClear ? CutInShow.HasPanel(_over) || _from > 0 ? 1 : Math.Min(1, _hush + (seconds / GoesIn)) : Math.Max(0, _hush - (seconds / ComesIn));
            // What was there goes for good, also behind one that was very short, and what comes after it comes whole: half of it and then all would be two lights.
            var gone = isClear ? _hush : (was > 0 && _wasClear) || (_holds && _isOn && _isBare) ? 1 : 0;
            _isBare = isClear || (_isBare && _isOn); // the clock still stands after her, and a cut that hangs in the air is no answer to anything
            _wasClear = isClear;
            _hits.Hush = gone;
            if (_effects != null) _effects.Hush = gone;
        }

        /// <summary>
        /// Who stands behind a panel is gone as long as it covers, and there again, whole, in the picture in which it does not: so it is asked when this picture is laid and the gate has let it through. Asked before, it saw the
        /// panel of the picture before, and then they faded in: after each cut-in the field was empty for .07 s. That of a trueArts covers the whole field by itself, and its edge uncovers them again.
        /// </summary>
        private void HideWhoIsBehind()
        {
            var isCovered = _holds && _isOn && _now.IsWhole && _now.Level != ActionSlot.TrueArts && CutInShow.HasPanel(_over) && !CutInShow.IsPanelLeaving(_over) && CutInShow.IsPanelOpen(_over, _now.Level);
            for (var i = 0; i < _fight.Figures.Count; i++) _fight.Figures[i].Veil = isCovered ? 1 : 0;
        }

        /// <summary>
        /// The fight stands still for a painting and not for the light that she still waits for: nothing would say why. It goes on very slowly until the picture in which she and her name are there together.
        /// Where the one before her is still on the glass, it is he for whom it stands.
        /// </summary>
        private void GoOnWhileSheWaits()
        {
            var waits = _holds && _isOn && !_now.IsLate && _painting != null && _hasRushed && !_came && !_isGone && !_isTheOneBefore;
            _fight.Clock.Breath = waits ? WaitsAt : 1;
            if (waits) LetGo(); // in each picture, for whoever is called meanwhile stops the clock again
            else if (_isWaitedFor && _isOn && _came) _fight.Clock.Set(Hold.CutIn, true);
            _isWaitedFor = waits;
        }

        private bool _isWaitedFor;
        /// <summary>So fast the fight goes while she waits: it breathes and does not stand, and makes next to no light, or she would wait for ever. At a fifth, six of 37 of a team with Auto had no painting.</summary>
        private const float WaitsAt = .125f;

        // In seconds on a real clock.
        private const float GoesIn = .07f, ComesIn = .1f;
        private const float ComesWithinMs = 50;
        private float _hush;
        private bool _wasClear, _isBare;

        // For the painted fire: what lies behind it, in the same place and before it, as the gate sees it.
        /// <summary>What lies on the glass behind the painted fire and before it, as the last gate has it.</summary>
        public LightMap Behind => _behind;
        public LightMap Before => _before;

        private readonly LightMap _behind = new LightMap(), _with = new LightMap(), _before = new LightMap();

        private void ShowThePainted()
        {
            Empty(_behind, _view);
            Empty(_with, _view);
            Empty(_before, default);
            Lay(_behind, LightSheet.Dark);
            Lay(_behind, LightSheet.Element);
            _effects!.Shine(_behind, _layout!);
            Lay(_behind, LightSheet.Struck);
            Lay(_with, LightSheet.Target);
            Lay(_before, LightSheet.CutIn);

            void Empty(LightMap map, in FieldView view)
            {
                map.Clear();
                map.Fit(_layout!.Width, _layout.FieldHeight);
                map.See(view);
            }
        }

        /// <summary>The next sound whose time has come. False: none, or it is quiet.</summary>
        public bool TakeSound(out SoundAsk sound)
        {
            for (var i = 0; i < _asked && !IsQuiet; i++)
            {
                if (_sounds[i].At > _time) continue;
                sound = _sounds[i].Ask;
                _sounds[i] = _sounds[--_asked];
                return true;
            }
            sound = default;
            return false;
        }

        /// <summary>The scene goes: whatever it holds is let go.</summary>
        public void Stop()
        {
            _fight.Ticked -= Read;
            _fight.Passed -= Pass;
            _fight.Flies -= IsFlying;
            Clear();
            // Nobody draws any more, so nothing can stay.
            for (var i = 0; i < _field.Length; i++) _field[i].Alpha = _fieldBefore[i].Alpha = 0;
            for (var i = 0; i < _over.Length; i++) _over[i].Alpha = _overBefore[i].Alpha = 0;
            _effects?.Clear();
            foreach (var sheet in Ours) _fight.Gate.Drop(sheet);
            See(Near); // whoever fits the names to it stays
        }

        private void Pass()
        {
            _passes++;
            _hits.Pass();
            // The pause and an open text stop whoever is on his way too.
            if (_layout != null && (_fight.Clock.Holds & (Hold.Player | Hold.Reading)) == 0) _casting.Pass(_seconds, _layout);
            _seconds = 0;
        }

        private void Read()
        {
            // Two times passed and nobody drew: a test or a jump. A cut-in would only hold it up.
            if (_passes > 1 || _layout == null) return;
            var events = _fight.Events;
            int strongest = -1, blow = -1;
            var screen = 0f;
            for (var i = 0; i < events.Count; i++)
            {
                if (!(KindOf(events[i]) is { } kind)) continue;
                strongest = Math.Max(strongest, (int)kind);
                if (kind != StrikeKind.Last) blow = Math.Max(blow, (int)kind);
                if (Brings(events[i]).Screen) screen = EffectShow.ScreenSeconds;
            }
            // All hits of one tick are one flash and one sound, those of the strongest. The end of a fight shines round the field, and there alone.
            if (strongest == (int)StrikeKind.Last) screen = 0;
            var light = strongest >= 0 ? AskFor((StrikeKind)strongest, screen) : default;
            // No room for that: then the blow that ended it shines as any other.
            if (strongest == (int)StrikeKind.Last && blow >= 0 && !light.Everywhere) light = AskFor((StrikeKind)blow, 0);
            var isWhole = light.Everywhere && screen > 0; // the light of an element over the field, instead of the white one
            var isLarge = light.Everywhere;
            if (isWhole) light.Everywhere = false;
            var fallen = -1;
            var lastBlow = Element.Neutral;
            for (var i = 0; i < events.Count; i++)
            {
                var what = events[i];
                if (what.Type == BattleEventType.Hit && what.Source >= 0 && !_fight.Figures[what.Source].IsEnemy) lastBlow = (Element)what.Kind;
                if (what.Type == BattleEventType.UnitDied) fallen = what.Target;
                if (what.Type == BattleEventType.ActionStarted && what.Source >= 0 && IsArts((ActionSlot)what.Kind) && !_fight.Figures[what.Source].IsEnemy && !WasCalled(what.Source)) Call(what.Source, (ActionSlot)what.Kind);
                if (what.Type == BattleEventType.Hit) Climaxes(what);
                if (!(KindOf(what) is { } kind)) continue;
                var isAll = kind == StrikeKind.Last;
                var brings = Brings(what);
                var isRefused = false;
                if (_effects != null) _effects.HasOwnFilm = what.Source >= 0 && _motion?.Of(what.Source) is { Sheet: { Ability: { } } };
                if (_effects != null) _effects.Keeps = kind < StrikeKind.Arts && TheHeaviestComes(1, what.Source) ? RoomForTheHeaviest : 0;
                // Where too much changed already, there is no effect, and the hit has what a plain one has.
                if ((brings.OnTarget || brings.Floor || brings.Screen) && !_effects!.Hit(what.Source, what.Target, SlotOf(what).Slot, what.HitIndex, light.OnTarget, isLarge, isWhole && brings.Screen, _time, SlotOf(what).Weight)) isRefused = true;
                // A plain hit has a few pieces of its element in place of the plain sparks.
                var flies = (brings.OnTarget && !isRefused) || (_effects != null && what.Type == BattleEventType.Hit && _effects.Spray(what.Source, what.Target, (Element)what.Kind, light.OnTarget));
                if (what.Type == BattleEventType.Hit && _motion?.Of(what.Source) is { Sheet: { Ability: { } } } play)
                {
                    _shapes!.Strike(what.Target, SlotOf(what).IsHeaviest, _effects is { Painted: { } }, UntilTheNext(play, what.HitIndex));
                    if (SlotOf(what).IsHeaviest) _camera!.Strike(what.Source, what.Target);
                }
                // Whoever else of us strikes him is answered too, a plain blow more softly.
                else if (what.Type == BattleEventType.Hit && what.Source >= 0 && !_fight.Figures[what.Source].IsEnemy)
                    _shapes?.Strike(what.Target, SlotOf(what) is { IsHeaviest: true, Slot: var slot } && IsArts(slot), strength: IsArts(SlotOf(what).Slot) ? 1 : SlotOf(what).Slot == ActionSlot.Basic ? StruckShow.ByABasic : StruckShow.ByASkill,
                        rim: ShowcaseShow.LightOf(TintOf(_fight.Figures[what.Source].Unit.Config.Element)));
                Strike(kind, isAll ? -1 : what.Source, isAll ? fallen : what.Target, what.Type == BattleEventType.Hit ? (Element)what.Kind : isAll ? lastBlow : Element.Neutral, light, (brings.OnTarget, brings.Floor, flies), (int)kind == strongest,
                    TouchOf(what), what.Type == BattleEventType.Hit ? SlotOf(what).Weight : 1, what.Type == BattleEventType.Hit ? what.HitIndex : 0);
                if ((int)kind == strongest) strongest = -1;
                if (isWhole && brings.Screen) _shoneAt = _time;
            }
            if (_effects != null) _effects.Keeps = TheHeaviestComes(1) ? RoomForTheHeaviest : 0; // for what is gathered in the next pictures
        }

        /// <summary>The plain star of a hit covers as much as an effect does.</summary>
        private bool HasRoomForAStar(StrikeRules row, int target)
        {
            if (target < 0 || row.FlashSize < LargeStar) return true;
            var place = _fight.PlaceSeen(_layout!, _fight.Figures[target]);
            var size = row.FlashSize * StarFills;
            return _guard.AskHere(LightBox.Around(place.X, place.FeetY - (place.Height / 2), size, size), row.FlashMs / Ms);
        }

        private (bool OnTarget, bool Floor, bool Screen) Brings(in BattleEvent what) =>
            _effects == null || _layout == null || what.Type != BattleEventType.Hit ? default : _effects.Of(what.Source, SlotOf(what).Slot, what.HitIndex);

        /// <summary>Of which ability, how heavy it is beside the heaviest blow of it, and whether it is that one: of equals the last.</summary>
        private (ActionSlot Slot, float Weight, bool IsHeaviest) SlotOf(in BattleEvent hit)
        {
            foreach (var action in _fight.Figures[hit.Source].Unit.Config.Actions)
            {
                if (action.Id != hit.ActionId) continue;
                var heaviest = HeaviestOf(action);
                var most = hit.HitIndex < action.Hits.Length ? action.Hits[heaviest].RateBp : 0;
                return (action.Slot, most > 0 ? action.Hits[hit.HitIndex].RateBp / (float)most : 1, hit.HitIndex == heaviest);
            }
            return (ActionSlot.Basic, 1, false);
        }

        private StrikeKind? KindOf(in BattleEvent what)
        {
            if (what.Type == BattleEventType.Broken) return StrikeKind.Break;
            if (what.Type == BattleEventType.BattleEnded) return (BattleOutcome)what.Kind == BattleOutcome.Victory ? StrikeKind.Last : (StrikeKind?)null;
            if (what.Type != BattleEventType.Hit || what.Source < 0 || what.Target < 0 || (what.Flags & (HitFlags.Missed | HitFlags.Immune)) != 0) return null;
            var (slot, _, isHeaviest) = SlotOf(what);
            if (isHeaviest && (IsArts(slot) || slot == ActionSlot.BossAttack)) return StrikeKind.Arts;
            return (what.Flags & HitFlags.Critical) != 0 ? StrikeKind.Critical : slot == ActionSlot.Basic ? StrikeKind.Basic : StrikeKind.Skill;
        }

        /// <summary>What the guard allows for a hit: light on the target, and light over the whole field. The second one leaves room for a cut-in that comes.</summary>
        /// <param name="longer">Its light over the field lasts at least so many seconds.</param>
        private (bool OnTarget, bool Everywhere) AskFor(StrikeKind kind, float longer)
        {
            var row = _rules.Strikes.Of(kind);
            if (row.FlashMs == 0) return default;
            if (!ReducedFlashes && row.ScreenBp + row.EdgeBp > 0 && _guard.AskWhole(Math.Max(row.FlashMs / Ms, longer), 1)) return (true, true);
            if ((kind == StrikeKind.Basic || kind == StrikeKind.Skill || kind == StrikeKind.Critical) && TheHeaviestComes(HeaviestAlone)) return default;
            return (row.FlashSize > 0 && _guard.Ask(kind == StrikeKind.Basic ? _rules.Flashes.BasicMost : kind == StrikeKind.Skill || kind == StrikeKind.Critical ? _rules.Flashes.SkillMost : _rules.Flashes.PerSecond), false);
        }

        /// <summary>
        /// Within so many seconds somebody of the party strikes the heaviest blow of his Arts. Whatever is lighter leaves him room for the light over the field,
        /// and just before him it comes softly: a core may burn only so often (LightLimits.CoreRests), and he shall have it.
        /// </summary>
        /// <param name="but">His own do not count: the blows before his heaviest one belong to it.</param>
        private bool TheHeaviestComes(float within, int but = -1)
        {
            var figures = _fight.Figures;
            for (var i = 0; i < figures.Count && !figures[i].IsEnemy; i++)
            {
                if (i != but && TicksToTheHeaviest(figures[i].Unit) is { } left && left > 0 && left <= within * SimInfo.TicksPerSecond * _fight.Clock.Speed) return true;
            }
            return false;
        }

        /// <summary>Until the heaviest blow of the Arts that it performs. Null: it performs none. Not above zero: it has struck.</summary>
        private int? TicksToTheHeaviest(UnitState unit)
        {
            var action = unit.Action;
            if (action.Phase != ActionPhase.Performing || !IsArts(action.Slot)) return null;
            foreach (var config in unit.Config.Actions)
                if (config.Slot == action.Slot && config.Hits.Length > 0) return config.Hits[HeaviestOf(config)].AtTick - (_fight.State.Tick - action.StartTick);
            return null;
        }

        /// <summary>In seconds: when the same one strikes him again. Never: none.</summary>
        private static float UntilTheNext(SheetPlay play, int hit)
        {
            var hits = play.Sheet.Hits;
            return hit >= 0 && hit + 1 < hits.Length ? (float)(hits[hit + 1] - hits[hit]) : float.PositiveInfinity;
        }

        // In seconds: what a core burns, and then the rest before the next one.
        private const float HeaviestAlone = LightLimits.CoreSeconds + LightLimits.CoreRests;

        /// <summary>Its hit with the most power, and of equals the last.</summary>
        private static int HeaviestOf(ActionConfig action)
        {
            var heaviest = 0;
            for (var i = 1; i < action.Hits.Length; i++)
                if (action.Hits[i].RateBp >= action.Hits[heaviest].RateBp) heaviest = i;
            return heaviest;
        }

        // It comes and goes, and a cut-in after it still has room, as for each light over the field.
        private const int RoomForTheHeaviest = ComesAndGoes + 1;

        private void Strike(StrikeKind kind, int source, int target, Element element, (bool OnTarget, bool Everywhere) light, (bool OnTarget, bool Floor, bool Sparks) has, bool sounds, Touch touch, float weight, int inARow)
        {
            var row = _rules.Strikes.Of(kind);
            Struck?.Invoke(kind, source, target);
            if (_layout == null) return;
            _hits.Strike(kind, row, source, target, element, light.OnTarget && !has.OnTarget && (light.Everywhere || HasRoomForAStar(row, target)), light.Everywhere, !has.Sparks, !has.Floor, _time, _layout);
            // This light was asked for, so whatever is there may be bright again together with it.
            if (light.OnTarget || light.Everywhere)
            {
                for (var i = 0; i < _may.Length; i++) _may[i] = 1;
                _strength.Struck();
            }
            if (has.Sparks && target >= 0 && _without < _bare.Length) _bare[_without++] = (row, target, element);
            if (source >= 0 && !_fight.Figures[source].IsEnemy && IsArts(_fight.Figures[source].Unit.Action.Slot))
            {
                _struck[source] = true;
                if (!HasOwnDark(source) && target >= 0) Color(element);
            }
            if (light.Everywhere && kind != StrikeKind.Last) _shoneAt = _time;
            if (row.DarkMs > 0 && !HasOwnDark(source)) _blackUntil = _fight.Clock.Time + (row.DarkMs / Ms * SimInfo.TicksPerSecond);
            if (!sounds) return;
            if (IsQuiet && kind < StrikeKind.Break) return; // the Break has the ear for itself
            if (row.QuietMs > 0) DropOut(row.QuietMs / Ms);
            // The light blows of a series are softer and climb, so that the ear hears where they lead. The heavy one is alone and stays as it was made.
            var isLight = kind < StrikeKind.Arts;
            Ask(kind switch { StrikeKind.Basic => Sound.Basic, StrikeKind.Skill => Sound.Skill, StrikeKind.Critical => Sound.Critical, StrikeKind.Arts => Sound.Arts, StrikeKind.Break => Sound.Break, _ => Sound.Victory },
                row.QuietMs / Ms, isLight ? LightestBlow + ((1 - LightestBlow) * Math.Min(1, weight)) : 1, element, touch, isLight ? 1 + Math.Min(MostClimb, Climb * inARow) : 1, SideOf(target));
            if (row.QuietMs > 0) QuietUntil = _time + (row.QuietMs / Ms);
        }

        private const float LightestBlow = .6f, Climb = .012f, MostClimb = .1f, Softer = .16f, ToTheSide = .35f;

        private void Ask(Sound sound, float after, float loud, Element element = Element.Neutral, Touch touch = Touch.Steel, float pitch = 1, float side = 0)
        {
            if (_asked == MostSounds) return;
            var away = _rules.Sound.PitchBp / 10_000f;
            var family = BlowSounds.FamilyOf(sound, element, touch);
            var version = _versions.Next(BlowSounds.NumberOf(family), BlowSounds.CountOf(family), _dice.Next());
            _sounds[_asked++] = (new SoundAsk(sound, family, version, pitch * _dice.Between(1 - away, 1 + away), loud * (1 - (Softer * _dice.Next() * (sound is Sound.Arts or Sound.Break ? 0 : 1))) * _rules.Sound.LoudBp / 10_000f, side), _time + after);
        }

        /// <summary>A little to where it happens.</summary>
        private float SideOf(int target) => target < 0 || _layout == null ? 0 : ToTheSide * Math.Max(-1, Math.Min(1, (2 * _fight.PlaceSeen(_layout, _fight.Figures[target]).X / _layout.Width) - 1));

        private Touch TouchOf(in BattleEvent what)
        {
            if (what.Type != BattleEventType.Hit || what.Source < 0) return Touch.Steel;
            if (_fight.Figures[what.Source].IsEnemy) return Touch.Body;
            foreach (var action in _fight.Figures[what.Source].Unit.Config.Actions)
                if (action.Id == what.ActionId) return action.DamageType == DamageType.Magic ? Touch.Magic : Touch.Steel;
            return Touch.Steel;
        }

        /// <summary>What swells before a heavy blow, as it is in this picture.</summary>
        public Rise Rise { get; private set; }

        // So many seconds it needs to come when it begins late, and to go when the fight is held.
        private const float SwellsIn = .15f;

        /// <summary>By how near the blow is, so a pause, a cut-in of somebody else or another speed moves it along.</summary>
        private void Swell(float seconds)
        {
            var (left, element) = UntilTheHeavyBlow();
            if (left <= BlowSounds.HushSeconds)
            {
                // Held here it is only silent, and nobody else has to be.
                (_risen, _rises) = (0, null);
                Rise = new Rise(BlowSounds.RiseOf(element), 0, 1, !_fight.Clock.IsHeld);
                return;
            }
            var near = Math.Max(0, 1 - (left / BlowSounds.RiseSeconds));
            // Another hero is nearer now: what swelled for the first one goes down, and only then his begins.
            var its = near > 0 ? BlowSounds.RiseOf(element) : null;
            if (_risen <= 0) _rises = its;
            var wanted = _rises == its && !_fight.Clock.IsHeld ? near * near : 0;
            _risen = wanted > _risen ? Math.Min(wanted, _risen + (seconds / SwellsIn)) : Math.Max(wanted, _risen - (seconds / SwellsIn));
            Rise = new Rise(_rises!, _risen * _rules.Sound.LoudBp / 10_000f, .8f + (.5f * near), false);
        }

        /// <summary>Of our party, whoever strikes his first. In seconds on a real clock, as long as nothing holds the fight.</summary>
        private (float Seconds, Element Element) UntilTheHeavyBlow()
        {
            var (least, element) = (float.PositiveInfinity, Element.Neutral);
            var figures = _fight.Figures;
            for (var i = 0; i < figures.Count && !figures[i].IsEnemy; i++)
            {
                if (TicksToTheHeaviest(figures[i].Unit) is not { } ticks || ticks <= 0) continue;
                // Between the blows of several Arts the fight runs slower (Casting.PaceNow): the next one is as far away as the player waits for it, not as few ticks.
                var seconds = (ticks - _fight.Clock.Blend) / (SimInfo.TicksPerSecond * _fight.Clock.Speed * Math.Max(.01f, _fight.Pace));
                if (seconds < least) (least, element) = (seconds, figures[i].Unit.Config.Element);
            }
            return (least, element);
        }

        /// <summary>For a moment there is no sound at all. What begins a cut-in is only late: it says who comes.</summary>
        private void DropOut(float seconds)
        {
            var stays = 0;
            for (var i = 0; i < _asked; i++)
                if (_sounds[i].Ask.Sound == Sound.CutIn) _sounds[stays++] = (_sounds[i].Ask, Math.Max(_sounds[i].At, _time + seconds));
            _asked = stays;
        }

        private double QuietUntil { get; set; } = double.NegativeInfinity;

        /// <summary>All other sounds have dropped out for a moment.</summary>
        public bool IsQuiet => _time < QuietUntil;

        // ---- Cut-ins

        private void Begin()
        {
            var follows = _isOn;
            if (follows) WasHeSeen();
            _now = _waiting[0];
            if (_isWaitedFor && !_now.IsLate) _fight.Clock.Set(Hold.CutIn, true); // the one before him never got his light
            _isWaitedFor = false;
            Array.Copy(_waiting, 1, _waiting, 0, --_waits);
            var figure = _fight.Figures[_now.Unit];
            var steps = _rules.CutIns.Of(_now.Level);
            var isShort = Seen.Mode == CutInMode.Short;
            if (_now.IsWhole && Seen.Count(figure.Id, _now.Level) > _rules.CutIns.HalfAfter) isShort |= Seen.HalfAfterTen;
            _stoodAtFirst = _stood;
            var share = isShort ? _rules.CutIns.ShortBp / 10_000f : 1;
            _now.Tint = TintOf(figure.Unit.Config.Element);
            var isThere = follows && _painting != null && CutInShow.HasFigure(_over);
            _painting = _now.IsWhole ? PaintingOf(_now) : null;
            _staysFor = isThere && _painting != null;
            (_came, _stands, _goes, _isGone, _late) = (false, false, false, false, 0);
            (_share, _clear) = (share, _painting != null && !_holds ? OverAllHeads() : 0);
            _chain = follows ? _chain + 1 : 1;
            (_isOn, _ms, _goodbye, _length, _still) = (true, 0, 0, _lengths.Of(_now.Level) * share, _chain > 1 ? Math.Max(ChainStill, steps.StillMs) : steps.StillMs * share);
            // One that follows another begins with its figure, else the field would blink between the two.
            if (follows) (_ms, _from, _length) = (steps.StrikeMs, steps.StrikeMs, _length + steps.StrikeMs);
            else _from = 0;
            _isFollowed = false;
            if (!follows) (_hasPanel, _hasFigure, _waited) = (false, false, 0);
            if (!follows) (_hasBand, _isBandAsked) = (false, false);
            (_isLit, _isStill, _isAsked, _hasRushed, _hasTorn) = (false, false, !_now.IsWhole, !_now.IsWhole, !_now.IsWhole);
            Ask(Sound.CutIn, 0, !_now.IsWhole ? .4f : follows ? .6f : 1); // one after the other: the first one has said it
            if (follows) Arrive(steps);
        }

        /// <summary>A step that is not painted yet has the picture of the Arts, on the field and with the name of its own step: never the gray stand-in (R120). Her own comes with "true" and "super" in showcase.json.</summary>
        private Showcase? PaintingOf(Called call) => _books[call.Unit]?.Of(call.Level) ?? _books[call.Unit]?.Of(ActionSlot.Arts);

        private void Run(float ms)
        {
            Stands(ms);
            Latecomers();
            if (!_isOn) return;
            if (_goodbye > 0)
            {
                // The one that waits begins with the next tick. Until then this picture stays.
                _goodbye -= ms;
                if (_goodbye <= 0) _isOn = false;
                return;
            }
            var steps = _rules.CutIns.Of(_now.Level);
            _ms += ms;
            // Nobody has seen her yet, for the light of the second before her has no room for her. She waits for it with the fight standing still, and not behind a name that goes before she came.
            if (_painting != null && _hasRushed && !_came && !_isGone && _length - _ms < WorthMs + ms && _late < LongestWaitMs)
            {
                _late += ms;
                _length += ms;
            }
            EndInTime(steps);
            Arrive(steps);
            ComeLate(steps);
            // The band of its name, as soon as there is room for it.
            if (!_isBandAsked && _ms >= steps.StrikeMs / 2f) (_isBandAsked, _hasBand) = (true, _hasPanel || _guard.HasRoom(CutInShow.BandOf(_layout!), ComesAndGoes));
            if (!_isAsked && steps.FlashMs > 0 && _ms >= steps.FlashAtMs)
            {
                _isAsked = true;
                // Its panel is still to come, or it is there and still has to go. A painting that waits needs this light for itself, or it could not come for so long.
                _isLit = !ReducedFlashes && _painting == null && !(_waits > 0 && PaintingOf(_waiting[0]) != null) && (_hasPanel || !_hasRushed) && _ms < steps.FlashAtMs + steps.FlashMs && _guard.AskWhole(steps.FlashMs / Ms, _hasPanel || _hasRushed ? 0 : ComesAndGoes);
            }
            // Nobody else cuts my own one short.
            var isWaiting = (_waits > 0 && (_waiting[0].IsMine || !_now.IsMine)) || ArtsArePressed();
            if (isWaiting && _ms - _from >= _rules.CutIns.WaitingStopMs && (HasBeenSeen || (IsItsTimeOver(ms) && (!_came || _ms - _cameAt >= KnownAfterMs))))
            {
                if (_waits > 0)
                {
                    Begin();
                    return;
                }
                WasHeSeen();
                _goodbye = _ms < _length ? _rules.CutIns.HandOverMs : 0;
                _isOn = _goodbye > 0;
                LetGo();
                return;
            }
            // Whoever waits comes with the end of this one, so its picture stays until then. To fade and be there again would be one more flash.
            if (_ms < _length - steps.ExitMs) _isFollowed = _waits > 0;
            if (!_hasTorn && _ms >= _length - steps.ExitMs)
            {
                _hasTorn = true;
                Ask(Sound.Tear, 0, .6f);
            }
            if (_ms < _length + (_holds && !_isFollowed ? Breath : 0)) return;
            // Whom it waited for may have been dropped since: then nobody comes, and it would stand there for ever.
            _isOn = _isFollowed && _waits > 0;
            if (!_isOn) WasHeSeen();
            if (_waits > 0) Begin();
            else LetGo();
        }

        private bool HasBeenSeen => _painting == null || (_came ? _ms - _cameAt >= LeastSeenMs : _ms - _from >= _rules.CutIns.WaitingStopMs + LongestWaitMs);

        private void Arrive(CutInSteps steps)
        {
            if (_hasRushed || _ms < steps.StrikeMs) return;
            _hasRushed = true;
            Ask(Sound.Rush, 0, .7f);
            // It comes and goes. One that follows another at once changes the whole picture once more: the figure goes pale and gets its colors.
            // When there was too much of that already, the figure only stands there, on the panel of the one before.
            var follows = _hadPanel && _hasPanel;
            // Half a panel that gets a whole one is new light too, and so is one that has faded already.
            var isLeaving = follows && (CutInShow.IsPanelLeaving(_over) || (_level == ActionSlot.Arts) != (_now.Level == ActionSlot.Arts));
            var figure = FigureOf(_now.Level);
            // The figure comes pale and gets its colors, which is one change. In the place of another one it is two.
            _isStill = !_guard.HasRoom(figure, follows ? 2 : 1, follows && !isLeaving ? 1 : ComesAndGoes);
            // A painting that comes in one color, close and then wide changes more than that. Without room for it, it stands there at once as well, on its panel.
            var hasWays = _guard.HasRoom(figure, _now.Level == ActionSlot.Arts ? 1 : 2, follows ? 1 : ComesAndGoes);
            if (_painting != null)
            {
                // She never stands in the bare field. Whether there is room for her now, the gate says in each picture (ComesWithLess).
                (_hasPanel, _hasFigure, _hasBand, _panelAt) = (true, true, true, _time);
                _isStill = !hasWays;
                _guard.Change(figure);
                _panel = !ReducedFlashes && _guard.Ask() ? _now.Tint : Night;
                return;
            }
            if (follows && !(isLeaving && _isStill))
            {
                if (_isStill) return;
                _guard.Change();
                if (isLeaving) _guard.Change(); // it went a part of its way already
            }
            else
            {
                // No room for a panel at all: the figure stands in the field, or only the name is there.
                _hasPanel = !_isStill;
                _hasFigure = _hasPanel || _guard.HasRoom(figure, ComesAndGoes);
                if (!_hasPanel) return;
                _panelAt = _time;
            }
            _hasBand = true;
            if (follows) _guard.Change(figure);
            _guard.Change(figure, (_rules.CutIns.Of(_now.Level).ColorMs - _rules.CutIns.Of(_now.Level).StrikeMs) / Ms);
            _panel = !ReducedFlashes && _guard.Ask() ? _now.Tint : Night;
        }

        /// <summary>What had no room when it should have come, comes as soon as there is some, if it can still stay long enough to be seen.</summary>
        private void ComeLate(CutInSteps steps)
        {
            if (!_hasRushed || !_now.IsWhole || _hasPanel || _length - steps.ExitMs - _ms < WorthMs) return;
            var figure = FigureOf(_now.Level);
            if (_guard.HasRoom(figure, _hasFigure ? 0 : 1, ComesAndGoes))
            {
                if (!_hasFigure) _guard.Change(figure);
                (_hasPanel, _hasFigure, _hasBand, _panelAt) = (true, true, true, _time);
                _panel = !ReducedFlashes && _guard.Ask() ? _now.Tint : Night;
            }
            else if (!_hasFigure) _hasFigure = _guard.HasRoom(figure, ComesAndGoes);
        }

        /// <summary>Where the cut-in that runs, or that has just gone, covers the field.</summary>
        private LightBox FigureOf(ActionSlot level) =>
            _painting != null ? ShowcaseShow.PlaceOf(level, _holds ? (float?)null : _clear, _layout!) : CutInShow.FigureOf(level, _layout!);

        /// <summary>Above this nobody stands and no number of a hit flies. In a fight together a painting stays there.</summary>
        private float OverAllHeads()
        {
            var highest = _layout!.FieldHeight;
            var figures = _fight.Figures;
            for (var i = 0; i < figures.Count; i++) // a foreach over a list behind an interface makes garbage in each picture
                if (figures[i].Unit.Present && figures[i].Unit.Alive) highest = Math.Min(highest, _fight.PlaceOnGlass(_layout, figures[i]).HeadY);
            return highest - NumbersOverHeads;
        }

        // The first row of them (Numbers in BattleOverlay): 82 over the head, and half of a line.
        private const float NumbersOverHeads = 120;

        private void LetGo()
        {
            if (_holds) _fight.Clock.Set(Hold.CutIn, false);
        }

        /// <summary>A finger has called one while the clock was held.</summary>
        private bool ArtsArePressed()
        {
            if (!_holds) return false;
            var pressed = _fight.Waiting;
            for (var i = 0; i < pressed.Count; i++)
                if (pressed[i].Action == InputAction.Arts || pressed[i].Action == InputAction.TrueArts || pressed[i].Action == InputAction.SuperArts) return true;
            return false;
        }

        // ---- The place behind the figures, and the limit of layers

        /// <summary>Half dark while an Arts of the party works, black from its first hit on, and light again when it is over.</summary>
        private void Darken(float seconds)
        {
            var rules = _rules.Dark;
            float wanted = 0;
            var isSheet = _camera is { IsDarkening: true };
            var figures = _fight.Figures;
            for (var i = 0; i < figures.Count && !figures[i].IsEnemy; i++)
            {
                var action = figures[i].Unit.Action;
                var works = action.Phase != ActionPhase.None && IsArts(action.Slot) && figures[i].Unit.Alive && !_fight.IsOver;
                // On the way to the next battle no tick comes, so an Arts that ended the last one is never over there: it has struck long ago.
                _struck[i] &= works && _fight.Moment.Kind != MomentKind.Between;
                if (works && !isSheet && !HasOwnDark(i)) wanted = Math.Max(wanted, _struck[i] ? rules.StrikeBp : rules.ArtsBp);
            }
            // His cut-in runs, so his Arts comes next: the field gets dark together with the panel, and not in a second step after it.
            if (!isSheet && _isOn && _now.IsWhole && _hasPanel && !_fight.IsOver) wanted = Math.Max(wanted, rules.ArtsBp);
            if (!isSheet && (_fight.Clock.Time < _blackUntil || IsFlooded)) wanted = Math.Max(wanted, rules.StrikeBp);
            // The way to the next battle gets dark by itself in a moment. A dark of ours that came now would only blink before it.
            if (_fight.Moment.Kind == MomentKind.Between) wanted = 0;
            if (ReducedFlashes) wanted = Math.Min(wanted, rules.ArtsBp); // no jump to black and back
            if (IsFlooded || _isFlood) wanted = Math.Min(wanted, FloodCovers * 10_000); // one dark from his first blow to his last: each step of it would be a turn of the whole field
            if (isSheet) DarkenByTheSheet(seconds);
            else
            {
                Aim(wanted / 10_000);
                var isFaster = _aim > _dark || _isOn;
                var step = seconds * Ms / Math.Max(1, isFaster ? rules.InMs : rules.OutMs);
                _dark = _aim > _dark ? Math.Min(_aim, _dark + step) : Math.Max(_aim, _dark - step);
                Flood(seconds);
                if (_dark == 0) (_red, _green, _blue, _isFlood) = (-1, 0, 0, false);
            }
            if (_dark > 0 && IsOnTheWay)
            {
                // That dark takes the place of this one.
                _guard.Change();
                _dark = _aim = 0;
            }
            var drawn = ReducedFlashes ? _dark == 0 || wanted > 0 || isSheet ? 1 : _drawn : isSheet ? SheetCovers : IsFlooded || _isFlood ? FloodIsDrawn / Math.Max(_dark, FloodIsDrawn) : _dark == 0 || wanted > 0 ? PlainCovers : _drawn; // also where the dark was deeper before, and has no room to get lighter yet
            _drawn = _dark == 0 ? drawn : drawn > _drawn ? Math.Min(drawn, _drawn + (seconds / SheetDarkIn)) : Math.Max(drawn, _drawn - (seconds / SheetDarkIn));
            var layout = _layout!;
            HitShow.Put(ref _field[0], ImpactPicture.Square, layout.Width / 2, (layout.FieldHeight + FieldLayout.GoesOnBelow - FieldLayout.GoesOnAbove) / 2, layout.Width + (2 * FieldLayout.GoesOnBeside),
                layout.FieldHeight + FieldLayout.GoesOnBelow + FieldLayout.GoesOnAbove, 0, _dark * _drawn, Night);
            TintThePlain(seconds);
            if (_red >= 0)
            {
                _field[0].Shade = FilmColor.ShadeOf(_red, _green, _blue);
                if (_camera is { IsRushing: true } && !ReducedFlashes) (_field[0].Picture, _field[0].Shade) = (ImpactPicture.Rush, FilmColor.ShadeOf(Lines(_red), Lines(_green), Lines(_blue)));
            }

            GlowOfTheCaster(layout);

            // The same light on the whole: the lines are darker than a plain field, so their color is brighter.
            static float Lines(float film) => BodyLight.Film(Part(BodyLight.Light(film) / Painter.RushMean));

            // The limit itself, whatever stands above: the cut-in first, then the dark, then light.
            var room = _rules.Flashes.ScreenLayers - (IsOnTheWay ? DarkOfTheWay : 0) - CutInShow.Covering(_over);
            if (_dark > 0 && room-- <= 0) _field[0].Alpha = _field[HitShow.CasterAt].Alpha = 0;
            if (room > 0) return;
            if (HitShow.HasLight(_field)) _hits.NoLight(_field);
            if (_effects is { HasScreen: true }) _effects.NoScreen();
        }

        /// <summary>
        /// The dark and the flood of a score sheet, in one color. The guard is asked for each step of it, as for every other dark; between two steps it goes as the sheet says.
        /// </summary>
        private void DarkenByTheSheet(float seconds)
        {
            // His cut-in is on its way: the dark comes together with its panel, for one change is enough.
            var waits = _isOn && _now.Unit == _camera!.Leader && !_hasRushed;
            var most = (float)(_rules.Dark.ArtsBp / 10_000f); // the cast is needed: below it is compared with a field, and Unity keeps the quotient more exact than a field
            var (stays, red, green, blue) = _camera!.Veil(true);
            var planned = FilmColor.Over(stays, red, green, blue).Alpha;
            if (ReducedFlashes) planned = Math.Min(planned, most);
            if (!waits && Math.Abs(planned - _aim) < SameDark && planned > 0 && _aim > 0) _aim = planned;
            else if (!waits) Aim(planned);
            if (_aim != planned) return; // there is no room for it yet
            (stays, red, green, blue) = _camera.Veil(false);
            if (ReducedFlashes) (red, green, blue) = (0, 0, 0); // no flood, and no color that comes and goes
            var veil = FilmColor.Over(stays, red, green, blue);
            // The film has all of it here, and then there was no place any more, one color or black (T-264). Its color stays, and the place shows through. Where it has none, the element has one.
            var goal = ReducedFlashes ? Math.Min(veil.Alpha, most) : veil.Alpha;
            var own = ReducedFlashes || _camera.Leader < 0 ? default : Grounds[(int)_fight.Figures[_camera.Leader].Unit.Config.Element];
            var (wantedRed, wantedGreen, wantedBlue) = (Math.Max(veil.Red, own.Red * OfItsColor), Math.Max(veil.Green, own.Green * OfItsColor), Math.Max(veil.Blue, own.Blue * OfItsColor));
            var step = seconds / SheetDarkIn;
            _dark = goal > _dark ? Math.Min(goal, _dark + step) : Math.Max(goal, _dark - step);
            var share = _red < 0 ? 1 : Math.Min(1, step);
            if (veil.Alpha > 0) _isFlood = false;
            if (veil.Alpha > 0) (_red, _green, _blue) = (Mix(Math.Max(0, _red), wantedRed, share), Mix(_green, wantedGreen, share), Mix(_blue, wantedBlue, share));
        }

        /// <summary>
        /// So much of the dark of a score sheet is drawn, in every step of it alike. In the film it was a hole in the glass. The gate goes on counting the dark of the film
        /// (<see cref="LightPainter.LayDark"/>), so nothing beside it changes.
        /// </summary>
        internal const float SheetCovers = .9f;

        /// <summary>
        /// The same for everybody without a sheet: until T-264 the place was one flat violet for a third of a fight on Auto. Darker, and in the color of who leads, and the place is always there.
        /// </summary>
        internal const float PlainCovers = .55f;

        private void TintThePlain(float seconds)
        {
            var who = _casting.Lead;
            if (who < 0 && _dark > 0) who = _tinted;
            _tinted = who;
            var own = ReducedFlashes || who < 0 ? default : Grounds[(int)_fight.Figures[who].Unit.Config.Element];
            var share = _dark == 0 ? 1 : Math.Min(1, seconds / SheetDarkIn / 2);
            _plain = (Mix(_plain.Red, own.Red * OfItsColor, share), Mix(_plain.Green, own.Green * OfItsColor, share), Mix(_plain.Blue, own.Blue * OfItsColor, share));
            if (_red < 0 && _dark > 0 && !ReducedFlashes) _field[0].Shade = FilmColor.ShadeOf(_plain.Red, _plain.Green, _plain.Blue);
        }

        private (float Red, float Green, float Blue) _plain;
        private int _tinted = -1;

        /// <summary>So much of the color of his element is in the black of a score sheet.</summary>
        private const float OfItsColor = .2f;

        /// <summary>
        /// Who works on an Arts is where the light comes from: a glow round him on the dark, in the color of his element. So faint that it is no turn of the light, for that begins at a tenth of white
        /// (<see cref="FlashGuard"/>), wherever it goes with him.
        /// </summary>
        private void GlowOfTheCaster(FieldLayout layout)
        {
            ref var glow = ref _field[HitShow.CasterAt];
            glow.Alpha = 0;
            if (_dark <= 0 || ReducedFlashes || _camera is { Leader: >= 0 }) return;
            var who = _camera is { Leader: >= 0 and var leads } && _motion!.Of(leads) is { IsFinished: false } ? leads : -1;
            for (var i = 0; who < 0 && i < _fight.Figures.Count; i++)
                if (!_fight.Figures[i].IsEnemy && _casting.AgeOf(i) == 0) who = i;
            if (who < 0) return;
            var figure = _fight.Figures[who];
            var place = _fight.PlaceSeen(layout, figure);
            var tint = TintOf(figure.Unit.Config.Element);
            HitShow.Put(ref glow, ImpactPicture.Glow, place.X, place.FeetY - (place.Height / 2), layout.Width * GlowWide, layout.Width * GlowWide * .65f, 0, _dark * Math.Min(GlowMost, GlowLight / LightOf(tint)), tint);
        }

        /// <summary>The large painted fire of an Arts is on the glass, from just before its first blow to the end of it. Below 0: nobody's.</summary>
        private int WhoBurns()
        {
            if (_effects!.Painted == null || _camera is not { Leader: >= 0 and var leads } || _motion!.Of(leads) is not { IsFinished: false, Action: >= MotionAction.Arts and <= MotionAction.SuperArts } play) return -1;
            return play.Sheet.Effects.Length > 0 && play.Sheet.Hits.Length > 0 && play.Seconds > play.Sheet.Hits[0] - BeforeItBurns ? leads : -1;
        }

        /// <summary>The heaviest blow of another one falls before hers, or fell just now: that light is the large one of this moment, and her fire steps back (T-264). In ticks.</summary>
        private bool IsTheMomentOfAnother(int burns)
        {
            var units = _fight.State.Units;
            if (Climax.Left(_fight, units[burns]) is not { } hers) return false;
            for (var i = 0; i < units.Length; i++)
                if (i != burns && !_fight.Figures[i].IsEnemy && Climax.Left(_fight, units[i]) is { } his && his < hers) _momentAt = _fight.Clock.Time + his;
            return _fight.Clock.Time < _momentAt + TicksOfAMoment && hers > EffectShow.StepsBack;
        }

        private double _momentAt = double.NegativeInfinity;
        private const float TicksOfAMoment = 7;

        private const float BeforeItBurns = .2f;
        private const float GlowWide = .85f, GlowMost = .4f, GlowLight = .045f;

        /// <summary>From no dark to all of it in so many seconds at least, also when it had to wait. And two that differ by less than that are one and the same for the eye.</summary>
        private const float SheetDarkIn = .05f, SameDark = .1f;

        /// <summary>His dark is that of his score sheet, or he has none, when it is not his turn or he is somebody else's. Before he begins he only walks there.</summary>
        private bool HasOwnDark(int figure)
        {
            if (_motion == null || figure < 0 || _bodies!.Of(figure) == null) return false;
            return _motion.Of(figure) is { Sheet: { Ability: { } } } || _fight.Figures[figure].Unit.Action.Phase != ActionPhase.Performing;
        }

        // ---- How the camera shows the field

        /// <summary>The sheet and a heavy blow together. Around both of their places, so never past an edge.</summary>
        private FieldView Wanted()
        {
            var all = ByAHit + (_camera?.View ?? default);
            return (all.More > SheetCamera.MostMore ? all.Times(SheetCamera.MostMore / all.More) : all) + Frame + Near;
        }

        /// <summary>The whole field a little lower and aside, when somebody strikes a giant.</summary>
        public FieldView Frame => _camera?.Frame ?? default;

        /// <summary>
        /// On a tall glass the field is as wide as ever and much higher, so its upper half was sky and nothing else. There the camera stands nearer, around the foot of the field: the sky goes, and everybody
        /// fills more of the glass (T-264, the judges). Her film has a camera of its own, and that stays as it was filmed (R98): while it runs this one goes back. Whoever wants no camera to move sees the whole field.
        /// </summary>
        private FieldView Near => _layout is not { } layout || ReducedShake ? default :
            FieldView.Around(layout.Width / 2, layout.FieldHeight, NearAtMost * Part((layout.FieldHeight - LowGlass) / (HighGlass - LowGlass)) * (1 - SheetCamera.Smooth(_filmed)));

        /// <summary>In seconds: so it goes back for her film, and comes again.</summary>
        private const float GoesBack = .25f;
        private float _filmed;
        private FieldView _nearBefore;

        /// <summary>One of ours plays a score sheet, also one that moves no camera.</summary>
        private bool HasSheet()
        {
            for (var i = 0; _motion != null && i < _fight.Figures.Count; i++)
                if (!_fight.Figures[i].IsEnemy && _motion.Of(i) is { IsFinished: false, Action: >= MotionAction.Skill and <= MotionAction.SuperArts }) return true;
            return false;
        }

        private void MakeRoomForHerFilm(float seconds)
        {
            var isFilm = _camera is { Leader: >= 0 and var leads } && _motion!.Of(leads) is { IsFinished: false };
            if (!_fight.Clock.IsHeld) _filmed = Part(_filmed + ((isFilm ? seconds : -seconds) / GoesBack));
        }

        internal const float NearAtMost = .145f, LowGlass = 1200, HighGlass = 1600;

        /// <summary>It comes in one picture. Around a place near the edge at which the party stands, so that nobody's coat is pushed past it. In her film around whom she strikes, as it was filmed (R98).</summary>
        private FieldView ByAHit => FieldView.Around(Mix(_hits.FocusX, _layout?.Width ?? _hits.FocusX, HasSheet() ? 0 : .8f), _hits.FocusY, _hits.Zoom - 1);

        private void See(FieldView view) => _fight.Gate.View = _view = view;

        /// <summary>
        /// The dark changes the whole field, so it asks the guard like everything else. It waits until there is room, or until it changes nothing
        /// that anybody could see: together with a light or a cut-in that goes away in this moment and is counted already.
        /// </summary>
        private void Aim(float wanted)
        {
            if (wanted == _aim) return;
            var isDeeper = wanted > _aim;
            var isWhole = _isOn && _now.IsWhole && _hasPanel;
            var goesAlong = _time - _shoneAt < MostAlong || _time - _panelAt < MostAlong || (isWhole && (_now.Level != ActionSlot.Arts ? CutInShow.Covering(_over) > 0 : (CutInShow.Covering(_over) > 0 && CutInShow.IsPanelLeaving(_over)) || CutInShow.IsLightLeaving(_over)));
            // Half dark and then black is one change, and so is a black that was only on its way back to half.
            if (!goesAlong && !(isDeeper && _isDeeper && _aim > 0 && _time - _deeperAt < MostOneChange))
            {
                // A cut-in that is there changes nearly everything twice. It keeps the field as it is until it goes.
                if (isWhole || !_guard.HasRoom(isDeeper ? ComesAndGoes : 1)) return;
                // It takes its time, and the eye sees it change until the end of that.
                _guard.Change((isDeeper ? _rules.Dark.InMs : _rules.Dark.OutMs) / Ms);
            }
            (_aim, _isDeeper) = (wanted, isDeeper);
            if (isDeeper) _deeperAt = _time;
        }

        /// <summary>What a cut-in lays over the field changes it when it comes and when it goes. The guard counts it, each where it is.</summary>
        private void CountCutIn()
        {
            bool panel = CutInShow.HasPanel(_over), band = CutInShow.HasBand(_over), figure = CutInShow.HasFigure(_over) && !panel;
            if (panel && !_hadPanel) _guard.Open();
            if (!panel && _hadPanel) _guard.Close();
            if (_layout != null && band != _hadBand && panel == _hadPanel) _guard.Change(CutInShow.BandOf(_layout));
            if (_layout != null && figure != _hadFigure && panel == _hadPanel) _guard.Change(FigureOf(_level));
            (_hadPanel, _hadBand, _hadFigure) = (panel, band, figure);
            _level = _now.Level;
        }

        // ---- How strong it may be (ruling R87, the numbers are in LightLimits)

        private void StayWeak(float seconds)
        {
            foreach (var sheet in Lights)
            {
                // Back to all of its light only bit by bit: at once would be one more flash.
                ref var may = ref _may[(int)sheet];
                may = Math.Min(1, may + (seconds / RecoversIn));
                if (may < 1) Weaken(sheet, may);
            }
            var map = _strength.Map;
            map.See(_view);
            _strength.Middle = 0;
            // Less than the share that is too much: light of many pieces lies over each other. So it may need another round.
            for (var i = 0; i < 6; i++)
            {
                map.Clear();
                Lay(map, LightSheet.Element);
                Lay(map, LightSheet.Flash);
                var share = _strength.OverTheField();
                if (share == 1) break;
                Dim(LightSheet.Element, share * .98f);
                Dim(LightSheet.Flash, share * .98f);
            }
            for (var i = 0; i < 8; i++)
            {
                map.Clear();
                foreach (var sheet in Lights) Lay(map, sheet);
                _strength.Middle = 0;
                for (var k = HitShow.FirstTarget; k <= HitShow.LastTarget; k++)
                    if (_field[k].Picture == ImpactPicture.Burst && _field[k].Width >= StarWithAMiddle) _strength.Middle = Math.Max(_strength.Middle, _field[k].Alpha);
                if (i == 0) _strength.Wants();
                var share = _strength.OnTheTargets();
                for (var k = 0; k < _fight.Figures.Count && _layout != null; k++)
                {
                    var figure = _fight.Figures[k];
                    if (!figure.IsGiant || !figure.Unit.Present) continue;
                    var place = _fight.PlaceSeen(_layout, figure);
                    share = Math.Min(share, _strength.OnABoss(LightBox.Around(place.X, place.FeetY - (place.Height / 2), place.Width, place.Height)));
                }
                if (share == 1) break;
                foreach (var sheet in Lights) Dim(sheet, share * .98f);
            }
            _strength.Pass(seconds);
            if (_layout != null) CutInShow.StayWeak(_over, _layout);
        }

        private FieldView _viewBefore, _frameBefore; // on the glass

        private const float RecoversIn = .5f;

        // The share of its light that each of them has, by LightSheet. What had to come with less stays so until a new light comes.
        private readonly float[] _may = { 1, 1, 1, 1, 1, 1, 1, 1 };

        // How much the cut-in that is there went without: CutInShow.Bare. -1: nothing.
        private int _stripped = -1;

        private static readonly LightSheet[] Lights = { LightSheet.Element, LightSheet.Target, LightSheet.Flash };

        // ---- The last gate (ruling R85)

        private static readonly LightSheet[] Ours = { LightSheet.CutIn, LightSheet.Dark, LightSheet.Element, LightSheet.Flash, LightSheet.Target, LightSheet.Struck };

        /// <summary>For how many pictures each of them was held back or came with less, by LightSheet.</summary>
        public int[] HeldBack { get; } = new int[Enum.GetValues(typeof(LightSheet)).Length];

        /// <summary>And of these, for how many it did not change at all.</summary>
        public int[] Kept { get; } = new int[Enum.GetValues(typeof(LightSheet)).Length];

        private readonly int[] _keptBefore = new int[Enum.GetValues(typeof(LightSheet)).Length], _heldBefore = new int[Enum.GetValues(typeof(LightSheet)).Length];

        /// <summary>
        /// Whatever was planned above, and by whom: only what the gate lets through is shown. Nearly always all of it. If not, one after the other,
        /// what counts most first, and what has no place stays as it was in the picture before.
        /// </summary>
        private void GoThroughTheGate()
        {
            var isLate = false;
            if (!_isOn) _stripped = -1;
            for (var i = 0; i <= _stripped; i++) CutInShow.Bare(_over, i);
            _isTheOneBefore = false;
            if (_isOn && _painting != null && !_came && CutInShow.HasFigure(_over)) AskForAllOfHer();
            else if (_isOn && _staysFor && !_came && _isFollowed) LeaveTheOneBefore(); // too late for this one, and the next one comes at once
            else if (_isOn && _painting != null && _stands && !_goes && !_isGone && IsLeaving) AskToGo();
            Array.Copy(Kept, _keptBefore, Kept.Length);
            Array.Copy(HeldBack, _heldBefore, HeldBack.Length);
            if (!AllShow(ref isLate) && !_view.Is(_viewBefore))
            {
                var isThere = Kept[(int)LightSheet.Target] == _keptBefore[(int)LightSheet.Target];
                Array.Copy(_keptBefore, Kept, Kept.Length);
                Array.Copy(_heldBefore, HeldBack, HeldBack.Length);
                // Light that has to stay as it was would be larger now, or beside its place: then the camera stands still for this picture too.
                var wanted = _view;
                if (isThere && _effects is { Painted: { } })
                {
                    // The gate has let this fire through already, so that is what it compares the next question with.
                    ShowThePainted();
                    _effects.IsLetThrough(_with, null);
                }
                See(_viewBefore);
                _camera?.StayAt(_viewBefore - _nearBefore - _frameBefore - ByAHit);
                if (isThere && _effects is { Painted: { } }) _effects.StayOnTheGlass(wanted, _view);
                PaintAgain();
                AllShow(ref isLate);
            }
            (_viewBefore, _frameBefore, _nearBefore) = (_view, Frame, Near);
            // An effect that may not come yet: its hits have their plain sparks, from the next picture on.
            for (var i = 0; i < _without && isLate && _layout != null; i++) _hits.Throw(_bare[i].Row, _bare[i].Target, _bare[i].Element, _layout);
            _without = 0;
            if (!_came && _isOn && _painting != null && !_isTheOneBefore && CutInShow.HasFigure(_over))
            {
                (_came, _cameAt) = (true, _ms);
                if (_now.IsLate) StandForHim();
                else _length = Math.Max(_length, _ms + KnownAfterMs); // however long she had to wait
            }
            if (_came || !_isOn || !CutInShow.HasFigure(_over)) _staysFor = false;
            if (_isOn && !_staysFor) _onTheGlass = (_now.Unit, _now.Level);
            (_nameBefore, _levelBefore) = (_name, _levelWord);
            _stands |= _came && (_isStill || _ms - _rules.CutIns.Of(_now.Level).StrikeMs >= ShowcaseShow.OpensIn);
            Array.Copy(_field, _fieldBefore, _field.Length);
            Array.Copy(_over, _overBefore, _over.Length);
        }

        /// <summary>The painted fire was laid for the camera that would have come. Now another one shows it, so all of it would be beside its place: for the eye and for the gate.</summary>
        private void PaintAgain()
        {
            if (_effects is not { Painted: { } } || _layout == null) return;
            _effects.Draw(_time, ReducedFlashes, _layout);
            if (_may[(int)LightSheet.Element] < 1) _effects.Dim(true, _may[(int)LightSheet.Element]);
            if (_may[(int)LightSheet.Target] < 1) _effects.Dim(false, _may[(int)LightSheet.Target]);
            ShowThePainted();
            _effects.Paint(_time, ReducedFlashes, _layout, _behind, _with, _before);
        }

        /// <returns>False: a light in the field had to stay as it was.</returns>
        private bool AllShow(ref bool isLate)
        {
            foreach (var sheet in Ours) Paint(sheet);
            if (_fight.Gate.Shows()) return true;
            var isFree = true;
            foreach (var sheet in Ours)
            {
                Paint(sheet);
                if (_fight.Gate.Shows(sheet == LightSheet.CutIn && IsLeaving)) continue;
                if (sheet == LightSheet.Target && IsFireOverWhatIsThere()) continue;
                HeldBack[(int)sheet]++;
                isLate |= sheet == LightSheet.Target;
                if (ComesWithLess(sheet)) continue;
                Kept[(int)sheet]++;
                Keep(sheet);
                // The dark lies over all of the field, however near the camera is.
                isFree &= sheet == LightSheet.CutIn || sheet == LightSheet.Dark;
            }
            return isFree;
        }

        /// <summary>
        /// The painted fire was laid over what wanted to be behind it. If the gate decided otherwise about that, the fire is laid once more, over what is really there. The gate counts
        /// only what it lets through, so the question costs no flash.
        /// </summary>
        private bool IsFireOverWhatIsThere()
        {
            if (_effects is not { Painted: { } }) return false;
            var isElementKept = Kept[(int)LightSheet.Element] > _keptBefore[(int)LightSheet.Element];
            Keep(LightSheet.Target);
            _shapes?.Keep(); // it is asked after the fire, and lies behind it: for this one picture it waits
            ShowThePainted();
            _effects.IsLetThrough(_with, _behind);
            PaintAgain();
            if (isElementKept) Keep(LightSheet.Element);
            Paint(LightSheet.Target);
            return _fight.Gate.Shows();
        }

        /// <summary>The cut-in fades, or is over.</summary>
        private bool IsLeaving => !_isOn || (_ms >= _length - _rules.CutIns.Of(_now.Level).ExitMs && !_isFollowed);

        // Each a share of the one before: 70%, 50%, 35%, 20% and nothing at all. An effect that stood still would look broken.
        private static readonly float[] Weaker = { .7f, .71f, .7f, .57f, 0 };

        /// <summary>A cut-in without what covers the most, an effect with as much light as there is room for. A dark and a flash wait.</summary>
        private bool ComesWithLess(LightSheet sheet)
        {
            if (sheet == LightSheet.Dark || sheet == LightSheet.Flash || sheet == LightSheet.Struck) return false;
            // Painted fire has asked already, for all of it at once. If something else came between, it waits for this one picture: weaker as a whole it would be gone.
            if (sheet == LightSheet.Target && _effects?.Painted?.Pieces > 0) return false;
            if (sheet == LightSheet.CutIn && _painting != null) return _isOn && PaintingComesWithLess();
            for (var i = sheet == LightSheet.CutIn ? _stripped + 1 : 0; i < (sheet == LightSheet.CutIn ? 3 : Weaker.Length); i++)
            {
                if (sheet == LightSheet.CutIn) CutInShow.Bare(_over, _stripped = i);
                else Dim(sheet, Weaker[i]);
                Paint(sheet);
                if (_fight.Gate.Shows(sheet == LightSheet.CutIn && IsLeaving)) return true;
            }
            return false;
        }

        private void DrawPainting(bool isSeen) => Show(isSeen);

        private void Show(bool isSeen)
        {
            ShowcaseShow.Draw(_over, ref _name, ref _levelWord, _ms, _length, _now.Level, _rules.CutIns.Of(_now.Level), _painting!, _now.Tint, _hasPanel && isSeen ? _panel : null, _hasFigure && isSeen, _hasBand, _isFollowed, _isStill, _from > 0, _share, _holds ? (float?)null : _clear, _layout!);
            // The bar belongs to the painting, and both come in the same picture. Alone it would cut the figures of the fight at their legs; under their feet, while she waited for her light, it was read twice,
            // and the painting seemed to be late (T-264, the robot at twice the speed).
            if (!_holds || CutInShow.HasPanel(_over)) return;
            CutInShow.NoName(_over);
            _name.Alpha = _levelWord.Alpha = 0;
        }

        /// <summary>
        /// She begins as a slit, and that may fit where the whole of her does not: then she would stay a slit. So the gate is asked for all of her first. It counts only what it is asked last
        /// in a picture, so the question costs no flash. No: nothing of her, and the same question in the next picture.
        /// </summary>
        private const int WayIn = 2;

        private void AskForAllOfHer()
        {
            var was = _isStill;
            _isStill = true;
            DrawPainting(true);
            Paint(LightSheet.CutIn);
            // Her way in changes places that she changes once more when she stands. Without room for that she was there for two pictures and gone for a second: then she comes at once.
            var fits = _fight.Gate.Shows(false, _staysFor ? WayIn + 1 : WayIn);
            if (!fits)
            {
                was = true;
                Paint(LightSheet.CutIn);
                fits = _fight.Gate.Shows();
            }
            _isStill = was;
            if (!fits) HeldBack[(int)LightSheet.CutIn]++;
            if (fits || !_staysFor) DrawPainting(fits);
            else LeaveTheOneBefore();
        }

        /// <summary>To go and then to come are two changes of light, and one of them would have no room: so the one before stays until the next one is there.</summary>
        private void LeaveTheOneBefore()
        {
            _isTheOneBefore = true;
            Array.Copy(_overBefore, _over, CutInShow.FirstShard);
            (_name, _levelWord) = (_nameBefore, _levelBefore);
        }

        /// <summary>It closes over several pictures. One change more must be free, or it would begin to close and stay half closed.</summary>
        private const int WayOut = 1;

        /// <summary>The same before it closes: when all of it may not go now, it stays whole and goes at once, as soon as that may be.</summary>
        private void AskToGo()
        {
            _goes = true;
            _fight.Gate.Paint(LightSheet.CutIn);
            if (_fight.Gate.Shows(true, WayOut)) return;
            HeldBack[(int)LightSheet.CutIn]++;
            _isStill = true;
            DrawPainting(true);
        }

        /// <summary>
        /// A painting that is half open, half closed or without its panel must not stay like that. So it comes whole and at once, or not before there is room. When it goes, it goes
        /// at once. If not even that may be, the picture before stays, and that one was whole.
        /// </summary>
        private bool PaintingComesWithLess()
        {
            if (IsLeaving)
            {
                CutInShow.Clear(_over, ref _name, ref _levelWord);
                if (_isGone = MayShow()) return true;
                // The solid bar is light too. Where it has no room to go now, the painting goes without it, and the bar follows in its own time.
                DrawPainting(false);
                return _isGone = MayShow();
            }
            if (!_isStill)
            {
                _isStill = true;
                DrawPainting(true);
                if (MayShow()) return true;
            }
            if (_stands) return false;
            DrawPainting(false);
            if (!MayShow()) return false;
            _came = false; // gone after a picture or two of her way in: nobody has seen her, and she comes again when there is room
            return true;

            bool MayShow()
            {
                Paint(LightSheet.CutIn);
                return _fight.Gate.Shows(IsLeaving);
            }
        }

        private void Dim(LightSheet sheet, float share)
        {
            _may[(int)sheet] *= share;
            Weaken(sheet, share);
        }

        private void Weaken(LightSheet sheet, float share)
        {
            var (pieces, from, to) = Of(sheet);
            for (var i = from; i <= to; i++) pieces[i].Alpha *= share;
            if (sheet == LightSheet.Element || sheet == LightSheet.Target) _effects?.Dim(sheet == LightSheet.Element, share);
        }

        private void Paint(LightSheet sheet)
        {
            Lay(_fight.Gate.Paint(sheet), sheet);
        }

        private void Lay(LightMap map, LightSheet sheet)
        {
            if (sheet == LightSheet.Struck && _layout != null) _shapes?.Lay(map, _layout);
            var (pieces, from, to) = Of(sheet);
            if (sheet == LightSheet.Dark) LightPainter.LayDark(map, pieces[from++], _drawn);
            for (var i = from; i <= to; i++) LightPainter.Lay(map, pieces[i]);
            if (_effects == null || (sheet != LightSheet.Element && sheet != LightSheet.Target)) return;
            LightPainter.Lay(map, _effects.Under, sheet == LightSheet.Element);
            LightPainter.Lay(map, _effects.Over, sheet == LightSheet.Element);
        }

        private void Keep(LightSheet sheet)
        {
            if (sheet == LightSheet.Struck) _shapes?.Keep();
            var (pieces, from, to) = Of(sheet);
            var before = pieces == _over ? _overBefore : _fieldBefore;
            // A light that was held goes on from there bit by bit, and does not jump to what it would be by now: that would be one more flash.
            if (sheet == LightSheet.Flash)
            {
                float held = Brightest(before, from, to), wanted = Brightest(pieces, from, to);
                if (held > 0 && held < wanted) _may[(int)sheet] *= held / wanted;
            }
            Array.Copy(before, from, pieces, from, to - from + 1);
            if (sheet == LightSheet.Element || sheet == LightSheet.Target) _effects?.Keep(sheet == LightSheet.Element, sheet == LightSheet.Target);
        }

        private static float Brightest(Piece[] pieces, int from, int to)
        {
            var most = 0f;
            for (var i = from; i <= to; i++) most = Math.Max(most, pieces[i].Alpha);
            return most;
        }

        private (Piece[] Pieces, int From, int To) Of(LightSheet sheet) => sheet switch
        {
            LightSheet.CutIn => (_over, 0, CutInShow.FirstShard - 1),
            LightSheet.Dark => (_field, 0, HitShow.CasterAt),
            LightSheet.Flash => (_field, HitShow.FirstFlash, HitShow.LastFlash),
            LightSheet.Target => (_field, HitShow.FirstTarget, HitShow.LastTarget),
            _ => (_field, 0, -1),
        };

        private bool IsOnTheWay => _fight.Moment.DarkAtTime(_fight.Clock.Time) > 0;

        private void Clear()
        {
            _hits.Clear();
            _casting.Clear();
            _fight.Pace = _fight.Clock.Breath = 1;
            _isWaitedFor = false;
            Array.Clear(_isAhead, 0, _isAhead.Length);
            Array.Clear(_isLate, 0, _isLate.Length);
            _effects?.Clear();
            _shapes?.Clear();
            _hush = 0;
            foreach (var figure in _fight.Figures) figure.Veil = 0;
            _camera?.Forget();
            See(Near);
            if (_isOn || _waits > 0) LetGo();
            _stood = 0;
            (_isOn, _waits, _goodbye, _asked, _dark, _aim, _red) = (false, 0, 0, 0, 0, 0, -1);
            _blackUntil = _coloredAt = _climaxAt = _shoneAt = _deeperAt = _panelAt = double.NegativeInfinity;
            for (var i = 0; i < _field.Length; i++) _field[i].Alpha = 0;
            for (var i = 0; i < _over.Length; i++) _over[i].Alpha = 0;
            GoThroughTheGate();
            CountCutIn();
            _name.Alpha = _levelWord.Alpha = 0;
        }

        private struct Called
        {
            public int Unit;
            public ActionSlot Level;
            public bool IsMine, IsWhole, IsLate;
            public string Tint;
        }
    }
}
