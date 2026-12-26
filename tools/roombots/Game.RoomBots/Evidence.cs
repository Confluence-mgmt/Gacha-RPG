using System.Text.Json;

namespace Game.RoomBots;

/// <summary>
/// What was played in a room with something wrong. The plan alone does not bring it back: the server draws the seed of the fight, and the network says in which tick a tap arrives. The database has the seed but not the
/// inputs. With setup, seed and inputs the fight can be played again tick by tick, with <see cref="Rulebook.Begin"/> and the config in the same folder.
/// </summary>
public static class Evidence
{
    /// <summary>When all rooms are wrong, a few tell it as well as a thousand.</summary>
    private const int MostRooms = 20;

    private static readonly JsonSerializerOptions Readable = new() { WriteIndented = true, IncludeFields = true };

    public static async Task WriteAsync(Order order, IReadOnlyList<RoomFacts> suspects)
    {
        foreach (var room in suspects.Take(MostRooms))
        {
            var file = Path.Combine(order.Folder, $"room-{room.Plan.Number}.json");
            await File.WriteAllTextAsync(file, JsonSerializer.Serialize(new
            {
                Again = $"--seed {room.Plan.Seed} --room {room.Plan.Number}{order.RaidWords}",
                Plan = room.Plan.ToString().Split('\n'),
                room.Fight,
                Saved = room.Saved is { } saved ? new { saved.Result, saved.Ticks, saved.Hash } : null,
                Setup = Array.Find(room.Phones, phone => phone.Info is not null)?.Info, // with the seed, and the hash of the beginning
                Phones = room.Phones.Select(phone => new
                {
                    phone.Plan.Number,
                    phone.Seat,
                    State = phone.State.ToString(),
                    Heard = phone.Heard?.ToString(),
                    phone.End,
                    phone.Wrong,
                    phone.Dropped,
                    phone.Absences,
                    phone.Leaves,
                    Taps = phone.Taps.Select(tap => $"{tap.Seen}: {tap.What.Action} of {tap.What.Unit} at {tap.What.Target}, {(tap.IsAccepted ? "counts" : tap.IsRefused ? "refused" : "no answer")}"),
                    To = phone.Played?.Tick,
                    Inputs = phone.Played?.Inputs.Select(input => $"{input.Tick}: {input.Action} of {input.PlayerSlot}.{input.UnitSlot} at {input.TargetSlot}"),
                }),
            }, Readable));
            order.Say($"room {room.Plan.Number}: everything that was played is in {file}");
        }
    }
}
