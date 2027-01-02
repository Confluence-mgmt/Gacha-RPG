using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;
using Element = Game.UiKit.Element;
using State = Game.UiKit.State;

namespace Game.Units
{
    /// <summary>
    /// One unit: its picture, its values, what it wears and what it can do. The large panel turns from the Arts to the stronger kinds, as in the
    /// reference; one that the unit has not reached yet is there and says so. Places: README.md.
    /// </summary>
    public sealed class UnitPage : MenuPage
    {
        /// <summary>HP, ATK and DEF, in this order: each word has a color, the same on every page (look.json). The number beside it is white, and what it gains is green.</summary>
        public static readonly string[] ValueRoles = { "hp", "atk", "def" };

        /// <summary>A kind of Arts, the name of it, and the tier that opens it.</summary>
        private static readonly (string Name, Func<Unit, string?> Of, Tier Needs)[] Kinds =
        {
            ("arts", u => u.Arts, Tier.Star3), ("true_arts", u => u.TrueArts, Tier.Awakened), ("super_arts", u => u.SuperArts, Tier.Awakened),
        };

        /// <summary>The room for the words of a passive.</summary>
        public const float PassiveWide = 928;

        private readonly long[] _all;
        private int _at, _kind;
        private GrowthInfo? _growth;
        private UnitSlotsLook? _slots;

        /// <param name="all">Those that the arrows lead to, in order. Null: only this one.</param>
        public UnitPage(long unit, IReadOnlyList<long>? all = null)
        {
            _all = all?.ToArray() ?? new[] { unit };
            _at = Math.Max(0, Array.IndexOf(_all, unit));
        }

        public override MenuFoot Foot => MenuFoot.Nothing;
        public override bool HasTopBar => false;

        /// <summary>The place of Home: who stands here is shown off, and a dark ground took the light from him.</summary>
        public override string? Ground => BrightGround;

        /// <summary>It stands lower than on the other pages: there are no tabs.</summary>
        public override bool HasBack => false;

        public override string? Target => _all[_at].ToString();

        private UnitInfo? Unit => _growth?.Unit.Id == _all[_at] ? _growth.Unit : Desk.Player.Unit(_all[_at]);

