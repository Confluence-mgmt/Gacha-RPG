using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Game.BattleView;
using Game.Sim;

namespace Game.Effects
{
    /// <summary>One piece of light in the field: a cell of the atlas at a place. In units of the canvas, y from the top, a turn in degrees against the clock.</summary>
    public struct EffectQuad
    {
        public EffectCell Cell;
        public Element Element;
        public float X, Y, Width, Height, Turn;

        /// <summary>1, or less for what lies on the floor: how high it is after the turn.</summary>
        public float Flat;

        /// <summary>In the color of the element, and nearly white. Both are added to what is behind.</summary>
        public float Light, Core;

        /// <summary>How much of what is behind it takes away. Only the dark and the stone of the earth have any.</summary>
        public float Cover;
        public bool IsMirrored;

        /// <summary>Which part of the attack it belongs to.</summary>
        public EffectLayer Layer;

        /// <summary>It lies before whoever is struck and behind the one who strikes: of the painted effects only.</summary>
        public bool IsBetween;

        /// <summary>A light of the painted fire: gold as in the picture, and not the red of the element. Impact counts its light with the red, so <see cref="EffectSheet.GoldLight"/> goes in first.</summary>
        public bool IsGold;

        /// <summary>A piece of a painted picture, if it is one.</summary>
        public PaintedQuad Painted;

        internal void Dim(float share)
        {
            (Cover, Light, Core) = (Cover * share, Light * share, Core * share);
            if (Painted.Page > 0) Painted.Dim(share);
        }

        /// <summary>What is worked out anew is never quite the same. A hair more light would be one that comes, where the gate is asked for one that stays: so it is a hair less.</summary>
        internal const float AHairLess = .99999f;

        /// <summary>It was laid for one camera, and lies in the same place of the glass under another one.</summary>
        internal void StayOnTheGlass(FieldView was, FieldView view)
        {
            if (view.Is(was)) return;
            Dim(AHairLess);
            var size = was.Zoom / view.Zoom;
            (X, Y) = Move(X, Y);
            (Width, Height) = (Width * size, Height * size);
            if (Painted.Page == 0) return;
            (Painted.A.X, Painted.A.Y) = Move(Painted.A.X, Painted.A.Y);
            (Painted.B.X, Painted.B.Y) = Move(Painted.B.X, Painted.B.Y);
            (Painted.C.X, Painted.C.Y) = Move(Painted.C.X, Painted.C.Y);
            (Painted.D.X, Painted.D.Y) = Move(Painted.D.X, Painted.D.Y);

            (float X, float Y) Move(float x, float y)
            {
                var at = was.OnGlass(x, y);
                return view.InField(at.X, at.Y);
            }
        }
    }

    /// <summary>One corner, as the graphics card gets it.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct EffectCorner
    {
        /// <summary>From the middle of the canvas, y up, 100 units of the canvas for one.</summary>
        public float X, Y, Z;
        /// <summary>The color of the element, linear, and how strong it shines.</summary>
        public float Red, Green, Blue, Light;
        /// <summary>Where in the atlas, from its lower left.</summary>
        public float U, V;
        public float Core, Cover;
        /// <summary>Of a painted picture: which atlas, from 1, and in which light. There Core is how strong its burning rim is and Cover how strong the rest.</summary>
        public float Page, Tone;

        public const int Floats = 13;
    }

    /// <summary>
    /// A sheet of quads that is filled anew for each picture. It never grows: what finds no place is not drawn. It remembers the picture before, for
    /// when the last gate of light says that nothing may change.
    /// </summary>
    public sealed class EffectSheet
    {
        public const float UnitsForOne = 100;

        /// <summary>
        /// No dark and no stone hides all of what is behind it (ruling R87): the edge of a boss still shows through the deepest hole. The shader has
        /// the same number.
        /// </summary>
        public const float HidesAtMost = .85f;

