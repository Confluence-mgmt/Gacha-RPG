using System;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Grpc.Core;

namespace Game.Pass
{
    /// <summary>
    /// What the server last said about the pass, for the button on Home and for the page. It asks quietly: after each start, when the missions have changed,
    /// when a season begins or ends, and every ten minutes. Without an answer there is no button, or the one that was there. Not during the first session.
    /// </summary>
    public sealed class PassWatch
    {
        /// <summary>After an answer, and without one.</summary>
        public const float Again = 600_000, Soon = 60_000;

        private readonly Func<float> _spread;
        private DailyInfo? _daily;
        private Guid _player;
        private float _wait;
        private long _next = long.MaxValue;
        private int _asked;
        private bool _asks;

        /// <param name="spread">0 to 1. When a season ends every phone asks what comes next, but not all in the same second.</param>
        public PassWatch(Func<float> spread) => _spread = spread;

        public PassInfo? Info { get; private set; }

        public bool IsThere => Info != null && (Info.Season != null || Info.Earlier.Length > 0);

        /// <summary>So much can be claimed now.</summary>
        public int Ready => Info == null ? 0 : Info.Earlier.Length + (Info.Season?.Steps.Sum(s => (s.FreeState == PassRewardState.Ready ? 1 : 0) + (s.PaidState == PassRewardState.Ready ? 1 : 0)) ?? 0);

        /// <summary>Another account comes. Nothing of the one before may show.</summary>
        public void Forget() => (Info, _daily, _player, _wait, _next, _asked) = (null, null, Guid.Empty, 0, long.MaxValue, _asked + 1);

        /// <summary>With every picture while the menus are there.</summary>
        public void Tick(float milliseconds, MenuDesk desk)
        {
            var player = desk.Server.Player;
            if (desk.Server.IsSignedOut || player == Guid.Empty || !desk.Player.Loaded || desk.Player.Progress.Session.Step != SessionStep.Finished) return;
            if (_player != player)
            {
                Forget();
                _player = player;
            }
            // Each answer about the missions is a new one, and a claimed mission brings points.
            if (!ReferenceEquals(_daily, desk.Player.Daily)) (_daily, _wait) = (desk.Player.Daily, 0);
            if (desk.Now.ToUnixTimeMilliseconds() >= _next)
            {
                _next = long.MaxValue;
                _wait = Math.Min(_wait, 1000 + _spread() * (Soon - 1000));
            }
            _wait -= milliseconds;
            if (_wait <= 0 && !_asks) _ = AskAsync(desk, player);
        }

        /// <summary>Whoever asked, or changed something.</summary>
        public void Take(MenuDesk desk, PassInfo info)
        {
            _asked++; // a question that is still on its way knows less than this
            Keep(desk, info);
        }

        private void Keep(MenuDesk desk, PassInfo info)
        {
            Info = info;
            _next = info.Season?.EndsAtMs ?? (info.NextStartsAtMs == 0 ? long.MaxValue : info.NextStartsAtMs);
            if (_next <= desk.Now.ToUnixTimeMilliseconds()) _next = long.MaxValue; // the answer is older than the end: the next question comes by itself
            desk.Redraw();
        }

        private async Task AskAsync(MenuDesk desk, Guid player)
        {
            (_asks, _wait) = (true, Again);
            var number = ++_asked;
            try
            {
                var info = await desk.Server.Service<IPassService>().GetPass();
                if (_player == player && _asked == number && !desk.Server.IsSignedOut) Keep(desk, info);
            }
            catch (RpcException) { _wait = Math.Min(_wait, Soon); }
            finally { _asks = false; }
        }
    }
}
