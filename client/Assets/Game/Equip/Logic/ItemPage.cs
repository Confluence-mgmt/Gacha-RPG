using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;
using Game.Units;
using Grpc.Core;

namespace Game.Equip
{
    /// <summary>One piece of equipment: its picture, level, breaks, values and what it does. Places: Units/README.md.</summary>
    public sealed class ItemPage : MenuPage
    {
        public override bool HasScene => true;

        private readonly long _id;
        private GetItemReply? _look;

        /// <summary>What the next level makes of it. It belongs to _look, and goes with that.</summary>
        private ItemLook? _next;
        private int _asked;

        /// <param name="overEnhance">The page that enhances it lies right behind this one: its button leads back there, and no second one is opened.</param>
        public ItemPage(long item, bool overEnhance = false) => (_id, _overEnhance) = (item, overEnhance);

        private readonly bool _overEnhance;

        private ItemInfo? Item => Desk.Player.Items.FirstOrDefault(i => i.Id == _id);

        public override string? Title => Item is { } item ? Things.Name(Desk.Words, item.Item) : Desk.Words.Text(TextIds.Title);
        public override MenuFoot Foot => MenuFoot.Nothing;
        public override bool HasBack => false;

        public override async Task LoadAsync()
        {
            var asked = ++_asked;
            var server = Desk.Server.Service<IEquipmentService>();
            var look = await server.GetItem(new GetItemRequest { ItemId = _id });
            if (asked != _asked || !Stands) return;
            (_look, _next) = (look, null);
            // What the server says now counts, also where the menus knew something older.
            if (Look == null && Item != null) Desk.Player.Take(look.Item.Item);
            Show();
            if (Top || !MayEnhance) return;
            // Only to look at: what one more level makes of it. Without an answer the page is whole all the same, so nobody is told.
            ItemPreview preview;
            try { preview = await server.GetEnhancePreview(new EnhanceRequest { RequestId = Guid.NewGuid(), ItemId = _id, ToLevel = look.Item.Item.Level + 1 }); }
            catch (RpcException) { return; }
            if (asked != _asked || !Stands) return;
            _next = preview.Step?.After;
            Show();
        }

        /// <summary>
        /// Its numbers. Null: not there yet, or those of before, as after a step on the page that enhances it. Level, values and what comes next are all drawn out of this one answer:
        /// an old number beside a new level would be a lie.
        /// </summary>
        private ItemLook? Look => _look?.Item is { } look && Item is { } item && look.Item.Level == item.Level && look.Item.Breaks == item.Breaks ? look : null;

        private static MenuPlace? Enhance => MenuPlaces.FindThere(EquipPlaces.Enhance);
        private bool MayEnhance => Enhance is { } place && Desk.WhyNot(place) == null;

        /// <summary>It has the highest level.</summary>
        private bool Top => Look != null && Look.Item.Level >= _look!.MaxLevel;

