using Game.Menu;

namespace Game.Quests
{
    /// <summary>
    /// A chapter and a place in it. The way from Home begins at the newest stage, and the page is there before the server has said
    /// which one that is: then it is found out as soon as he has, once. After a win the player is still where he was.
    /// </summary>
    public sealed class Spot
    {
        private readonly bool _newest;
        private int _chapter, _place;

        /// <summary>Where the newest stage is.</summary>
        public Spot() => _newest = true;

        public Spot(int chapter, int place = 0) => (_chapter, _place) = (chapter, place);

        /// <summary>From 1. 0: not known yet.</summary>
        public int Chapter(MenuDesk desk) => Find(desk) ? _chapter : 0;

        /// <summary>From 1. 0: not known yet, or the whole chapter.</summary>
        public int Place(MenuDesk desk) => Find(desk) ? _place : 0;

        private bool Find(MenuDesk desk)
        {
            if (!_newest || _chapter > 0) return true;
            if (!desk.Player.Loaded) return false;
            var row = Stages.Newest(desk) is { } newest ? Stages.Row(desk, newest.Id) : null;
            (_chapter, _place) = row?.Story == null ? (1, 1) : (row.Story.Chapter, Stages.PlaceOf(desk, row));
            return true;
        }
    }
}
