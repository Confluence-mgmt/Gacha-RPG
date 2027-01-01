using System;
using Game.UiKit;

namespace Game.BattleOverlay
{
    /// <summary>
    /// Something good for everybody: all four cards shine at once, a green light comes up from their feet, and stars fly up their sides. Only edges and sides, so every number on a card can be read all the
    /// while. Whoever draws it has asked for its light (R85).
    /// </summary>
    internal sealed class CardBurst
    {
        public const float Seconds = .7f;

        private const int Stars = 6;
        private const float Flashes = .28f;

        private readonly Group _group;
        private readonly Mark _rim, _light;
        private readonly Mark[] _edges, _stars;
        private readonly Box[] _cards;

        public CardBurst(Sheet sheet, Box[] cards)
        {
            _cards = cards;
            var all = new Box(cards[0].X, cards[0].Y, cards[^1].Right - cards[0].X, cards[0].Height);
            _group = sheet.Add("Glow", all);
            _rim = _group.Picture("", all.Grown(12), "edge_chosen", "gain");
            _light = _group.Picture("/Light", all.Grown(12), "card_ready", "gain");
            _edges = new Mark[cards.Length];
            for (var i = 0; i < cards.Length; i++) _edges[i] = _group.Picture("/Edge " + (i + 1), cards[i].Grown(8), "gauge_glow", "gain");
            _stars = new Mark[cards.Length * Stars];
            for (var i = 0; i < _stars.Length; i++) _stars[i] = _group.Picture("/Star " + (i + 1), new Box(cards[i / Stars].X, cards[i / Stars].Bottom, 2, 2), i % 2 == 0 ? "gauge_star" : "gauge_light", i % 2 == 0 ? "chosen" : "gain");
            _group.On = false;
        }

        /// <param name="strong">1, or less when it must be no flash.</param>
        public void Draw(float since, float strong)
        {
            _group.On = since < Seconds;
            if (!_group.On) return;
            var part = since / Seconds;
            _group.Alpha = strong;
            // First all of it, then only the edges and the stars.
            var flash = Math.Max(0, 1 - since / Flashes);
            _rim.Alpha = 1 - part;
            _light.On = flash > 0;
            _light.Alpha = .3f * flash;
            foreach (var edge in _edges) edge.Alpha = 1 - part * part;
            for (var i = 0; i < _stars.Length; i++)
            {
                var card = _cards[i / Stars];
                int star = i % Stars, side = star % 2;
                var own = Math.Min(1, Math.Max(0, (part - star * .05f) / (1 - .05f * Stars)));
                float up = 1 - (1 - own) * (1 - own), size = (star % 3 == 0 ? 25 : 17) * (float)Math.Sin(Math.Min(1, own * 1.08f) * Math.PI);
                float x = side == 0 ? card.X + 3 + star * 2 : card.Right - 3 - star * 2, y = card.Bottom - 20 - star * 22 - up * 190;
                _stars[i].On = size > 1;
                _stars[i].Box = new Box(x - size, y - size, 2 * size, 2 * size);
            }
        }
    }
}