        public override async Task LoadAsync()
        {
            var id = _all[_at];
            var growth = Desk.Server.Service<IGrowthService>().GetGrowth(new GetGrowthRequest { UnitId = id }).ResponseAsync;
            var slots = Desk.Server.Service<IEquipmentService>().GetUnitEquipment(new GetUnitEquipmentRequest { UnitId = id }).ResponseAsync;
            await Task.WhenAll(growth, slots);
            if (_all[_at] != id) return;
            (_growth, _slots) = (growth.Result, slots.Result.Unit);
            Show();
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("Back", "second-button", "bottom", 16, 2120, 212, 112, e => (e.Text, e.Form) = (words.Text(TextIds.Back), "back"));
            if (!(Unit is { } unit))
            {
                yield return Make.Part("Nothing", "empty-state", "top", 140, 640, 800, 420, e => (e.Icon, e.Text, e.Text2) = ("units", words.Text(TextIds.Gone), words.Text(TextIds.GoneMore)));
                yield break;
            }
            var row = UnitCards.Row(Desk, unit.Unit);
            var growth = _growth?.Unit.Id == unit.Id ? _growth : null;
            var worn = _slots?.UnitId == unit.Id ? _slots : null;
            // The lit ground under the feet; it stays when the next unit comes in. All of it lies over the boxes and within the glass, and so do his feet.
            // On a higher glass than drawn they keep their size and stand lower: larger ones would run over its edge and behind the values (T-279).
            const float Right = 1071, Largest = 1050, Shape = 651 / Largest;
            var more = Math.Max(0, Desk.GlassHigh - (Placing.DrawnHeight - Placing.DrawnAbove - Placing.DrawnBelow));
            float from = 246 + more, tall = Largest - more, broad = tall * Shape, side = Right - (Largest * Shape + broad) / 2;
            yield return Make.Part("Ground", "art", "between", side, from, broad, tall, e => (e.Art, e.Held) = ("home_ground", true));
            // As high as the glass leaves room. A picture for each unit, so that the next one comes in and does not only change.
            var (left, top, wide, high) = HeroArt.Stand(unit.Unit, side, from, broad, tall);
            yield return Make.Part("Picture/" + unit.Id, "art", "between", left, top, wide, high, e => // in the shape of the paintings, and right of the values
            {
                (e.Means, e.Art, e.Swipe, e.Form, e.Icon) = (unit.Id.ToString(), Things.Figure(unit.Unit), "Unit", "lit", Things.ElementOf(Desk.Config, unit.Unit));
                // Between the arrows, and clear of everything else that a finger may mean.
                // On a higher glass than drawn the picture grows by so much around its middle, and the finger's place lies as much lower as he does.
                float grows = (high + more) / high, edge = left + (wide - wide * grows) / 2;
                e.HitNumbers = new[] { left + (130 - edge) / grows, top + (660 + more - top) / grows, 820 / grows, 420 / grows };
            });
            // The boxes of a hero have the color of their element.
            var element = Things.ElementOf(Desk.Config, unit.Unit);
            string own = "element_" + element, deep = "deep_" + element;
            yield return Make.Part("Values", "panel", "top", 12, 334, 452, 300, e => e.Tint = own);
            yield return Make.Part("Plate", "art", "top", 0, 240, 645, 86, e => (e.Art, e.Tint) = ("title", own));
            yield return Make.Part("Element", "element-badge", "top", 34, 250, 66, 66, e => e.Icon = Things.ElementOf(Desk.Config, unit.Unit));
            yield return Make.Text("Name", "top", 114, 243, 400, 48, UnitCards.Name(Desk, unit), "number");
            yield return Make.Part("Stars", "star-row", "top", 112, 290, 170, 30, e => (e.Count, e.Max) = (Math.Min(5, unit.Tier + 3), 5));
            yield return Make.Part("Star", "art", "top", 528, 247, 68, 68, e => (e.Art, e.Tint) = ("icon_star", "star"));
            yield return Make.Text("Star/Now", "top", 528, 255, 68, 54, unit.Breaks.ToString(), "onStar", "center");
            yield return Make.Part("Tier", "name-plate", "top", 30, 344, 200, 54, e => (e.Text, e.Role, e.Tint) = (UnitCards.TierName(Desk, unit.Tier), "small", unit.Tier >= (int)Tier.Ascended ? "danger" : "title"));
            if (row != null) yield return Make.Part("Role", "name-plate", "top", 236, 344, 220, 54, e => (e.Text, e.Role, e.Tint) = (words.Text(UnitCards.RoleOf + KitWords.Key(row.Role)), "small", "defense"));
            yield return Make.Text("Level", "top", 46, 416, 220, 62, words.Text(TextIds.Level, ("level", unit.Level)), "count");
            yield return Make.Part("Luck", "name-plate", "top", 236, 420, 220, 54, e => (e.Text, e.Role, e.Tint) = (words.Text(TextIds.LuckOf, ("luck", unit.Luck)), "small", "heal"));
            var values = new (string Name, int? Value, int Boost, int Worn)[]
            {
                (TextIds.Hp, growth?.Stats.Hp, unit.BoostHp, Sum(worn, n => n.Hp)), (TextIds.Atk, growth?.Stats.Atk, unit.BoostAtk, Sum(worn, n => n.Atk)), (TextIds.Def, growth?.Stats.Def, unit.BoostDef, Sum(worn, n => n.Def)),
            };
            for (var i = 0; i < values.Length; i++)
            {
                var (y, v) = (486 + 46 * i, values[i]);
                yield return Make.Text("Value/" + i + "/Name", "top", 46, y, 90, 44, words.Text(v.Name), ValueRoles[i]);
                // The boosts are in the value of the server already. What it wears is not.
                yield return Make.Text("Value/" + i, "top", 136, y, 130, 44, v.Value is { } value ? Written.Number(value) : null, "number", "right");
                yield return Make.Text("Value/" + i + "/Worn", "top", 276, y, 160, 44, v.Worn > 0 ? "+" + Written.Number(v.Worn) : null, "gain");
            }
            if (_all.Length > 1)
            {
                yield return Arrow("Before", "icon_before", "top", 46, 720, 0);
                yield return Arrow("Next", "icon_next", "top", 980, 720, 956);
            }

            var passives = row?.Passives ?? Array.Empty<string>();
            for (var i = 0; i < Math.Min(3, passives.Count); i++)
            {
                var y = 1300 + 92 * i;
                yield return Make.Part("Passive/" + i, "name-plate", "bottom", 20, y, 1040, 86, e => e.Tint = deep);
                yield return Make.Part("Passive/" + i + "/Icon", "art", "bottom", 40, y + 11, 64, 64, e => (e.Art, e.Tint) = ("icon_star", "ready"));
                // One sentence has room in one line and stands in the middle of its plate; of two, each has its own (UnitPageTests.EachPassiveFitsItsPlate).
                var says = KitWords.Lines(words, Desk.Config, passives[i]).Select(line => KitWords.Sentences(words, new[] { line })).ToArray();
                yield return Make.Text("Passive/" + i + "/Words", "bottom", 118, y + 3, PassiveWide, 80, string.Join("\n", says), "small", "left", says.Length > 1);
            }
            for (var i = 0; i < 3; i++)
            {
                // Beside each other, as on the page where he puts them on.
                var x = 20 + 350 * i;
                yield return Make.Part("Worn/" + i, "panel", "bottom", x, 1578, 340, 118, e => e.Tint = own);
                if (worn == null || i >= worn.Slots.Length) continue;
                var slot = worn.Slots[i];
                var type = slot.Type.ToString().ToLowerInvariant();
                var shut = SlotStars.Lock(Desk, unit, slot, i)?.Short;
                yield return Make.Part("Worn/" + i + "/Icon", "art", "bottom", x + 14, 1601, 72, 72, e => (e.Art, e.Tint) = shut != null ? ("icon_lock", null) : slot.Item != null && Things.OwnPicture(slot.Item.Item.Item) is { } itself ? (itself, null) : ("icon_" + ItemIcon(slot.Type), type));
                var two = slot.Item != null && shut == null && Things.Name(words, slot.Item.Item.Item).Length > 16; // "Polished Warding Seal" was wider than its room (T-283)
                yield return Make.Text("Worn/" + i + "/Name", "bottom", x + 94, slot.Item == null ? 1590 : two ? 1580 : 1586, 238, slot.Item == null ? 94 : two ? 76 : 54, shut ?? (slot.Item == null ? words.Text(TextIds.SlotEmpty, ("stars", slot.Stars)) : Things.Name(words, slot.Item.Item.Item)), slot.Item == null ? "quiet" : "small", "left", two || shut != null);
                if (slot.Item != null) yield return Make.Text("Worn/" + i + "/Level", "bottom", x + 94, two ? 1648 : 1638, 232, 48, words.Text(TextIds.Level, ("level", slot.Item.Item.Level)), "small");
            }

            var (name, of, needs) = Kinds[_kind];
            var closed = unit.Tier < (int)needs;
            foreach (var e in Skill("Arts", own, 1701, words.Name(name), row == null ? null : of(row), closed ? words.Text(TextIds.OpensWith, ("tier", UnitCards.TierName(Desk, (int)needs))) : null)) yield return e;
            if (row != null && Kinds.Count(k => k.Of(row) != null) > 1) yield return Arrow("Turn", "icon_next", "bottom", 1016, 1770, 956);
            foreach (var e in Skill("Skill", own, 1908, words.Text(TextIds.Skill), row?.Skill, null)) yield return e;
            if (MenuPlaces.Find(UnitPlaces.Auto) is { } auto)
                yield return Make.Part(UnitPlaces.Auto, "second-button", "bottom", 480, 2114, 284, 124, e =>
                {
                    (e.Icon, e.Text) = ("auto", words.Text(TextIds.AutoPlay));
                    Desk.Sign(e, auto);
                });
            // As the reference has it in two buttons: a favourite, and a lock. Here one is the other.
            yield return Make.Part("Lock", "second-button", "bottom", 780, 2114, 284, 124, e => (e.Icon, e.Text, e.Tint) = (unit.Locked ? "lock" : "star", words.Text(unit.Locked ? TextIds.Unlock : TextIds.Lock), "support"));
        }

