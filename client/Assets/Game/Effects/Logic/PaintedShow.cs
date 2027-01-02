using System;
using Game.BattleView;
using Game.Motion;
using Game.Sim;
using ActionSlot = Game.Sim.ActionSlot;
using Layer = Game.Motion.EffectLayer;

namespace Game.Effects
{
    /// <summary>
    /// The painted effects of whoever plays a score sheet: which picture of which series is where in this moment. The rules are those of the film
    /// (tools/motion/play.py, effect), which the founder approved: change both. It reads the sheets and the bodies and changes nothing in the fight.
    /// </summary>
    public sealed partial class PaintedShow
    {
        /// <summary>The most pieces of painted pictures, sparks and lines in one picture of the fight.</summary>
        public const int MostPieces = 13000;

        private const float Width = BodyShow.Width, FilmBoss = .335f;

        /// <summary>Whoever is no giant is so much smaller than the enemy of the film, and what burns on him too.</summary>
        private const float OnSomebodySmall = .62f;

        /// <summary>So many who paint at once get fewer sparks each and larger pieces: together they still are more than one alone.</summary>
        private const int Crowd = 3;

        private readonly Fight _fight;
        private readonly MotionShow _motion;
        private readonly BodyShow _bodies;
        private readonly PaintedBook _book;
        private readonly PaintedLimit _limit = new PaintedLimit(MostPieces * 2);
        private readonly Wanted[] _wanted = new Wanted[MostPieces * 2];
        private readonly int _heroes;
        private int _count, _between, _plays;
        private FieldLayout _layout = null!;

        // Of the line that is laid now.
        private Element _element;
        private bool _isBetween;
        private int _way;
        private float _strength, _scale;

        /// <param name="player">Whose phone this is, by BattleInput.PlayerSlot.</param>
        public PaintedShow(Fight fight, MotionShow motion, BodyShow bodies, PaintedBook book, int player = 0)
        {
            _painter = player;
            (_fight, _motion, _bodies, _book) = (fight, motion, bodies, book);
            _heroes = fight.Figures.Count;
            _still = new (float, float)[_heroes];
            _gone = new (SheetPlay?, MotionAction, double)[_heroes, 2];
        }

        // Only the heroes of one player are painted, for four of them at once are too much for a phone (T-239): one's own, or if none of those has a sheet, those of the first friend who has.
        // It stays so for the whole fight: a fire that changes in the middle of a blow would be a flash of its own.
        private int _painter;
        private bool _isChosen;

        /// <summary>Somebody who is painted plays an ability now, and this one is not painted.</summary>
        public bool Outshines(int source)
        {
            if (source < 0 || IsPainted(source)) return false;
            for (var i = 0; i < _heroes; i++)
                if (IsPainted(i) && _motion.Of(i) is { Action: MotionAction.Skill or MotionAction.Arts or MotionAction.TrueArts or MotionAction.SuperArts }) return true;
            return false;
        }

        private bool IsPainted(int figure) => _fight.Figures[figure].IsEnemy || _fight.Figures[figure].Unit.Setup.PlayerSlot == _painter;

        /// <summary>Once, as soon as the bodies say who has a sheet.</summary>
        private void ChooseThePainter()
        {
            var first = int.MaxValue;
            for (var i = 0; i < _heroes; i++)
            {
                if (_fight.Figures[i].IsEnemy || _bodies.Of(i) == null) continue;
                _isChosen = true;
                if (IsPainted(i)) return;
                first = Math.Min(first, _fight.Figures[i].Unit.Setup.PlayerSlot);
            }
            if (_isChosen) _painter = first;
        }

        /// <summary>
        /// The sorting (FigurePlace.Sorting) of what lies between the one who is struck and the one who strikes: the painted effects before the enemy do.
        /// </summary>
        public int Between { get; private set; } = FigurePlace.FirstSorting;

        /// <summary>There is such a piece, so its order counts.</summary>
        internal bool HasBetween => _count > 0;

        /// <summary>How many pieces the last picture had. More than <see cref="MostPieces"/> are never drawn.</summary>
        public int Pieces => _count;

        /// <summary>In so many pictures the fire of the one before stayed, for a new one would have been a flash too many.</summary>
        public int Stood => _limit.Stood;
        /// <summary>So much of its light is on the glass in this picture, 0 to 1 (PaintedLimit).</summary>
        internal float Shows => _limit.Shows;

        /// <summary>
        /// His sheet paints this action, so the small shapes stay away. Only the sheet that still plays counts: the blow that wins the fight ends it in
        /// the same tick, what is left of its fire goes out, and without the small shapes that blow would have none.
        /// </summary>
        public bool Paints(int source, ActionSlot slot)
        {
            if (source < 0 || !IsPainted(source)) return false;
            var action = ActionOf(slot);
            return action != null && _motion.Of(source) is { } now && now.Action == action && now.Sheet.Effects.Length > 0;
        }

        internal void IsLetThrough(LightMap on, LightMap? behind) => _limit.IsLetThrough(on, behind);

        /// <summary>So much of the fire is away while a large picture stands before it (EffectShow.Hush).</summary>
        internal float Hush { private get; set; }

        internal void Forget()
        {
            _limit.Forget();
            (_stood, _isShown, _viewBefore) = (0, false, default);
            Array.Clear(_blows, 0, _blows.Length);
        }

        /// <summary>This picture came to the glass. The three maps are as for <see cref="Draw(double, bool, FieldLayout, EffectSheet, EffectSheet, LightMap, LightMap, LightMap)"/>, now with the fire.</summary>
        internal void Seen(LightMap behind, LightMap on, LightMap over)
        {
            Stand();
            _limit.See(behind, on, over);
            _viewBefore = _fight.Gate.View;
        }

        /// <summary>Once for each picture, when everything else is on the two sheets.</summary>
        /// <param name="behind">What lies behind the fire, <paramref name="on"/> the same place as it, and <paramref name="over"/> it.</param>
        internal void Draw(double now, bool isCalm, FieldLayout layout, EffectSheet under, EffectSheet over, LightMap behind, LightMap on, LightMap above)
        {
            // Twice in one picture, for the camera had to stay after all: the gate let the first one through, so that one is what would stay now, and not the one before it.
            Stand();
            (_count, _layout, _between, _giantWide) = (0, layout, int.MaxValue, 0);
            _limit.Begin(now, layout, _fight.Gate.View, behind, on, above);
            for (var i = 0; i < _stood; i++)
            {
                var piece = _shown[i];
                if (!_viewOfShown.Is(_fight.Gate.View)) piece.There *= EffectQuad.AHairLess;
                piece.Quad.StayOnTheGlass(_viewOfShown, _fight.Gate.View); // the camera moves on, and what stays does not go with it: else it would be somewhere else
                if (!_limit.Wants(piece.Quad, piece.Rim + (piece.Body * piece.Hot), LightOf(piece), piece.There, true)) break;
                _wanted[_count++] = piece;
            }
            _stoodNow = _count;
            _plays = 0;
            bool isSaving = false, isABlow = false;
            var ofARow = 1f;
            if (!_isChosen) ChooseThePainter();
            for (var i = 0; i < _heroes; i++) _plays += !IsPainted(i) ? 0 : _motion.Leaving(i) != null || _motion.Of(i) != null ? 1 : 0;
            var time = _fight.Clock.Time;
            Expect(time);
            _fight.Gate.IsSaving = Saves(time);
            var hasBlows = HasBlows(time);
            if (hasBlows) _plays++;
            for (var i = 0; i < _heroes; i++)
            {
                if (!IsPainted(i)) continue;
                if (_motion.Leaving(i) is { } before) Draw(before, i);
                if (_motion.Of(i) is not { } play) continue;
                Draw(play, i);
                var hits = play.Sheet.Hits;
                foreach (var hit in hits) (isSaving, isABlow) = (isSaving | hit - play.Seconds is > .02 and < 1.06, isABlow | play.Seconds - hit is >= 0 and < New);
                ofARow = Math.Min(ofARow, OfARow(hits, play.Seconds));
            }
            if (hasBlows) DrawBlows(time, ref isSaving, ref isABlow);
            // Else it stays: the last gate can hold a picture for longer than its fire lasts.
            if (_between != int.MaxValue) Between = _between;
            LeaveHim();
            for (var i = _stoodNow; i < _count; i++) if (_wanted[i].IsDrawn) Grow(i);
            (_limit.IsSaving, _limit.IsABlow, _limit.OfARow) = (isSaving, isABlow, ofARow);
            _limit.Solve(isCalm);
            _coming = 0;
            int roomUnder = EffectShow.MostUnder - under.Count, roomOver = EffectShow.MostOver - over.Count;
            var glows = 0;
            for (var i = 0; i < _count; i++)
            {
                if (!Has(i, out var quad) || (quad.Cell == EffectCell.Leaf && !HasItsFire(_wanted[i].Blow))) continue;
                if (quad.Cell == EffectCell.Shine && quad.Width * quad.Height > layout.Width * layout.FieldHeight / 2 && ++glows > MostGlows) continue;
                if ((quad.IsBetween ? roomOver-- : roomUnder--) <= 0 || _coming == MostPieces) continue;
                (quad.IsBetween ? over : under).Add(quad);
                if (quad.Painted.Page == 0) continue; // sparks never stay
                ref var next = ref _next[_coming++];
                (next, next.Quad) = (_wanted[i], quad);
                next.There *= _limit.Share(i);
            }
            (_isShown, _viewOfNext) = (true, _fight.Gate.View);
        }

        // The camera under which the fire that stands now was laid. A picture that the gate held back does not count.
        private FieldView _viewOfShown, _viewOfNext;

