using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.News
{
    /// <summary>What can open for a player, where it is and its sign.</summary>
    public sealed class Opening
    {
        private Opening(Unlock what, string place, string icon) => (What, Place, Icon) = (what, place, icon);

        /// <summary>The most exciting first.</summary>
        public static readonly IReadOnlyList<Opening> All = new[]
        {
            new Opening(Unlock.Arena, "Arena", "arena"),
            new Opening(Unlock.WeeklyRaid, "Raid", "raid"),
            new Opening(Unlock.Coop, "Join", "units"),
            new Opening(Unlock.Guilds, "Guild", "guild"),
            new Opening(Unlock.GiantBosses, "Exploring", "boots"),
            new Opening(Unlock.Awakening, "Units_evolve", "star"),
            new Opening(Unlock.Ascension, "Units_evolve", "up"),
            new Opening(Unlock.Friends, "Friends", "friend"),
            new Opening(Unlock.EquipmentUpgrade, "Equip_enhance", "equip"),
            new Opening(Unlock.Shop, "Shop", "shop"),
            new Opening(Unlock.DailyMissions, "Missions", "mission"),
        };

        public Unlock What { get; }
        public string Place { get; }
        public string Icon { get; }
    }

    /// <summary>What has opened since the last visit, each with one tap to it.</summary>
    public sealed class OpenedPopUp : MenuPopUp
    {
        /// <summary>At once. The others come after it.</summary>
        public const int Most = 3;

        private const string Row = "Open/";
        private const float High = 190, Step = 210, Tall = 470;
        private readonly IReadOnlyList<Opening> _opened;

        public OpenedPopUp(IReadOnlyList<Opening> opened) => _opened = opened;

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var high = 150 + Step * _opened.Count + 170;
            var top = 1240 - high / 2;
            yield return Make.Part("Herald", "art", "middle", 540 - Tall * 913 / 1240 / 2, top - Tall + 24, Tall * 913 / 1240, Tall, e => e.Art = "story_u01");
            yield return Make.Part("Box", "pop-up", "middle", 60, top, 960, high, e => e.Text = words.Text(TextIds.OpenedTitle));
            for (var i = 0; i < _opened.Count; i++)
            {
                var one = _opened[i];
                var id = one.What.ToString().ToLowerInvariant();
                yield return Make.Part(Row + one.What, "list-row", "middle", 100, top + 150 + Step * i, 880, High, e =>
                    (e.Tint, e.Icon, e.Art, e.Text, e.Text2) = ("heal", one.Icon, one.What == Unlock.WeeklyRaid ? "boss" : null, words.Text(TextIds.Opened + id), words.Text(TextIds.OpenedAbout + id)));
            }
            yield return Make.Part(MenuFrame.Close, "second-button", "middle", 330, top + high - 160, 420, 120, e => e.Text = words.Text(Menu.TextIds.Close));
        }

        public override void Tapped(string id)
        {
            if (id == MenuFrame.Close) Desk.Close(this);
            else if (_opened.FirstOrDefault(o => id == Row + o.What) is { } one)
            {
                Desk.Close(this);
                Desk.Go(one.Place);
            }
        }
    }
}