        public override void Swiped(string name, int way) => Turn(way);

        public override void Tapped(string id)
        {
            switch (id)
            {
                case "Back":
                    Desk.Back();
                    break;
                case "Before":
                    Turn(-1);
                    break;
                case "Next":
                    Turn(1);
                    break;
                case "Turn":
                    if (UnitCards.Row(Desk, Unit?.Unit ?? "") is not { } row) return;
                    do _kind = (_kind + 1) % Kinds.Length;
                    while (Kinds[_kind].Of(row) == null);
                    Show();
                    break;
                case UnitPlaces.Auto:
                    if (Unit is { } who) Desk.Go(UnitPlaces.Auto, who.Id);
                    break;
                case "Lock":
                    if (Unit is { } unit) Lock(unit);
                    break;
            }
        }

        /// <summary>The picture of a kind of equipment, as in the fight.</summary>
        public static string ItemIcon(ItemType type) => Things.Kind(type);

        public static int Sum(UnitSlotsLook? worn, Func<ItemNumbersInfo, int> of) => worn?.Slots.Sum(s => s.Item == null ? 0 : of(s.Item.Numbers)) ?? 0;

        private void Lock(UnitInfo unit) => _ = Desk.ChangeAsync(new LockUnitRequest { RequestId = Guid.NewGuid(), UnitId = unit.Id, Locked = !unit.Locked }, (s, r) => s.Service<IBoxService>().LockUnit(r), reply =>
        {
            foreach (var u in new[] { Desk.Player.Unit(reply.Id), _growth?.Unit })
                if (u?.Id == reply.Id) u.Locked = reply.Locked;
            if (Desk.Player.Unit(reply.Id) is { } known) Desk.Player.Take(known);
            Show();
        });

