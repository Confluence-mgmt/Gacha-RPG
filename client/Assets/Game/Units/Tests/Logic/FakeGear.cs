using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Contracts;
using Game.Menu.Tests;
using Game.Net.Tests;

namespace Game.Units.Tests
{
    /// <summary>
    /// The calls of the equipment screens behind the stand-in player. Kinds, types, stars and slots are those of /config; to reach a level costs
    /// three powder and 1,000 gold for each level before it, a break one stone. The form of every answer, and what is refused, is that of the real server.
    /// </summary>
    public static class FakeGear
    {
        private const int MostLevel = 10, MostBreaks = 10;

        public static FakePlayer WithGear(this FakePlayer player)
        {
            player.Server
                .Read<GetUnitEquipmentRequest, GetUnitEquipmentReply>("IEquipmentService/GetUnitEquipment", r =>
                {
                    var unit = Unit(player, r.UnitId);
                    var types = Slots(unit).Select(s => s.Type).ToHashSet();
                    return new GetUnitEquipmentReply
                    {
                        Unit = Look(player, r.UnitId),
                        Choices = player.Items.Where(i => types.Contains(Look(i).Type)).OrderBy(i => i.Id)
                            .Select(i => new WearChoice { Item = Look(i), Slots = Enumerable.Range(0, 3).Select(s => Why(player, r.UnitId, s, i, false)).ToArray() }).ToArray(),
                    };
                })
                .Read<GetItemRequest, GetItemReply>("IEquipmentService/GetItem", r => Screen(player, Item(player, r.ItemId)))
                .Read<EquipRequest, EquipPreview>("IEquipmentService/GetEquipPreview", r =>
                {
                    var why = WhyNot(player, r);
                    return new EquipPreview { Seen = Mark(player, r), Refused = why, Step = why == null ? Wear(player, r, true) : null };
                })
                .Change<EquipRequest, EquipStep>("IEquipmentService/Equip", r =>
                {
                    EquipmentRefused Now() => new EquipmentRefused { Unit = Look(player, r.UnitId) };
                    if (r.Seen != Mark(player, r)) throw FakeServer.Refused(EquipmentErrorCodes.Changed, EquipmentRefused.Trailer, Now());
                    if (WhyNot(player, r) is { } why) throw FakeServer.Refused(why, EquipmentRefused.Trailer, Now());
                    return Wear(player, r, false);
                })
                .Read<EnhanceRequest, ItemPreview>("IEquipmentService/GetEnhancePreview", r => Preview(player, Item(player, r.ItemId), t => Enhance(t, r.ToLevel), Array.Empty<long>()))
                .Read<LimitBreakItemRequest, ItemPreview>("IEquipmentService/GetLimitBreakItemPreview", r => Preview(player, Item(player, r.ItemId), t => Break(player, t, r), r.Copies))
                .Change<EnhanceRequest, ItemReply>("IEquipmentService/Enhance", r => Step(player, Item(player, r.ItemId), r.Seen, t => Enhance(t, r.ToLevel), Array.Empty<long>()))
                .Change<LimitBreakItemRequest, ItemReply>("IEquipmentService/LimitBreakItem", r => Step(player, Item(player, r.ItemId), r.Seen, t => Break(player, t, r), r.Copies))
                .Change<LockItemRequest, LockReply>("IBoxService/LockItem", r =>
                {
                    Item(player, r.ItemId).Locked = r.Locked;
                    return new LockReply { Id = r.ItemId, Locked = r.Locked };
                })
                .Read("ISellingService/GetSelling", () => new GetSellingReply { Prices = new[] { 3, 4, 5 }.Select(s => new SellPrice { Stars = s, Gold = Gold(s) }).ToArray() })
                .Read<SellRequest, SellPreview>("ISellingService/GetSellPreview", r =>
                {
                    var blocked = Blocked(player, r.Items);
                    return new SellPreview { Seen = SellMark(player, r.Items), Blocked = blocked, Refused = blocked.FirstOrDefault()?.Refused, Step = blocked.Length > 0 ? null : Sale(player, r.Items) };
                })
                .Change<SellRequest, SellReply>("ISellingService/Sell", r =>
                {
                    if (r.Seen != SellMark(player, r.Items)) throw FakeServer.Refused(SellingErrorCodes.Changed);
                    if (Blocked(player, r.Items).FirstOrDefault() is { } no) throw FakeServer.Refused(no.Refused);
                    var step = Sale(player, r.Items);
                    player.Items.RemoveAll(i => r.Items.Contains(i.Id));
                    player.Wallet["gold"] += step.Gold;
                    return new SellReply { Step = step, Balances = player.Now(new[] { "gold" }) };
                });
            return player;
        }

