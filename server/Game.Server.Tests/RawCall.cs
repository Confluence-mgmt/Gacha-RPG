using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;

namespace Game.Server.Tests;

/// <summary>Calls the way a hostile program makes them: any bytes, and as slowly as it likes.</summary>
public sealed class RawCall(string address) : IDisposable
{
    public const string Login = "/IAccountService/Login", GetState = "/IPlayerService/GetState", AddRank = "/ITestService/AddRank";

    private readonly HttpClient _http = new(new SocketsHttpHandler { UseProxy = false }) { BaseAddress = new Uri(address) };

    /// <returns>Status and detail, such as "3 bad_request".</returns>
    public Task<string> SendAsync(string call, byte[] message, string? token = null, bool gzip = false)
    {
        var body = new byte[message.Length + 5];
        body[0] = gzip ? (byte)1 : (byte)0;
        BinaryPrimitives.WriteInt32BigEndian(body.AsSpan(1), message.Length);
        message.CopyTo(body, 5);
        return SendAsync(call, new ByteArrayContent(body), token, gzip, default);
    }

    /// <summary>Announces a message, sends the first bytes and then nothing more.</summary>
    public Task<string> StallAsync(string call, string? token = null, CancellationToken stop = default) =>
        SendAsync(call, new Stalled(stop), token, false, stop);

    public static byte[] Gzip(byte[] bytes)
    {
        var packed = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionLevel.Optimal)) gzip.Write(bytes);
        return packed.ToArray();
    }

    public void Dispose() => _http.Dispose();

    private async Task<string> SendAsync(string call, HttpContent body, string? token, bool gzip, CancellationToken stop)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, call)
        {
            Version = HttpVersion.Version20,
            VersionPolicy = HttpVersionPolicy.RequestVersionExact,
            Content = body,
        };
        body.Headers.TryAddWithoutValidation("content-type", "application/grpc");
        request.Headers.TryAddWithoutValidation("te", "trailers");
        if (gzip) request.Headers.TryAddWithoutValidation("grpc-encoding", "gzip");
        if (token is not null) request.Headers.TryAddWithoutValidation("authorization", "Bearer " + token);
        using var answer = await _http.SendAsync(request, stop);
        await answer.Content.ReadAsByteArrayAsync(stop);
        return $"{Header("grpc-status")} {Header("grpc-message")}".Trim();

        string Header(string name) =>
            answer.TrailingHeaders.TryGetValues(name, out var values) || answer.Headers.TryGetValues(name, out values) ? values.Single() : "";
    }

    private sealed class Stalled(CancellationToken stop) : HttpContent
    {
        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            await stream.WriteAsync(new byte[] { 0, 0, 0, 0, 90, 0x92 }, stop);
            await stream.FlushAsync(stop);
            await Task.Delay(Timeout.Infinite, stop);
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