        private void Stand()
        {
            if (_isShown) (_shown, _next, _stood, _viewOfShown, _isShown) = (_next, _shown, _coming, _viewOfNext, false);
        }

        // The fire of the picture before, as it was on the glass: when the new one would be a flash too many all of it stays.
        private Wanted[] _shown = new Wanted[MostPieces], _next = new Wanted[MostPieces];
        private int _stood, _stoodNow, _coming;
        private bool _isShown;

        /// <summary>The last gate held it back.</summary>
        internal void IsNotShown() => _isShown = false;

        /// <summary>It came with less light.</summary>
        internal void IsShown(float share)
        {
            for (var i = 0; i < _coming; i++)
            {
                _next[i].Quad.Dim(share);
                _next[i].There *= share;
            }
        }

        // The camera of the picture before: Motion asks the gate before this one has moved it.
        private FieldView _viewBefore;

        /// <summary>The after-images of whoever leaps, as Motion shows them to the gate (BodyShow, Shine): a sheet that nobody else can see.</summary>
        internal void Shine(LightMap map, FieldLayout layout)
        {
            map.See(_viewBefore);
            for (var i = 0; i < _heroes; i++)
            {
                if (_bodies.Of(i) is not { Picture: { } } shot) continue;
                var his = _fight.Place(layout, _fight.Figures[i]);
                for (var k = 1; k <= shot.Ghosts; k++)
                {
                    var (x, y, alpha) = shot.Ghost(k, 1);
                    var light = BodyLight.OfGhost(alpha);
                    var ((left, right), (top, bottom)) = (map.Across(x - (his.Width / 2), x + (his.Width / 2)), map.Down(y - his.Height, y));
                    for (var row = top; row <= bottom; row++)
                        for (var column = left; column <= right; column++) map.Lay(column, row, 0, light);
                }
            }
            map.See(_fight.Gate.View);
        }

        /// <summary>
        /// A blow without an Arts that a cut-in has covered is over: its fire there again, whole and a second later, would be one more flash that answers nothing. What is laid after it comes as always,
        /// and the fire of an Arts plays on.
        /// </summary>
        /// <returns>The second of the sheet before which everything has gone. Below 0: nothing has.</returns>
        private double GoneBefore(SheetPlay play)
        {
            if (play.Action is >= MotionAction.Arts and <= MotionAction.SuperArts) return -1;
            var which = play.IsLeaving ? 1 : 0;
            ref var gone = ref _gone[play.Figure, which];
            if (play.IsLeaving && _gone[play.Figure, 0].Of == play) gone = _gone[play.Figure, 0];
            if (gone.Of != play || gone.Action != play.Action || play.Seconds < gone.At) gone = (play, play.Action, -1);
            if (Hush >= 1) gone.At = play.Seconds;
            return gone.At;
        }

        private readonly (SheetPlay? Of, MotionAction Action, double At)[,] _gone;

        private void Draw(SheetPlay play, int figure)
        {
            var effects = play.Sheet.Effects;
            var him = _fight.Figures[figure];
            _figure = figure;
            _element = him.Unit.Config.Element;
            var gone = GoneBefore(play);
            // The film shows a hero, who looks to the left.
            _way = him.IsEnemy ? -1 : 1;
            // What burns already stays before what comes: else each blow of a row would darken the one before it, and that is a flash more.
            // Only a great blow lies over the cuts before it.
            foreach (var line in effects)
                if (line.Layer == Layer.Back && !IsAFlash(line)) Lay(line, Layer.Back);
            for (var layer = Layer.Back; layer <= Layer.Over; layer++)
                for (var glow = 0; glow < Glows; glow++)
                    for (var i = effects.Length - 1; i >= 0; i--)
                        if (IsACut(effects[i]) && Math.Min(Glows - 1, Together(effects, effects[i]).Glow) == glow) Lay(effects[i], layer);
            for (var layer = Layer.Back; layer <= Layer.Over; layer++)
                for (int last = effects.Length - 1, first; last >= 0; last = first - 1)
                {
                    // The dark fires of one blow lie as in the film: its burst over its pillars. A bright one would cost light.
                    for (first = last; first > 0 && IsDark(effects[first - 1]) && IsDark(effects[last]) && Math.Abs(effects[first - 1].At - effects[last].At) <= AtOnce;) first--;
                    for (var i = first; i <= last; i++)
                        if (IsAFlash(effects[i]) && !IsACut(effects[i])) Lay(effects[i], layer);
                }
            for (var layer = Layer.Back + 1; layer <= Layer.Over; layer++)
                foreach (var line in effects)
                    if (!IsAFlash(line)) Lay(line, layer);

            void Lay(EffectLine line, Layer layer)
            {
                if (line.Layer != layer || line.At <= gone) return;
                var stays = (float)StaysFor(effects, line);
                _isInARow = IsInARow(effects, line);
                _isBehindHim = IsACut(line) && PassesBehindHim(effects, line);
                // As long as a hit-stop holds him back his fire stands too, closed as it is, and then goes on where he does. As in the film: "freezes stop everything".
                var late = line.Hit < 0 || line.What == "cut" ? 0 : (float)(play.Seconds - play.SecondsAt(him.Late));
                if (!play.Shows(line, out var age, late + (line.What == "embers" ? .4f * (float)line.Lasts : stays))) return;
                if (late > 0) age = Math.Max(Math.Min(age, Math.Max(IsACut(line) ? Drawn : 0, (float)(play.Sheet.Hits[line.Hit] - line.At) + Struck)), age - late);
                _blow = (figure * LinesAtMost) + line.Hit;
                _glow = line.What == "comet" ? 1 - (CometCools * Part((age - (float)line.Lasts) / Fades * 2)) : 1;
                Draw(play, him, line, AgeOf(line, age, stays));
                _glow = 1;
            }
        }

        private const int LinesAtMost = 1000;
        private int _blow;

        /// <summary>A row has at most so many glows, for the order in which they are laid.</summary>
        private const int Glows = 4;

        /// <summary>The fire of a sheet that is over goes out in half of the time it has: before the dark behind it leaves, or both would turn in the same places.</summary>
        private const float GoesOut = 2;

        /// <summary>Cuts that follow each other so soon are one row.</summary>
        private const double Quick = .2, APause = .3;

        /// <summary>
        /// How bright a quick row of three cuts and more may be, when a pause and a blow follow: in the pause it gets dark once more, and that is a turn too. Without a pause all of it is one glow.
        /// It is the same from the first cut to the last one, for to cool on the way would be one more turn (ruling R107).
        /// </summary>
        private static float OfARow(double[] hits, double seconds)
        {
            var last = -1;
            for (var k = 0; k < hits.Length && hits[k] <= seconds + BeforeAHit; k++) last = k;
            if (last < 0) return 1;
            int first = last, end = last;
            while (first > 0 && hits[first] - hits[first - 1] < Quick) first--;
            while (end + 1 < hits.Length && hits[end + 1] - hits[end] < Quick) end++;
            return end - first >= 2 && end + 1 < hits.Length && hits[end + 1] - hits[end] > APause ? .71f : 1;
        }

        /// <summary>So long after its hit a blow is new.</summary>
        private const double New = .35, BeforeAHit = .06;

        /// <summary>So long a comet takes to go out when its line is over: gone at once it would be a turn of the light in every place it crossed.</summary>
        private const float Fades = .1f;

        /// <summary>So much of its light is gone when it goes out: it gets red, and not only thin.</summary>
        private const float CometCools = .6f;

        /// <summary>Fire that comes so soon after another one belongs to its row, and after a row of more than so many still a little later.</summary>
        private const double Soon = .34, AtOnce = .06;

        /// <summary>After so long a stroke is drawn whole, and only then a hit-stop can hold it.</summary>
        private const float Drawn = .06f;

        /// <summary>The film holds everything so long after a hit.</summary>
        private const float Struck = .02f;

        /// <summary>So many blows of a row are one glow. With more of them too many lie before the giant, and each one alone would be a flash more.</summary>
        private const int InAGlow = 2;

        /// <summary>The last drawing in which a sickle is closed, and the last one of the other fires.</summary>
        private const int ClosedCut = 3, ClosedFire = 4;

        /// <summary>At this age it is the last drawing that is closed. There it waits for the next one.</summary>
        private const float Bright = .09f;

        private int DrawingOf(EffectLine line, float age)
        {
            if (_isInARow && IsACut(line)) return Math.Max(ClosedCut, Math.Min(12, (int)(Math.Pow(Math.Min(1, age / Math.Max(.01f, (float)line.Lasts)), .8) * 13)));
            var part = Math.Min(1, age / Math.Max(.01f, (float)line.Lasts));
            var isNew = age < (line.Hot ?? 0);
            if (line.What == "cone") return isNew ? 4 : Math.Min(12, 4 + (int)(Math.Pow(part, .9) * 9));
            var at = Math.Min(12, (int)(Math.Pow(part, .8) * 13) + (IsACut(line) ? 0 : 3));
            // Its first drawings are nearly black. The film lays a red light over them, and here nothing shines through the fire: so it begins with the first one that is red.
            if (IsDark(line) && line.What == "burst") at = Math.Max(at, ClosedFire);
            return isNew ? Math.Min(at, line.What switch { "burst" => 4, "pillar" => 3, _ => 1 }) : at;
        }

        private float BrightFor(EffectLine line)
        {
            var closed = IsACut(line) ? ClosedCut : ClosedFire;
            var at = Math.Max(Bright, line.Hot ?? 0);
            while (at > .005f && DrawingOf(line, at) > closed) at -= .005f;
            return at;
        }

        private static bool IsACut(EffectLine line) => line.What is "slash_a" or "slash_b";
        private static bool IsDark(EffectLine line) => line.Tone == "storm";
        private static bool IsAFlash(EffectLine line) => IsACut(line) || line.What is "burst" or "pillar" or "cone";

