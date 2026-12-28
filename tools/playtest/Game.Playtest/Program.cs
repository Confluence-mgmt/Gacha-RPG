using System.Text;
using Game.Playtest;

// Start.cmd, Stop.cmd, Gifts.cmd and "Start over.cmd" call this with one word. Exit: 0 done, 1 it did not work and the window says why.
Console.OutputEncoding = Encoding.UTF8;
try
{
    var home = Home.Find();
    return args switch
    {
        ["start"] => await Clicks.StartAsync(home),
        ["stop"] => await Clicks.StopAsync(home),
        ["gifts"] => await Clicks.GiftsAsync(home),
        ["start-over"] => await Clicks.StartOverAsync(home),
        _ => Clicks.Fail("Double click Start, Stop, Gifts or \"Start over\" in the folder above this one."),
    };
}
catch (PlainException e)
{
    return Clicks.Fail(e.Message);
}
catch (Exception e) when (e is not OperationCanceledException)
{
    return Clicks.Fail($"Something went wrong that nobody has thought of. Try again, and if it stays so, send us these lines:\n{e}");
}
