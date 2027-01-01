using System;
using Game.Sim;

namespace Game.Effects
{
    /// <summary>Puts the pieces of one effect on the two sheets. One pen for all of them, so nothing is made while a fight runs.</summary>
    internal sealed class EffectPen
    {
        private readonly EffectSheet _under, _over;
        private Element _element;
        private uint _seed;
        private float _power, _hot;
        private EffectLayer _layer;

        public EffectPen(EffectSheet under, EffectSheet over) => (_under, _over) = (under, over);

        public Element Element => _element;

        /// <summary>What follows lies on the floor and behind the figures.</summary>
        public bool IsUnder { get; set; }

        /// <summary>What follows lies over the one who is struck and behind whoever works on an Arts (EffectShow.Between).</summary>
        public bool IsBetween { get; set; }

        /// <summary>How high it looks after its turn: less than 1 for what lies on the floor.</summary>
        public float Flat { get; set; } = 1;

        /// <param name="power">How strong all of it is.</param>
        /// <param name="hot">How much of the white there is.</param>
        public void Begin(in EffectId id, uint seed, float power, float hot) =>
            (_element, _layer, _seed, _power, _hot, IsUnder, IsBetween, Flat) = (id.Element, id.Layer, seed, power, hot, false, false, 1);

        /// <summary>0 to 1, the same for this effect in each picture.</summary>
        public float Dice(int at) => EffectShapes.Noise(_seed, (uint)at);

        /// <summary>A piece with its middle here.</summary>
        /// <param name="turn">Degrees, against the clock.</param>
        /// <param name="light">0: it is not there.</param>
        /// <param name="core">How white its hot parts are.</param>
        public void Put(EffectCell cell, float x, float y, float wide, float high, float turn, float light, float core = .8f, float cover = 0, bool isMirrored = false)
        {
            if (light <= .004f || wide < 1 || high < 1) return;
            (IsUnder ? _under : _over).Add(new EffectQuad
            {
                Cell = cell,
                Element = _element,
                X = x,
                Y = y,
                Width = wide,
                Height = high,
                Turn = turn,
                Flat = Flat,
                Light = light * _power,
                Core = light * core * _power * _hot,
                Cover = Math.Min(1, light) * cover * _power,
                IsMirrored = isMirrored,
                Layer = _layer,
                IsBetween = IsBetween && !IsUnder,
            });
        }

        /// <summary>One that goes from its left end to its right, from here and in this direction.</summary>
        public void Along(EffectCell cell, float x, float y, float way, float length, float wide, float light, float core = .8f, float cover = 0, bool isMirrored = false)
        {
            var turn = way * (float)Math.PI / 180;
            Put(cell, x + ((float)Math.Cos(turn) * length / 2), y - ((float)Math.Sin(turn) * length / 2 * Flat), length, wide, way, light, core, cover, isMirrored);
        }

        /// <summary>One that stands on its lower end, here, and points in this direction. 90 is up.</summary>
        public void Up(EffectCell cell, float x, float y, float way, float high, float wide, float light, float core = .8f, bool isMirrored = false, float cover = 0)
        {
            var turn = way * (float)Math.PI / 180;
            Put(cell, x + ((float)Math.Cos(turn) * high / 2), y - ((float)Math.Sin(turn) * high / 2 * Flat), wide, high, way - 90, light, core, cover, isMirrored);
        }
    }
}