        /// <summary>
        /// Film 7 lets each fire of a row of blows fall before the next one rises, and that is more than three flashes in a second. Here the whole row is one longer glow (ruling R107):
        /// each fire stays bright until the last one of its row has come, and then all of them go out together.
        /// </summary>
        private double StaysFor(EffectLine[] lines, EffectLine line)
        {
            if (line.What == "comet" && _plays < Crowd) return Fades;
            return IsAFlash(line) && _plays < Crowd ? Together(lines, line).Until - line.At : 0;
        }

        // The cuts of a row have their red rim from the first moment on: when each came paler than it stays, that would be two turns of the light for each of them.
        private bool _isInARow;

        private static bool IsInARow(EffectLine[] lines, EffectLine line)
        {
            foreach (var one in lines)
                if (IsACut(line) && IsAFlash(one) && Math.Abs(one.At - line.At) is > AtOnce and <= Soon) return true;
            return false;
        }

        /// <summary>The fires that are one glow together: how many such glows its row had before this one, and until when it stays.</summary>
        private static (int Glow, double Until) Together(EffectLine[] lines, EffectLine line)
        {
            var first = line.At;
            for (var isMore = true; isMore;)
            {
                isMore = false;
                foreach (var one in lines)
                    if (IsAFlash(one) && one.At < first && one.At >= first - Soon) (first, isMore) = (one.At, true);
            }
            for (int glow = 0, many = 1; ; many++)
            {
                var next = double.MaxValue;
                foreach (var one in lines)
                    if (IsAFlash(one) && one.At > first + AtOnce) next = Math.Min(next, one.At);
                var isLast = next > first + Soon;
                if (isLast || many == InAGlow)
                {
                    if (isLast || line.At < next) return (glow, Math.Max(line.At, isLast ? first : next));
                    (glow, many) = (glow + 1, 0);
                }
                first = next;
            }
        }

        private float AgeOf(EffectLine line, float age, float stays)
        {
            if (line.What == "comet") return age;
            var bright = BrightFor(line);
            return stays <= 0 || age <= bright ? age : age <= stays + bright ? bright : age - stays;
        }

        private void Draw(SheetPlay play, Figure him, EffectLine line, float age)
        {
            var target = play.TargetOf(line);
            var place = _fight.PlaceSeen(_layout, him);
            var shot = _bodies.Of(him.Unit.Index);
            float x = place.X, ground = place.FeetY, y = ground;
            (_scale, _strength, _isBetween) = (1, Math.Max(0, 1 - ((1 - play.Strength) * GoesOut)) * (1 - Hush), line.Layer >= Layer.Mid);
            switch (line.From)
            {
                case Origin.Enemy:
                    if (target < 0) return;
                    var foe = _fight.Figures[target];
                    var at = _fight.PlaceSeen(_layout, foe);
                    (x, y, ground) = (at.X, at.FeetY, at.FeetY);
                    if (!foe.IsGiant) _scale = OnSomebodySmall;
                    else if (_isBehindHim) _isBetween = false;
                    break;
                case Origin.Field:
                    (x, y) = (_layout.Width / 2, target < 0 ? ground : _fight.Place(_layout, _fight.Figures[target]).FeetY);
                    ground = y;
                    break;
                default:
                    if (shot is not { } body) break;
                    (x, y, ground) = (body.X, body.Y, body.Ground);
                    if (line.From != Origin.Weapon) break;
                    var pose = play.Sheet.Body[Math.Max(0, play.Sheet.BodyAt(play.Seconds))].Drawing;
                    // He is gone from the glass, or this drawing has no weapon: then nothing shines there.
                    if (body.Picture == null || pose?.Tip == null) return;
                    (x, y) = body.At(pose.Tip);
                    break;
            }
            if (_isBetween) _between = Math.Min(_between, OrderOf(place, shot, target));
            Shield(target);
            var unit = Width * _scale;
            Lay(line, age, x + (_way * line.X * unit), y - (line.Y * unit), ground, (line.Width ?? .6f) * unit);
        }

        // Before a giant the fire is thin: only its hot heart stays, and he can be made out through it. As in the film (play.py, put: thin).
        private const float GlowOverHim = .1f;

        /// <summary>The light of a piece for all that it covers, linear: from here on it begins to be hot, and here it is.</summary>
        private const float HotFrom = .3f, HotAll = .6f;

        /// <summary>So much of his box is he: half as wide and high, as an egg, and so soft at its edge.</summary>
        private const float HisWidth = .42f, HisHeight = .46f, HisEdge = .3f;

        /// <summary>The shape of the giant, when it is known: null is an egg in his box. The stand-ins of the bosses are about half as high as the giant of the film.</summary>
        public FoeOutline? Giant { get; set; }

        private float _rest, _heart, _hisX, _hisY, _hsizeX, _hisHigh, _hisFeetX, _hisFeetY;

        /// <summary>Whom the fire of this line may not hide.</summary>
        private void Shield(int target)
        {
            _hsizeX = 0;
            if (target < 0 || !_fight.Figures[target].IsGiant) return;
            var his = _fight.PlaceSeen(_layout, _fight.Figures[target]);
            (_hisFeetX, _hisFeetY) = (his.X, his.FeetY);
            (_hisX, _hisY, _hsizeX, _hisHigh) = Giant is { } shape
                ? (his.X + ((shape.Left + shape.Right) / 2), his.FeetY + ((shape.Top + shape.Bottom) / 2), (shape.Right - shape.Left) / 2, (shape.Bottom - shape.Top) / 2)
                : (his.X, his.FeetY - (his.Height / 2), his.Width * HisWidth, his.Height * HisHeight);
            (_giantX, _giantY, _giantWide, _giantHigh) = (_hisX, _hisY, _hsizeX, _hisHigh);
        }

        /// <summary>
        /// Ruling R87 and tools/motion/check.py: of a giant at most .3 may lie behind something that hides more than half of what is behind it. Here a little less of both.
        /// </summary>
        private const float HidesOfHim = .285f, IsHidden = .485f;

        /// <summary>A piece beside him still reaches over his edge.</summary>
        private const float Round = 1.12f;

        /// <summary>He is looked at in so many places across and down.</summary>
        private const int LooksAtHim = 24;

        private float _giantX, _giantY, _giantWide, _giantHigh;
        private readonly bool[] _isHe = new bool[LooksAtHim * LooksAtHim];
        private readonly float[] _before = new float[LooksAtHim * LooksAtHim], _always = new float[LooksAtHim * LooksAtHim], _leaves = new float[LooksAtHim * LooksAtHim];
        private readonly (int At, float Hides, Depth Deep)[] _onHim = new (int, float, Depth)[LooksAtHim * LooksAtHim * 60];
        private int _manyOnHim;
        private float _shareOnHim = 1;

        /// <summary>
        /// In the film only one strikes, and the giant is large. Here up to four do, and some are smaller: then all of them hide too much of him, and everything that lies
        /// on him gets thinner: from its edges inwards, so that the heart of a sickle stays closed as in the film, and only when that is not enough all of it.
        /// </summary>
        private void LeaveHim()
        {
            if (_giantWide <= 0) return;
            var grid = _limit.Grid;
            var all = 0;
            for (var i = 0; i < _isHe.Length; i++)
            {
                var (x, y) = (LookX(i % LooksAtHim), LookY(i / LooksAtHim));
                _isHe[i] = IsOnTheGiant(x, y, 1) && x > grid.Left && y > grid.Top && x < grid.Left + (grid.Wide * LightGate.Columns) && y < grid.Top + (grid.High * LightGate.Rows);
                if (_isHe[i]) all++;
                (_before[i], _always[i]) = (1, 1);
            }
            if (all == 0) return;
            // Where the last gate has places wait there is what was there before, and it can be that all of that waits.
            for (var i = _stoodNow; i < _count; i++) if (!CanBeThin(_wanted[i])) See(_wanted[i], false, _always);
            ThinWhatStays(HidesOfHim * all);
            _manyOnHim = 0;
            for (var i = _stoodNow; i < _count; i++) if (CanBeThin(_wanted[i])) See(_wanted[i], true, _always);
            if (_manyOnHim == 0) _shareOnHim = 1;
            var most = Math.Max(HidesOfHim * all, Hidden(0));
            // As long as something burns he does not get darker and brighter again.
            if (Hidden(_shareOnHim) > most)
            {
                // The most that is still well.
                float least = 0, share = 1;
                for (var step = 0; step < 7; step++)
                {
                    var half = (least + share) / 2;
                    if (Hidden(1 - half) <= most) share = half;
                    else least = half;
                }
                _shareOnHim = Math.Min(_shareOnHim, 1 - share);
            }
            if (_shareOnHim == 1) return;
            for (var i = _stoodNow; i < _count; i++)
                if (CanBeThin(_wanted[i])) Thin(i, _shareOnHim, true);

            static bool CanBeThin(in Wanted piece) => piece.Quad.IsBetween && piece.Quad.Painted.Page > 0;
        }

        /// <summary>
        /// Thinner on him, and round him softly less so: each corner has its own, and two pieces that meet have the same one there. So nobody sees where a piece
        /// ends (ruling R107).
        /// </summary>
        private void Thin(int i, float share, bool isFromTheEdge = false)
        {
            ref var piece = ref _wanted[i];
            ref var p = ref piece.Quad.Painted;
            var picture = piece.Picture;
            float a = At(p.A), b = At(p.B), c = At(p.C), d = At(p.D), all = (a + b + c + d) / 4;
            if (all >= 1) return;
            Dim(ref p.A, a);
            Dim(ref p.B, b);
            Dim(ref p.C, c);
            Dim(ref p.D, d);
            piece.There *= all;
            _limit.Thin(i, piece.There);

            float At(in PaintedCorner corner) => 1 - ((1 - (isFromTheEdge ? Leaves(share, DeepAt(picture, corner)) : share)) * NearHim(corner.X, corner.Y));
            static void Dim(ref PaintedCorner corner, float with) => (corner.Rim, corner.Body) = (corner.Rim * with, corner.Body * with);
        }

