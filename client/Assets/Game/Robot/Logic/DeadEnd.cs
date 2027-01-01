#if GAME_ROBOT || UNITY_EDITOR || !UNITY_5_3_OR_NEWER
namespace Game.Robot
{
    /// <summary>
    /// The alarm: a page on which a player can do nothing any more. For ten seconds of the game there is nothing that a finger reaches, and nothing goes on by itself either. Whether a
    /// button that is there leads anywhere shows only when it is tapped: play.py does that, and is red in the same words.
    /// </summary>
    public sealed class DeadEnd
    {
        public const float Seconds = 10;

        private string _page = "";
        private long _moves;
        private float _since;

        /// <summary>Null: all is well. Otherwise the page, and it stays so until something is there again.</summary>
        public string? Page { get; private set; }

        /// <param name="seconds">Of the game, since the call before.</param>
        /// <param name="ways">How many things a finger reaches that do more than say why they do not go.</param>
        /// <param name="moves">What goes on by itself, as the tick of a fight: another number is a sign of life.</param>
        public void Pass(float seconds, string page, int ways, long moves)
        {
            if (page != _page || moves != _moves || ways > 0) (_page, _moves, _since, Page) = (page, moves, 0, null);
            else if ((_since += seconds) >= Seconds) Page = page;
        }
    }
}
#endif
