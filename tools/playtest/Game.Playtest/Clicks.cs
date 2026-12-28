using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Game.Playtest;

/// <summary>What happens behind each of the four files, and every word that the window shows.</summary>
internal static class Clicks
{
    private const string Stop = "stop", GiftsWord = "gifts";

    /// <summary>For the run on GitHub and whoever starts it without a keyboard: nobody is asked, and the window ends with the program.</summary>
    private static bool HasPerson => !Console.IsInputRedirected;

    public static int Fail(string words)
    {
        Console.WriteLine();
        Console.WriteLine("IT DID NOT WORK");
        Console.WriteLine(words);
        return 1;
    }

    /// <summary>Runs until somebody ends it: Stop, a second Start, Ctrl+C, or the window is closed.</summary>
    public static async Task<int> StartAsync(Home home)
    {
        using var alone = home.TryLock();
        if (alone == null) return await SecondStartAsync(home);

        using var ending = new CancellationTokenSource();
        using var ended = new ManualResetEventSlim();
        void End(PosixSignalContext signal)
        {
            signal.Cancel = true;
            ending.Cancel();
            // Windows ends the program as soon as this returns when the window was closed. So it waits for the database.
            if (signal.Signal is PosixSignal.SIGHUP or PosixSignal.SIGTERM) ended.Wait(TimeSpan.FromSeconds(20));
        }
        using var ctrlC = PosixSignalRegistration.Create(PosixSignal.SIGINT, End);
        using var closed = PosixSignalRegistration.Create(PosixSignal.SIGHUP, End);
        using var broken = PosixSignalRegistration.Create(PosixSignal.SIGQUIT, End);
        using var shutdown = PosixSignalRegistration.Create(PosixSignal.SIGTERM, End);

        Console.WriteLine("The game server starts. The first time this takes a minute. Please wait.");
        try
        {
            await using var database = await Postgres.StartAsync(home);
            if (ending.IsCancellationRequested) return 0;
            await database.RefuseANewerWorldAsync();
            PlaytestServer server;
            try { server = await PlaytestServer.StartAsync(database.Connection, home.Log); }
            catch (Exception e) when (e is not PlainException)
            {
                LogFiles.Note(home.Log, e.ToString());
                throw new PlainException($"The game server did not start. The reason stands in {home.Log}\nIf you took an older zip than last time: take the newest one.", e);
            }
            await using (server)
            {
                Welcome(server);
                var open = Door.ServeAsync(home.DoorName, word => AnswerAsync(word, server, ending), ending.Token);
                if (await Task.WhenAny(open, database.EndedAsync(ending.Token)) != open && !ending.IsCancellationRequested)
                {
                    await ending.CancelAsync();
                    await open;
                    throw new PlainException($"The database has ended by itself, so the game cannot go on. What you had won before is saved.\nDouble click Start again. If it happens again: what the database said stands in {home.DatabaseLog}");
                }
                await open;
                Console.WriteLine("The game server ends. Everything is saved.");
            }
        }
        finally { ended.Set(); }
        Console.WriteLine("It has ended. You can close this window.");
        return 0;
    }

