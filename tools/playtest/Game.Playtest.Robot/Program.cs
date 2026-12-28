using System.Text.Json;
using Game.Config;
using Game.Playtest.Robot;

// play  <address> <config folder> <note>   a new player: first session, a won story fight. What it has goes into the note.
// pull  <address> <config folder> <note>   takes the gifts out of the mail and pulls once
// check <address> <config folder> <note>   the same phone again: everything must be as the note says
// fresh <address> <config folder> <note>   the same phone, and the server must not know it any more
if (args is not [var what, var address, var folder, var note])
{
    Console.WriteLine("play, pull, check or fresh, then the address, the config folder and the file for the note");
    return 2;
}
var before = File.Exists(note) ? JsonSerializer.Deserialize<Note>(File.ReadAllText(note)) : null;
using var player = new Player(address, ConfigLoader.Load(ConfigFiles.FromFolder(folder)), before?.Secret);
switch (what)
{
    case "play": await player.PlayAsync(); break;
    case "pull": await player.TakeGiftsAsync(); await player.PullAsync(); break;
}
var now = await player.LookAsync();
Console.WriteLine(now with { Secret = "" });
if (what is "play" or "pull") File.WriteAllText(note, JsonSerializer.Serialize(now));
else if (what == "check" && now != before) throw new InvalidOperationException($"It was {before! with { Secret = "" }}");
else if (what == "fresh" && now.Player == before!.Player) throw new InvalidOperationException("The old player is still there");
Console.WriteLine($"robot: {what} ok");
return 0;
