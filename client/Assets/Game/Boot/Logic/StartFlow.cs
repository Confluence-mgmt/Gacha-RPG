using System;
using System.Threading;
using System.Threading.Tasks;
using Game.App;
using Game.Contracts;
using Game.Net;
using Grpc.Core;

namespace Game.Boot
{
    public enum StartStep
    {
        Connecting,
        LoggingIn,

        /// <summary>State, Daily and Clock are there: Home can be shown.</summary>
        Ready,

        /// <summary>No answer. The waiting requests are kept, Retry sends the same bytes.</summary>
        Offline,

        /// <summary>The server is there and could not do it.</summary>
        Trouble,

        UpdateNeeded,

        /// <summary>The phone does not give out the secret now. The account is safe.</summary>
        SecretLater,

        /// <summary>The phone has lost the secret. The player decides.</summary>
        SecretLost,
    }

    /// <summary>From the start of the app to Home. No Unity in it, so that every way through it is tested.</summary>
    public sealed class StartFlow
    {
        private readonly DeviceAccount _account;
        private readonly GameConnection _server;
        private readonly Action<Exception> _report;
        private int _closed;
        private bool _gaveUp;
        private bool _openDue;
        private bool _running;

        /// <summary>After so many tries in a row with a closed storage the player may give up. The app never does it by itself.</summary>
        private const int ClosedTries = 3;

        public StartFlow(DeviceAccount account, GameConnection server, Action<Exception> report)
        {
            _account = account;
            _server = server;
            _report = report;
            server.Renewed += () =>
            {
                _openDue = true;
                if (!_running) _ = OpenInTheBackgroundAsync();
            };
        }

        /// <summary>After each change of Step, and when State is a newer one.</summary>
        public event Action? Changed;

        public StartStep Step { get; private set; } = StartStep.Connecting;

        public GetStateReply? State { get; private set; }

        public DailyInfo? Daily { get; private set; }

        public ServerClock? Clock { get; private set; }

        /// <summary>For SecretLost: with this number support can find the old account.</summary>
        public Guid? OldPlayer => _account.KnownPlayer;

        /// <summary>On SecretLater: the storage was closed again and again. Some phones never say that a key is broken for good.</summary>
        public bool CanGiveUp => Step == StartStep.SecretLater && _closed >= ClosedTries;

        /// <summary>On SecretLost: the player came here with GiveUp, so the old account may still come back.</summary>
        public bool GaveUp => Step == StartStep.SecretLost && _gaveUp;

        /// <summary>Says to Game.App.SignIn who is signed in: after the login, and with each newer state of the player. counts: false for a flow that is no longer the one of the app.</summary>
        public void TellSignIn(Func<bool> counts)
        {
            GetStateReply? told = null;
            Changed += () =>
            {
                if (Step != StartStep.Ready || State == null || State == told || !counts()) return;
                told = State;
                var clock = Clock!; // a flow that was put away sets nobody's clock any more
                SignIn.Enter(State.PlayerId, () => clock.Now);
            };
        }

        /// <summary>The cold start, and each press of Retry. A second press while it runs does nothing.</summary>
        public Task RunAsync(CancellationToken stop = default)
        {
            if (!_running) _gaveUp = false;
            return InTurnAsync(() => SignInAsync(_account.Open(), stop), stop);
        }

        /// <summary>The button on SecretLater. It changes nothing yet, it only leads to the question of SecretLost.</summary>
        public void GiveUp()
        {
            if (!CanGiveUp || _running) return;
            _gaveUp = true;
            Go(StartStep.SecretLost);
        }

        /// <summary>The button on SecretLost. It cannot be reached from anywhere else.</summary>
        public Task StartAnewAsync(CancellationToken stop = default) =>
            Step == StartStep.SecretLost ? InTurnAsync(() => SignInAsync(_account.StartAnew(_gaveUp), stop), stop) : Task.CompletedTask;

        /// <summary>
        /// When the app comes back to the front: the clock may have stood still. Home stays where it is meanwhile. Not when the
        /// account was deleted: the menus say so and have the button for a new game, and nothing may stand before them.
        /// </summary>
        public Task RefreshAsync(CancellationToken stop = default) =>
            Step == StartStep.Ready && !_server.IsSignedOut ? InTurnAsync(() => LoadStateAsync(stop), stop) : Task.CompletedTask;

        private async Task<StartStep> SignInAsync(SecretRead device, CancellationToken stop)
        {
            if (device.State == SecretState.Lost) return StartStep.SecretLost;
            _closed = device.State == SecretState.Found ? 0 : _closed + 1;
            if (device.State != SecretState.Found) return StartStep.SecretLater;
            Go(StartStep.LoggingIn);
            var login = await _server.LoginAsync(device.Secret!, stop);
            _openDue = true;
            _account.Remember(login.PlayerId);
            await _server.ResendWaitingAsync(stop);
            return await LoadStateAsync(stop);
        }

        private async Task<StartStep> LoadStateAsync(CancellationToken stop)
        {
            await OpenIfDueAsync(stop);
            var state = await _server.Service<IPlayerService>().WithCancellationToken(stop).GetState();
            State = state;
            Clock = new ServerClock(state.ServerTimeMs);
            await OpenIfDueAsync(stop); // when that very call had to log in again
            await OpenIfDueAsync(stop); // when another call had to while that one was on its way
            return StartStep.Ready;
        }

        /// <summary>Once after each login, before the first screen (IDailyService).</summary>
        private async Task OpenIfDueAsync(CancellationToken stop)
        {
            if (!_openDue) return;
            // Before the call and not after it: a login while its answer is on the way makes the next one due.
            _openDue = false;
            try { Daily = (await _server.Service<IDailyService>().WithCancellationToken(stop).Open(new OpenDailyRequest { RequestId = Guid.NewGuid() })).Daily; }
            catch
            {
                _openDue = true;
                throw;
            }
        }

        /// <summary>After a login in the middle of the game. No screen changes: when it does not work, it stays due for the next refresh.</summary>
        private async Task OpenInTheBackgroundAsync()
        {
            try
            {
                await OpenIfDueAsync(default);
                Changed?.Invoke();
            }
            catch (RpcException e) when (ServerFaults.Of(e) == ServerFault.NoAnswer || _server.IsSignedOut) { }
            catch (Exception e) { _report(e); }
        }

        private async Task InTurnAsync(Func<Task<StartStep>> steps, CancellationToken stop)
        {
            if (_running) return;
            _running = true;
            StartStep end;
            try
            {
                if (Step != StartStep.Ready) Go(StartStep.Connecting);
                end = await steps();
            }
            catch (Exception) when (stop.IsCancellationRequested) { return; } // the app ends
            catch (RpcException) when (_server.IsSignedOut && State != null) { end = StartStep.Ready; } // found out by this very call
            catch (RpcException e) when (ServerFaults.Of(e) == ServerFault.NoAnswer) { end = StartStep.Offline; }
            catch (RpcException e) when (ServerFaults.Of(e) == ServerFault.UpdateNeeded) { end = StartStep.UpdateNeeded; }
            catch (Exception e)
            {
                _report(e);
                end = StartStep.Trouble;
            }
            finally { _running = false; }
            Go(end);
        }

        private void Go(StartStep step)
        {
            Step = step;
            Changed?.Invoke();
        }
    }
}
