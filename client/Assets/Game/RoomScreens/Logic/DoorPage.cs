using System;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;

namespace Game.RoomScreens
{
    /// <summary>
    /// The pages that lead into a room. They connect while the player still reads: so a tap is answered at once, and whoever sits in a
    /// room already, after the app was closed, is led back into it. A tap always counts: without a line it waits until there is one.
    /// </summary>
    public abstract class DoorPage : MenuPage
    {
        /// <summary>So long a tap waits for a line that broke. Then the player hears that there is none.</summary>
        public const float WaitsMs = 8000;

        private RoomSession? _session;
        private Func<RoomSession, Task<RoomAnswer?>>? _wanted;
        private bool _connects, _sends, _back;
        private float _waits;
        private MessagePopUp? _offline;

        /// <summary>The player tapped a way into a room, and he is not in it yet.</summary>
        protected bool Asks => _wanted != null;

        public override string? Ground => BrightGround;

        public sealed override async Task LoadAsync()
        {
            await ConnectAsync();
            await LoadListsAsync();
        }

        protected virtual Task LoadListsAsync() => Task.CompletedTask;

        /// <summary>Once at a time, also when the player goes and comes back meanwhile: a second line would end the first.</summary>
        private async Task ConnectAsync()
        {
            if (_session != null || _connects) return;
            _connects = true;
            try
            {
                var session = new RoomSession(Desk.Server);
                var back = await session.OpenAsync();
                if (Stands) (_session, _back) = (session, back);
                else _ = session.LeaveAsync(false);
            }
            catch (Exception)
            {
                _wanted = null; // the desk says what is wrong, and the next tap tries again
                throw;
            }
            finally
            {
                _connects = false;
                Show();
            }
        }

        public override void Tick(float milliseconds)
        {
            if (_session is { } session)
            {
                session.Tick(milliseconds);
                if (session.TakeFault() is { } fault) RoomPlaces.Trouble(Desk, fault, Stands);
                if (session.Room != null)
                {
                    if (!Desk.Go(new RoomPage(session, _back))) return; // he is on his way somewhere else, and Left ends it
                    (_session, _wanted) = (null, null);
                    Forget();
                    return;
                }
                if (session.Closed is { } code) Closed(code);
            }
            if (_wanted == null || _sends || _connects) return;
            if (_session == null)
            {
                Desk.Load(this);
                return;
            }
            _waits += milliseconds;
            if (_session.Line == RoomLine.Open && !_session.Sits) SendAsync(_session, _wanted);
            else if (_waits >= WaitsMs) Offline(_wanted);
        }

        /// <summary>
        /// The server hung up. When nobody goes into a room for minutes, or another phone came, that is nothing to tell: the next tap
        /// connects again. Not before, or two phones at the door would take the line from each other for ever.
        /// </summary>
        private void Closed(string code)
        {
            _session = null;
            if (code == RoomsErrorCodes.NoRoom || code == RoomsErrorCodes.OtherPhone) return;
            _wanted = null;
            RoomPlaces.Refuse(Desk, code, null, Stands);
            Show();
        }

        public override void Left()
        {
            // Whoever sat in the room before he came here keeps his seat: perhaps a fight of his is running there.
            if (_session is { } session) _ = session.LeaveAsync(!_back);
            (_session, _wanted) = (null, null);
            Forget();
        }

        /// <summary>"No connection" is not true any more, or not about this. Its Retry would open or join once more without a tap.</summary>
        private void Forget()
        {
            var box = _offline;
            _offline = null;
            if (box != null) Desk.Close(box);
        }

        /// <summary>One way into a room. It is sent now or as soon as there is a line. What the room says comes with a later Tick.</summary>
        protected void Enter(Func<RoomSession, Task<RoomAnswer?>> ask)
        {
            if (Asks || !Stands) return;
            (_wanted, _waits) = (ask, 0);
            if (_session?.Line == RoomLine.Lost) _session.TryNow();
            Show();
            if (_session?.Line == RoomLine.Open && !_session.Sits) SendAsync(_session, ask);
        }

        private async void SendAsync(RoomSession session, Func<RoomSession, Task<RoomAnswer?>> ask)
        {
            _sends = true;
            RoomAnswer? answer = null;
            try { answer = await ask(session); }
            catch (Exception e)
            {
                if (_wanted == ask) _wanted = null;
                RoomPlaces.Trouble(Desk, e, Stands);
            }
            finally { _sends = false; }
            // Null: the line broke. When it is back the session knows whether he sits there. If not, it is sent again.
            if (session != _session || _wanted != ask) return;
            if (answer?.Refused is { } no)
            {
                _wanted = null;
                if (!Stands || !LeadsOn(no)) RoomPlaces.Refuse(Desk, no, answer.Off, Stands);
            }
            Show();
        }

        /// <summary>The server said no to a way into a room. True: the page has told it, with something better to do than to close a window.</summary>
        protected virtual bool LeadsOn(string code) => false;

        /// <summary>To the search. False: he is on his way into a room, or it is off and he was told so.</summary>
        protected bool GoToStrangers(string stage) => !Asks && Desk.Go(RoomPlaces.Strangers, stage);

        private void Offline(Func<RoomSession, Task<RoomAnswer?>> ask)
        {
            _wanted = null;
            var words = Desk.Words;
            MessagePopUp? box = null;
            box = new MessagePopUp(words.Text(Menu.TextIds.OfflineTitle), words.Text(Menu.TextIds.OfflineBody), words.Text(Menu.TextIds.Close), words.Text(Menu.TextIds.Retry), () =>
            {
                if (_offline != box) return; // it waited behind another one, and is over
                _offline = null;
                Enter(ask);
            });
            if (Desk.Open(box)) _offline = box;
            Show();
        }
    }
}
