using System;
using System.Collections.Generic;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.ArenaScreens
{
    /// <summary>The player between the five above and the five below, wherever that is. Their names can be reported from here.</summary>
    public sealed class ArenaNearPopUp : MenuPopUp
    {
        private const float First = 510, Down = 130;
        private readonly Action _again;
        private ArenaRanking _ranking;

        /// <param name="again">Asks for the ranking anew. What comes is given to Take.</param>
        internal ArenaNearPopUp(ArenaRanking ranking, Action again) => (_ranking, _again) = (ranking, again);

        internal void Take(ArenaRanking ranking)
        {
            _ranking = ranking;
            Show();
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("Panel", "panel", "tall", 28, 492, 1024, 1537);
            yield return Make.Part("Name", "name-plate", "top", 50, 394, 980, 88, e => (e.Text, e.Role) = (words.Text(TextIds.RankingNear), "title"));
            yield return Make.Room("Foot", "bottom", 1880);
            yield return Make.Part("Close", "second-button", "bottom", 130, 1893, 390, 112, e => e.Text = words.Text(Menu.TextIds.Close));
            yield return Make.Part("Opponents", "main-button", "bottom", 560, 1893, 390, 112, e => e.Text = words.Text(TextIds.Fight));
            var y = First;
            for (var i = 0; i < _ranking.Near.Length; i++, y += Down)
            {
                if (_ranking.Near[i].IsMe)
                {
                    var (text, up) = RankingRow.GapOf(Desk, _ranking);
                    foreach (var e in RankingRow.Gap(Desk, "Missing", "list", text, up, new Box(ArenaRankingPage.Side, y, ArenaRankingPage.Width, 60))) yield return e;
                    y += 68;
                }
                foreach (var e in RankingRow.Line(Desk, "Around/" + i, "list", _ranking.Near[i], _ranking.MovesSinceMs > 0, new Box(ArenaRankingPage.Side, y, ArenaRankingPage.Width, Down - 10))) yield return e;
            }
            if (_ranking.MovesSinceMs > 0) yield return Make.Text("Since", "list", 60, y + 6, 960, 48, words.Text(TextIds.RankingSince), "quiet", "center");
            yield return Make.Room("End", "list", y + 54, 20);
        }

        public override void Tapped(string id)
        {
            if (id == "Close") Desk.Close(this);
            else if (id == "Opponents")
            {
                Desk.Close(this);
                Desk.Back(); // from the ranking to the opponents
            }
            else if (id.EndsWith("/Row", StringComparison.Ordinal) && int.Parse(id.Split('/')[1]) is var i && i < _ranking.Near.Length) RankingRow.Look(Desk, _ranking.Near[i], _again);
        }
    }
}