        /// <summary>Painted fire hides more: that of film 7 is solid (ruling R103), and before a giant it is thin anyway (PaintedShow, Shield). The shader has the same number.</summary>
        public const float PaintedHidesAtMost = .97f;

        /// <summary>
        /// Thin fire still shines: of a painted piece that hides the share t of what is behind it t(1 + this - this t) of its light comes. With only t of it a pale body before a dark giant
        /// would be grey mist. The shader (Effects.shader, Painted) has the same number.
        /// </summary>
        public const float StillShines = .8f;

        /// <summary>How bright the color of each element is, linear, in the order of Element. ImpactRows.LightOf has the same, and a test compares them.</summary>
        public static IReadOnlyList<float> Tints { get; } = new[] { 1, .22f, .26f, .30f, .44f, .20f };

        /// <summary>The gold of the painted fire, linear, and how much brighter it is than the red of the element as Impact counts it: its light and its white part.</summary>
        public const float GoldRed = 1, GoldGreen = .42f, GoldBlue = .08f, GoldLight = .519f / .22f, GoldCore = .85f / .727f;

        private EffectQuad[] _quads, _before, _spare;
        private int _countBefore, _screensBefore;

        public EffectSheet(int most) => (_quads, _before, _spare) = (new EffectQuad[most], new EffectQuad[most], new EffectQuad[most]);

        public int Most => _quads.Length;
        public int Count { get; private set; }

        /// <summary>How many of them lie over the whole field. They come first.</summary>
        public int Screens { get; private set; }

        /// <summary>Read only up to Count.</summary>
        public EffectQuad[] Quads => _quads;

        /// <summary>A new picture.</summary>
        internal void Clear()
        {
            (_quads, _before) = (_before, _quads);
            (_countBefore, _screensBefore, Count, Screens) = (Count, Screens, 0, 0);
        }

        internal void Add(in EffectQuad quad)
        {
            if (Count == _quads.Length || IsUnseen(quad)) return;
            if (quad.Layer == EffectLayer.Screen && Screens == Count) Screens++;
            _quads[Count++] = quad;
        }

        /// <summary>The same with less light, for all over the whole field or for all the rest.</summary>
        internal void Dim(bool screens, float share)
        {
            for (var i = screens ? 0 : Screens; i < (screens ? Screens : Count); i++)
            {
                _quads[i].Dim(share);
            }
            DropUnseen();
        }

        /// <summary>Linear, of 1: at its brightest place less than two of the 255 steps of the glass.</summary>
        private const float Unseen = .0005f;

        /// <summary>Only what fills much of the field is worth it, on a canvas of 1080.</summary>
        private const float Wide = 1000;

        private static bool IsUnseen(in EffectQuad quad) => quad.Width > Wide && quad.Painted.Page == 0 && quad.Light < (quad.IsGold ? Unseen * GoldLight : Unseen) && quad.Cover < Unseen;

        /// <summary>A glow as wide as the field costs the same when nobody can see it any more.</summary>
        private void DropUnseen()
        {
            int kept = 0, screens = Screens;
            for (var i = 0; i < Count; i++)
            {
                ref var quad = ref _quads[i];
                if (IsUnseen(quad))
                {
                    if (i < Screens) screens--;
                    continue;
                }
                if (kept != i) _quads[kept] = quad;
                kept++;
            }
            (Count, Screens) = (kept, screens);
        }

        /// <summary>What lay over the whole field in the picture before stays instead of what is there now, or all the rest does, or both.</summary>
        internal void Keep(bool screens, bool rest)
        {
            var (first, firstCount) = screens ? (_before, _screensBefore) : (_quads, Screens);
            var (second, from, secondCount) = rest ? (_before, _screensBefore, _countBefore - _screensBefore) : (_quads, Screens, Count - Screens);
            secondCount = Math.Min(secondCount, _spare.Length - firstCount);
            Array.Copy(first, 0, _spare, 0, firstCount);
            Array.Copy(second, from, _spare, firstCount, secondCount);
            (_quads, _spare, Count, Screens) = (_spare, _quads, firstCount + secondCount, firstCount);
        }