    private static async Task<(bool, string)> AnswerAsync(string word, PlaytestServer server, CancellationTokenSource ending)
    {
        switch (word)
        {
            case Stop:
                await ending.CancelAsync();
                return (true, "The game server ends. Everything is saved.");
            case GiftsWord:
                try { return await server.Services.GetRequiredService<Gifts>().GiveAsync(ending.Token); }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    server.Services.GetRequiredService<ILogger<Gifts>>().LogError(e, "The gifts could not be sent");
                    return (false, "The gifts could not be sent. Try again. The reason stands in server.log.");
                }
            default: return (false, "This belongs to another version. Use the files of one zip together.");
        }
    }

    private static void Welcome(PlaytestServer server)
    {
        var isUsual = server.Port == House.Port;
        Console.WriteLine();
        Console.WriteLine("READY. Now start the game in BlueStacks.");
        Console.WriteLine("Leave this window open while you play. Closing it ends the game server, and everything stays saved.");
        Console.WriteLine();
        if (!isUsual) Console.WriteLine("Another program uses the usual door, so the game does not find this server by itself.");
        Console.WriteLine(isUsual ? "If the game says \"No connection\": tap \"Server address\" there and type one of these:" : "Tap \"Server address\" in the game and type one of these:");
        Console.WriteLine($"  In BlueStacks:            {Typed("10.0.2.2")}");
        foreach (var address in server.InTheHouse) Console.WriteLine($"  In BlueStacks or a phone: {Typed(address.ToString())}");
        Console.WriteLine();
        Console.WriteLine("Windows may ask whether this program may use the network. For BlueStacks the answer does not matter.");
        Console.WriteLine("For a phone in your house: allow it for PRIVATE networks only, never for public ones.");
        Console.WriteLine($"Version {(PlaytestServer.Commit.Length >= 8 ? PlaytestServer.Commit[..8] : "?")}. Buying with real money is closed.");

        string Typed(string address) => isUsual ? address : $"{address}:{server.Port}";
    }

    private static async Task<int> SecondStartAsync(Home home)
    {
        Console.WriteLine("The game server is running already, in another window.");
        if (!HasPerson) return 0;
        Console.Write("End it now? Type y and press Enter to end it. Only Enter lets it run: ");
        return IsYes(Console.ReadLine()) ? await StopAsync(home) : 0;
    }

    public static async Task<int> StopAsync(Home home)
    {
        if (await Door.AskAsync(home.DoorName, Stop) is { } answer && !answer.Ok) return Fail(answer.Words);
        if (!await EndedAsync(home)) return Fail("The game server is still starting or ending. Wait a minute and try again.");
        Console.WriteLine("The game server has ended. Everything is saved.");
        return 0;
    }

    public static async Task<int> GiftsAsync(Home home)
    {
        if (await Door.AskAsync(home.DoorName, GiftsWord) is not { } answer) return Fail("The game server does not run, or it is still starting. Double click Start, wait for READY, and try again.");
        if (!answer.Ok) return Fail(answer.Words);
        Console.WriteLine(answer.Words);
        return 0;
    }

    /// <summary>Nothing is deleted: the old world gets another name, and the next Start makes a new one. The app notices that by itself and begins with a new player.</summary>
    public static async Task<int> StartOverAsync(Home home)
    {
        Console.WriteLine("This begins a NEW game: a new player, with nothing. What you have played until now is over.");
        Console.Write("Are you sure? Type yes and press Enter. Everything else changes nothing: ");
        if (Console.ReadLine()?.Trim().ToLowerInvariant() != "yes")
        {
            Console.WriteLine("Nothing was changed.");
            return 0;
        }
        _ = await Door.AskAsync(home.DoorName, Stop);
        if (!await EndedAsync(home)) return Fail("The game server is still starting or ending. Wait a minute and try again.");
        using (var alone = home.TryLock())
        {
            if (alone == null) return Fail("The game server was started again meanwhile. Close it first.");
            // One that was left over when the program was ended by force still has its hands on the files.
            Postgres.EndLeftOver(home);
            home.PutAside();
        }
        Console.WriteLine("Done. Double click Start, wait for READY, then close the game in BlueStacks and open it again.");
        return 0;
    }

    /// <summary>Its lock is free as soon as it has really ended, database and all.</summary>
    private static async Task<bool> EndedAsync(Home home)
    {
        for (var end = DateTime.UtcNow.AddSeconds(45); DateTime.UtcNow < end; await Task.Delay(200))
            using (var free = home.TryLock())
                if (free != null) return true;
        return false;
    }

    private static bool IsYes(string? typed) => typed?.Trim().ToLowerInvariant() is "y" or "yes";
}
