using System;
using Game.BattleView;
using Game.Motion;
using Game.Sim;
using static Game.Impact.ImpactRows;

namespace Game.Impact
{
    /// <summary>What is laid over and round a figure in this picture, each 0 to 1 for the glass. The colors: <see cref="StruckShow"/>.</summary>
    public readonly struct StruckLook
    {
        internal StruckLook(float dark, float rim, float halo, int rimShade = 0) => (Dark, Rim, Halo, RimShade) = (dark, rim, halo, rimShade);

        /// <summary>His own shape over him.</summary>
        public float Dark { get; }

        /// <summary>The same shape a little larger behind him.</summary>
        public float Rim { get; }

        /// <summary>The color of that light, as <see cref="Piece.Shade"/>.</summary>
        public int RimShade { get; }

        /// <summary>A soft dark behind both: what burns there is darker near him.</summary>
        public float Halo { get; }
        public bool IsNothing => !(Dark > 0) && !(Rim > 0) && !(Halo > 0);
    }

    /// <summary>
    /// Whoever is struck by a hero of ours is a dark shape with a cool rim (docs/MOTION.md, "Rules for every ability"): so one sees whom it hits, whatever burns. The numbers
    /// are those of the film (tools/motion/play.py, draw_giant).
    /// </summary>
    public sealed class StruckShow
    {
        /// <summary>In seconds of the fight: so long he is dark, longer after the heaviest blow, and then so long until he has his own colors.</summary>
        public const float Stays = .12f, StaysLong = .30f, Goes = .25f;

        /// <summary>Painted blows that follow each other so soon find him still dark.</summary>
        public const float Together = 1;

        /// <summary>So strong is the answer to a plain blow and to a Skill, beside that to an Arts: it is seen, and the great ones stay great.</summary>
        public const float ByABasic = .45f, ByASkill = .7f;

        /// <summary>So much of his own color goes, and how strong the rim is: always while the field is dark, and more when he is struck.</summary>
        public const float Mix = .46f, RimAlways = .30f, RimStruck = .65f, HaloMost = .92f;

        /// <summary>The film has the soft dark only while the whole field is dark. On a light ground (a Skill) it would be a cloud of its own: there it has this share, enough to dim fire.</summary>
        public const float HaloInTheLight = .35f;

        /// <summary>As written in a picture.</summary>
        public const float DarkRed = .05f, DarkGreen = .03f, DarkBlue = .10f, RimRed = .42f, RimGreen = .67f, RimBlue = .62f, HaloRed = .10f, HaloGreen = .01f, HaloBlue = .02f;

        /// <summary>How far the rim reaches beyond him, and how large the soft dark is beside his box.</summary>
        public const float RimWide = 6, RimAside = 2, HaloLarge = 1.5f;

        /// <summary>So often his shape is laid behind him, each a little aside.</summary>
        public const int RimCopies = 8;

        /// <summary>
        /// Where the copy with this number lies, in units of the canvas, up is more. Wide toward the party and above him, and a hair on the other side: an even line all round him is the sign for
        /// "chosen", and light comes from where the fire is (the judges of T-264).
        /// </summary>
        public static (float Right, float Up) RimAt(int copy) => (RimAside + ((float)Math.Cos(copy * Math.PI / 4) * (RimWide - RimAside)), RimAside + ((float)Math.Sin(copy * Math.PI / 4) * (RimWide - RimAside)));

        /// <summary>How strong each copy is, when about three lie over each other beside him.</summary>
        public static float RimOf(float all) => 1 - (float)Math.Pow(1 - Part(all), 1 / 3.0);

        /// <summary>With fewer flashes: so much of it, and it comes as slowly as it goes.</summary>
        public const float CalmShare = .5f;

        private const float OfHim = .5f; // about how bright a figure is, as a picture: for the color that is laid over him
        private const float HaloIn = .05f, OfHisBox = .75f, RimOfHisBox = .1f;

