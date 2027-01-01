using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Units;
using Element = Game.UiKit.Element;
using State = Game.UiKit.State;

namespace Game.Equip
{
    /// <summary>What goes into one slot of one unit: all items of its type, the best first. A tap shows the old and the new values, Set puts it on.</summary>
    public sealed class WearPage : GridPage
    {
        private readonly long _unit;
        private readonly int _slot;
        private readonly Action<long, int, long> _took;
        private GetUnitEquipmentReply? _now;
        private WearChoice[] _found = Array.Empty<WearChoice>();
        private EquipPreview? _preview;
        private long _chosen;
        private int _asked;

        /// <param name="took">Which unit lost what out of which of its slots.</param>
        public WearPage(long unit, int slot, Action<long, int, long> took) => (_unit, _slot, _took) = (unit, slot, took);

        public override string? Title => Desk.Words.Text(TextIds.Choose);
        public override string? Main => _chosen == 0 ? Desk.Words.Text(TextIds.ChooseItem) : _chosen == Worn?.Item.Id ? Desk.Words.Text(TextIds.TakeOff) : _preview?.Refused is { } code && code != EquipmentErrorCodes.WornByOther ? Refusals.Short(Desk, code) : Desk.Words.Text(Units.TextIds.Set);
        public override bool MainReady => _chosen != 0 && (_preview != null && (_preview.Refused == null || _preview.Refused == EquipmentErrorCodes.WornByOther));

        public override bool MainWaits => _now == null || _chosen != 0 && _preview == null;

        protected override bool HasFilter => false;
        protected override (string Name, string[] Choices)[] Rows => Array.Empty<(string, string[])>();
        protected override string[] Orders => Array.Empty<string>();
        protected override string Nothing => Desk.Words.Text(TextIds.NoItems);
        protected override bool Ready => _now != null;

        private SlotLook? Slot => _now != null && _slot < _now.Unit.Slots.Length ? _now.Unit.Slots[_slot] : null;
        private ItemLook? Worn => Slot?.Item;

        public override async Task LoadAsync()
        {
            _now ??= await Desk.Server.Service<IEquipmentService>().GetUnitEquipment(new GetUnitEquipmentRequest { UnitId = _unit });
            if (Slot == null || _now.Choices.All(c => c.Item.Item.Id != _chosen)) _chosen = 0;
            Show();
            if (_chosen != 0) await AskAsync();
        }

        protected override int Find()
        {
            if (!(Slot is { } slot)) return 0;
            // What can never go in is not there at all. What only now does not go says why.
            _found = _now!.Choices.Where(c => c.Item.Type == slot.Type)
                .OrderByDescending(c => c.Item.Item.Id == Worn?.Item.Id).ThenBy(c => c.Slots[_slot] == EquipmentErrorCodes.TooManyStars || c.Slots[_slot] == EquipmentErrorCodes.SameKindTwice)
                .ThenByDescending(c => c.Item.Stars).ThenByDescending(c => c.Item.Item.Level).ThenByDescending(c => c.Item.Item.Breaks).ThenBy(c => c.Item.Item.Id).ToArray();
            return _found.Length;
        }

        protected override Element Card(int index)
        {
            var choice = _found[index];
            var item = choice.Item.Item;
            var card = ItemCards.Small(Desk, item, item.WornBy == 0 ? null : Desk.Words.Text(item.WornBy == _unit ? TextIds.Worn : TextIds.WornByOther));
            if (item.Id == _chosen) card.State = State.Selected;
            else if (choice.Slots[_slot] is { } why && why != EquipmentErrorCodes.WornByOther && why != EquipmentErrorCodes.AlreadyThere) card.Tint = "off";
            return card;
        }