        /// <summary>One of each kind that the units of the stand-in player can wear, and a few copies.</summary>
        public static FakePlayer WithItems(this FakePlayer player)
        {
            foreach (var (id, item, level, breaks) in new[]
            {
                (301L, "eq_clapper_spear", 5, 1), (302, "eq_worn_clapper_spear", 1, 0), (303, "eq_clapper_spear", 1, 0), (304, "eq_storm_glass", 3, 0), (305, "eq_tuning_fork", 2, 0),
                (306, "eq_warding_bell", 1, 0), (307, "eq_worn_warding_bell", 4, 0), (308, "eq_mending_chime", 1, 0), (309, "eq_worn_tuning_fork", 1, 0), (310, "eq_yoke_hammer", 1, 0), (311, "eq_worn_warding_bell", 1, 0),
            }) player.Items.Add(new ItemInfo { Id = id, Item = item, Level = level, Breaks = breaks });
            return player;
        }

        public static void Wears(this FakePlayer player, long unit, int slot, long item)
        {
            var it = player.Items.Single(i => i.Id == item);
            (it.WornBy, it.Slot) = (unit, slot);
        }

        public static ItemLook Look(ItemInfo item)
        {
            var row = PaperMenu.Config.Tables.EquipmentTable.FindById(item.Item);
            var share = 55 + 5 * (item.Level - 1);
            var skill = PaperMenu.Config.Tables.SkillTable.FindById(row.Skill);
            return new ItemLook
            {
                Item = Copy(item),
                Type = (ItemType)row.Type,
                Stars = row.Stars,
                Numbers = new ItemNumbersInfo
                {
                    Hp = row.Stats.Hp * share / 100,
                    Atk = row.Stats.Atk * share / 100,
                    Def = row.Stats.Def * share / 100,
                    StrengthBp = share * 100,
                    PowerBp = (int)((long)(skill.PowerBp ?? 0) * share / 100),
                    CooldownMs = skill.CooldownMs * (100 - 3 * item.Breaks) / 100,
                },
            };
        }

        private static ItemInfo Copy(ItemInfo i) => new ItemInfo { Id = i.Id, Item = i.Item, Level = i.Level, Breaks = i.Breaks, Locked = i.Locked, WornBy = i.WornBy, Slot = i.Slot };
        private static UnitInfo Unit(FakePlayer player, long id) => player.Units.SingleOrDefault(u => u.Id == id) ?? throw FakeServer.Refused(ErrorCodes.NotFound);
        private static ItemInfo Item(FakePlayer player, long id) => player.Items.SingleOrDefault(i => i.Id == id) ?? throw FakeServer.Refused(ErrorCodes.NotFound);
        private static int Gold(int stars) => stars == 3 ? 100 : stars == 4 ? 300 : 1000;

        private static IEnumerable<(ItemType Type, int Stars, int Most)> Slots(UnitInfo unit) => PaperMenu.Config.Tables.UnitTable.FindById(unit.Unit).Slots.Select(s =>
        {
            var start = unit.Tier >= 3 ? s.StartAwakened ?? s.Start : s.Start;
            return ((ItemType)s.Type, start + (s.Max - start) * Math.Min(5, unit.Breaks) / 5, s.Max);
        });

        private static UnitSlotsLook Look(FakePlayer player, long id) => new UnitSlotsLook
        {
            UnitId = id,
            Slots = Slots(Unit(player, id)).Select((s, at) => new SlotLook
            {
                Type = s.Type,
                Stars = s.Stars,
                StarsAtMost = s.Most,
                Item = player.Items.FirstOrDefault(i => i.WornBy == id && i.Slot == at) is { } worn ? Look(worn) : null,
            }).ToArray(),
        };

