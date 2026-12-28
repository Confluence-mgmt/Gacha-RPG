using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Equip;
using Game.Menu;
using Game.UiKit;
using Game.Units;
using Grpc.Core;
using ItemType = Game.Contracts.ItemType;

namespace Game.FirstSession
{
    /// <summary>
    /// What the level and the item have in common: a hero on the stone, one thing for him below, one button, and a moment of joy when it is done. When the player has
    /// nothing for it any more, the first battle brings it again: the page is that of the battle then.
    /// </summary>
    internal abstract class GrowView : TeamView
    {
        private const float Rejoices = 2400, Runs = 900;

        private float? _done;

        /// <summary>The server has said what there is.</summary>
        protected bool Knows { get; set; }
        protected bool HasNone { get; set; }
        protected UnitInfo? Unit { get; set; }

        /// <summary>The first one of the session, also when he stands there twice: then the better one. The others come after him.</summary>
        protected IEnumerable<UnitInfo> Heroes => UnitCards.Strongest(Desk.Player.Units).OrderByDescending(u => u.Unit == Session.Starter);

        protected override string? Stage => HasNone ? Desk.Config.Story?.FirstSession.FirstStages.FirstOrDefault() : null;
        protected override (string, string) Says() => (Text(TextIds.NoneTitle), Text(TextIds.NoneLine, ("hero", Name(Session.Starter ?? ""))));

        public override bool Holds => _done != null;
        protected override bool HasGo => HasNone || _done == null && Knows;

        protected string First => Unit == null ? "" : Name(Unit.Unit);

        /// <summary>0 before it is done, then up to 1: how far the numbers have run.</summary>
        protected float Run => _done is { } done ? Math.Min(1, done / Runs) : 0;
        protected bool IsDone => _done != null;

        protected abstract (string Title, string? Line) Head();
        protected abstract IEnumerable<Element> Thing();
        protected abstract string Does { get; }
        protected abstract void Do();
        
        /// <summary>What there is for him by now. False: nothing.</summary>
        protected abstract Task<bool> AskAsync();

        /// <summary>What runs up while he rejoices.</summary>
        protected abstract IEnumerable<Element> Numbers();

        public sealed override IEnumerable<Element> Parts()
        {
            if (HasNone)
            {
                foreach (var e in base.Parts()) yield return e;
                yield break;
            }
            if (!Knows || Unit == null) yield break;
            var (title, line) = Head();
            foreach (var e in Head(title, line)) yield return e;
            yield return Ring();
            foreach (var e in Hero(Unit.Unit, 540, 1090, .82f, Hop(0))) yield return e;
            foreach (var e in Thing()) yield return e;
            foreach (var e in Numbers()) yield return e;
            if (_done == null)
                foreach (var e in Go(Does)) yield return e;
        }

        public sealed override IEnumerable<Element> Moving(float since)
        {
            if (HasNone || !Knows || Unit == null) return HasNone ? base.Moving(since) : Array.Empty<Element>();
            var moving = new List<Element> { Ring(), Figure(Unit.Unit, 540, 1090, .82f, Hop(since)) };
            if (_done != null && _done < Runs + 100) moving.AddRange(Numbers());
            if (_done == null) moving.AddRange(base.Moving(since));
            return moving;
        }

        private float Hop(float since) => _done is { } done ? Joy(done - 200) : Calm(since);

        private Element Ring()
        {
            var way = _done is { } done ? Math.Min(1, done / 600) : 1;
            var size = way >= 1 ? 10 : 300 + 900 * way;
            return Picture("Ring", "light_ring", "field", way >= 1 ? 4000 : 540, 830, size, size, "ready");
        }

        public sealed override async Task LoadAsync()
        {
            if (Holds) return;
            HasNone = !await AskAsync();
            if (!Page.IsShown || Holds) return;
            if (HasNone) await base.LoadAsync();
            Page.Draw();
        }

        public sealed override void Tapped(string id)
        {
            if (HasNone) base.Tapped(id);
            else if (id == "Go" && Knows && _done == null) Do();
        }

        public sealed override void Tick(float milliseconds)
        {
            if (HasNone) base.Tick(milliseconds);
            if (_done == null) return;
            _done += milliseconds;
            if (_done < Rejoices) return;
            _done = null;
            Knows = false; // the server says whether that was the step
            Page.Next();
        }