        /// <summary>All that does not lie over the whole field stays where it is on the glass, under another camera.</summary>
        internal void StayOnTheGlass(in FieldView was, in FieldView view)
        {
            for (var i = Screens; i < Count; i++) _quads[i].StayOnTheGlass(was, view);
        }

        /// <summary>Takes away what lies over the whole field. It was drawn first.</summary>
        internal void DropScreen()
        {
            Array.Copy(_quads, Screens, _quads, 0, Count - Screens);
            (Count, Screens) = (Count - Screens, 0);
        }

        /// <summary>Four corners for each quad: lower left, upper left, upper right, lower right.</summary>
        /// <param name="colors">Red, green and blue of each element, linear, in the order of Element.</param>
        public void Write(EffectCorner[] corners, float[] colors, FieldLayout layout) => Write(corners, colors, layout, null);

        /// <param name="between">Only those between the one who is struck and the one who strikes, or only all others.</param>
        /// <returns>How many quads.</returns>
        public int Write(EffectCorner[] corners, float[] colors, FieldLayout layout, bool? between)
        {
            float middleX = layout.Width / 2, middleY = layout.Height / 2;
            var written = 0;
            for (var i = 0; i < Count; i++)
            {
                ref var quad = ref _quads[i];
                if (between is { } only && only != quad.IsBetween) continue;
                var first = written++ * 4;
                if (quad.Painted.Page > 0)
                {
                    corners[first] = Corner(quad.Painted, quad.Painted.A, middleX, middleY);
                    corners[first + 1] = Corner(quad.Painted, quad.Painted.B, middleX, middleY);
                    corners[first + 2] = Corner(quad.Painted, quad.Painted.C, middleX, middleY);
                    corners[first + 3] = Corner(quad.Painted, quad.Painted.D, middleX, middleY);
                    continue;
                }
                var turn = quad.Turn * (float)Math.PI / 180;
                float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
                float wide = quad.Width / 2, high = quad.Height / 2;
                var (left, bottom, right, top) = EffectAtlas.Within(quad.Cell);
                if (quad.IsMirrored) (left, right) = (right, left);
                var tint = (int)quad.Element * 3;
                for (var c = 0; c < 4; c++)
                {
                    float x = c < 2 ? -wide : wide, y = c == 0 || c == 3 ? -high : high;
                    ref var corner = ref corners[first + c];
                    corner.X = (quad.X - middleX + (x * cos) - (y * sin)) / UnitsForOne;
                    corner.Y = (middleY - quad.Y + (((x * sin) + (y * cos)) * quad.Flat)) / UnitsForOne;
                    corner.Z = 0;
                    (corner.Red, corner.Green, corner.Blue, corner.Light) = quad.IsGold ? (GoldRed, GoldGreen, GoldBlue, quad.Light / GoldLight) : (colors[tint], colors[tint + 1], colors[tint + 2], quad.Light);
                    (corner.U, corner.V, corner.Core, corner.Cover) = (c < 2 ? left : right, c == 0 || c == 3 ? bottom : top, quad.IsGold ? quad.Core / GoldCore : quad.Core, quad.Cover);
                    (corner.Page, corner.Tone) = (0, 0);
                }
            }
            return written;
        }

        private static EffectCorner Corner(in PaintedQuad quad, in PaintedCorner at, float middleX, float middleY) => new EffectCorner
        {
            X = (at.X - middleX) / UnitsForOne,
            Y = (middleY - at.Y) / UnitsForOne,
            U = at.U,
            V = at.V,
            Core = at.Rim,
            Cover = at.Body,
            Light = quad.Glow,
            Page = quad.Page,
            Tone = quad.Light,
        };
    }
}
