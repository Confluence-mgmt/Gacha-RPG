namespace Game.RoomBots;

/// <summary>
/// The one place for what a room pays. Empty until T-050 part 2 is in. What belongs here then: everybody who is owed something has it
/// once, whoever left has nothing, whoever did nothing in the fourth win of a day has half, and the host has the energy of a
/// fight that was not won back. All of it is in the database when the run is over, beside <see cref="RoomFacts.Phones"/>, which says who did what.
/// </summary>
public static class Pay
{
    public const bool IsChecked = false;
}