        public static readonly int DarkShade = FilmColor.Over(1 - Mix, DarkRed * Mix, DarkGreen * Mix, DarkBlue * Mix, OfHim).Shade;
        /// <summary>The cool light of the film, half of it white: as it is written there it looks like a marker on a field that has no other light of that color.</summary>
        public static readonly int RimShade = FilmColor.ShadeOf((1 + RimRed) / 2, (1 + RimGreen) / 2, (1 + RimBlue) / 2);
        public static readonly int HaloShade = FilmColor.ShadeOf(HaloRed, HaloGreen, HaloBlue);
        private static readonly float DarkLight = LightOf(DarkShade), HaloLight = LightOf(HaloShade);

        private readonly Fight _fight;
        private readonly MotionShow _motion;
        private readonly double[] _at;
        private readonly int[] _rims;
        private readonly float[] _stays, _struck, _halo, _strength;
        private float _dark;
        private readonly bool[] _burns, _isSteady;
        private readonly StruckLook[] _looks, _before;

        public StruckShow(Fight fight, MotionShow motion)
        {
            (_fight, _motion) = (fight, motion);
            var count = fight.Figures.Count;
            (_at, _stays, _struck, _strength, _halo, _burns, _isSteady) = (new double[count], new float[count], new float[count], new float[count], new float[count], new bool[count], new bool[count]);
            (_looks, _before) = (new StruckLook[count], new StruckLook[count]);
            _rims = new int[count];
            Array.Fill(_rims, RimShade);
            Clear();
        }

        /// <summary>So much darker somebody of the party stands there, 0 to 1 (Casting.ShadeOf): another one leads.</summary>
        internal Func<int, float>? ShadeOf { private get; set; }

        public StruckLook Of(int figure) => _looks[figure];

        /// <param name="isPainted">His blow brings painted fire. A rim that comes and goes with each blow would take turns that the fire needs in the last gate (ruling R105), so it comes once and stays as long as he or the field is dark.</param>
        /// <param name="strength">Of a blow that no score sheet has planned. It takes nothing away from a stronger one that is still seen.</param>
        /// <param name="rim">The light of whoever strikes, as <see cref="Piece.Shade"/>. 0: that of the film.</param>
        /// <param name="next">So many seconds until the same one strikes him again.</param>
        public void Strike(int target, bool isHeaviest, bool isPainted = false, float next = float.PositiveInfinity, float strength = 1, int rim = 0)
        {
            if (!_fight.Figures[target].IsEnemy) return; // a hero of ours keeps his colors: whom he is hurt by, one sees by his drawing
            var now = _fight.Clock.Time;
            var stays = isHeaviest ? StaysLong : Stays;
            // His own colors between two blows that follow each other would be two turns of the light, and the fire of the second one needs them (ruling R107).
            if (isPainted && next < Together) stays = Math.Max(stays, next + .05f);
            // A light blow after a heavy one takes nothing away from it.
            if (_at[target] + (_stays[target] * SimInfo.TicksPerSecond) > now + (stays * SimInfo.TicksPerSecond)) return;
            if (strength < _struck[target]) return;
            (_at[target], _stays[target], _strength[target]) = (now, stays, strength);
            if (!(_isSteady[target] && _dark > 0)) _rims[target] = rim != 0 ? rim : RimShade;
            _isSteady[target] = isPainted || (_isSteady[target] && _dark > 0); // while her field is dark his rim stays as it is
            _fight.Figures[target].IsDark = true; // he is drawn before this is asked for his look
        }