        private void Turn(int way)
        {
            if (_all.Length < 2) return;
            _at = (_at + way + _all.Length) % _all.Length;
            _kind = 0;
            Show();
            Desk.Load(this);
        }

        private IEnumerable<Element> Skill(string id, string color, float y, string kind, string? skill, string? closed)
        {
            yield return Make.Part(id, "panel", "bottom", 40, y + 14, 1012, 178, e => (e.Tint, e.Form) = (color, "head"));
            yield return Make.Part(id + "/Kind", "name-plate", "bottom", 18, y, 250, 56, e => (e.Text, e.Role, e.Tint) = (kind, "label", id == "Arts" ? "physical" : "defense"));
            if (skill == null) yield break;
            // Its own name, as the fight calls it out.
            if (Desk.Words.HasName("skill." + skill)) yield return Make.Text(id + "/Name", "bottom", 284, y + 12, 400, 52, Desk.Words.Name("skill." + skill), "button");
            yield return Make.Text(id + "/Head", "bottom", 560, y + 18, 440, 44, KitWords.Head(Desk.Words, Desk.Config, skill), "label", "right");
            var lines = KitWords.Sentences(Desk.Words, KitWords.Lines(Desk.Words, Desk.Config, skill));
            yield return Make.Text(id + "/Words", "bottom", 64, y + 62, 884, 124, closed == null ? lines : closed + " " + lines, closed == null ? "small" : "quiet", "left", true);
        }

        private static Element Arrow(string id, string picture, string at, float x, float y, float hit) => Make.Part(id, "art", at, x, y, 54, 63, e =>
        {
            (e.Art, e.Tint) = (picture, "ready");
            e.HitNumbers = new[] { hit, y - 31, 124, 124 };
        });
    }
}
