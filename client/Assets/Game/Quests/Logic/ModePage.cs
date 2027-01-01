using System.Collections.Generic;
using System.Linq;
using Game.Menu;
using Game.UiKit;

namespace Game.Quests
{
    /// <summary>Alone or together. It comes only for a stage that can be both. The room itself is a place of its own.</summary>
    public sealed class ModePage : MenuPage
    {
        private const string Alone = "Alone", Together = "Together", Rooms = "Rooms";
        private const float Top = 520, Wide = 443, High = 760;

        private readonly string _stage;

        public ModePage(string stage) => _stage = stage;

        public override string? Title => Desk.Words.Text(TextIds.Mode);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var stage = Stages.Row(Desk, _stage);
            var cost = words.Text(TextIds.EnergyCost, ("energy", stage != null ? Stages.Cost(Desk, stage) : 0));
            yield return Card(Alone, 57, TextIds.Alone, null);
            if (Desk.Player.Team.Count > 0) yield return Make.Part(Alone + "/Hero", "art", "top", 67, Top + 14, Wide - 20, 682, e => e.Art = Things.Figure(Desk.Player.Team[0].Unit));
            yield return Make.Text(Alone + "/Cost", "top", 57, Top + High + 10, Wide, 56, cost, "number", "center");
            if (!(MenuPlaces.Find(QuestPlaces.Room) is { } room)) yield break; // its place stays free

            var together = Card(Together, 580, TextIds.Together, room);
            yield return together;
            var tint = together.Tint == "off" ? "off" : null;
            yield return Make.Part(Together + "/Boss", "art", "top", 597, Top + 14, Wide - 34, Wide - 34, e => (e.Art, e.Tint) = ("boss", tint));
            // As many as a room has places, and the own leader is one of them. The outer ones stand behind the inner ones.
            var own = Desk.Player.Team.Count > 0 ? Desk.Player.Team[0].Unit : null;
            var heroes = new[] { "u05", "u04", "u02", "u07", "u03" }.Where(u => u != own).Take(own == null ? 4 : 3).ToList();
            if (own != null) heroes.Insert(1, own);
            foreach (var i in new[] { 0, 3, 2, 1 })
                yield return Make.Part(Together + "/Hero/" + i, "art", "top", 590 + 82 * i, Top + 404, 174, 281, e => (e.Art, e.Tint) = (Things.Figure(heroes[i]), tint));
            yield return Make.Text(Together + "/Cost", "top", 580, Top + High + 10, Wide, 56, cost, "number", "center");
            yield return Make.Part(Rooms, "banner-card", "top", 57, Top + High + 90, 966, 190, e =>
                (e.Form, e.Art, e.Text, e.Text3) = ("place", BannerArt.Join, words.Text(TextIds.RoomsHow), words.Text(TextIds.RoomsLine, ("units", Desk.Config.Combat.Battle.UnitsPerParty))));
            yield return Make.Part(Rooms + "/Sign", "art", "top", 928, Top + High + 105, 72, 72, e => e.Art = "icon_info"); // it tells, and leads to no fight
        }

        /// <summary>A tall picture with one word at its foot. Who stands on it is laid over it.</summary>
        private Element Card(string id, float x, string text, MenuPlace? place) => Make.Part(id, "banner-card", "top", x, Top, Wide, High, e =>
        {
            (e.Text, e.Role, e.Art) = (Desk.Words.Text(text), "section", "town_ground2");
            if (place != null) Desk.Sign(e, place);
        });

        public override void Tapped(string id)
        {
            if (id == Alone) QuestPlaces.Prepare(Desk, _stage);
            else if (id == Together && Desk.Player.Loaded && !QuestPlaces.IsShut(Desk, _stage)) Desk.Go(QuestPlaces.Room, _stage);
            else if (id == Rooms) Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.RoomsHow), Help(), Desk.Words.Text(Menu.TextIds.Close)));
        }

        private string Help()
        {
            var opens = Desk.Config.Story!.Unlocks.Single(u => u.Feature == Config.UnlockFeature.Coop).Stage!;
            return Desk.Words.Text(TextIds.RoomsHelp, ("units", Desk.Config.Combat.Battle.UnitsPerParty), ("stage", Stages.Name(Desk, opens)));
        }
    }
}