        private static string? Why(FakePlayer player, long unit, int at, ItemInfo item, bool take)
        {
            var slot = Slots(Unit(player, unit)).ElementAt(at);
            var look = Look(item);
            if (look.Type != slot.Type) return EquipmentErrorCodes.WrongType;
            if (look.Stars > slot.Stars) return EquipmentErrorCodes.TooManyStars;
            if (item.WornBy == unit && item.Slot == at) return EquipmentErrorCodes.AlreadyThere;
            if (player.Items.Any(i => i.WornBy == unit && i.Slot != at && i.Item == item.Item && i.Id != item.Id)) return EquipmentErrorCodes.SameKindTwice;
            return item.WornBy != 0 && item.WornBy != unit && !take ? EquipmentErrorCodes.WornByOther : null;
        }

        private static string? WhyNot(FakePlayer player, EquipRequest r) => r.ItemId != 0 ? Why(player, r.UnitId, r.Slot, Item(player, r.ItemId), r.TakeFromOther)
            : player.Items.Any(i => i.WornBy == r.UnitId && i.Slot == r.Slot) ? null : EquipmentErrorCodes.SlotEmpty;

        private static string Mark(FakePlayer player, EquipRequest r) =>
            string.Join("|", r.UnitId, r.Slot, r.ItemId, r.TakeFromOther, string.Join(",", player.Items.Where(i => i.Id == r.ItemId || i.WornBy == r.UnitId).Select(State)));

        private static string State(ItemInfo i) => string.Join(".", i.Id, i.Level, i.Breaks, i.Locked, i.WornBy, i.Slot);

        private static EquipStep Wear(FakePlayer player, EquipRequest r, bool onlyTry)
        {
            var before = player.Items.Select(i => (i, i.WornBy, i.Slot)).ToArray();
            var moved = new List<ItemInfo>();
            if (player.Items.FirstOrDefault(i => i.WornBy == r.UnitId && i.Slot == r.Slot) is { } off)
            {
                (off.WornBy, off.Slot) = (0, 0);
                moved.Add(off);
            }
            long other = 0;
            if (r.ItemId != 0)
            {
                var item = Item(player, r.ItemId);
                if (item.WornBy != r.UnitId) other = item.WornBy;
                (item.WornBy, item.Slot) = (r.UnitId, r.Slot);
                moved.Add(item);
            }
            var step = new EquipStep { Unit = Look(player, r.UnitId), Moved = moved.Select(Look).ToArray(), TakenFrom = other == 0 ? null : Look(player, other) };
            if (onlyTry)
                foreach (var (item, by, slot) in before) (item.WornBy, item.Slot) = (by, slot);
            return step;
        }

        private static GetItemReply Screen(FakePlayer player, ItemInfo item)
        {
            var copies = player.Items.Where(i => i.Item == item.Item && i.Id != item.Id).Select(i => new ItemCopy { Item = Look(i), Refused = WhyKept(i) }).OrderBy(c => c.Refused != null).ThenBy(c => c.Item.Item.Level + c.Item.Item.Breaks).ToArray();
            return new GetItemReply { Item = Look(item), MaxLevel = MostLevel, MaxBreaks = MostBreaks, Copies = copies.Take(GetItemReply.MostCopies).ToArray(), MoreCopies = copies.Length > GetItemReply.MostCopies };
        }

        private static string? WhyKept(ItemInfo i) => i.Locked ? BoxErrorCodes.ItemLocked : i.WornBy != 0 ? BoxErrorCodes.ItemWorn : null;

        private sealed class Try
        {
            public Try(ItemInfo item) => Item = Copy(item);
            public ItemInfo Item { get; }
            public List<ItemCount> Pays { get; } = new List<ItemCount>();
            public List<UsedCopy> Used { get; } = new List<UsedCopy>();
        }

        private static string? Enhance(Try it, int to)
        {
            if (it.Item.Level >= MostLevel || to > MostLevel) return EquipmentErrorCodes.MaxLevel;
            if (to <= it.Item.Level) return EquipmentErrorCodes.LevelReached;
            var steps = Enumerable.Range(it.Item.Level, to - it.Item.Level).Sum();
            it.Pays.Add(new ItemCount { Item = "enhance_small", Count = 3 * steps });
            it.Pays.Add(new ItemCount { Item = "gold", Count = 1000 * steps });
            it.Item.Level = to;
            return null;
        }