        /// <summary>
        /// The smithy, and the thing in its light. Whatever room a tall glass has goes to these: they stand in the field, and all else at the foot. 240 pixels at a side is what there is of it
        /// (BattleOverlay/Resources), so it is never drawn at more than twice that.
        /// </summary>
        private IEnumerable<Element> Stage(ItemInfo item)
        {
            // The fire stands behind the thing. Its upper end lies in the dark behind the title, and its foot goes out behind the values: no edge is seen.
            yield return Make.Part("Smithy", "art", "tall", -1444, 345, 3100, 1079, e => (e.Art, e.Tint, e.Form) = ("banner_forge", "off", "cover"));
            yield return Make.Part("Smithy/Top", "art", "tall", 0, 345, 1080, 560, e => (e.Art, e.Tint, e.Wide) = ("edge_top", "shade", true));
            yield return Make.Part("Smithy/Foot", "art", "tall", 0, 920, 1080, 506, e => (e.Art, e.Tint, e.Wide) = ("edge_foot", "shade", true));
            yield return Make.Part("Smithy/Under", "art", "bottom", 0, 1424, 1080, 320, e => (e.Art, e.Tint, e.Wide) = ("edge_top", "shade", true));
            yield return Make.Part("Glow", "art", "field", 180, 540, 720, 720, e => (e.Art, e.Tint) = ("grow_glow", "lost"));
            yield return Make.Part("Platform", "art", "field", 540 - 250, 1170 - Game.UiKit.Parts.PlatformFeet * 5 / 3, 500, 667, e => e.Art = "platform_plain");
            yield return Make.Part("Picture", "art", "field", 540 - 235, 664, 470, 470, e => (e.Art, e.Tint) = ItemCards.Picture(Desk, item.Item));
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            if (!(Item is { } item))
            {
                yield return Back();
                yield return Make.Part("Nothing", "empty-state", "top", 140, 640, 800, 420, e => (e.Icon, e.Text, e.Text2) = ("equip", words.Text(Units.TextIds.Gone), words.Text(Units.TextIds.GoneMore)));
                yield break;
            }
            foreach (var e in Stage(item)) yield return e;
            yield return Back();
            var type = ItemCards.TypeOf(Desk, item.Item);
            yield return Make.Part("Stars", "star-row", "top", 652, 412, 200, 44, e => (e.Count, e.Max) = (ItemCards.Stars(Desk, item.Item), 5));
            yield return Make.Part("Type", "art", "top", 866, 408, 52, 52, e => (e.Art, e.Tint) = ("icon_" + UnitPage.ItemIcon(type), ItemCards.Word(type)));
            yield return Make.Text("Type/Name", "top", 926, 408, 150, 52, words.Text(Units.TextIds.Slot + ItemCards.Word(type)), "small");
            var look = Look;
            foreach (var e in Values(item, look)) yield return e;
            foreach (var e in Skill(item, look)) yield return e;
            foreach (var e in Next(look)) yield return e;
            if (Enhance is { } place) yield return Make.Part("Enhance", "main-button", "bottom", 250, 2105, 508, 135, e =>
            {
                e.Text = words.Text(Units.TextIds.EnhanceDo);
                if (Top || Desk.WhyNot(place) != null) e.Tint = "off"; // it still answers: a tap says why
            });
            yield return Make.Part("Lock", "second-button", "bottom", 780, 2110, 284, 124, e => (e.Icon, e.Text, e.Tint) = (item.Locked ? "lock" : "star", words.Text(item.Locked ? Units.TextIds.Unlock : Units.TextIds.Lock), "support"));
        }

        private Element Back() => Make.Part("Back", "second-button", "bottom", 16, 2116, 212, 112, e => (e.Text, e.Form) = (Desk.Words.Text(Units.TextIds.Back), "back"));

        private static readonly string[] Names = { Units.TextIds.Hp, Units.TextIds.Atk, Units.TextIds.Def };
        private static long[] Of(ItemNumbersInfo n) => new long[] { n.Hp, n.Atk, n.Def };

        private IEnumerable<Element> Values(ItemInfo item, ItemLook? look)
        {
            var words = Desk.Words;
            yield return Make.Part("Values", "panel", "bottom", 40, 1296, 1000, 206);
            yield return Make.Text("Level/Name", "bottom", 72, 1320, 96, 52, words.Text(Units.TextIds.LevelName), "label");
            yield return Make.Text("Level", "bottom", 174, 1312, 160, 64, item.Level + (look == null ? "" : "/" + _look!.MaxLevel), "section");
            yield return Make.Part("Star", "art", "bottom", 344, 1310, 64, 64, e => (e.Art, e.Tint) = ("icon_star", "star"));
            yield return Make.Text("Star/Now", "bottom", 344, 1316, 64, 52, item.Breaks.ToString(), "onStar", "center");
            if (item.WornBy != 0 && Desk.Player.Unit(item.WornBy) is { } unit)
            {
                yield return Make.Text("Worn", "bottom", 420, 1320, 500, 48, words.Text(TextIds.WornBy, ("name", UnitCards.Name(Desk, unit))), "label", "right");
                yield return Make.Part("Worn/Head", "art", "bottom", 936, 1308, 72, 72, e => e.Art = Things.Head(unit.Unit));
            }
            yield return Make.Part("Values/Line", "art", "bottom", 64, 1390, 952, 4, e => (e.Art, e.Tint) = ("line", "edge"));
            for (var i = 0; i < Names.Length; i++)
            {
                yield return Make.Text("Value/" + i + "/Name", "bottom", 72 + 322 * i, 1420, 90, 52, words.Text(Names[i]), UnitPage.ValueRoles[i]);
                yield return Make.Text("Value/" + i, "bottom", 166 + 322 * i, 1408, 190, 70, look == null ? null : Written.Number(Of(look.Numbers)[i]), look != null && Of(look.Numbers)[i] == 0 ? "quiet" : "numberBig"); // what it does not give is no news
            }
        }

