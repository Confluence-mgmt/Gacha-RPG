using System.Collections.Generic;
using Game.Menu;
using Game.UiKit;

namespace Game.Quests
{
    /// <summary>Alone or together. It comes only for a stage that can be both. The room itself is a place of its own.</summary>
    public sealed class ModePage : MenuPage
    {
        private const string Alone = "Alone", Together = "Together";

        private readonly string _stage;

        public ModePage(string stage) => _stage = stage;

        public override string? Title => Desk.Words.Text(TextIds.Mode);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var cost = Stages.Row(Desk, _stage) is { } stage ? Stages.Cost(Desk, stage) : 0;
            foreach (var (id, x, text, below, art) in new[] { (Alone, 57, TextIds.Alone, TextIds.ModeAlone, "fighter"), (Together, 588, TextIds.Together, TextIds.ModeTogether, "fighter2") })
            {
                var room = id == Together ? MenuPlaces.Find(QuestPlaces.Room) : null;
                if (id == Together && room == null) continue; // its place stays free
                yield return Make.Part(id, "banner-card", "top", x, 680, 443, 470, e =>
                {
                    (e.Text, e.Art) = (words.Text(text), art);
                    if (room != null) Desk.Sign(e, room);
                });
                yield return Make.Text(id + "/Name", "top", x, 1162, 443, 60, words.Text(below), "section", "center");
                yield return Make.Text(id + "/Cost", "top", x, 1232, 443, 56, words.Text(TextIds.EnergyCost, ("energy", cost)), "number", "center");
            }
        }

        public override void Tapped(string id)
        {
            if (id == Alone) QuestPlaces.Prepare(Desk, _stage);
            else if (id == Together && Desk.Player.Loaded && !QuestPlaces.IsShut(Desk, _stage)) Desk.Go(QuestPlaces.Room, _stage);
        }
    }
}
