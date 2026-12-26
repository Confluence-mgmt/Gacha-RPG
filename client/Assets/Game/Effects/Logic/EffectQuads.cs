using System;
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

        public const int Floats = 11;
    }

    /// <summary>A sheet of quads that is filled anew for each picture. It never grows: what finds no place is not drawn.</summary>
    public sealed class EffectSheet
    {
        public const float UnitsForOne = 100;

        private readonly EffectQuad[] _quads;

        public EffectSheet(int most) => _quads = new EffectQuad[most];

        public int Most => _quads.Length;
        public int Count { get; private set; }

        /// <summary>Read only up to Count.</summary>
        public EffectQuad[] Quads => _quads;

        internal void Clear() => Count = 0;

        internal void Add(in EffectQuad quad)
        {
            if (Count < _quads.Length) _quads[Count++] = quad;
        }

        /// <summary>Takes away what lies over the whole field. It was drawn first.</summary>
        internal void DropScreen()
        {
            var from = 0;
            while (from < Count && _quads[from].Layer == EffectLayer.Screen) from++;
            Array.Copy(_quads, from, _quads, 0, Count - from);
            Count -= from;
        }

        /// <summary>Four corners for each quad: lower left, upper left, upper right, lower right.</summary>
        /// <param name="colors">Red, green and blue of each element, linear, in the order of Element.</param>
        public void Write(EffectCorner[] corners, float[] colors, FieldLayout layout)
        {
            float middleX = layout.Width / 2, middleY = layout.Height / 2;
            for (var i = 0; i < Count; i++)
            {
                ref var quad = ref _quads[i];
                var turn = quad.Turn * (float)Math.PI / 180;
                float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
                float wide = quad.Width / 2, high = quad.Height / 2;
                var (left, bottom, right, top) = EffectAtlas.Within(quad.Cell);
                if (quad.IsMirrored) (left, right) = (right, left);
                var tint = (int)quad.Element * 3;
                for (var c = 0; c < 4; c++)
                {
                    float x = c < 2 ? -wide : wide, y = c == 0 || c == 3 ? -high : high;
                    ref var corner = ref corners[(i * 4) + c];
                    corner.X = (quad.X - middleX + (x * cos) - (y * sin)) / UnitsForOne;
                    corner.Y = (middleY - quad.Y + (((x * sin) + (y * cos)) * quad.Flat)) / UnitsForOne;
                    corner.Z = 0;
                    (corner.Red, corner.Green, corner.Blue, corner.Light) = (colors[tint], colors[tint + 1], colors[tint + 2], quad.Light);
                    (corner.U, corner.V, corner.Core, corner.Cover) = (c < 2 ? left : right, c == 0 || c == 3 ? bottom : top, quad.Core, quad.Cover);
                }
            }
        }
    }
}