        /// <summary>
        /// How much of a place stays that lies so deep in the body. Down to a half the edge goes first, to less than what counts as hidden, and then what lies deeper. From there on all of it gets thinner.
        /// </summary>
        private static float Leaves(float share, float deep) => share <= .5f ? share : .5f + (.5f * Part(1 + ((deep - ((1 - share) * 2 * (1 + (1 / Inwards)))) * Inwards)));

        /// <summary>The same between three corners, as the piece is drawn.</summary>
        private static float Leaves(float share, in Depth deep)
        {
            var a = Leaves(share, deep.A);
            return a + ((Leaves(share, deep.B) - a) * deep.S) + ((Leaves(share, deep.C) - a) * deep.T);
        }

        /// <summary>How deep three corners lie, and where between them somebody looks.</summary>
        private struct Depth
        {
            public float A, B, C, S, T;
        }

        private bool _isBehindHim;

        /// <summary>
        /// Of a row before the giant two cuts come before him and the next two pass behind him, so the rings wind round him, as in the film. Were all of them before him he would stand in a mist of
        /// thin rings, and no blow would be seen on him. Each one is where it is from its first moment on: to change over would be a turn of the light on him.
        /// </summary>
        private static bool PassesBehindHim(EffectLine[] lines, EffectLine line)
        {
            var before = 0;
            for (var at = line.At; ; before++)
            {
                var next = double.MinValue;
                foreach (var one in lines)
                    if (IsACut(one) && one.At < at - AtOnce && one.At >= at - Soon) next = Math.Max(next, one.At);
                if (next == double.MinValue) return before % 4 >= 2;
                at = next;
            }
        }

        /// <summary>How sharp the border is between what stays closed and what gets thin.</summary>
        private const float Inwards = 6;

        private static float DeepAt(PaintedPicture picture, in PaintedCorner corner) => picture.DeepAt((corner.U - picture.U0) / (picture.U1 - picture.U0), (corner.V - picture.V0) / (picture.V1 - picture.V0));

        /// <summary>A stroke is drawn along its way. How thin it is before the giant was asked for all of it, or it would get darker while it grows.</summary>
        private void Grow(int i)
        {
            ref var piece = ref _wanted[i];
            ref var p = ref piece.Quad.Painted;
            var (a, b, c, d) = piece.Grown;
            (p.A.Rim, p.A.Body, p.B.Rim, p.B.Body, p.C.Rim, p.C.Body, p.D.Rim, p.D.Body) = (p.A.Rim * a, p.A.Body * a, p.B.Rim * b, p.B.Body * b, p.C.Rim * c, p.C.Body * c, p.D.Rim * d, p.D.Body * d);
            piece.There *= (a + b + c + d) / 4;
            _limit.Thin(i, piece.There);
        }

        /// <summary>1 on him and close by, and then less and less.</summary>
        private float NearHim(float x, float y) => IsOnTheGiant(x, y, Round) ? 1 : IsOnTheGiant(x, y, 1 + ((Round - 1) * 2)) ? .67f : IsOnTheGiant(x, y, 1 + ((Round - 1) * 3)) ? .33f : 0;

        /// <summary>
        /// What stays lies where it was on the glass, and he is pushed. And what cannot be thin, as the stone of the earth, comes beside it. So all that can hide more of him than it did: then what
        /// stays gets thinner too. That is less light, and no new one.
        /// </summary>
        private void ThinWhatStays(float most)
        {
            _manyOnHim = 0;
            for (var i = 0; i < _stoodNow; i++) See(_wanted[i], _wanted[i].Quad.Painted.Page > 0, _before);
            if (Hidden(1) > most)
            {
                var share = 1f;
                for (var step = 0; step < 9 && Hidden(share) > most; step++) share -= .1f;
                for (var i = 0; i < _stoodNow; i++)
                    if (_wanted[i].Quad.IsBetween) Thin(i, share);
            }
            for (var i = 0; i < _before.Length; i++) _before[i] = 1;
            for (var i = 0; i < _stoodNow; i++) See(_wanted[i], false, _before);
        }

        private float LookX(float column) => _giantX + (_giantWide * (((column + .5f) / LooksAtHim * 2) - 1));
        private float LookY(float row) => _giantY + (_giantHigh * (((row + .5f) / LooksAtHim * 2) - 1));

        /// <summary>In how many places he is hidden when the painted pieces have such a share.</summary>
        private float Hidden(float share)
        {
            Array.Copy(_always, _leaves, _leaves.Length);
            for (var i = 0; i < _manyOnHim; i++) _leaves[_onHim[i].At] *= 1 - Math.Min(EffectSheet.PaintedHidesAtMost, Leaves(share, _onHim[i].Deep) * _onHim[i].Hides);
            var many = 0;
            for (var i = 0; i < _leaves.Length; i++)
                if (_isHe[i] && 1 - Math.Min(_leaves[i], _before[i]) > IsHidden) many++;
            return many;
        }

        /// <summary>What a piece hides of him, look for look: into the list when it can be made thinner, else into <paramref name="leaves"/>.</summary>
        private void See(in Wanted piece, bool isListed, float[] leaves)
        {
            var quad = piece.Quad;
            if (!quad.IsBetween || (quad.Painted.Page == 0 && quad.Cover <= 0)) return;
            var reach = (quad.Width + quad.Height) * (quad.Painted.Page == 0 ? .5f : 1);
            int left = Math.Max(0, Column(quad.X - reach)), right = Math.Min(LooksAtHim - 1, Column(quad.X + reach)), top = Math.Max(0, Row(quad.Y - reach)), bottom = Math.Min(LooksAtHim - 1, Row(quad.Y + reach));
            for (var row = top; row <= bottom; row++)
                for (var column = left; column <= right; column++)
                {
                    var at = (row * LooksAtHim) + column;
                    if (!_isHe[at]) continue;
                    var (hides, body, deep) = quad.Painted.Page == 0 ? (OfALine(quad, LookX(column), LookY(row)), 0, default(Depth)) : OfAPiece(piece, LookX(column), LookY(row));
                    if (hides + body <= 0) continue;
                    if (isListed && _manyOnHim < _onHim.Length) _onHim[_manyOnHim++] = (at, hides + body, deep);
                    else leaves[at] *= 1 - Math.Min(quad.Painted.Page == 0 ? EffectSheet.HidesAtMost : EffectSheet.PaintedHidesAtMost, hides + body);
                }

            int Column(float x) => (int)Math.Floor((((x - _giantX) / _giantWide) + 1) / 2 * LooksAtHim);
            int Row(float y) => (int)Math.Floor((((y - _giantY) / _giantHigh) + 1) / 2 * LooksAtHim);
        }

        private static float OfALine(in EffectQuad quad, float x, float y)
        {
            var turn = quad.Turn * (float)Math.PI / 180;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn), aside = x - quad.X, up = (quad.Y - y) / quad.Flat;
            float u = (((aside * cos) + (up * sin)) / quad.Width) + .5f, v = (((up * cos) - (aside * sin)) / quad.Height) + .5f;
            if (!(u >= 0 && u < 1 && v >= 0 && v < 1)) return 0;
            if (quad.IsMirrored) u = Math.Max(0, .99999f - u);
            return quad.Cover * EffectAtlas.CoarseOf(quad.Cell)[(((int)(v * EffectAtlas.Fine) * EffectAtlas.Fine) + (int)(u * EffectAtlas.Fine)) * 2];
        }

        private static (float Rim, float Body, Depth Deep) OfAPiece(in Wanted piece, float x, float y)
        {
            var p = piece.Quad.Painted;
            var hides = In(p.A, p.B, p.C, false, piece.Picture);
            if (hides.Rim < 0) hides = In(p.A, p.C, p.D, true, piece.Picture);
            return hides.Rim < 0 ? (0, 0, default) : hides;

            (float Rim, float Body, Depth Deep) In(in PaintedCorner a, in PaintedCorner b, in PaintedCorner c, bool isSecond, PaintedPicture picture)
            {
                var all = ((b.X - a.X) * (c.Y - a.Y)) - ((c.X - a.X) * (b.Y - a.Y));
                if (Math.Abs(all) < 1e-3f) return (-1, 0, default);
                float s = (((x - a.X) * (c.Y - a.Y)) - ((c.X - a.X) * (y - a.Y))) / all, t = (((b.X - a.X) * (y - a.Y)) - ((x - a.X) * (b.Y - a.Y))) / all;
                if (s < 0 || t < 0 || s + t >= 1 || (isSecond && s <= 0)) return (-1, 0, default);
                const int fine = PaintedBook.Fine;
                var column = Math.Min(fine - 1, Math.Max(0, (int)((a.U + ((b.U - a.U) * s) + ((c.U - a.U) * t) - picture.U0) / (picture.U1 - picture.U0) * fine)));
                var row = Math.Min(fine - 1, Math.Max(0, (int)((a.V + ((b.V - a.V) * s) + ((c.V - a.V) * t) - picture.V0) / (picture.V1 - picture.V0) * fine)));
                var part = ((row * fine) + column) * 4;
                return (Math.Min(1, a.Rim + ((b.Rim - a.Rim) * s) + ((c.Rim - a.Rim) * t)) * picture.Parts[part], Math.Min(1, a.Body + ((b.Body - a.Body) * s) + ((c.Body - a.Body) * t)) * picture.Parts[part + 1],
                    new Depth { A = DeepAt(picture, a), B = DeepAt(picture, b), C = DeepAt(picture, c), S = s, T = t });
            }
        }

