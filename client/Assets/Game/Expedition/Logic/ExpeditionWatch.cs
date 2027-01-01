using System;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Grpc.Core;

namespace Game.Expedition
{
    /// <summary>
    /// What the server said last about the expedition, for the button on Home: whether there is one, and how many chests wait. It asks quietly: each time the
    /// menus come up, and now and then. When a chest is due it knows by itself, because it has the time.
    /// </summary>
    public sealed class ExpeditionWatch
    {
        /// <summary>After an answer, and without one.</summary>
        public const float Again = 600_000, Soon = 60_000;

        private ExpeditionInfo? _info;
        private MenuDesk? _desk;
        private Guid _player;
        private float _wait;
        private bool _asks;
        private string? _said;

        /// <summary>A way is open, or somebody is away. During the first session there is none.</summary>
        public bool IsThere => _desk != null && _info != null && _desk.Player.Loaded && _desk.Player.Progress.Session.Step == SessionStep.Finished && _info.Places.Any(p => p.Open || p.Journey != null);

        /// <summary>So many chests wait.</summary>
        public string? Mark
        {
            get
            {
                if (_desk == null || _info == null) return null;
                var now = _desk.Now.ToUnixTimeMilliseconds();
                var many = _info.Places.Count(p => p.Journey != null && ExpeditionPlaces.IsBack(p.Journey, now));
                return many == 0 ? null : Written.Number(many);
            }
        }

        /// <summary>Whoever asked or changed something.</summary>
        public void Take(ExpeditionInfo info) => (_info, _wait) = (info, Again);

        /// <summary>Another account comes.</summary>
        public void Forget() => (_info, _desk, _player, _wait, _said) = (null, null, Guid.Empty, 0, null);

        /// <summary>With every picture while the menus are there.</summary>
        public void Tick(float milliseconds, MenuDesk desk)
        {
            var player = desk.Server.Player;
            if (desk.Server.IsSignedOut || player == Guid.Empty || !desk.Player.Loaded) return;
            if (_player != player)
            {
                Forget();
                _player = player;
            }
            // After a fight the menus are new ones, and a stage that was won may have opened a way.
            if (_desk != desk) (_desk, _wait) = (desk, 0);
            _wait -= milliseconds;
            if (_wait <= 0 && !_asks) _ = AskAsync(desk, player);
            var says = IsThere ? Mark ?? "" : null;
            if (says == _said) return;
            _said = says;
            MenuPlaces.MarksAreNew();
            desk.Redraw();
        }

        private async Task AskAsync(MenuDesk desk, Guid player)
        {
            (_asks, _wait) = (true, Again);
            try
            {
                var info = await desk.Server.Service<IExpeditionService>().GetExpedition();
                if (_player == player) _info = info;
            }
            catch (RpcException) { _wait = Math.Min(_wait, Soon); }
            finally { _asks = false; }
        }
    }
}