        /// <summary>It is done: the light, the joy, the numbers. Meanwhile the server is asked how far that has brought him.</summary>
        protected void Rejoice()
        {
            _done = 0;
            Page.Draw();
            Desk.Refresh();
        }

        /// <summary>Something is another thing by now: the desk says it, and the page asks anew.</summary>
        protected void Again()
        {
            Knows = false;
            Page.Next();
        }

        protected IEnumerable<Element> Values(params (string Word, string Tint, long Now, long Then)[] values)
        {
            for (var i = 0; i < values.Length; i++)
            {
                var (word, tint, now, then) = values[i];
                var x = 96 + 300 * i;
                yield return Make.Part("Value/" + word, "name-plate", "bottom", x, 1700, 110, 52, e => (e.Text, e.Role, e.Tint) = (Text(word), "small", tint));
                yield return Make.Text("Value/" + word + "/Now", "bottom", x, 1752, 270, 60, Written.Number(now + (long)((then - now) * (double)Run)), "numberBig");
                yield return Make.Text("Value/" + word + "/Then", "bottom", x + 122, 1698, 160, 56, IsDone || then == now ? null : "+" + Written.Number(then - now), "gain");
            }
        }
    }

    /// <summary>One level up with all the books that the first battle brought, on the hero he chose.</summary>
    internal sealed class LevelView : GrowView
    {
        private GrowthPreview? _preview;
        private ItemCount[] _items = Array.Empty<ItemCount>();

        protected override string Does => Text(TextIds.LevelGo);
        protected override (string, string?) Head() => IsDone ? (Text(TextIds.LevelDone), null) : (Text(TextIds.LevelTitle, ("hero", First)), Text(TextIds.LevelLine, ("hero", First.Split(' ')[0])));

        protected override async Task<bool> AskAsync()
        {
            foreach (var hero in Heroes.Take(6))
            {
                var now = await Desk.Server.Service<IGrowthService>().GetGrowth(new GetGrowthRequest { UnitId = hero.Id });
                // As much as still helps, the server gives back what is too much. The small ones first.
                long left = now.XpFromItems;
                var items = new List<ItemCount>();
                foreach (var x in now.XpItems.Where(x => x.Have > 0 && x.Xp > 0).OrderBy(x => x.Xp).Take(LevelUpRequest.MostLines))
                {
                    if (left <= 0) break;
                    var count = Math.Min(x.Have, (left + x.Xp - 1) / x.Xp);
                    items.Add(new ItemCount { Item = x.Item, Count = count });
                    left -= count * x.Xp;
                }
                if (items.Count == 0) continue;
                var preview = await Desk.Server.Service<IGrowthService>().GetLevelUpPreview(Request(hero.Id, items.ToArray(), ""));
                if (preview.Refused != null || preview.After == null) continue;
                (Unit, _items, _preview, Knows) = (hero, items.ToArray(), preview, true);
                return true;
            }
            return false;
        }

        private static LevelUpRequest Request(long unit, ItemCount[] items, string seen) => new LevelUpRequest { RequestId = Guid.NewGuid(), UnitId = unit, Items = items, Seen = seen };

        protected override IEnumerable<Element> Thing()
        {
            yield return Make.Part("Panel", "panel", "bottom", 60, 1420, 960, 414);
            if (_items.Length > 0) yield return Make.Part("Books", "item-card", "bottom", 92, 1452, 190, 210, e => (e.Icon, e.Text, e.Tint) = (Things.Icon(_items[0].Item), "x " + Written.Number(_items.Sum(i => i.Count)), "support"));
            yield return Make.Text("Level/Name", "bottom", 330, 1462, 300, 60, Text(TextIds.LevelOf), "section");
        }

        protected override IEnumerable<Element> Numbers()
        {
            var (now, then) = (_preview!.Now, _preview.After!.Now);
            int before = now.Unit.Level, after = then.Unit.Level;
            // Old, new, how many: it runs up in whole levels.
            yield return Make.Part("Level", "number-roller", "bottom", 320, 1540, 668, 112, e => (e.Text, e.Text2, e.Text3) = (Written.Number(before), Written.Number(IsDone ? before + (int)((after - before) * Run) : after), "+" + Written.Number(after - before)));
            foreach (var e in Values((TextIds.Hp, "heal", now.Stats.Hp, then.Stats.Hp), (TextIds.Atk, "physical", now.Stats.Atk, then.Stats.Atk), (TextIds.Def, "defense", now.Stats.Def, then.Stats.Def))) yield return e;
        }