        private bool IsOnTheGiant(float x, float y, float far)
        {
            if (Giant is { } shape)
            {
                if (far <= 1) return shape.At(x - _hisFeetX, y - _hisFeetY) >= .5f;
                float beside = _giantWide * (far - 1), over = _giantHigh * (far - 1);
                for (var i = 0; i < 9; i++)
                    if (shape.At(x - _hisFeetX + (((i % 3) - 1) * beside), y - _hisFeetY + (((i / 3) - 1) * over)) > .1f) return true;
                return false;
            }
            float right = (x - _giantX) / _giantWide, down = (y - _giantY) / _giantHigh;
            return (right * right) + (down * down) < far * far;
        }

        /// <summary>1: it lies on him, 0: beside him.</summary>
        private float OnHim(float x, float y)
        {
            if (_hsizeX <= 0) return 0;
            if (Giant is { } shape) return shape.At(x - _hisFeetX, y - _hisFeetY);
            float right = (x - _hisX) / _hsizeX, down = (y - _hisY) / _hisHigh;
            return Part((1 + (HisEdge / 2) - (float)Math.Sqrt((right * right) + (down * down))) / HisEdge);
        }

        /// <summary>One place behind him, or one before the enemy when he strikes from behind that one.</summary>
        private int OrderOf(in FigurePlace place, in BodyShot? shot, int target)
        {
            var his = place.Sorting + (shot?.Order ?? 0);
            var foe = target < 0 ? int.MinValue : _fight.Place(_layout, _fight.Figures[target]).Sorting;
            return his < foe ? foe + 1 : his - 1;
        }

        // ---- The rules of the film. A picture has its middle, or another point of it, at x and y, and is so wide.

        private void Lay(EffectLine line, float age, float x, float y, float ground, float wide)
        {
            var lasts = (float)line.Lasts;
            var part = lasts > 0 ? age / lasts : 1;
            var turn = _way * line.Rot * (float)Math.PI / 180;
            var tall = line.Tall ?? 1;
            var light = PaintedBook.LightOf(_element, line.Tone);
            var thin = line.What switch { "slash_a" or "slash_b" => line.Thin ?? .58f, "comet" => .3f, "burst" or "pillar" or "cone" => line.Thin ?? .75f, _ => 0 };
            (_rest, _heart) = thin > 0 ? (1 - Math.Min(1, thin + .22f), line.What[0] == 's' ? 1 - (thin * .25f) : 1 - (thin / 4)) : (1, 1);
            switch (line.What)
            {
                case "slash_a":
                case "slash_b":
                case "burst":
                case "pillar":
                    {
                        var isSlash = line.What[0] == 's';
                        var i = DrawingOf(line, age);
                        var size = wide * (1 + ((line.Grow ?? .12f) * .3f));
                        Put(_book.Of(line.What)[i], x, y, size, tall, turn, .5f, line.What == "pillar" ? .955f : .5f, line.Alpha ?? 1, light, line.Flip,
                            isSlash && age < .055f ? line.What == "slash_a" ? Form.SlashA : Form.SlashB : Form.Whole, age);
                        var lum = (1 - part) * (1 - part) * (line.Tone == "storm" ? .35f : 1);
                        Glow(x, y - (line.What == "pillar" ? wide * .4f : 0), wide * 1.2f, .10f * lum, 0);
                        break;
                    }
                case "cone":
                    {
                        Put(_book.Of("pillar")[DrawingOf(line, age)], x, y, wide, tall, turn, 1, .5f, 1, light, false, Form.Cone, age);
                        break;
                    }
                case "comet":
                    {
                        float toX = x + (_way * ((line.ToX ?? line.X) - line.X) * Width * _scale), toY = y - (((line.ToY ?? line.Y) - line.Y) * Width * _scale), way = (float)Math.Pow(Part(part), 1.4), there = 1 - Part((age - lasts - (line.Hot ?? 0)) / Fades);
                        float nowX = x + ((toX - x) * way), nowY = y + ((toY - y) * way);
                        Put(_book.Of("comet")[0], nowX, nowY, wide, 1, _way * (float)Math.Atan2(y - toY, (x - toX) * _way), .05f, .5f, there, light, false, Form.Whole, age);
                        Glow(nowX, nowY, wide * .25f, .5f * there, .5f * there);
                        break;
                    }
                case "crack":
                    // The hot lines: once as they are painted, and brighter while it is new.
                    Put(_book.Of("crack")[0], x, ground + 20, wide * Ease(age / .1f), 1, 0, .5f, .49f, (part < .6f ? 1 : 1 - ((part - .6f) / .4f)) * .95f, light, false, Form.Whole, age);
                    break;
                case "aura":
                    {
                        var there = Window(age, lasts);
                        // The film changes the picture 15 times a second and mirrors it, and it goes with each breath of her. Here that would be a flicker.
                        x = Still(x, y).X;
                        Put(_book.Of("aura")[0], x, ground + 30, wide, .9f, 0, .5f, .93f, there, light, false, Form.Whole, age);
                        Glow(x, ground - (wide * .25f), wide * 1.2f, .25f * there, 0);
                        break;
                    }
                case "towers":
                    {
                        var there = Ease(age / .25f) * (part < .86f ? 1 : 1 - ((part - .86f) / .14f));
                        float foot = ground - (.315f * Width) + ((1 - Ease(age / .3f)) * 150), one = wide / 1500;
                        Put(_book.Of("towers")[0], x, foot, wide, 1, 0, .5f, 1, there, PaintedBook.LightOf(_element, _element == Element.Fire ? null : "storm"), false, Form.Whole, age);
                        for (var i = 0; i < Tops.Length; i++)
                            Put(_book.Of("pillar")[((i * 3) % 4) + 3], x + ((70 + (i * 136) - 750) * one), foot - ((560 - Tops[i] + 18) * one) + 6, 87, 1, 0, .5f, .94f, there, light, false, Form.Whole, age);
                        break;
                    }
                case "crater":
                    Crater(age, part, x, ground + 22, wide);
                    break;
                case "rocks":
                    Rocks(line, age, x, ground - 10);
                    break;
                case "embers":
                    Embers(line, age, x, y);
                    break;
                case "gather":
                    Embers(line, age, x, y);
                    var still = Still(x, y);
                    Glow(still.X, still.Y, wide * 1.4f * (.25f + (.5f * Ease(part))), .7f * Ease(part), .35f * Ease(part));
                    break;
                case "glint":
                    Glint(part, x, y, wide, turn);
                    break;
                case "ring":
                    Ring(line, part, x, y, wide);
                    break;
                case "dust":
                    for (var i = 0u; i < 10; i++)
                    {
                        var side = i % 2 == 0 ? 1 : -1;
                        var far = wide * .5f * Ease(part) * (.3f + (.7f * Dice(line, i)));
                        Glow(x + (side * far), ground + 16 - (far * .2f * Dice(line, i + 20)), 110 * (.5f + Dice(line, i + 40)) * (1 + part), .03f * (1 - part), 0); // dull brown in the film
                    }
                    break;
                case "cut":
                    {
                        // The blade was faster than the eye: a slender leaf, nearly white, with an orange edge. The film draws it last of all (play.py, "the only white").
                        float gone = Part((age - .05f) / .07f), there = 1 - (gone * gone * (3 - (2 * gone))), thick = wide * .028f * there;
                        if (there < .03f) break;
                        Add(EffectCell.Leaf, x, y, (thick * 5.2f) + 4, wide * (.45f + (.55f * Ease(age / .04f))), 90 - (turn * 180 / (float)Math.PI), 1, there, there, EffectSheet.HidesAtMost * there);
                        break;
                    }
                case "rays":
                    for (var i = 0u; i < 14; i++)
                    {
                        var way = Dice(line, i) * 2 * (float)Math.PI;
                        var far = 420 + (300 * Dice(line, i + 20));
                        Streak(x + ((float)Math.Cos(way) * far / 2), y + ((float)Math.Sin(way) * far / 2), far, 14 + (26 * Dice(line, i + 40)), -way, .16f * Window(age, lasts), 0);
                    }
                    break;
            }
        }

        /// <summary>How high above their foot the eleven towers carry their fire: as they are drawn, tools/motion/towers.py.</summary>
        private static readonly int[] Tops = { 150, 230, 110, 200, 60, 170, 90, 215, 130, 190, 100 };

        /// <summary>How bright the edge of a crater is.</summary>
        private const float CraterRim = 1.2f;

        private void Crater(float age, float part, float x, float y, float wide)
        {
            var there = Ease(age / .08f) * (part < .7f ? 1 : 1 - ((part - .7f) / .3f));
            Add(EffectCell.Shine, x, y, wide * 1.15f * Ease(age / .1f), wide * 1.15f * Ease(age / .1f), 0, .24f, 0, 0, .5f * there);
            // Its edge glows, and a little of its inside: as long as it is there.
            var burns = there * (part < .5f ? 1 : (1 - part) * 2);
            Circle(x, y, wide * .5f * Ease(age / .1f), .24f, wide * .1f, CraterRim * burns, 0);
            Circle(x, y, wide * .31f * Ease(age / .1f), .24f, wide * .09f, CraterRim * .4f * burns, 0);
            var stones = _book.Of("stones");
            for (var i = 0; i < 13; i++)
            {
                var turn = (i / 13f * 6.283f) + .2f;
                Put(stones[i % stones.Length], x + ((float)Math.Cos(turn) * wide * .5f), y + ((float)Math.Sin(turn) * wide * .12f) - (10 * (float)Math.Sin(Math.Min(age / .12f, 1) * 3.14f)),
                    180 * _scale * (.36f + (.16f * (i % 3))) * Ease(age / .06f) * (part < .8f ? 1 : (1 - part) * 5), 1, i * 1.7f, .5f, .5f, 1, OfAStone, false, Form.Whole, age);
            }
        }