        private IEnumerable<Element> Skill(ItemInfo item, ItemLook? look)
        {
            var words = Desk.Words;
            yield return Make.Part("Skill", "panel", "bottom", 40, 1560, 1000, 240);
            yield return Make.Part("Skill/Kind", "name-plate", "bottom", 46, 1530, 220, 60, e => (e.Text, e.Role, e.Tint) = (words.Text(Units.TextIds.Skill), "label", "title"));
            if (look == null || !(ItemCards.Row(Desk, item.Item) is { } row))
            {
                yield return Make.Part("Skill/Coming", "panel", "bottom", 64, 1640, 950, 140, e => e.State = look == null ? State.Loading : State.Normal);
                yield break;
            }
            // When it is ready again, and what it takes off the bar of a boss: side by side, each only when it has one.
            var blow = Desk.Config.Tables.SkillTable.TryFindById(row.Skill, out var skill) ? skill.BreakValue : 0;
            yield return Make.Part("Skill/Clock", "art", "bottom", 72, 1606, 48, 48, e => (e.Art, e.Tint) = ("icon_clock", "sign"));
            yield return Make.Text("Skill/Time", "bottom", 130, 1602, 200, 56, words.Text(Units.TextIds.Cooldown, ("seconds", KitWords.Tenths(look.Numbers.CooldownMs))), "number");
            if (blow > 0) yield return Make.Text("Skill/Break", "bottom", 350, 1602, 640, 56, words.Text(Units.TextIds.BreakOf, ("value", Written.Number(blow))), "number");
            yield return Make.Text("Skill/Words", "bottom", 72, 1672, 936, 116, ItemCards.Ability(Desk, look), "body", "left", true);
        }

        private IEnumerable<Element> Next(ItemLook? look)
        {
            var words = Desk.Words;
            if (Enhance == null) yield break;
            yield return Make.Part("Next", "panel", "bottom", 40, 1836, 1000, 220, e => e.State = look == null ? State.Loading : State.Normal);
            if (look == null) yield break;
            if (Top || _next == null)
            {
                yield return Make.Text("Next/None", "bottom", 72, 1892, 936, 108, Top ? Refusals.Long(Desk, EquipmentErrorCodes.MaxLevel) : Desk.WhyNot(Enhance) is { } shut ? shut.Text : null, "body", "center", true);
                yield break;
            }
            yield return Make.Text("Next/From", "bottom", 72, 1852, 120, 64, words.Text(Units.TextIds.Level, ("level", look.Item.Level)), "section");
            yield return Make.Part("Next/Arrow", "art", "bottom", 192, 1864, 40, 40, e => (e.Art, e.Tint) = ("icon_next", "gain"));
            yield return Make.Text("Next/Level", "bottom", 246, 1852, 200, 64, words.Text(Units.TextIds.Level, ("level", _next.Item.Level)), "section");
            yield return Make.Text("Next/ToGo", "bottom", 560, 1860, 448, 48, words.Text(Units.TextIds.LevelsToGo, ("count", _look!.MaxLevel - look.Item.Level)), "label", "right");
            yield return Make.Part("Next/Line", "art", "bottom", 64, 1930, 952, 4, e => (e.Art, e.Tint) = ("line", "edge"));
            var (now, then) = (Of(look.Numbers), Of(_next.Numbers));
            var x = 72;
            for (var i = 0; i < Names.Length; i++)
            {
                if (now[i] == then[i]) continue;
                yield return Make.Text("Next/" + i + "/Name", "bottom", x, 1964, 84, 56, words.Text(Names[i]), UnitPage.ValueRoles[i]);
                yield return Make.Text("Next/" + i + "/Now", "bottom", x + 88, 1964, 90, 56, Written.Number(now[i]), "number", "right");
                yield return Make.Part("Next/" + i + "/Arrow", "art", "bottom", x + 190, 1974, 32, 32, e => (e.Art, e.Tint) = ("icon_next", "gain"));
                yield return Make.Text("Next/" + i + "/Then", "bottom", x + 232, 1964, 90, 56, Written.Number(then[i]), "gain");
                x += 322;
            }
        }

        public override void Tapped(string id)
        {
            if (id == "Back") Desk.Back();
            if (id == "Enhance" && Enhance is { } place)
            {
                if (Desk.WhyNot(place) is { } why) Desk.Open(new MessagePopUp(why.Title, why.Text, Desk.Words.Text(Units.TextIds.Shut)));
                else if (Top) Desk.Open(new MessagePopUp(Desk.Words.Text(Units.TextIds.EnhanceDo), Refusals.Long(Desk, EquipmentErrorCodes.MaxLevel), Desk.Words.Text(Units.TextIds.Shut)));
                else if (_overEnhance) Desk.Back();
                else Desk.Go(new ItemEnhancePage(_id, true));
            }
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
