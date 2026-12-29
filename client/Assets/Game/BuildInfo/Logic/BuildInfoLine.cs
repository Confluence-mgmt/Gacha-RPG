using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Boot;
using Game.Contracts;
using Game.Net;
using Grpc.Core;

namespace Game.BuildInfo
{
    /// <summary>
    /// "v0.1.0 · 1a2b3c4d · #12": the version of the app, its commit, and the number of the config that the server runs with. "?" is
    /// not known. No word in it, so there is nothing to translate. It follows the StartFlow: nothing is asked before the sign-in,
    /// and coming back to the app asks again.
    /// </summary>
    public sealed class BuildInfoLine : IDisposable
    {
        /// <summary>Where it stands, at the top: left, top, width, height.</summary>
        public static float[] Strip => new float[] { 110, 137, 860, 38 };

        private readonly string _build;
        private readonly StartFlow _flow;
        private readonly GameConnection _server;
        private readonly Action<Exception> _report;
        private readonly CancellationTokenSource _gone = new CancellationTokenSource();
        private int? _config;

        public BuildInfoLine(string version, string? commit, StartFlow flow, GameConnection server, Action<Exception> report)
        {
            _build = $"v{version} · {GitCommit.Short(commit)}";
            _flow = flow;
            _server = server;
            _report = report;
            flow.Changed += Follow;
            AskWhenReady();
        }

        /// <summary>Text may be another one now.</summary>
        public event Action? Changed;

        /// <summary>Null while Home is not shown.</summary>
        public string? Text => _flow.Step == StartStep.Ready ? $"{_build} · #{_config?.ToString() ?? "?"}" : null;

        /// <summary>The last question to the server. It never fails.</summary>
        public Task Asking { get; private set; } = Task.CompletedTask;

        /// <summary>Its screen is gone.</summary>
        public void Dispose()
        {
            _flow.Changed -= Follow;
            Changed = null;
            _gone.Cancel();
        }

        private void Follow()
        {
            AskWhenReady();
            Changed?.Invoke();
        }

        private void AskWhenReady()
        {
            if (_flow.Step == StartStep.Ready && Asking.IsCompleted) Asking = AskAsync(_gone.Token);
        }

        private async Task AskAsync(CancellationToken stop)
        {
            try
            {
                var answer = await _server.Service<IPlayerService>().WithCancellationToken(stop).GetConfigVersion();
                if (stop.IsCancellationRequested) return;
                _config = answer.Version;
                Changed?.Invoke();
            }
            catch (Exception) when (stop.IsCancellationRequested) { }
            catch (RpcException) { } // The number stays as it was. Whoever needs the server for the game says so, this line does not.
            catch (Exception e) { _report(e); }
        }
    }
}
