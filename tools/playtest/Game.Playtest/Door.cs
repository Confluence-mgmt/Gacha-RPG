using System.IO.Pipes;
using System.Text;

namespace Game.Playtest;

/// <summary>
/// How Stop, Gifts and "Start over" reach the running Start: a named pipe of this computer, only for the same user of Windows. It is no port, so nobody in the house and no app can use it.
/// One word goes in, "ok" or "no" and the words for the person come out.
/// </summary>
public static class Door
{
    private static readonly TimeSpan MostWait = TimeSpan.FromSeconds(90);

    /// <param name="answer">Gets the word.</param>
    public static async Task ServeAsync(string name, Func<string, Task<(bool Ok, string Words)>> answer, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                await using var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(stop);
                using var patience = CancellationTokenSource.CreateLinkedTokenSource(stop);
                patience.CancelAfter(TimeSpan.FromSeconds(5)); // whoever says nothing does not hold the door
                using var reader = new StreamReader(pipe, Encoding.UTF8, leaveOpen: true);
                var word = await reader.ReadLineAsync(patience.Token);
                var (ok, words) = await answer(word ?? "");
                await pipe.WriteAsync(Encoding.UTF8.GetBytes((ok ? "ok" : "no") + "\n" + words), CancellationToken.None); // "stop" is one of the words, and it has an answer too
                await pipe.FlushAsync(CancellationToken.None);
                if (OperatingSystem.IsWindows()) pipe.WaitForPipeDrain();
            }
            catch (OperationCanceledException) { }
            catch (IOException) { } // the caller is gone
            catch (UnauthorizedAccessException) { } // it was another user. The door stays, for the right one
        }
    }

    /// <returns>Null: nobody is there.</returns>
    public static async Task<(bool Ok, string Words)?> AskAsync(string name, string word)
    {
        try
        {
            await using var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await pipe.ConnectAsync(TimeSpan.FromSeconds(3), CancellationToken.None);
            using var patience = new CancellationTokenSource(MostWait);
            await pipe.WriteAsync(Encoding.UTF8.GetBytes(word + "\n"), patience.Token);
            using var reader = new StreamReader(pipe, Encoding.UTF8, leaveOpen: true);
            var said = await reader.ReadToEndAsync(patience.Token);
            return said.Split('\n', 2) is [var how, var words] ? (how == "ok", words) : (false, "The game server did not answer. Close its window and double click Start again.");
        }
        catch (Exception e) when (e is TimeoutException or IOException or UnauthorizedAccessException) { return null; }
        catch (OperationCanceledException) { return (false, "The game server did not answer in time. Try again."); }
    }
}
