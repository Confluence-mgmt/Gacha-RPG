using System;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Net;
using Game.Net.Tests;
using Grpc.Core;
using MessagePack;

namespace Game.BuildInfo.Tests
{
    /// <summary>The stand-in of the net tests does not know GetConfigVersion. This one answers it and passes on all the rest.</summary>
    public sealed class ServerWithConfig : CallInvoker
    {
        public const string Call = "/IPlayerService/GetConfigVersion";

        public FakeServer Rest { get; } = new FakeServer();

        public int Version { get; set; }

        /// <summary>How often somebody asked for the version.</summary>
        public int Asked { get; private set; }

        /// <summary>Not null: what the next questions get instead of an answer.</summary>
        public RpcException? Refusal { get; set; }

        /// <summary>Not null: the answer waits for it.</summary>
        public TaskCompletionSource<bool>? Gate { get; set; }

        public GameConnection Connect(WaitingRequests waiting) => new GameConnection(this, waiting, () => Rest.TimeMs, (_, _) => Task.CompletedTask);

        public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
            Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request)
        {
            if (method.FullName != Call) return Rest.AsyncUnaryCall(method, host, options, request);
            return new AsyncUnaryCall<TResponse>((Task<TResponse>)(object)AnswerAsync(), Task.FromResult(new Metadata()), () => Status.DefaultSuccess, () => new Metadata(), () => { });
        }

        private async Task<byte[]> AnswerAsync()
        {
            Asked++;
            if (Gate != null) await Gate.Task;
            await Task.Yield();
            if (Refusal != null) throw Refusal;
            return MessagePackSerializer.Serialize(new GetConfigVersionReply { Version = Version, ContentHash = Version == 0 ? "" : new string('a', 64) });
        }

        public override TResponse BlockingUnaryCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) => throw new NotSupportedException();

        public override AsyncServerStreamingCall<TResponse> AsyncServerStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) => throw new NotSupportedException();

        public override AsyncClientStreamingCall<TRequest, TResponse> AsyncClientStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options) => throw new NotSupportedException();

        public override AsyncDuplexStreamingCall<TRequest, TResponse> AsyncDuplexStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options) => throw new NotSupportedException();
    }
}