        protected override void Do() => _ = Desk.ChangeAsync(Request(Unit!.Id, _items, _preview!.Seen), (s, r) => s.Service<IGrowthService>().LevelUp(r), reply =>
        {
            Desk.Player.Take(reply.Now.Unit);
            Desk.Player.Take(reply.Received);
            if (Page.IsShown) Rejoice();
        }, Refused, Again);

        private bool Refused(RpcException refusal)
        {
            Again();
            return false;
        }
    }

    /// <summary>One item of the first battle that fits him.</summary>
    internal sealed class WearView : GrowView
    {
        private ItemLook? _item;
        private int _slot;
        private EquipPreview? _preview;
        private UnitSlotsLook? _before;
        private StatsInfo _own = new StatsInfo();

        protected override string Does => Text(TextIds.WearGo);
        protected override (string, string?) Head() => IsDone ? (Text(TextIds.WearDone), null) : (Text(TextIds.WearTitle, ("hero", First)), Text(TextIds.WearLine));

        protected override async Task<bool> AskAsync()
        {
            var server = Desk.Server.Service<IEquipmentService>();
            foreach (var hero in Heroes.Take(6))
            {
                var now = await server.GetUnitEquipment(new GetUnitEquipmentRequest { UnitId = hero.Id });
                // The best that nobody wears and that goes into an empty slot. Null in Slots: nothing is in the way.
                var found = now.Choices.Where(c => c.Item.Item.WornBy == 0).OrderByDescending(c => c.Item.Stars).ThenByDescending(c => c.Item.Item.Level).ThenBy(c => c.Item.Item.Id)
                    .Select(c => (c.Item, Slot: Enumerable.Range(0, Math.Min(c.Slots.Length, now.Unit.Slots.Length)).Where(s => c.Slots[s] == null && now.Unit.Slots[s].Item == null).DefaultIfEmpty(-1).First()))
                    .FirstOrDefault(c => c.Slot >= 0);
                if (found.Item == null) continue;
                var preview = await server.GetEquipPreview(Wearing.Request(hero.Id, found.Slot, found.Item.Item.Id, false));
                if (preview.Refused != null || preview.Step == null) continue;
                _own = (await Desk.Server.Service<IGrowthService>().GetGrowth(new GetGrowthRequest { UnitId = hero.Id })).Stats;
                (Unit, _item, _slot, _preview, _before, Knows) = (hero, found.Item, found.Slot, preview, now.Unit, true);
                return true;
            }
            return false;
        }

        protected override IEnumerable<Element> Thing()
        {
            var item = _item!;
            yield return Make.Part("Panel", "panel", "bottom", 60, 1420, 960, 414);
            yield return Make.Part("Item", "item-card", "bottom", 92, 1452, 190, 210, e => (e.Icon, e.Tint, e.Text) = (UnitPage.ItemIcon(item.Type), ItemCards.Word(item.Type), Text(Units.TextIds.Level, ("level", item.Item.Level))));
            yield return Make.Text("Item/Name", "bottom", 316, 1450, 680, 64, Things.Name(Desk.Words, item.Item.Item), "section");
            yield return Make.Part("Item/Stars", "star-row", "bottom", 316, 1520, 170, 36, e => e.Count = e.Max = item.Stars);
            yield return Make.Text("Item/Does", "bottom", 316, 1564, 680, 120, ItemCards.Ability(Desk, item), "small", "left", true);
        }

        protected override IEnumerable<Element> Numbers()
        {
            // What he is with everything he wears.
            var then = _preview!.Step!.Unit;
            (string, string, long, long) Of(string word, string tint, int own, Func<ItemNumbersInfo, int> of) => (word, tint, own + UnitPage.Sum(_before, of), own + UnitPage.Sum(then, of));
            return Values(Of(TextIds.Hp, "heal", _own.Hp, n => n.Hp), Of(TextIds.Atk, "physical", _own.Atk, n => n.Atk), Of(TextIds.Def, "defense", _own.Def, n => n.Def));
        }

        protected override void Do()
        {
            _ = SendAsync();

            async Task SendAsync()
            {
                var done = await Wearing.SendAsync(Desk, Wearing.Request(Unit!.Id, _slot, _item!.Item.Id, false), _preview!.Seen, _ => { });
                if (!Page.IsShown) return;
                if (done) Rejoice();
                else Again();
            }
        }
    }
}
