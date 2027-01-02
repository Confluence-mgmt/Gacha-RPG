using System;
using Game.BattleView;
using Game.UiKit;

namespace Game.BattleOverlay
{
    /// <summary>What the server has given for this fight, as the answer to its end says it. Nobody else makes one: <see cref="Overlay.Give"/>.</summary>
    public readonly struct LootGiven
    {
        public LootGiven(int chests, long crystals, long gold) => (Chests, Crystals, Gold) = (chests, crystals, gold);

        public int Chests { get; }
        public long Crystals { get; }
        public long Gold { get; }
        public bool IsNothing => Chests <= 0 && Crystals <= 0 && Gold <= 0;
    }

    /// <summary>
    /// Chests, crystals and gold (docs/REFERENCE_TOUR.md: "Loot so far", and "gold and chests fly into the counters"). The server rolls when a fight is over, never before, so nothing can be said
    /// while it runs: the counters come with his answer to a victory, and what falls from the last enemy is exactly that. In seconds on a real clock, measured in the recording.
    /// </summary>
    internal sealed class LootPanel
    {
        /// <summary>Chests lie for a second, coins stream, and the numbers run up.</summary>
        private const float Falls = .35f, Lies = 1, Flies = .4f, RingSeconds = .35f, ChestAfter = .1f, Streams = .6f, CoinFlies = .5f, Runs = 1.2f, ComesSeconds = .15f;

        /// <summary>All has arrived.</summary>
        public const float Seconds = Falls + Lies + Flies + RingSeconds + 3 * ChestAfter;

        private const int Kinds = 3, MostChests = 3, MostCoins = 9, MostCrystals = 5, Flying = MostChests + MostCoins + MostCrystals;
        private const float Gap = 8, Icon = 66, Side = 16, Fly = 86, Coin = 52;
        private static readonly string[] Names = { "Chests", "Crystals", "Gold" }, Icons = { "icon_chest", "icon_crystal", "icon_gold" }, Tints = { "support", "crystal", "gold" };

        private readonly Func<string, string, float> _width;
        private readonly Group[] _counters = new Group[Kinds], _rings = new Group[Kinds], _flying = new Group[Flying];
        private readonly Mark[] _numbers = new Mark[Kinds];
        private readonly long[] _given = new long[Kinds];
        private readonly bool[] _asked = new bool[Kinds], _shines = new bool[Kinds];
        private Box _place;
        private float _since = -1, _fromX, _fromY, _landsX;
        private bool _isFitted;

        public LootPanel(Func<string, string, float> width) => _width = width;

        public bool IsOn => _since >= 0;

        /// <summary>Where nothing else lies while it is there.</summary>
        public Box Place => _place;

        public void Fit(Sheet sheet, Box place)
        {
            _place = place;
            for (var i = 0; i < Kinds; i++)
            {
                _counters[i] = sheet.Add("Loot/" + Names[i], place);
                _counters[i].Picture("/Plate", place, "panel-panel", "sign");
                _counters[i].Picture("/Icon", place, Icons[i], Tints[i]);
                _numbers[i] = _counters[i].Word("/Number", place, "button", "right", "0");
                _rings[i] = sheet.Add("Loot ring/" + Names[i], new Box(-46, -46, 92, 92));
                _rings[i].Picture("", _rings[i].Box, "tap_ring", "ready");
            }
            for (var i = 0; i < Flying; i++)
            {
                var kind = KindOf(i);
                var size = kind == 0 ? Fly : Coin;
                _flying[i] = sheet.Add("Loot fly/" + (i + 1), new Box(-size / 2, -size / 2, size, size));
                _flying[i].Picture("", _flying[i].Box, Icons[kind], Tints[kind]);
            }
            _isFitted = true;
            Lay();
            Hide();
        }

        /// <summary>The server has given this. Once for a fight.</summary>
        /// <param name="fromX">Where whoever had it lies.</param>
        /// <param name="landsX">From here on to the right it lies on the ground.</param>
        public void Give(LootGiven given, float fromX, float fromY, float landsX)
        {
            if (IsOn || given.IsNothing) return;
            (_given[0], _given[1], _given[2]) = (Math.Max(0, given.Chests), Math.Max(0, given.Crystals), Math.Max(0, given.Gold));
            (_since, _fromX, _fromY, _landsX) = (0, fromX, fromY, landsX);
            if (_isFitted) Lay();
        }

        /// <summary>It goes on: whoever lost and stands up again has no loot yet.</summary>
        public void Clear()
        {
            _since = -1;
            Array.Clear(_asked, 0, Kinds);
            if (_isFitted) Hide();
        }

