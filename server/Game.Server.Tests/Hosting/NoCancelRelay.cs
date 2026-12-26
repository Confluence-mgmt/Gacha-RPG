using System.Buffers.Binary;
using System.Net.Sockets;
using Npgsql;

namespace Game.Server.Tests.Limits;

/// <summary>
/// Stands between a server and Postgres and passes everything on, only no request to cancel a statement. Really such a
/// request gets lost when it is quicker than the statement it is meant for: Postgres ignores it, because nothing runs yet.
/// </summary>
internal sealed class NoCancelRelay : IDisposable
{
    // postgresql.org/docs/16/protocol-message-formats.html
    private const int CancelRequest = 80877102, SslRequest = 80877103, GssEncRequest = 80877104;
    private const string SocketName = ".s.PGSQL.5432";

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("relay-");
    private readonly Socket _listener = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
    private int _lost;

    public NoCancelRelay(string database)
    {
        var there = new NpgsqlConnectionStringBuilder(database);
        var postgres = Path.Combine(there.Host!, SocketName);
        there.Host = _folder.FullName;
        Database = there.ConnectionString;
        _listener.Bind(new UnixDomainSocketEndPoint(Path.Combine(_folder.FullName, SocketName)));
        _listener.Listen();
        _ = AcceptAsync(postgres);
    }

    /// <summary>The same database, through here.</summary>
    public string Database { get; }

    /// <summary>How many requests to cancel something came and went no further.</summary>
    public int Lost => Volatile.Read(ref _lost);

    public void Dispose()
    {
        _listener.Dispose();
        _folder.Delete(recursive: true);
    }

    private async Task AcceptAsync(string postgres)
    {
        try
        {
            while (true) _ = PassOnAsync(await _listener.AcceptAsync(), postgres);
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException)
        {
            // The test is over.
        }
    }

    private async Task PassOnAsync(Socket from, string postgres)
    {
        using var client = new NetworkStream(from, ownsSocket: true);
        var first = new byte[8]; // length and kind
        await client.ReadExactlyAsync(first);
        while (Kind() is SslRequest or GssEncRequest)
        {
            await client.WriteAsync("N"u8.ToArray()); // no
            await client.ReadExactlyAsync(first);
        }
        if (Kind() == CancelRequest)
        {
            Interlocked.Increment(ref _lost);
            return;
        }
        var to = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        await to.ConnectAsync(new UnixDomainSocketEndPoint(postgres));
        using var server = new NetworkStream(to, ownsSocket: true);
        await server.WriteAsync(first);
        await Task.WhenAny(client.CopyToAsync(server), server.CopyToAsync(client)); // whoever hangs up ends both

        int Kind() => BinaryPrimitives.ReadInt32BigEndian(first.AsSpan(4));
    }
}