        // The film rolls its stones with a dice that we do not have. Of 3000 seeds of ours these are the ones whose stones lie most like those: with the plain ones a heap lay before the legs of the giant.
        private static float Fall(EffectLine line, uint at) => EffectShapes.Noise(line.Seed switch { null => 2066u, 77 => 1592u, { } seed => (uint)seed + 1000 }, at);

        /// <summary>The stones are painted with the glow of fire at their edge. For another element they are of its color, as all else.</summary>
        private int OfAStone => PaintedBook.LightOf(_element, _element == Element.Fire ? null : "deep");

        private void Rocks(EffectLine line, float age, float x, float y)
        {
            var stones = _book.Of("stones");
            var fades = Math.Min(1, (1.5f - age) / .2f);
            for (var i = 0u; i < (line.Count ?? 14) && fades > 0; i++)
            {
                double way = .25 + (2.65 * Fall(line, i)), far = (line.Reach ?? .9f) * Width * _scale * (.5 + (.75 * Fall(line, i + 50))) * age;
                float nowX = x + (_way * (float)(Math.Cos(way) * far)), nowY = y - (float)(Math.Sin(way) * far * 1.25) + (1.5f * Width * age * age);
                if (nowY >= y + 70 && age >= .2f) continue;
                Put(stones[(int)(Fall(line, i + 100) * stones.Length) % stones.Length], nowX, nowY, (line.Size ?? 70) * _scale * (.35f + (.85f * Fall(line, i + 150))) * (1 + (age * .5f)), 1, (Fall(line, i + 200) - .5f) * 18 * age, .5f, .5f, fades, OfAStone, false, Form.Whole, age);
            }
        }

        /// <summary>Sparks that fly out and cool down, or come in from all sides ("gather").</summary>
        private void Embers(EffectLine line, float age, float x, float y)
        {
            var comes = line.What == "gather";
            var count = line.Count ?? (comes ? 46 : 60);
            if (_plays >= Crowd) count /= 3;
            float reach = (line.Reach ?? (comes ? .45f : .5f)) * Width * _scale, up = (comes ? 0 : line.Up ?? .25f) * Width * _scale, falls = (line.Gravity ?? 0) * Width * _scale, spreads = line.Spread ?? 6.28f, wide = (line.Wide ?? 0) * Width * _scale;
            var lasts = (float)line.Lasts;
            for (var i = 0u; i < count; i++)
            {
                var begins = Dice(line, i + 300) * (comes ? .6f * lasts : wide > 0 ? .3f * lasts : .03f);
                var part = (age - begins) / (lasts * (.5f + (.8f * Dice(line, i + 600))));
                if (part < 0 || part > 1) continue;
                var way = (line.Angle ?? 0) + ((Dice(line, i) - .5f) * spreads);
                var dice = Dice(line, i + 900);
                float cos = (float)Math.Cos(way) * _way, sin = (float)Math.Sin(way), far = reach * (.25f + (dice * (float)Math.Sqrt(dice))), aside = (Dice(line, i + 1200) - .5f) * wide;
                var (nowX, nowY) = At(part);
                var (wasX, wasY) = At(Math.Max(0, part - .05f));
                float right = nowX - wasX, above = wasY - nowY, light = comes ? Math.Min(part * 3, 1) : 1 - part, thick = (comes ? 6 : line.Thick ?? 6) * (.5f + (.8f * (1 - part)));
                Streak((nowX + wasX) / 2, (nowY + wasY) / 2, (float)Math.Sqrt((right * right) + (above * above)) + (thick * 3), thick * 3, (float)Math.Atan2(above, right), 1.6f * light, 1.2f * light * (1 - part));

                (float X, float Y) At(float when)
                {
                    var gone = far * (comes ? 1 - (float)Math.Pow(when, 1.7) : 1 - (float)Math.Pow(1 - when, 2.4));
                    return (x + aside + (cos * gone), y - (sin * gone) - (up * when * when) + (falls * when * when));
                }
            }
        }

        private void Glint(float part, float x, float y, float wide, float turn)
        {
            var there = part < .87f ? (float)Math.Pow(Math.Max(0, Math.Sin(Math.Min(part * 1.15f, 1) * Math.PI)), .6) : 0;
            var far = wide * (.5f + (.6f * Ease(part * 2))) * 1.5f;
            Glow(x, y, wide * .55f, .7f * there, .5f * there);
            for (var i = 0; i < 4; i++)
            {
                var one = i < 2 ? 1 : .45f;
                var way = turn + (i == 0 ? 0 : i == 1 ? (float)Math.PI / 2 : i == 2 ? (float)Math.PI / 4 : -(float)Math.PI / 4);
                Streak(x, y, far * one, 20, way, there * one, there * one);
            }
        }

        private void Ring(EffectLine line, float part, float x, float y, float wide)
        {
            var there = (float)Math.Pow(1 - part, 1.2);
            Circle(x, y, wide * .5f * Ease(part), line.Flat ?? 1, (((line.Thick ?? 16) * (1 - part)) + 1) * 3.2f, .5f * there, .28f * there);
        }

        /// <summary>A circle of light, lying on the ground when it is flat.</summary>
        private void Circle(float x, float y, float far, float flat, float thick, float light, float hot)
        {
            const int pieces = 30;
            for (var i = 0; i < pieces; i++)
            {
                double way = i * 2 * Math.PI / pieces, half = Math.PI / pieces;
                float ax = (float)Math.Cos(way - half) * far, ay = (float)Math.Sin(way - half) * far * flat, bx = (float)Math.Cos(way + half) * far, by = (float)Math.Sin(way + half) * far * flat;
                float right = bx - ax, down = by - ay, length = (float)Math.Sqrt((right * right) + (down * down));
                Streak(x + ((ax + bx) / 2), y + ((ay + by) / 2), (length * 2.4f) + 4, thick * (flat < 1 ? .45f + (.55f * Math.Abs((float)Math.Sin(way))) : 1), (float)Math.Atan2(-down, right), light, hot);
            }
        }

        /// <summary>A soft light, so wide in all.</summary>
        private void Glow(float x, float y, float wide, float light, float hot)
        {
            if (light > .01f) Add(EffectCell.Shine, x, y, wide, wide, 0, 1, light, 0, 0);
            if (hot > .01f) Add(EffectCell.Glint, x, y, wide * .4f, wide * .4f, 0, 1, 0, hot, 0);
        }

        /// <param name="turn">Against the clock, on the glass.</param>
        private void Streak(float x, float y, float length, float thick, float turn, float light, float hot)
        {
            var degrees = turn * 180 / (float)Math.PI;
            if (light > .01f || hot > .01f) Add(EffectCell.Ember, x, y, thick, length, degrees - 90, 1, light, hot, 0);
        }

        private void Add(EffectCell cell, float x, float y, float wide, float high, float degrees, float flat, float light, float core, float cover)
        {
            if (wide < 1 || high < 1 || _count == _wanted.Length) return;
            ref var wanted = ref _wanted[_count];
            wanted.Blow = _blow;
            var isGold = _element == Element.Fire;
            if (_plays >= Crowd) (light, core, cover) = (light / _plays, core / _plays, cover / _plays); // over each other they are as bright as one
            if (_isBetween && cover == 0) (light, core) = (light * Over(x, y), core * Over(x, y));
            if (isGold) (light, core) = (light * EffectSheet.GoldLight, core * EffectSheet.GoldCore);
            wanted.Quad = new EffectQuad
            {
                Cell = cell,
                Element = _element,
                X = x,
                Y = y,
                Width = wide,
                Height = high,
                Turn = degrees,
                Flat = flat,
                Light = light * _strength,
                Core = core * _strength,
                Cover = cover * _strength,
                Layer = EffectLayer.Impact,
                IsBetween = _isBetween,
                IsGold = isGold,
            };
            if (_limit.Sparks(wanted.Quad)) _count++;
        }

        private float Over(float x, float y) => 1 - ((1 - GlowOverHim) * OnHim(x, y));

        /// <summary>She moves so much and more while she stands.</summary>
        private const float Breath = 120;

        /// <summary>Where she stood when she last went further than that.</summary>
        private (float X, float Y) Still(float x, float y)
        {
            ref var last = ref _still[_figure];
            if (Math.Abs(x - last.X) > Breath || Math.Abs(y - last.Y) > Breath) last = (x, y);
            return last;
        }

        private readonly (float X, float Y)[] _still;
        private int _figure;
        private float _glow = 1;

        private const int MostInARow = 32;

        private enum Form { Whole, SlashA, SlashB, Cone }

