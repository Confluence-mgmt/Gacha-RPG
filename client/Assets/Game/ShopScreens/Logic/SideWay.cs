using Game.UiKit;

namespace Game.ShopScreens
{
    /// <summary>One goes out at a side while the next one comes in at the other: an offer after a swipe, a part of the town. Only for as long as it lasts anything moves.</summary>
    public sealed class SideWay
    {
        /// <summary>From here on nothing of it is seen, also on a tablet.</summary>
        private const float Out = 1300;

        private int _way;
        private float? _since;

        public bool Walks => _since != null;

        /// <summary>How far beside its place what comes stands now, and what goes.</summary>
        public float Comes { get; private set; }
        public float Goes { get; private set; }

        /// <summary>way: 1, the next one comes from the right.</summary>
        public void Start(int way)
        {
            (_way, _since) = (way, 0);
            Put(0);
        }

        /// <summary>True: it is there now.</summary>
        public bool Tick(float milliseconds, Look look)
        {
            if (_since == null) return false;
            _since += milliseconds;
            var share = _since.Value / look.Time("open");
            Put(share >= 1 ? 1 : look.Ease("arrive").At(share));
            if (share < 1) return false;
            _since = null;
            return true;
        }

        private void Put(float share) => (Comes, Goes) = (_way * Out * (1 - share), -_way * Out * share);
    }
}
