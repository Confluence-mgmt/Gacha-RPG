using System;
using System.Collections.Generic;
using Game.Contracts;
using Game.Menu;
using Game.Quests;
using Game.UiKit;

namespace Game.RoomScreens
{
    /// <summary>Whom the room is for: friends, the guild, or whoever has the code. One tap opens it. The stage comes along as With.</summary>
    public sealed class OpenPage : DoorPage
    {
        private static readonly (string Id, RoomKind Kind, string Text, string About, string Art)[] Kinds =
        {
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
                var y = 520f + 273 * i;
                yield return Make.Part(id, "banner-card", "top", 57, y, 971, 234, e =>
                {
                    (e.Text, e.Art) = (words.Text(text), art);
                    if (Asks) e.State = State.Loading;
                });
                yield return Make.Text(id + "/About", "top", 81, y + 98, 700, 56, words.Text(about), "label");
            }
            if (Stages.Row(Desk, Stage) is not { } stage) yield break;
            yield return Make.Part("Ground", "panel", "top", 57, 1326, 971, 160); // the words below lie on it
            yield return Make.Text("About", "top", 81, 1348, 920, 120, words.Text(TextIds.OpenAbout, ("energy", Stages.Cost(Desk, stage))), "body", "center", true);
        }

        public override void Tapped(string id)
        {
            foreach (var kind in Kinds)
            {
                if (kind.Id != id || !Desk.Player.Loaded || QuestPlaces.IsShut(Desk, Stage)) continue;
                if (!(RoomPlaces.RaidOf(Desk, Stage) is { } raid)) Desk.Say(RoomsErrorCodes.RaidClosed);
                else if (!QuestPlaces.IsShort(Desk, Stage)) Enter(session => session.CreateAsync(raid.Id, kind.Kind));
            }
        }
    }
}
