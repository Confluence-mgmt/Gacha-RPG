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
                var y = 508f + 226 * i;
                yield return Make.Part(id, "banner-card", "top", 57, y, 971, 212, e =>
                {
                    (e.Text, e.Art) = (words.Text(text), art);
                    if (Asks) e.State = State.Loading;
                });
                yield return Make.Text(id + "/About", "top", 81, y + 80, 700, 56, words.Text(about), "label");
            }
            if (Stages.Row(Desk, Stage) is not { } stage) yield break;
            yield return Make.Part("Ground", "panel", "top", 57, 1418, 971, 150); // the words below lie on it
            yield return Make.Text("About", "top", 81, 1434, 920, 118, words.Text(TextIds.OpenAbout, ("energy", Stages.Cost(Desk, stage))), "body", "center", true);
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
