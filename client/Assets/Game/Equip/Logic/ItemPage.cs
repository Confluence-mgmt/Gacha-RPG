using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;
using Game.Units;

namespace Game.Equip
{
    /// <summary>One piece of equipment: its picture, level, breaks, values and what it does. Places: Units/README.md.</summary>
    public sealed class ItemPage : MenuPage
    {
        private readonly long _id;
        private GetItemReply? _look;

        public ItemPage(long item) => _id = item;

        private ItemInfo? Item => Desk.Player.Items.FirstOrDefault(i => i.Id == _id);

        public override string? Title => Item is { } item ? Things.Name(Desk.Words, item.Item) : Desk.Words.Text(TextIds.Title);
        public override MenuFoot Foot => MenuFoot.Nothing;
        public override bool HasBack => false;

        public override async Task LoadAsync()
        {
            _look = await Desk.Server.Service<IEquipmentService>().GetItem(new GetItemRequest { ItemId = _id });
            Show();
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("Back", "second-button", "bottom", 16, 2120, 212, 112, e => (e.Text, e.Form) = (words.Text(Units.TextIds.Back), "back"));
            if (!(Item is { } item))
            {
                yield return Make.Part("Nothing", "empty-state", "top", 140, 640, 800, 420, e => (e.Icon, e.Text, e.Text2) = ("equip", words.Text(Units.TextIds.Gone), words.Text(Units.TextIds.GoneMore)));
                yield break;
            }
            var type = ItemCards.TypeOf(Desk, item.Item);
            var stars = ItemCards.Stars(Desk, item.Item);
            yield return Make.Part("Stars", "star-row", "top", 652, 412, 200, 44, e => (e.Count, e.Max) = (stars, 5));
            yield return Make.Part("Type", "art", "top", 866, 408, 52, 52, e => (e.Art, e.Tint) = ("icon_" + UnitPage.ItemIcon(type), ItemCards.Word(type)));
            yield return Make.Text("Type/Name", "top", 926, 408, 150, 52, words.Text(Units.TextIds.Slot + ItemCards.Word(type)), "small");
            yield return Make.Part("Picture", "art", "top", 330, 620, 480, 480, e => (e.Art, e.Tint) = ("icon_" + UnitPage.ItemIcon(type), ItemCards.Word(type)));
            var look = _look?.Item;
            yield return Make.Text("Level", "top", 62, 994, 200, 54, item.Level + (_look == null ? "" : "/" + _look.MaxLevel), "section");
            yield return Make.Part("Star", "art", "top", 262, 988, 64, 64, e => (e.Art, e.Tint) = ("icon_star", "star"));
            yield return Make.Text("Star/Now", "top", 262, 994, 64, 52, item.Breaks.ToString(), "onStar", "center");
            var values = new[] { (Units.TextIds.Hp, look?.Numbers.Hp), (Units.TextIds.Atk, look?.Numbers.Atk), (Units.TextIds.Def, look?.Numbers.Def) };
            for (var i = 0; i < values.Length; i++)
            {
                yield return Make.Text("Value/" + i + "/Name", "top", 62, 1056 + 44 * i, 90, 44, words.Text(values[i].Item1), UnitPage.ValueRoles[i]);
                yield return Make.Text("Value/" + i, "top", 140, 1056 + 44 * i, 100, 44, values[i].Item2 is { } v ? Written.Number(v) : null, "number", "right");
            }
            if (item.WornBy != 0 && Desk.Player.Unit(item.WornBy) is { } unit)
                yield return Make.Text("Worn", "top", 480, 1144, 540, 44, words.Text(TextIds.WornBy, ("name", UnitCards.Name(Desk, unit))), "label", "right");
            yield return Make.Part("Skill", "panel", "bottom", 40, 1616, 1000, 180);
            yield return Make.Part("Skill/Kind", "name-plate", "bottom", 46, 1590, 220, 56, e => (e.Text, e.Role, e.Tint) = (words.Text(Units.TextIds.Skill), "label", "title"));
            if (look == null || !(ItemCards.Row(Desk, item.Item) is { } row)) yield return Make.Part("Skill/Coming", "panel", "bottom", 64, 1660, 950, 110, e => e.State = _look == null ? State.Loading : State.Normal);
            else
            {
                yield return Make.Text("Skill/Head", "bottom", 480, 1624, 530, 44, KitWords.Head(words, Desk.Config, row.Skill, look.Numbers.CooldownMs), "label", "right");
                yield return Make.Text("Skill/Words", "bottom", 64, 1672, 950, 116, ItemCards.Ability(Desk, look), "small", "left", true);
            }
            yield return Make.Part("Lock", "second-button", "bottom", 780, 2114, 284, 124, e => (e.Icon, e.Text) = (item.Locked ? "lock" : "star", words.Text(item.Locked ? Units.TextIds.Unlock : Units.TextIds.Lock)));
        }

        public override void Tapped(string id)
        {
            if (id == "Back") Desk.Back();
            if (id == "Lock" && Item is { } item) _ = Desk.ChangeAsync(new LockItemRequest { RequestId = Guid.NewGuid(), ItemId = _id, Locked = !item.Locked }, (s, r) => s.Service<IBoxService>().LockItem(r), reply =>
            {
                if (!(Item is { } known)) return;
                known.Locked = reply.Locked;
                Desk.Player.Take(known);
                Show();
            });
        }
    }
}
