using System;
using Game.Sim;

namespace Game.Effects
{
    /// <summary>The six layers of an Arts (spec 15.5). A slash is a travel for somebody who stands beside his enemy. Spray flies off at any other hit.</summary>
    public enum EffectLayer { Charge, Travel, Slash, Impact, Glow, Floor, Screen, Spray, Great }

    /// <summary>What an id in animation.json says: fx_{element}_{layer}_{size}, such as fx_fire_slash_m.</summary>
    public readonly struct EffectId
    {
        private static readonly string[] Sizes = { "s", "m", "l", "xl" };
        private static readonly float[] Scales = { .7f, 1, 1.25f, 1.5f };

        private EffectId(Element element, EffectLayer layer, float scale)
        {
            Element = element;
            Layer = layer;
            Scale = scale;
        }

        public Element Element { get; }
        public EffectLayer Layer { get; }

        /// <summary>1 for m.</summary>
        public float Scale { get; }

        /// <summary>It begins with a hit of the fight and not with a picture.</summary>
        public bool ComesWithTheHit => Layer >= EffectLayer.Impact;

        /// <summary>The same element in another layer.</summary>
        internal EffectId As(EffectLayer layer) => new EffectId(Element, layer, Scale);

        internal static EffectId Spray(Element element) => new EffectId(element, EffectLayer.Spray, 1);

        /// <returns>False: nobody can draw this one.</returns>
        public static bool TryRead(string id, out EffectId read)
        {
            read = default;
            var words = id.Split('_');
            if (words.Length != 4 || words[0] != "fx") return false;
            var size = Array.IndexOf(Sizes, words[3]);
            if (size < 0 || !Named(words[1], out Element element) || element == Element.Neutral || !Named(words[2], out EffectLayer layer)) return false;
            read = new EffectId(element, layer, Scales[size]);
            return true;
        }

        private static bool Named<T>(string word, out T value) where T : struct
        {
            foreach (T one in Enum.GetValues(typeof(T)))
            {
                value = one;
                if (one.ToString()!.ToLowerInvariant() == word) return true;
            }
            value = default;
            return false;
        }
    }
}