        /// <param name="ahead">Less than 1 while a large word needs the place: it stands there again afterwards.</param>
        public void Draw(float seconds, float calm, FlashGuard guard, float ahead = 1)
        {
            if (!IsOn) return;
            for (var i = 0; i < Kinds; i++)
            {
                var isOn = _given[i] > 0;
                _counters[i].On = isOn;
                if (!isOn)
                {
                    _rings[i].On = false;
                    continue;
                }
                _counters[i].Alpha = Part(_since / ComesSeconds) * ahead;
                // Never more than is there already, and at the end all of it.
                var arrives = i == 0 ? Falls + Lies + Flies : CoinFlies;
                var share = Part((_since - arrives) / Runs);
                // A chest counts when it is there, and the last one brings those that had no room on the ground.
                var there = (int)((_since - arrives) / ChestAfter) + 1;
                _numbers[i].Say(i > 0 ? (long)(_given[i] * (double)(1 - (1 - share) * (1 - share))) : _since < arrives ? 0 : there >= Math.Min(MostChests, _given[0]) ? _given[0] : there);
                var rings = _since - arrives;
                if (rings >= 0 && !_asked[i]) (_asked[i], _shines[i]) = (true, guard.Ask());
                _rings[i].On = _shines[i] && rings >= 0 && rings < RingSeconds;
                var icon = IconOf(i);
                (_rings[i].X, _rings[i].Y) = (icon.MiddleX, icon.MiddleY);
                _rings[i].Scale = .5f + .7f * Part(rings / RingSeconds);
                _rings[i].Alpha = ahead * calm * (1 - Part(rings / RingSeconds));
            }
            for (var i = 0; i < Flying; i++) FlyOne(i);
            _since += seconds;
        }

        private void FlyOne(int i)
        {
            var (kind, group) = (KindOf(i), _flying[i]);
            var number = kind == 0 ? i : kind == 2 ? i - MostChests : i - MostChests - MostCoins;
            var most = kind == 0 ? MostChests : kind == 2 ? MostCoins : MostCrystals;
            var count = Math.Min(most, _given[kind]);
            var to = IconOf(kind);
            // They burst out of him to the side of the enemies, where nobody stands any more.
            float landsX = _landsX + (kind == 0 ? number * 112 : number * 37 % 230), landsY = _fromY + (kind == 0 ? number % 2 * 34 : 10 - number * 53 % 70);
            float begins = kind == 0 ? number * ChestAfter : number * Streams / most, rests = kind == 0 ? Lies : 0, falls = kind == 0 ? Falls : .22f, flies = kind == 0 ? Flies : CoinFlies - .22f;
            var age = _since - begins;
            group.On = number < count && age >= 0 && age < falls + rests + flies;
            if (!group.On) return;
            var fall = Part(age / falls);
            var fly = Part((age - falls - rests) / flies);
            fly *= fly;
            group.X = Mix(Mix(_fromX, landsX, fall), to.MiddleX, fly);
            group.Y = Mix(Mix(_fromY, landsY, fall) - 150 * 4 * fall * (1 - fall) * (kind == 0 ? 1 : .6f), to.MiddleY, fly);
            group.Scale = 1 - .25f * fly;
        }

        /// <summary>Each counter as wide as its number, all of them in the middle of the place.</summary>
        private void Lay()
        {
            var all = 0f;
            for (var i = 0; i < Kinds; i++) all += _given[i] > 0 ? WideOf(i) + Gap : 0;
            var x = _place.MiddleX - (all - Gap) / 2;
            var scale = Math.Min(1, _place.Width / Math.Max(1, all - Gap)); // however much it is, it stays between the buttons
            for (var i = 0; i < Kinds; i++)
            {
                if (_given[i] <= 0) continue;
                var wide = WideOf(i);
                _counters[i].Scale = scale;
                _counters[i]["/Plate"].Box = new Box(x, _place.Y, wide, _place.Height);
                _counters[i]["/Icon"].Box = new Box(x + Side, _place.MiddleY - Icon / 2, Icon, Icon);
                _numbers[i].Box = new Box(x + Side + Icon, _place.Y, wide - 2 * Side - Icon - 6, _place.Height);
                x += wide + Gap;
            }
        }

        /// <summary>On the glass.</summary>
        private Box IconOf(int kind)
        {
            var (group, box) = (_counters[kind], _counters[kind]["/Icon"].Box);
            return new Box(group.Box.MiddleX + (box.X - group.Box.MiddleX) * group.Scale, group.Box.MiddleY + (box.Y - group.Box.MiddleY) * group.Scale, box.Width * group.Scale, box.Height * group.Scale);
        }

        private float WideOf(int kind) => 2 * Side + Icon + 22 + _width(_given[kind].ToString("#,0", System.Globalization.CultureInfo.InvariantCulture), "button");

        private void Hide()
        {
            foreach (var group in _counters) group.On = false;
            foreach (var group in _rings) group.On = false;
            foreach (var group in _flying) group.On = false;
        }

        private static int KindOf(int flying) => flying < MostChests ? 0 : flying < MostChests + MostCoins ? 2 : 1;
        private static float Mix(float a, float b, float share) => a + (b - a) * share;
        private static float Part(float share) => Math.Min(1, Math.Max(0, share));
    }
}