        protected override IEnumerable<Element> Over()
        {
            if (!(_found.FirstOrDefault(c => c.Item.Item.Id == _chosen) is { } choice)) yield break;
            yield return Make.Part("Chosen", "panel", "bottom", 16, 1610, 1048, 260);
            yield return Make.Text("Chosen/Name", "bottom", 44, 1622, 620, 50, Things.Name(Desk.Words, choice.Item.Item.Item), "label");
            yield return Make.Text("Chosen/Stars", "bottom", 700, 1622, 336, 50, Desk.Words.Text(TextIds.Stars, ("stars", choice.Item.Stars)), "small", "right");
            yield return Make.Text("Chosen/Words", "bottom", 44, 1676, 992, 84, ItemCards.Ability(Desk, choice.Item), "small", "left", true);
            // Of the whole unit, so that what goes off is counted too.
            var after = _preview?.Step?.Unit;
            var values = new[] { (Units.TextIds.Hp, UnitPage.Sum(_now!.Unit, n => n.Hp), UnitPage.Sum(after, n => n.Hp)), (Units.TextIds.Atk, UnitPage.Sum(_now.Unit, n => n.Atk), UnitPage.Sum(after, n => n.Atk)), (Units.TextIds.Def, UnitPage.Sum(_now.Unit, n => n.Def), UnitPage.Sum(after, n => n.Def)) };
            for (var i = 0; i < values.Length; i++)
            {
                var ((name, now, then), x) = (values[i], 44 + 336 * i);
                yield return Make.Text("Change/" + i + "/Name", "bottom", x, 1790, 80, 50, Desk.Words.Text(name), UnitPage.ValueRoles[i]);
                yield return Make.Text("Change/" + i, "bottom", x + 80, 1790, 90, 50, "+" + Written.Number(now), "number", "right");
                yield return Make.Text("Change/" + i + "/Then", "bottom", x + 190, 1790, 120, 50, after == null || then == now ? null : "+" + Written.Number(then), then > now ? "gain" : "low");
            }
        }

        protected override void Chosen(int index)
        {
            var choice = _found[index];
            var item = choice.Item.Item;
            if (choice.Slots[_slot] is { } why && why != EquipmentErrorCodes.WornByOther && why != EquipmentErrorCodes.AlreadyThere)
            {
                Desk.Open(new MessagePopUp(Things.Name(Desk.Words, item.Item), Refusals.Long(Desk, why), Desk.Words.Text(Units.TextIds.Shut)));
                return;
            }
            _chosen = item.Id;
            _preview = null; // that of another one does not count
            _asked++;
            Show();
            Desk.Load(this);
        }

        public override void Tapped(string id)
        {
            if (id == MenuFrame.Main && Why is { } why) Desk.Open(new MessagePopUp(Title!, why, Desk.Words.Text(Units.TextIds.Shut)));
            else if (id == MenuFrame.Main) Put();
            else base.Tapped(id);
        }

        /// <summary>Why the main button is dull. Null: it is not, or the server has not answered yet.</summary>
        private string? Why => !Ready ? null
            : _chosen == 0 ? Desk.Words.Text(_found.Length == 0 ? TextIds.NoItems : TextIds.ItemFirst)
            : _preview?.Refused is { } code && code != EquipmentErrorCodes.WornByOther ? Refusals.Long(Desk, code) : null;

        /// <summary>What it would do. The answer to an older question is not heard.</summary>
        private async Task AskAsync()
        {
            var asked = ++_asked;
            _preview = null;
            var preview = await Desk.Server.Service<IEquipmentService>().GetEquipPreview(Request());
            // Somebody else has it: what it would do then, so that the player sees who and says yes.
            if (preview.Refused == EquipmentErrorCodes.WornByOther) preview = await Desk.Server.Service<IEquipmentService>().GetEquipPreview(Request(true));
            if (asked != _asked) return;
            _preview = preview;
            Show();
        }

        private EquipRequest Request(bool take = false) => Wearing.Request(_unit, _slot, _chosen == Worn?.Item.Id ? 0 : _chosen, take);

        private void Put()
        {
            if (!MainReady || !(_preview is { Refused: null } preview)) return;
            var other = preview.Step?.TakenFrom?.UnitId;
            if (other == null)
            {
                Send(Request(), preview);
                return;
            }
            var name = Desk.Player.Unit(other.Value) is { } unit ? UnitCards.Name(Desk, unit) : "";
            var request = Request(true);
            Desk.Open(new MessagePopUp(Title!, Desk.Words.Text(TextIds.TakeAsk, ("name", name)), Desk.Words.Text(Units.TextIds.Shut), Desk.Words.Text(Units.TextIds.Yes), () => Send(request, preview)));
        }

        private void Send(EquipRequest request, EquipPreview preview)
        {
            var from = _now!.Choices.FirstOrDefault(c => c.Item.Item.Id == request.ItemId)?.Item.Item;
            var (unit, slot) = (from?.WornBy ?? 0, from?.Slot ?? 0);
            _ = SendAsync();

            async Task SendAsync()
            {
                var done = await Wearing.SendAsync(Desk, request, preview.Seen, step =>
                {
                    if (unit != 0) _took(unit, slot, request.ItemId);
                    if (Stands) Desk.Back();
                });
                if (done) return;
                (_now, _preview) = (null, null); // how it is now
                Show();
                Desk.Load(this);
            }
        }
    }
}
