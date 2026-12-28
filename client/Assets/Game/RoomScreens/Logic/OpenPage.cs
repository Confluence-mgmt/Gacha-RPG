using System;
using System.Collections.Generic;
using Game.Contracts;
using Game.Menu;
using Game.Quests;
using Game.UiKit;

namespace Game.RoomScreens
{
    /// <summary>Whom he wants to play with: anyone, friends, the guild, or whoever has the code. One tap opens the room, or begins the search. The stage comes along as With.</summary>
    public sealed class OpenPage : DoorPage
    {
        private static readonly (string Id, RoomKind Kind, string Text, string About, string Art)[] Kinds =
        {
            ("Kind/anyone", RoomKind.Public, TextIds.Anyone, TextIds.AnyoneAbout, "place"),
            ("Kind/friends", RoomKind.Friends, TextIds.Friends, TextIds.FriendsAbout, "land"),
            ("Kind/guild", RoomKind.Guild, TextIds.Guild, TextIds.GuildAbout, "land2"),
            ("Kind/code", RoomKind.Code, TextIds.Code, TextIds.CodeAbout, "land3"),
        };

        private string Stage => With as string ?? "";

        public override string? Title => Stages.Name(Desk, Stage);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            for (var i = 0; i < Kinds.Length; i++)
            {
                var (id, _, text, about, art) = Kinds[i];
                // The first one needs nobody and nothing, so it is the largest, and whom he will meet stand on it.
                var (y, height) = i == 0 ? (508f, 312f) : (834f + 202 * (i - 1), 190f);
                yield return Make.Part(id, "banner-card", "top", 57, y, 971, height, e =>
                {
                    e.Art = art;
                    if (Asks) e.State = State.Loading;
                });
                if (i == 0)
                    for (var who = 1; who < RoomPlaces.Outlines.Length; who++)
                    {
                        var hero = RoomPlaces.Outlines[who];
                        yield return Make.Part(id + "/Hero/" + who, "art", "top", 208 + 124 * who, y + 22, 175, 210, e => e.Art = hero);
                    }
                if (i == 0) yield return Make.Part(id + "/Boss", "art", "top", 706, y + 10, 232, 232, e => e.Art = "boss"); // they stand before him
                yield return Make.Part(id + "/Go", "art", "top", 940, y + height / 2 - 28, 56, 56, e => e.Art = "icon_next");
                yield return Make.Text(id + "/Name", "top", 81, y + height - 148, 460, 70, words.Text(text), "title");
                yield return Make.Text(id + "/About", "top", 81, y + height - 74, 900, 62, words.Text(about), "label");
            }
            if (Stages.Row(Desk, Stage) is not { } stage) yield break;
            yield return Make.Part("Ground", "panel", "top", 57, 1444, 971, 136); // the words below lie on it
            yield return Make.Text("About", "top", 81, 1460, 920, 108, words.Text(TextIds.OpenAbout, ("energy", Stages.Cost(Desk, stage))), "body", "center", true);
        }

        public override void Tapped(string id)
        {
            foreach (var kind in Kinds)
            {
                if (kind.Id != id || !Desk.Player.Loaded || QuestPlaces.IsShut(Desk, Stage)) continue;
                if (!(RoomPlaces.RaidOf(Desk, Stage) is { } raid)) Desk.Say(RoomsErrorCodes.RaidClosed);
                else if (QuestPlaces.IsShort(Desk, Stage)) return;
                else if (kind.Kind == RoomKind.Public) GoToStrangers(Stage);
                else Enter(session => session.CreateAsync(raid.Id, kind.Kind));
            }
        }
    }
}
