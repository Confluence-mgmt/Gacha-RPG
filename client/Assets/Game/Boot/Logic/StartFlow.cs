using System;
using System.Threading;
using System.Threading.Tasks;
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
        private bool _running;

        public StartFlow(DeviceAccount account, GameConnection server, Action<Exception> report)
        {
            _account = account;
            _server = server;
            _report = report;
        }

        /// <summary>After each change of Step, and when State is a newer one.</summary>
        public event Action? Changed;

        public StartStep Step { get; private set; } = StartStep.Connecting;

        public GetStateReply? State { get; private set; }

        public DailyInfo? Daily { get; private set; }

        public ServerClock? Clock { get; private set; }

        /// <summary>For SecretLost: with this number support can find the old account.</summary>
        public Guid? OldPlayer => _account.KnownPlayer;

        /// <summary>The cold start, and each press of Retry. A second press while it runs does nothing.</summary>
        public Task RunAsync(CancellationToken stop = default) => InTurnAsync(() => SignInAsync(_account.Open(), stop), stop);

        /// <summary>The button on SecretLost. It cannot be reached from anywhere else.</summary>
        public Task StartAnewAsync(CancellationToken stop = default) =>
            Step == StartStep.SecretLost ? InTurnAsync(() => SignInAsync(_account.StartAnew(), stop), stop) : Task.CompletedTask;

        /// <summary>When the app comes back to the front: the clock may have stood still. Home stays where it is meanwhile.</summary>
        public Task RefreshAsync(CancellationToken stop = default) =>
            Step == StartStep.Ready ? InTurnAsync(() => LoadStateAsync(stop), stop) : Task.CompletedTask;

        private async Task<StartStep> SignInAsync(SecretRead device, CancellationToken stop)
        {
            if (device.State == SecretState.Lost) return StartStep.SecretLost;
            if (device.State != SecretState.Found) return StartStep.SecretLater;
            Go(StartStep.LoggingIn);
            var login = await _server.LoginAsync(device.Secret!, stop);
            _account.Remember(login.PlayerId);
            await _server.ResendWaitingAsync(stop);
            // Once after each login, before the first screen (IDailyService).
            Daily = (await _server.Service<IDailyService>().WithCancellationToken(stop).Open(new OpenDailyRequest { RequestId = Guid.NewGuid() })).Daily;
            return await LoadStateAsync(stop);
        }

        private async Task<StartStep> LoadStateAsync(CancellationToken stop)
        {
            var state = await _server.Service<IPlayerService>().WithCancellationToken(stop).GetState();
            State = state;
            Clock = new ServerClock(state.ServerTimeMs);
            return StartStep.Ready;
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