        private static string? Break(FakePlayer player, Try it, LimitBreakItemRequest r)
        {
            var count = r.Breaks + r.Copies.Length;
            if (count < 1 || r.Breaks > 0 && r.Copies.Length > 0) return EquipmentErrorCodes.BadCount;
            if (it.Item.Breaks + count > MostBreaks) return EquipmentErrorCodes.MaxBreaks;
            if (r.Breaks > 0) it.Pays.Add(new ItemCount { Item = "stone_" + Look(it.Item).Type.ToString().ToLowerInvariant(), Count = r.Breaks });
            foreach (var id in r.Copies)
            {
                var copy = Item(player, id);
                if (copy.Id == it.Item.Id) return EquipmentErrorCodes.SameItem;
                if (copy.Item != it.Item.Item) return EquipmentErrorCodes.OtherKind;
                if (WhyKept(copy) is { } why) return why;
                it.Used.Add(new UsedCopy { Item = Copy(copy), Gives = 1, LostBreaks = copy.Breaks });
            }
            it.Item.Breaks += count;
            return null;
        }

        private static string Mark(FakePlayer player, ItemInfo item, long[] copies) => State(item) + "|" + string.Join(",", player.Items.Where(i => copies.Contains(i.Id)).Select(State));

        private static (ItemPreview Preview, Try Try) Work(FakePlayer player, ItemInfo item, Func<Try, string?> step, long[] copies)
        {
            var it = new Try(item);
            var refused = step(it);
            var preview = new ItemPreview { Seen = Mark(player, item, copies), Refused = refused };
            if (refused != null) return (preview, it);
            preview.Missing = it.Pays.Select(p => new ItemCount { Item = p.Item, Count = p.Count - player.Wallet.GetValueOrDefault(p.Item) }).Where(p => p.Count > 0).ToArray();
            if (preview.Missing.Length > 0) preview.Refused = WalletErrorCodes.NotEnough;
            preview.Step = new ItemStep
            {
                Before = Look(item).Numbers,
                After = Look(it.Item),
                Price = it.Pays.Select(p => new NeedInfo { Item = p.Item, Count = p.Count, Have = player.Wallet.GetValueOrDefault(p.Item), Missing = Math.Max(0, p.Count - player.Wallet.GetValueOrDefault(p.Item)) }).ToArray(),
                Used = it.Used.ToArray(),
            };
            return (preview, it);
        }

        private static ItemPreview Preview(FakePlayer player, ItemInfo item, Func<Try, string?> step, long[] copies) => Work(player, item, step, copies).Preview;

        private static ItemReply Step(FakePlayer player, ItemInfo item, string seen, Func<Try, string?> step, long[] copies)
        {
            var (preview, it) = Work(player, item, step, copies);
            var now = new EquipmentRefused { Item = Screen(player, item), Missing = preview.Missing };
            if (seen != preview.Seen) throw FakeServer.Refused(EquipmentErrorCodes.Changed, EquipmentRefused.Trailer, now);
            if (preview.Refused != null) throw FakeServer.Refused(preview.Refused, EquipmentRefused.Trailer, now);
            player.Pay(it.Pays.ToArray());
            player.Items[player.Items.IndexOf(item)] = it.Item;
            player.Items.RemoveAll(i => copies.Contains(i.Id));
            return new ItemReply { Step = preview.Step!, Balances = player.Now(it.Pays.Select(p => p.Item)) };
        }

        private static string SellMark(FakePlayer player, long[] ids) => string.Join(",", ids.Select(id => player.Items.FirstOrDefault(i => i.Id == id) is { } item ? State(item) : "-"));

        private static BlockedSale[] Blocked(FakePlayer player, long[] ids) => ids
            .Select(id => (id, Why: player.Items.FirstOrDefault(i => i.Id == id) is { } item ? WhyKept(item) : SellingErrorCodes.Gone)).Where(i => i.Why != null).Select(i => new BlockedSale { ItemId = i.id, Refused = i.Why! }).ToArray();

        private static SellStep Sale(FakePlayer player, long[] ids)
        {
            var lines = ids.Select(id => player.Items.Single(i => i.Id == id)).Select(i => new SellLine
            {
                Item = Look(i),
                Gold = Gold(Look(i).Stars),
                Grown = i.Level > 1 || i.Breaks > 0,
                LastOfKind = player.Items.All(o => o.Item != i.Item || ids.Contains(o.Id)),
            }).ToArray();
            return new SellStep { Items = lines, Gold = lines.Sum(l => (long)l.Gold) };
        }
    }
}
