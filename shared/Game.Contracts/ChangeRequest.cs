using System;

namespace Game.Contracts
{
    /// <summary>
    /// Every call that changes something takes one of these. The app makes a new random id for each thing the player does
    /// and sends the SAME id again when no answer came. The server then changes things once and repeats its first answer.
    /// The server remembers an id for 7 days, so the app never repeats one that is older than a day.
    /// </summary>
    public interface IChangeRequest
    {
        Guid RequestId { get; }
    }
}
