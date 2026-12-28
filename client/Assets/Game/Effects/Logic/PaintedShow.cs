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
    public sealed class PaintedShow
    {
        /// <summary>The most pieces of painted pictures, sparks and lines in one picture of the fight.</summary>
        public const int MostPieces = 2600;

        private const float Width = BodyShow.Width, FilmBoss = .335f;

        /// <summary>Whoever is no giant is so much smaller than the enemy of the film, and what burns on him too.</summary>
        private const float OnSomebodySmall = .62f;

        /// <summary>So many who paint at once get fewer sparks each and larger pieces: together they still are more than one alone.</summary>
        private const int Crowd = 3;

        /// <summary>So many pictures a second of the fire round a hero who gathers strength.</summary>
        private const float AuraPictures = 1.5f;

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

        public PaintedShow(Fight fight, MotionShow motion, BodyShow bodies, PaintedBook book)
        {
            (_fight, _motion, _bodies, _book) = (fight, motion, bodies, book);
            _heroes = fight.Figures.Count;
        }

        /// <summary>
        /// The sorting (FigurePlace.Sorting) of what lies between the one who is struck and the one who strikes: the painted effects before the enemy do.
        /// </summary>
        public int Between { get; private set; } = FigurePlace.FirstSorting;

        /// <summary>How many pieces the last picture had. More than <see cref="MostPieces"/> are never drawn.</summary>
        public int Pieces => _count;

        /// <summary>
        /// His sheet paints this action, so the small shapes stay away. Only the sheet that still plays counts: the blow that wins the fight ends it in
        /// the same tick, what is left of its fire goes out, and without the small shapes that blow would have none.
        /// </summary>
        public bool Paints(int source, ActionSlot slot)
        {
            if (source < 0) return false;
            var action = ActionOf(slot);
            return action != null && _motion.Of(source) is { } now && now.Action == action && now.Sheet.Effects.Length > 0;
        }

        internal void Forget()
        {
            _limit.Forget();
            (_stood, _isShown) = (0, false);
        }

        /// <summary>This picture came to the glass. The three maps are as for <see cref="Draw(double, bool, FieldLayout, EffectSheet, EffectSheet, LightMap, LightMap, LightMap)"/>, now with the fire.</summary>
        internal void Seen(LightMap behind, LightMap on, LightMap over)
        {
            if (_isShown) (_shown, _next, _stood, _isShown) = (_next, _shown, _coming, false);
            Shine(behind);
            _limit.See(behind, on, over);
        }

        /// <summary>Once for each picture, when everything else is on the two sheets.</summary>
        /// <param name="behind">What lies behind the fire, <paramref name="on"/> the same place as it, and <paramref name="over"/> it.</param>
        internal void Draw(double now, bool isCalm, FieldLayout layout, EffectSheet under, EffectSheet over, LightMap behind, LightMap on, LightMap above)
        {
            (_count, _layout, _between) = (0, layout, int.MaxValue);
            Shine(behind);
            _limit.Begin(now, layout, _fight.Gate.View, behind, on, above);
            for (var i = 0; i < _stood; i++)
            {
                ref var piece = ref _shown[i];
                if (piece.IsBrief) continue;
                StayOnTheGlass(ref piece, _fight.Gate.View);
                if (!(piece.Quad.Painted.Page == 0 ? _limit.Sparks(piece.Quad, piece.X, piece.Y, true) : _limit.Wants(piece.Quad, piece.Rim + (piece.Body * HotOf(piece.Quad.Painted)), LightOf(piece, HotOf(piece.Quad.Painted)), true))) break;
                _wanted[_count++] = piece;
            }
            _viewOfShown = _fight.Gate.View;
            var kept = _count;
            _plays = 0;
            for (var i = 0; i < _heroes; i++) _plays += (_motion.Leaving(i) != null ? 1 : 0) + (_motion.Of(i) != null ? 1 : 0);
            for (var i = 0; i < _heroes; i++)
            {
                if (_motion.Leaving(i) is { } before) Draw(before, i);
                if (_motion.Of(i) is { } play) Draw(play, i);
            }
            // Else it stays: the last gate can hold a picture for longer than its fire lasts.
            if (_between != int.MaxValue) Between = _between;
            _limit.Solve(isCalm);
            _coming = 0;
            int roomUnder = EffectShow.MostUnder - under.Count, roomOver = EffectShow.MostOver - over.Count;
            for (var i = 0; i < _count; i++)
            {
                if (!Has(i, i < kept, out var quad)) continue;
                if ((quad.IsBetween ? roomOver-- : roomUnder--) <= 0 || _coming == MostPieces) continue;
                (quad.IsBetween ? over : under).Add(quad);
                (_next[_coming], _next[_coming++].Quad) = (_wanted[i], quad);
            }
            (_isShown, _viewOfShown) = (true, _fight.Gate.View);
        }

        private FieldView _viewOfShown;

        /// <summary>The camera moves on, and what stays from the picture before does not go with it: else it would be somewhere else.</summary>
        private void StayOnTheGlass(ref Wanted piece, FieldView view)
        {
            ref var quad = ref piece.Quad;
            if (view.Is(_viewOfShown)) return;
            var size = _viewOfShown.Zoom / view.Zoom;
            (quad.X, quad.Y) = Move(quad.X, quad.Y);
            (piece.X, piece.Y) = Move(piece.X, piece.Y);
            (quad.Width, quad.Height) = (quad.Width * size, quad.Height * size);
            if (quad.Painted.Page == 0) return;
            ref var p = ref quad.Painted;
            (p.A.X, p.A.Y) = Move(p.A.X, p.A.Y);
            (p.B.X, p.B.Y) = Move(p.B.X, p.B.Y);
            (p.C.X, p.C.Y) = Move(p.C.X, p.C.Y);
            (p.D.X, p.D.Y) = Move(p.D.X, p.D.Y);

            (float X, float Y) Move(float x, float y)
            {
                var at = _viewOfShown.OnGlass(x, y);
                return view.InField(at.X, at.Y);
            }
        }

        // The fire of the picture before, as it was on the glass: where a new one would be a flash too many it stays.
        private Wanted[] _shown = new Wanted[MostPieces], _next = new Wanted[MostPieces];
        private int _stood, _coming;
        private bool _isShown;

        /// <summary>The last gate held it back.</summary>
        internal void IsNotShown() => _isShown = false;

        /// <summary>It came with less light.</summary>
        internal void IsShown(float share)
        {
            for (var i = 0; i < _coming; i++) _next[i].Quad.Dim(share);
        }

        /// <summary>The after-images of whoever leaps, as Motion shows them to the gate (BodyShow, Shine): a sheet that nobody else can see.</summary>
        private void Shine(LightMap map)
        {
            for (var i = 0; i < _heroes; i++)
            {
                if (_bodies.Of(i) is not { Picture: { } } shot) continue;
                var his = _fight.Place(_layout, _fight.Figures[i]);
                for (var k = 1; k <= shot.Ghosts; k++)
                {
                    var (x, y, alpha) = shot.Ghost(k, 1);
                    var light = BodyLight.OfGhost(alpha);
                    var ((left, right), (top, bottom)) = (map.Across(x - (his.Width / 2), x + (his.Width / 2)), map.Down(y - his.Height, y));
                    for (var row = top; row <= bottom; row++)
                        for (var column = left; column <= right; column++) map.Lay(column, row, 0, light);
                }
            }
        }

        private void Draw(SheetPlay play, int figure)
        {
            var effects = play.Sheet.Effects;
            var him = _fight.Figures[figure];
            _element = him.Unit.Config.Element;
            // The film shows a hero, who looks to the left.
            _way = him.IsEnemy ? -1 : 1;
            for (var layer = Layer.Back; layer <= Layer.Over; layer++)
                foreach (var line in effects)
                    if (line.Layer == layer && play.Shows(line, out var age, line.What == "embers" ? .4f * (float)line.Lasts : 0)) Draw(play, him, line, age);
        }

        private void Draw(SheetPlay play, Figure him, EffectLine line, float age)
        {
            var target = play.TargetOf(line);
            var place = _fight.PlaceSeen(_layout, him);
            var shot = _bodies.Of(him.Unit.Index);
            float x = place.X, ground = place.FeetY, y = ground;
            (_scale, _strength, _isBetween) = (1, play.Strength, line.Layer >= Layer.Mid);
            switch (line.From)
            {
                case Origin.Enemy:
                    if (target < 0) return;
                    var foe = _fight.Figures[target];
                    var at = _fight.PlaceSeen(_layout, foe);
                    (x, y, ground) = (at.X, at.FeetY, at.FeetY);
                    if (!foe.IsGiant) _scale = OnSomebodySmall;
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

        /// <summary>The stand-ins of the bosses are about half as high as the giant of the film. For whoever compares with it.</summary>
        public float GiantHigh { get; set; } = 1;

        private float _rest, _heart, _hisX, _hisY, _hsizeX, _hisHigh;

        /// <summary>Whom the fire of this line may not hide.</summary>
        private void Shield(int target)
        {
            _hsizeX = 0;
            if (target < 0 || !_fight.Figures[target].IsGiant) return;
            var his = _fight.PlaceSeen(_layout, _fight.Figures[target]);
            var high = his.Height * GiantHigh;
            (_hisX, _hisY, _hsizeX, _hisHigh) = (his.X, his.FeetY - (high / 2), his.Width * HisWidth, high * HisHeight);
        }

        /// <summary>1: it lies on him, 0: beside him.</summary>
        private float OnHim(float x, float y)
        {
            if (_hsizeX <= 0) return 0;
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
            (_rest, _heart) = thin > 0 ? (1 - Math.Min(1, thin + .22f), 1 - (thin / 4)) : (1, 1);
            switch (line.What)
            {
                case "slash_a":
                case "slash_b":
                case "burst":
                case "pillar":
                    {
                        var isSlash = line.What[0] == 's';
                        var first = isSlash ? 0 : 3;
                        var i = Math.Min(12, (int)(Math.Pow(part, .8) * 13) + first);
                        if (age < line.Hot) i = Math.Min(i, line.What == "burst" ? 4 : line.What == "pillar" ? 3 : 1);
                        var size = wide * (.72f + (.28f * Ease(age / .07f)) + ((line.Grow ?? .12f) * part));
                        Put(_book.Of(line.What)[i], x, y, size, tall, turn, .5f, line.What == "pillar" ? .955f : .5f, line.Alpha ?? 1, light, line.Flip,
                            isSlash && age < .055f ? line.What == "slash_a" ? Form.SlashA : Form.SlashB : Form.Whole, age);
                        var lum = (1 - part) * (1 - part) * (line.Tone == "storm" ? .35f : 1);
                        Glow(x, y - (line.What == "pillar" ? wide * .4f : 0), wide * 1.2f, .10f * lum, 0);
                        break;
                    }
                case "cone":
                    {
                        var i = age < line.Hot ? 4 : Math.Min(12, (int)(Math.Pow(part, .9) * 9) + 4);
                        Put(_book.Of("pillar")[i], x, y, wide * (.55f + (.45f * Ease(age / .09f))), tall, turn, 1, .5f, 1, light, false, Form.Cone, age);
                        break;
                    }
                case "comet":
                    {
                        float toX = x + (_way * ((line.ToX ?? line.X) - line.X) * Width * _scale), toY = y - (((line.ToY ?? line.Y) - line.Y) * Width * _scale), way = (float)Math.Pow(part, 1.4);
                        float nowX = x + ((toX - x) * way), nowY = y + ((toY - y) * way);
                        Put(_book.Of("comet")[Math.Min(2, (int)(age * 30) % 3)], nowX, nowY, wide, 1, _way * (float)Math.Atan2(y - toY, (x - toX) * _way), .05f, .5f, 1, light, false, Form.Whole, age);
                        Glow(nowX, nowY, wide * .5f, .5f, .5f);
                        break;
                    }
                case "crack":
                    // The hot lines: once as they are painted, and brighter while it is new.
                    Put(_book.Of("crack")[0], x, ground + 20, wide * Ease(age / .1f), 1, 0, .5f, .49f, (part < .6f ? 1 : 1 - ((part - .6f) / .4f)) * .95f, light, false, Form.Whole, age);
                    break;
                case "aura":
                    {
                        var there = Window(age, lasts);
                        // The film changes the picture 15 times a second and mirrors it: here that would be a flicker, and the limits would leave hardly any of it.
                        Put(_book.Of("aura")[(int)(age * AuraPictures) % 2], x, ground + 30, wide, .9f + (.06f * (float)Math.Sin(age * 5)), 0, .5f, .93f, there, light, false, Form.Whole, age);
                        Glow(x, y, wide * 1.2f, .25f * there, 0);
                        break;
                    }
                case "towers":
                    {
                        var there = Ease(age / .25f) * (part < .86f ? 1 : 1 - ((part - .86f) / .14f));
                        float foot = ground - (.315f * Width) + ((1 - Ease(age / .3f)) * 150), one = wide / 1500;
                        Put(_book.Of("towers")[0], x, foot, wide, 1, 0, .5f, 1, there, PaintedBook.LightOf(_element, _element == Element.Fire ? null : "storm"), false, Form.Whole, age);
                        for (var i = 0; i < Tops.Length; i++)
                            Put(_book.Of("pillar")[(((i * 3) + (int)(age * 9)) % 4) + 3], x + ((70 + (i * 136) - 750) * one), foot - ((560 - Tops[i] + 18) * one) + 6, 87 * (1 + (.12f * (float)Math.Sin((age * 7) + i))), 1, 0, .5f, .94f, there, light, false, Form.Whole, age);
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
                    Glow(x, y, wide * 1.4f * (.25f + (.5f * Ease(part))), .7f * Ease(part), .35f * Ease(part));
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
                        Leaf(x, y, wide / 2 * (.45f + (.55f * Ease(age / .04f))), (thick * 5.2f) + 4, turn, there, 0);
                        Leaf(x, y, wide / 2 * (.45f + (.55f * Ease(age / .04f))) * .9f, thick * 2, turn, .4f * there, there);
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

        private void Crater(float age, float part, float x, float y, float wide)
        {
            var there = Ease(age / .08f) * (part < .7f ? 1 : 1 - ((part - .7f) / .3f));
            Add(EffectCell.Shine, x, y, wide * 1.15f * Ease(age / .1f), wide * 1.15f * Ease(age / .1f), 0, .24f, 0, 0, .5f * there);
            var stones = _book.Of("stones");
            for (var i = 0; i < 13; i++)
            {
                var turn = (i / 13f * 6.283f) + .2f;
                Put(stones[i % stones.Length], x + ((float)Math.Cos(turn) * wide * .5f), y + ((float)Math.Sin(turn) * wide * .12f) - (10 * (float)Math.Sin(Math.Min(age / .12f, 1) * 3.14f)),
                    180 * _scale * (.36f + (.16f * (i % 3))) * Ease(age / .06f) * (part < .8f ? 1 : (1 - part) * 5), 1, i * 1.7f, .5f, .5f, 1, -1, false, Form.Whole, age);
            }
        }

        private void Rocks(EffectLine line, float age, float x, float y)
        {
            var stones = _book.Of("stones");
            var fades = Math.Min(1, (1.5f - age) / .2f);
            for (var i = 0u; i < (line.Count ?? 14) && fades > 0; i++)
            {
                double way = .25 + (2.65 * Dice(line, i)), far = (line.Reach ?? .9f) * Width * _scale * (.5 + (.75 * Dice(line, i + 50))) * age;
                float nowX = x + (_way * (float)(Math.Cos(way) * far)), nowY = y - (float)(Math.Sin(way) * far * 1.25) + (1.5f * Width * age * age);
                if (nowY >= y + 70 && age >= .2f) continue;
                Put(stones[(int)(Dice(line, i + 100) * stones.Length) % stones.Length], nowX, nowY, (line.Size ?? 70) * _scale * (.35f + (.85f * Dice(line, i + 150))) * (1 + (age * .5f)), 1, (Dice(line, i + 200) - .5f) * 18 * age, .5f, .5f, fades, -1, false, Form.Whole, age);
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
            const int pieces = 30;
            float far = wide * .5f * Ease(part), flat = line.Flat ?? 1, there = (float)Math.Pow(1 - part, 1.2), thick = (((line.Thick ?? 16) * (1 - part)) + 1) * 3.2f;
            for (var i = 0; i < pieces; i++)
            {
                double way = i * 2 * Math.PI / pieces, half = Math.PI / pieces;
                float ax = (float)Math.Cos(way - half) * far, ay = (float)Math.Sin(way - half) * far * flat, bx = (float)Math.Cos(way + half) * far, by = (float)Math.Sin(way + half) * far * flat;
                float right = bx - ax, down = by - ay, length = (float)Math.Sqrt((right * right) + (down * down));
                Streak(x + ((ax + bx) / 2), y + ((ay + by) / 2), (length * 2.4f) + 4, thick * (flat < 1 ? .45f + (.55f * Math.Abs((float)Math.Sin(way))) : 1), (float)Math.Atan2(-down, right), .5f * there, .28f * there);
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

        /// <summary>The middle of the leaf that is laid now.</summary>
        private (float X, float Y)? _leaf;

        /// <summary>A leaf that bends a little, pointed at both ends: two embers head to head. It hides what is behind it.</summary>
        /// <param name="half">From its middle to an end.</param>
        /// <param name="turn">With the clock.</param>
        private void Leaf(float x, float y, float half, float thick, float turn, float light, float hot)
        {
            // An ember is as thick as .3 of its picture, and from its head to its point it is .625 of it long.
            const float fills = .3f, reaches = .625f, bends = .1f;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
            _leaf = (x, y);
            for (var side = -1; side <= 1; side += 2)
            {
                float right = half * ((side * cos) - (bends * sin)), down = half * ((side * sin) + (bends * cos)), length = (float)Math.Sqrt((right * right) + (down * down)) / reaches;
                Add(EffectCell.Ember, x + (right * .2f / reaches), y + (down * .2f / reaches), thick / fills, length, ((float)Math.Atan2(down, -right) * 180 / (float)Math.PI) - 90, 1, light, hot, EffectSheet.HidesAtMost * Math.Max(light, hot));
            }
            _leaf = null;
        }

        private void Add(EffectCell cell, float x, float y, float wide, float high, float degrees, float flat, float light, float core, float cover)
        {
            if (wide < 1 || high < 1 || _count == _wanted.Length) return;
            ref var wanted = ref _wanted[_count];
            var isGold = _element == Element.Fire;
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
            (wanted.X, wanted.Y, wanted.IsBrief) = _leaf is { } leaf ? (leaf.X, leaf.Y, true) : (x, y, false);
            if (_limit.Sparks(wanted.Quad, wanted.X, wanted.Y)) _count++;
        }

        private float Over(float x, float y) => 1 - ((1 - GlowOverHim) * OnHim(x, y));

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
            // No larger than a place, or the light could not be another one in each. The cone is wider at its end than its picture.
            var place = _limit.Place * (_plays >= Crowd ? 2 : 1);
            int columns = Pieces(sizeX, form == Form.Cone ? 1.6f : 1), rows = Pieces(sizeY, form == Form.Cone ? 1.6f : 1);
            float rimThere = 1, bodyThere = 1;
            for (var row = 0; row < rows; row++)
                for (var column = 0; column < columns; column++)
                {
                    float rim = 0, body = 0, rimLight = 0, bodyLight = 0, many = 0;
                    int lastRow = Last(row, rows), lastColumn = Last(column, columns);
                    for (var i = row * PaintedBook.Fine / rows; i < lastRow; i++)
                        for (var k = column * PaintedBook.Fine / columns; k < lastColumn; k++, many++)
                        {
                            var at = ((i * PaintedBook.Fine) + k) * 4;
                            rim += picture.Parts[at];
                            body += picture.Parts[at + 1];
                            rimLight += picture.Parts[at + 2];
                            bodyLight += picture.Parts[at + 3];
                        }
                    if (rim + body < .02f * many || _count == _wanted.Length) continue;
                    // Before a giant what is dark or red goes, and what burns bright stays.
                    (rimThere, bodyThere) = (Left(rim, rimLight), Left(body, bodyLight));
                    ref var wanted = ref _wanted[_count];
                    ref var quad = ref wanted.Quad;
                    (quad.Painted.Page, quad.Painted.Light) = (picture.Page, light);
                    float left = column / (float)columns, right = (column + 1f) / columns, top = row / (float)rows, bottom = (row + 1f) / rows;
                    quad.Painted.A = Corner(left, top);
                    quad.Painted.B = Corner(left, bottom);
                    quad.Painted.C = Corner(right, bottom);
                    quad.Painted.D = Corner(right, top);
                    var there = (quad.Painted.A.Rim + quad.Painted.B.Rim + quad.Painted.C.Rim + quad.Painted.D.Rim) / 4;
                    if (there <= .004f) continue;
                    (wanted.Rim, wanted.Body, wanted.RimLight, wanted.BodyLight) = (rim / many, body / many, rimLight / many, bodyLight / many);
                    Measure(ref quad);
                    if (quad.Width < .5f || quad.Height < .5f || _limit.IsOutside(quad)) continue;
                    (quad.Cell, quad.Element, quad.Layer, quad.IsBetween) = (EffectAtlas.Whole, _element, EffectLayer.Impact, _isBetween);
                    var hot = HotOf(quad.Painted);
                    if (_limit.Wants(quad, wanted.Rim + (wanted.Body * hot), LightOf(wanted, hot))) _count++;
                }

            int Pieces(float size, float more) => Math.Min(MostInARow, Math.Max(1, (int)Math.Ceiling(size * more / place)));

            static int Last(int at, int of) => Math.Max((at * PaintedBook.Fine / of) + 1, (at + 1) * PaintedBook.Fine / of);

            float Left(float covers, float light) => _rest + ((_heart - _rest) * Part(((light / Math.Max(1e-4f, covers)) - HotFrom) / (HotAll - HotFrom)));

            PaintedCorner Corner(float across, float down)
            {
                float pixelX = picture.Left + (across * (picture.Right - picture.Left)), pixelY = picture.Top + (down * (picture.Bottom - picture.Top)), strong = alpha;
                float shareX = pixelX / picture.Wide, shareY = pixelY / picture.High;
                if (form == Form.Cone)
                {
                    float up = Part((.95f - shareY) / .93f), aside = Math.Max(-1, Math.Min(1, (shareX - .5f) / .42f));
                    strong *= Part((up - .02f) / .08f);
                    (pixelX, pixelY) = (720 * (1 - up), 310 + (aside * (26 + (284 * (float)Math.Pow(up, .8)))));
                }
                else if (form != Form.Whole)
                {
                    // It is drawn along its way in three pictures.
                    var isA = form == Form.SlashA;
                    var angle = Math.Atan2(pixelY - ((isA ? .5 : .52) * picture.High), pixelX - ((isA ? .62 : .45) * picture.Wide));
                    angle = isA ? (-angle + (4 * Math.PI)) % (2 * Math.PI) : (angle + 3 + (2 * Math.PI)) % (2 * Math.PI);
                    strong *= Part((float)(((isA ? .5 : 0) + ((age + .017) / .055 * (isA ? 5.6 : 6)) - angle) * 3));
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

        /// <summary>How much of its rest there is beside its heart. The limit counts with the heart alone.</summary>
        private static float HotOf(in PaintedQuad quad) => (quad.A.Body + quad.B.Body + quad.C.Body + quad.D.Body) / Math.Max(1e-4f, quad.A.Rim + quad.B.Rim + quad.C.Rim + quad.D.Rim);

        /// <summary>The light of a piece as Impact counts it.</summary>
        private static float LightOf(in Wanted piece, float hot)
        {
            var tint = EffectSheet.Tints[(int)piece.Quad.Element];
            return CountedLight(piece.Quad.Element) * (piece.RimLight + (piece.BodyLight * hot)) * (tint + ((1 - tint) * .65f)) / Dimmest;
        }

        /// <summary>Where a piece is, as a plain turned box: so the limits of light see it.</summary>
        private static void Measure(ref EffectQuad quad)
        {
            ref var p = ref quad.Painted;
            (quad.X, quad.Y, quad.Flat, quad.IsMirrored) = ((p.A.X + p.B.X + p.C.X + p.D.X) / 4, (p.A.Y + p.B.Y + p.C.Y + p.D.Y) / 4, 1, false);
            float right = (p.D.X + p.C.X - p.A.X - p.B.X) / 2, down = (p.D.Y + p.C.Y - p.A.Y - p.B.Y) / 2, downX = (p.B.X + p.C.X - p.A.X - p.D.X) / 2, downY = (p.B.Y + p.C.Y - p.A.Y - p.D.Y) / 2;
            quad.Width = (float)Math.Sqrt((right * right) + (down * down));
            quad.Height = (float)Math.Sqrt((downX * downX) + (downY * downY));
            quad.Turn = (float)(Math.Atan2(-down, right) * 180 / Math.PI);
        }

        /// <summary>Impact makes light of Core with the color of the element: at the least .72 of it, for the dark one.</summary>
        private const float Dimmest = .72f;

        /// <summary>The pictures are measured in fire. Another light can be brighter.</summary>
        private static float CountedLight(Element element) => element == Element.Fire ? 1 : 1.6f;

        /// <summary>Thinner than this a line would be none.</summary>
        private const float Thinnest = .3f;

        /// <summary>As much of it as may be.</summary>
        /// <param name="isKept">It is one of the picture before.</param>
        private bool Has(int item, bool isKept, out EffectQuad quad)
        {
            ref var wanted = ref _wanted[item];
            quad = wanted.Quad;
            if (quad.Painted.Page == 0)
            {
                if (isKept) return _limit.Stays(wanted.X, wanted.Y);
                var share = _limit.At(wanted.X, wanted.Y) * _limit.Own(item);
                if (share <= .004f) return false;
                // A line gets thinner, not paler.
                if (quad.Cell == EffectCell.Ember)
                {
                    var thin = Math.Max(Thinnest, share);
                    quad.Width *= thin;
                    share /= thin;
                }
                (quad.Light, quad.Core, quad.Cover) = (quad.Light * share, quad.Core * share, quad.Cover * share);
                return true;
            }
            float rim = 0, body = 0;
            var isSmall = _limit.IsSmall(quad);
            float own = _limit.Own(item), x = quad.X, y = quad.Y;
            Weaken(ref quad.Painted.A);
            Weaken(ref quad.Painted.B);
            Weaken(ref quad.Painted.C);
            Weaken(ref quad.Painted.D);
            quad.Cover = (wanted.Rim * rim) + (wanted.Body * body);
            quad.Core = ((wanted.RimLight * rim) + (wanted.BodyLight * body)) * CountedLight(quad.Element) / Dimmest;
            quad.Light = 0;
            return quad.Cover > .003f;

            void Weaken(ref PaintedCorner corner)
            {
                var share = own * (isSmall ? _limit.Small(x, y, corner, isKept) : !isKept ? _limit.At(corner.X, corner.Y) : _limit.Stays(corner.X, corner.Y) ? 1 : 0);
                corner.Rim = Math.Min(EffectSheet.PaintedHidesAtMost, corner.Rim * share);
                corner.Body = Math.Min(EffectSheet.PaintedHidesAtMost, corner.Body * share);
                rim += corner.Rim / 4;
                body += corner.Body / 4;
            }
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
            public EffectQuad Quad;
            public float Rim, Body, RimLight, BodyLight;

            /// <summary>Of a light: where its share is asked for. And it goes at once: a cut that stood still beside the next one would be a cross.</summary>
            public float X, Y;
            public bool IsBrief;
        }
    }
}
