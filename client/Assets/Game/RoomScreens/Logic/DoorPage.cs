using System;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;

namespace Game.RoomScreens
{
    /// <summary>
    /// The pages that lead into a room. They connect while the player still reads: so a tap is answered at once, and whoever sits in a
    /// room already, after the app was closed, is led back into it.
    /// </summary>
    public abstract class DoorPage : MenuPage
    {
        private RoomSession? _session;
        private bool _opens, _back;

        /// <summary>There is a line, and nothing is on its way.</summary>
        protected bool IsReady => _session != null && !_opens && !Asks;

        /// <summary>The player tapped a way into a room, and there is no answer yet.</summary>
        protected bool Asks { get; private set; }

        public sealed override async Task LoadAsync()
        {
            if (_session == null && !_opens)
            {
                _opens = true;
                var session = new RoomSession(Desk.Server);
                try
                {
                    _back = await session.OpenAsync();
                    if (_opens) _session = session;
                    else _ = session.LeaveAsync(false); // the page has gone meanwhile
                }
                finally { _opens = false; }
                Show();
            }
            await LoadListsAsync();
        }

        protected virtual Task LoadListsAsync() => Task.CompletedTask;

        public override void Tick(float milliseconds)
        {
            if (!(_session is { } session)) return;
            session.Tick(milliseconds);
            if (session.Room != null)
            {
                if (Desk.Page != this) return; // he is on his way somewhere else, and Left ends it
                if (Desk.Go(new RoomPage(session, _back))) _session = null;
            }
            else if (session.Closed is { } code)
            {
                _session = null;
                RoomPlaces.Refuse(Desk, code, null);
                Show();
            }
        }

        public override void Left()
        {
            _opens = false;
            // Whoever sat in the room before he came here keeps his seat: perhaps a fight of his is running there.
            if (_session is { } session) _ = session.LeaveAsync(!_back);
            _session = null;
        }

        /// <summary>One way into a room. What the room says comes with the next Tick.</summary>
        protected async void Enter(Func<RoomSession, Task<RoomAnswer?>> ask)
        {
            if (Asks || _opens) return;
            if (!(_session is { } session))
            {
                Desk.Load(this); // there was no line, or it is gone
                return;
            }
            Asks = true;
            Show();
            var answer = await ask(session);
            Asks = false;
            if (session != _session) return;
            if (answer?.Refused is { } no) RoomPlaces.Refuse(Desk, no, answer.Off);
            Show();
        }
    }
}