        /// <summary>A picture in pieces. Each corner knows how much of it is there.</summary>
        /// <param name="wide">Of the whole picture, also of what is empty of it.</param>
        /// <param name="turn">With the clock, in radians, round the point of the picture that is at x and y.</param>
        private void Put(PaintedPicture picture, float x, float y, float wide, float tall, float turn, float pointX, float pointY, float alpha, int light, bool isFlipped, Form form, float age)
        {
            alpha *= _strength;
            if (alpha <= .004f || wide < 1) return;
            // The cone is the column laid down and spread: its foot is the point.
            float frameWide = form == Form.Cone ? 720 : picture.Wide, frameHigh = form == Form.Cone ? 620 : picture.High, one = wide / frameWide;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn), mirror = _way * (isFlipped ? -1 : 1);
            float sizeX = (picture.Right - picture.Left) * wide / picture.Wide, sizeY = (picture.Bottom - picture.Top) * wide / picture.Wide * tall;
            // Cut where the places of the gate meet: so each piece is in one of them, and is counted where it is. A cone is bent, and is laid in small parts first.
            var grid = _limit.Grid;
            int columns = form == Form.Cone ? Parts(sizeX) : 1, rows = form == Form.Cone ? Parts(sizeY) : 1;
            // Before a giant what is dark or red goes, and what burns bright stays: the same for the whole picture, or one would see its pieces.
            float allRim = 0, allBody = 0, allRimLight = 0, allBodyLight = 0;
            for (var i = 0; i < picture.Parts.Length; i += 4) (allRim, allBody, allRimLight, allBodyLight) = (allRim + picture.Parts[i], allBody + picture.Parts[i + 1], allRimLight + picture.Parts[i + 2], allBodyLight + picture.Parts[i + 3]);
            float rimThere = Left(allRim, allRimLight), bodyThere = Left(allBody, allBodyLight);
            for (var row = 0; row < rows; row++)
                for (var column = 0; column < columns; column++)
                {
                    float left = column / (float)columns, right = (column + 1f) / columns, top = row / (float)rows, bottom = (row + 1f) / rows;
                    _whole[0] = At(left, top);
                    _whole[1] = At(left, bottom);
                    _whole[2] = At(right, bottom);
                    _whole[3] = At(right, top);
                    float fromX = _whole[0].X, toX = fromX, fromY = _whole[0].Y, toY = fromY;
                    for (var i = 1; i < 4; i++) (fromX, toX, fromY, toY) = (Math.Min(fromX, _whole[i].X), Math.Max(toX, _whole[i].X), Math.Min(fromY, _whole[i].Y), Math.Max(toY, _whole[i].Y));
                    int firstX = Math.Max(0, (int)fromX), lastX = Math.Min(LightGate.Columns - 1, (int)toX), firstY = Math.Max(0, (int)fromY), lastY = Math.Min(LightGate.Rows - 1, (int)toY);
                    if (toX < 0 || toY < 0) continue;
                    for (var y1 = firstY; y1 <= lastY; y1++)
                        for (var x1 = firstX; x1 <= lastX; x1++) Lay(Cut(x1, y1), x1, y1);
                }

            int Parts(float size) => Math.Min(MostInARow, Math.Max(1, (int)Math.Ceiling(size / grid.Wide / (_plays > Crowd ? 2 : _plays == Crowd ? 1.25f : 1))));

            Point At(float across, float down)
            {
                var corner = Corner(across, down);
                return new Point { X = (corner.X - grid.Left) / grid.Wide, Y = (corner.Y - grid.Top) / grid.High, Across = across, Down = down };
            }

            // What _cut has now, in one place.
            void Lay(int corners, int inColumn, int inRow)
            {
                if (corners < 3) return;
                float all = 0, rim = 0, body = 0, rimLight = 0, bodyLight = 0, many = 0;
                for (var i = 2; i < corners; i++) all += AreaOf(_cut[0], _cut[i - 1], _cut[i]);
                if (all < SmallestPiece) return;
                float fromAcross = 1, toAcross = 0, fromDown = 1, toDown = 0, middleAcross = 0, middleDown = 0;
                for (var i = 0; i < corners; i++)
                {
                    ref var at = ref _cut[i];
                    (fromAcross, toAcross, fromDown, toDown) = (Math.Min(fromAcross, at.Across), Math.Max(toAcross, at.Across), Math.Min(fromDown, at.Down), Math.Max(toDown, at.Down));
                    (middleAcross, middleDown) = (middleAcross + (at.Across / corners), middleDown + (at.Down / corners));
                }
                const int fine = PaintedBook.Fine;
                var isEmpty = true; // a piece can have only the edge of what is painted in it, and without that edge one would see where it ends
                for (var i = (int)(fromDown * fine); i < Math.Min(fine, (toDown * fine) + 1); i++)
                    for (var k = (int)(fromAcross * fine); k < Math.Min(fine, (toAcross * fine) + 1); k++)
                    {
                        isEmpty &= picture.Parts[((i * fine) + k) * 4] + picture.Parts[(((i * fine) + k) * 4) + 1] < .02f;
                        if (IsWithin(corners, (k + .5f) / fine, (i + .5f) / fine)) Look(i, k);
                    }
                if (isEmpty || IsNothing()) return;
                if (many == 0) Look(Math.Min(fine - 1, (int)(middleDown * fine)), Math.Min(fine - 1, (int)(middleAcross * fine)));
                for (var i = 1; i + 1 < corners && _count < _wanted.Length; i += 2)
                {
                    ref var wanted = ref _wanted[_count];
                    ref var quad = ref wanted.Quad;
                    ref var last = ref _cut[Math.Min(corners - 1, i + 2)];
                    ref var p = ref quad.Painted;
                    (p.Page, p.Light, p.Glow, wanted.Picture) = (picture.Page, light, _glow, picture);
                    wanted.Blow = _blow;
                    (p.A, p.B, p.C, p.D) = (OnTheSeam(_cut[0]), OnTheSeam(_cut[i]), OnTheSeam(_cut[i + 1]), OnTheSeam(last));
                    wanted.There = (p.A.Rim + p.B.Rim + p.C.Rim + p.D.Rim) / 4;
                    if (wanted.There <= .004f) continue;
                    wanted.IsDrawn = form is Form.SlashA or Form.SlashB;
                    if (wanted.IsDrawn) wanted.Grown = (GrownAt(_cut[0]), GrownAt(_cut[i]), GrownAt(_cut[i + 1]), GrownAt(last));
                    wanted.Hot = (p.A.Body + p.B.Body + p.C.Body + p.D.Body) / 4 / wanted.There;
                    (wanted.Rim, wanted.Body, wanted.RimLight, wanted.BodyLight) = (rim / many, body / many, PaintedBook.LightIn(light, rim, rimLight) / many, PaintedBook.LightIn(light, body, bodyLight) / many);
                    // For the limits of light: a box of the same share of a place, round its middle.
                    float first = AreaOf(_cut[0], _cut[i], _cut[i + 1]), second = AreaOf(_cut[0], _cut[i + 1], last), size = (float)Math.Sqrt(Math.Min(.999f, first + second));
                    if (first + second < SmallestPiece / 4) continue;
                    var share = first / (first + second);
                    quad.X = grid.Left + (grid.Wide * InPlace((_cut[0].X + _cut[i + 1].X + (_cut[i].X * share) + (last.X * (1 - share))) / 3, inColumn));
                    quad.Y = grid.Top + (grid.High * InPlace((_cut[0].Y + _cut[i + 1].Y + (_cut[i].Y * share) + (last.Y * (1 - share))) / 3, inRow));
                    (quad.Width, quad.Height, quad.Turn, quad.Flat, quad.IsMirrored) = (grid.Wide * size, grid.High * size, 0, 1, false);
                    (quad.Cell, quad.Element, quad.Layer, quad.IsBetween, quad.IsGold) = (EffectAtlas.Whole, _element, EffectLayer.Impact, _isBetween, false);
                    (quad.Light, quad.Core, quad.Cover) = (0, 0, 0);
                    if (_limit.Wants(quad, wanted.Rim + (wanted.Body * wanted.Hot), LightOf(wanted), wanted.There)) _count++;
                }

                // Beside what is painted there is not one pixel, and to fill the field with that costs as much as with fire (T-239).
                bool IsNothing()
                {
                    float besideDown = Beside / (picture.Bottom - picture.Top), besideAcross = Beside / (picture.Right - picture.Left);
                    for (var i = (int)Math.Max(0, (fromDown - besideDown) * fine); i < Math.Min(fine, (toDown + besideDown) * fine); i++)
                        for (var k = (int)Math.Max(0, (fromAcross - besideAcross) * fine); k < Math.Min(fine, (toAcross + besideAcross) * fine); k++)
                            for (var c = 0; c < 4; c++)
                                if (picture.Parts[(((i * fine) + k) * 4) + c] > 0) return false;
                    return true;
                }

                void Look(int down, int across)
                {
                    var at = ((down * PaintedBook.Fine) + across) * 4;
                    rim += picture.Parts[at];
                    body += picture.Parts[at + 1];
                    rimLight += picture.Parts[at + 2];
                    bodyLight += picture.Parts[at + 3];
                    many++;
                }
            }

            // The gate asks for the middle.
            static float InPlace(float at, int place) => Math.Min(place + .95f, Math.Max(place + .05f, at));

            float Left(float covers, float light) => _rest + ((_heart - _rest) * Part(((light / Math.Max(1e-4f, covers)) - HotFrom) / (HotAll - HotFrom)));

            // It is drawn along its way in three pictures.
            float GrownAt(in Point at)
            {
                var isA = form == Form.SlashA;
                var angle = Math.Atan2(picture.Top + (at.Down * (picture.Bottom - picture.Top)) - ((isA ? .5 : .52) * picture.High), picture.Left + (at.Across * (picture.Right - picture.Left)) - ((isA ? .62 : .45) * picture.Wide));
                angle = isA ? (-angle + (4 * Math.PI)) % (2 * Math.PI) : (angle + 3 + (2 * Math.PI)) % (2 * Math.PI);
                return Part((float)(((isA ? .5 : 0) + ((age + .017) / .055 * (isA ? 5.6 : 6)) - angle) * 3));
            }