        /// <param name="dark">How dark the sheet of the player's own hero makes the field, 0 to 1.</param>
        public void Draw(float seconds, float dark, bool isCalm)
        {
            _dark = dark;
            Array.Copy(_looks, _before, _looks.Length);
            Array.Clear(_burns, 0, _burns.Length);
            for (var i = 0; i < _looks.Length; i++)
            {
                Burn(_motion.Of(i));
                Burn(_motion.Leaving(i));
            }
            for (var i = 0; i < _looks.Length; i++)
            {
                var figure = _fight.Figures[i];
                var there = figure.Unit.Present ? figure.OpacityAt(_fight.Clock.Time - figure.Late) * (1 - figure.Veil) : 0;
                if (!(there > 0) && figure.Veil <= 0)
                {
                    (_at[i], _struck[i], _halo[i], _looks[i], figure.IsDark) = (double.NegativeInfinity, 0, 0, default, false);
                    continue;
                }
                if (figure.Veil >= 1) _at[i] = double.NegativeInfinity; // the time stood behind the cut-in, and he came back from it as a shape of one flat color
                var wanted = 1 - SheetCamera.Smooth((((float)(_fight.Clock.Time - _at[i]) / SimInfo.TicksPerSecond) - _stays[i]) / Goes);
                wanted *= _strength[i];
                _struck[i] = isCalm ? Math.Min(wanted, _struck[i] + (seconds / Goes)) : wanted;
                figure.IsDark = wanted > 0;
                _halo[i] = Part(_halo[i] + ((_burns[i] ? 1 : -1) * seconds / HaloIn));
                var share = isCalm ? CalmShare : 1;
                var rim = (figure.IsEnemy ? _isSteady[i] ? RimStruck * Math.Max(_struck[i], dark) : (RimAlways * dark) + (RimStruck * _struck[i]) : 0) * share;
                var dims = figure.IsEnemy ? Mix * _struck[i] * share : Casting.Shaded * (ShadeOf?.Invoke(i) ?? 0);
                _looks[i] = new StruckLook(OnGlass(dims) * there, OnGlass(rim) * there, OnGlass(HaloMost * ImpactRows.Mix(HaloInTheLight, 1, dark) * _halo[i] * share) * there, _rims[i]);
            }
        }

        /// <summary>The gate says no: all of it stays as it was.</summary>
        public void Keep() => Array.Copy(_before, _looks, _looks.Length);

        public void Clear()
        {
            Array.Clear(_looks, 0, _looks.Length);
            Array.Clear(_struck, 0, _struck.Length);
            Array.Clear(_halo, 0, _halo.Length);
            for (var i = 0; i < _at.Length; i++) (_at[i], _fight.Figures[i].IsDark) = (double.NegativeInfinity, false);
        }

        /// <summary>For the gate. A rim is thin: of the places in which he stands it is a small part.</summary>
        public void Lay(LightMap map, FieldLayout layout)
        {
            for (var i = 0; i < _looks.Length; i++)
            {
                var look = _looks[i];
                if (look.IsNothing) continue;
                var place = _fight.PlaceSeen(layout, _fight.Figures[i]);
                float x = place.X, y = place.FeetY - (place.Height / 2);
                map.Lay(LightBox.Around(x, y, place.Width * HaloLarge * .7f, place.Height * HaloLarge * .7f), HaloLight, look.Halo * .6f); // it fades to its edge
                var box = LightBox.Around(x, y, place.Width * OfHisBox, place.Height);
                map.Lay(box, LightOf(look.RimShade), look.Rim * RimOfHisBox);
                map.Lay(box, DarkLight, look.Dark * OfHisBox);
            }
        }

        /// <summary>Fire that stands behind the enemy.</summary>
        private void Burn(SheetPlay? play)
        {
            if (play == null) return;
            foreach (var line in play.Sheet.Effects)
                if (line.Layer == EffectLayer.Under && (line.What == "burst" || line.What == "pillar" || line.What == "cone") && play.Shows(line, out _) && play.TargetOf(line) is var target && target >= 0) _burns[target] = true;
        }

        private static float OnGlass(float film) => film > 0 ? BodyLight.Shadow(Part(film)) : 0;
    }
}