            // Two pieces meet on the line between two places. Worked out for each of them it is not quite the same line, and the field showed through as a row of dashes (T-264).
            PaintedCorner OnTheSeam(in Point at)
            {
                var corner = Corner(at.Across, at.Down);
                float seamX = (float)Math.Round(at.X), seamY = (float)Math.Round(at.Y);
                if (Math.Abs(at.X - seamX) < NearASeam) corner.X = grid.Left + (grid.Wide * seamX);
                if (Math.Abs(at.Y - seamY) < NearASeam) corner.Y = grid.Top + (grid.High * seamY);
                return corner;
            }

            PaintedCorner Corner(float across, float down)
            {
                float pixelX = picture.Left + (across * (picture.Right - picture.Left)), pixelY = picture.Top + (down * (picture.Bottom - picture.Top)), strong = alpha;
                float shareX = pixelX / picture.Wide, shareY = pixelY / picture.High;
                if (form == Form.Cone)
                {
                    float up = Part((.95f - shareY) / .93f), aside = Math.Max(-1, Math.Min(1, (shareX - .5f) / .42f));
                    // The column is wider than the cone: it goes out at the two sides and is not cut off there, and not over so short a way that one sees a straight line (T-264).
                    strong *= Part((up - .02f) / .08f) * Part((1 - Math.Abs(aside)) / .5f);
                    (pixelX, pixelY) = (720 * (1 - up), 310 + (aside * (26 + (284 * (float)Math.Pow(up, .8)))));
                }
                float moveX = (pixelX - (pointX * frameWide)) * one * mirror, moveY = (pixelY - (pointY * frameHigh)) * one * tall;
                float nowX = x + (moveX * cos) - (moveY * sin), nowY = y + (moveX * sin) + (moveY * cos), onHim = _isBetween ? OnHim(nowX, nowY) : 0;
                return new PaintedCorner
                {
                    X = nowX,
                    Y = nowY,
                    U = picture.U0 + (across * (picture.U1 - picture.U0)),
                    V = picture.V0 + (down * (picture.V1 - picture.V0)),
                    Rim = strong * (1 - (onHim * (1 - rimThere))),
                    Body = strong * (1 - (onHim * (1 - bodyThere))),
                };
            }
        }

        // A corner of a piece, in places of the gate, and where it is in the picture, from its upper left.
        private struct Point
        {
            public float X, Y, Across, Down;
        }

        /// <summary>In pixels of a picture: so near the filter of the graphics chip still finds one. Itself it reaches one far, and painted.py lets the parts begin at whole pixels, half of one beside.</summary>
        private const float Beside = 2;

        /// <summary>In shares of a place: what is less is not laid.</summary>
        private const float SmallestPiece = .002f, NearASeam = .001f;

        private readonly Point[] _whole = new Point[4];
        private Point[] _cut = new Point[12], _spare = new Point[12];

        /// <summary>What of the part in _whole lies in one place, into _cut: cut along one side of the place after the other.</summary>
        /// <returns>How many corners it has.</returns>
        private int Cut(int column, int row)
        {
            var many = 4;
            Array.Copy(_whole, _cut, 4);
            for (var side = 0; side < 4 && many > 2; side++)
            {
                var now = 0;
                var (a, b) = (CornerOf(column, row, side), CornerOf(column, row, (side + 1) % 4));
                for (var i = 0; i < many; i++)
                {
                    ref var from = ref _cut[i];
                    ref var to = ref _cut[(i + 1) % many];
                    float one = Inside(from), two = Inside(to);
                    if (one >= 0) _spare[now++] = from;
                    if ((one >= 0) == (two >= 0)) continue;
                    var part = one / (one - two);
                    _spare[now++] = new Point { X = from.X + ((to.X - from.X) * part), Y = from.Y + ((to.Y - from.Y) * part), Across = from.Across + ((to.Across - from.Across) * part), Down = from.Down + ((to.Down - from.Down) * part) };
                }
                (_cut, _spare, many) = (_spare, _cut, now);

                float Inside(in Point at) => ((at.X - a.X) * (b.Y - a.Y)) - ((at.Y - a.Y) * (b.X - a.X));
            }
            return many;
        }

        /// <summary>The corners of a place, one after the other round it, from the upper left down.</summary>
        private static (float X, float Y) CornerOf(int column, int row, int corner) => (column + (corner >= 2 ? 1 : 0), row + (corner is 1 or 2 ? 1 : 0));

        private static float AreaOf(in Point a, in Point b, in Point c) => Math.Abs(((b.X - a.X) * (c.Y - a.Y)) - ((c.X - a.X) * (b.Y - a.Y))) / 2;

        /// <summary>This point of the picture lies in _cut.</summary>
        private bool IsWithin(int corners, float across, float down)
        {
            var way = 0;
            for (var i = 0; i < corners; i++)
            {
                ref var a = ref _cut[i];
                ref var b = ref _cut[(i + 1) % corners];
                var side = Math.Sign(((b.Across - a.Across) * (down - a.Down)) - ((across - a.Across) * (b.Down - a.Down)));
                if (side * way < 0) return false;
                if (side != 0) way = side;
            }
            return true;
        }

        /// <summary>The light of a piece as Impact counts it, when all of it is there.</summary>
        private static (float All, float Lost) LightOf(in Wanted piece) => ((piece.RimLight + (piece.BodyLight * piece.Hot)) * piece.Quad.Painted.Glow * (1 + EffectSheet.StillShines), (piece.RimLight + (piece.BodyLight * piece.Hot * piece.Hot)) * piece.Quad.Painted.Glow * EffectSheet.StillShines);

        /// <summary>Impact makes light of Core with the color of the element: so much of it (LightPainter).</summary>
        private static float LightOfCore(Element element) => EffectSheet.Tints[(int)element] + ((1 - EffectSheet.Tints[(int)element]) * .65f);

        /// <summary>Thinner than this a line would be none.</summary>
        private const float Thinnest = .3f;

        /// <summary>The white of the blade belongs to its fire. Where the last gate holds that back, a pale blade would hang over him alone (T-264).</summary>
        private const float BurnsWithACut = .25f;

        /// <summary>Glows as large as half of the field. A phone pays for each of them as for all the fire, and where one goes and the next one comes the fourth is not missed.</summary>
        private const int MostGlows = 3;

        private bool HasItsFire(int blow)
        {
            for (var i = 0; i < _count; i++)
                if (_wanted[i].Blow == blow && _wanted[i].Quad.Painted.Page > 0 && _wanted[i].There * _limit.Share(i) >= BurnsWithACut) return true;
            return false;
        }

        /// <summary>As much of it as may be.</summary>
        private bool Has(int item, out EffectQuad quad)
        {
            ref var wanted = ref _wanted[item];
            quad = wanted.Quad;
            if (quad.Painted.Page == 0)
            {
                var share = _limit.Share(item);
                if (share == 1) return true;
                if (share <= .004f) return false;
                // A line gets thinner, not paler. But one that crosses several places does get paler: the gate looks at the middle of each, and there a thin line is as bright as a wide one.
                if (quad.Cell == EffectCell.Ember && _limit.IsInOnePlace(item))
                {
                    var thin = Math.Max(Thinnest, share);
                    quad.Width *= thin;
                    share /= thin;
                }
                (quad.Light, quad.Core, quad.Cover) = (quad.Light * share, quad.Core * share, quad.Cover * share);
                return true;
            }
            var fire = _limit.Share(item);
            var part = wanted.There * fire;
            if (part <= .003f) return false;
            var glow = item < _stoodNow ? 1 : _limit.Glow;
            quad.Painted.Glow *= glow;
            Weaken(ref quad.Painted.A);
            Weaken(ref quad.Painted.B);
            Weaken(ref quad.Painted.C);
            Weaken(ref quad.Painted.D);
            quad.Cover = (wanted.Rim + (wanted.Body * wanted.Hot)) * part;
            var (all, lost) = LightOf(wanted);
            (quad.Core, quad.Light) = ((all - (lost * part)) * glow * part / LightOfCore(quad.Element), 0);
            return true;

            void Weaken(ref PaintedCorner corner) => (corner.Rim, corner.Body) = (corner.Rim * fire, corner.Body * fire);
        }

        private static float Dice(EffectLine line, uint at) => EffectShapes.Noise((uint)(line.Seed ?? 5) + 1000, at);
        private static float Part(float share) => share > 0 ? Math.Min(1, share) : 0;

        private static float Ease(float share)
        {
            var left = 1 - Part(share);
            return 1 - (left * left * left);
        }

        /// <summary>It comes, stays and goes.</summary>
        private static float Window(float age, float lasts)
        {
            float comes = Part(age / .12f), goes = Part((lasts - age) / .15f);
            return comes * comes * (3 - (2 * comes)) * goes;
        }

        private static MotionAction? ActionOf(ActionSlot slot) => slot switch
        {
            ActionSlot.Basic => MotionAction.Basic,
            ActionSlot.Skill => MotionAction.Skill,
            ActionSlot.Arts => MotionAction.Arts,
            ActionSlot.TrueArts => MotionAction.TrueArts,
            ActionSlot.SuperArts => MotionAction.SuperArts,
            _ => null,
        };

        private struct Wanted
        {
            /// <summary>Of a painted piece: from which it is cut.</summary>
            public PaintedPicture Picture;

            /// <summary>Of whom and of which of his hits it is.</summary>
            public int Blow;

            public EffectQuad Quad;
            public float Rim, Body, RimLight, BodyLight;

            /// <summary>How much of the burning rim is there, on the whole, and how much there is of the rest for each part of that.</summary>
            public float There, Hot;

            /// <summary>Of a stroke that is still drawn: how much of each corner is there already.</summary>
            public bool IsDrawn;
            public (float A, float B, float C, float D) Grown;
        }
    }
}
