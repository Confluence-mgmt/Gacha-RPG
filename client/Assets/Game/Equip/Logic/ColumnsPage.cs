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
    /// <summary>
    /// What four units wear, in the four columns that the fight has them in. Every change is with the server at once; Reset puts back what was
    /// worn when the page opened. Desk.Go(UnitPlaces.Columns, number of the team).
    /// </summary>
    public sealed class ColumnsPage : MenuPage
    {
        private const int Slots = 3;

        /// <summary>Everything that was somewhere else when the page opened: which unit, which slot, which item. 0: nothing.</summary>
        private readonly Dictionary<(long Unit, int Slot), long> _before = new Dictionary<(long, int), long>();
        private readonly Dictionary<long, UnitSlotsLook> _worn = new Dictionary<long, UnitSlotsLook>();
        private readonly Dictionary<long, StatsInfo> _stats = new Dictionary<long, StatsInfo>();
        private bool _works, _gone;
        private int _asked;

        public override string? Title => Desk.Words.Text(TextIds.Title);
        public override MenuFoot Foot => MenuFoot.Dark;
        public override Way Way => Way.Fade;
        public override bool HasBack => false;

        private int Number => With is int number ? number : 1;
        private UnitInfo?[] Team => UnitsPage.TeamOf(Desk, Number);

        public override async Task LoadAsync()
        {
            _gone = false;
            var asked = ++_asked;
            var team = Team.Where(u => u != null).Select(u => u!.Id).ToArray();
            var worn = team.Select(u => Desk.Server.Service<IEquipmentService>().GetUnitEquipment(new GetUnitEquipmentRequest { UnitId = u }).ResponseAsync).ToArray();
            var stats = team.Select(u => Desk.Server.Service<IGrowthService>().GetGrowth(new GetGrowthRequest { UnitId = u }).ResponseAsync).ToArray();
            await Task.WhenAll(worn.Cast<Task>().Concat(stats));
            if (asked != _asked) return;
            for (var i = 0; i < team.Length; i++)
            {
                _worn[team[i]] = worn[i].Result.Unit;
                _stats[team[i]] = stats[i].Result.Stats;
                for (var slot = 0; slot < worn[i].Result.Unit.Slots.Length; slot++) Remember(team[i], slot, worn[i].Result.Unit.Slots[slot].Item?.Item.Id ?? 0);
            }
            Show();
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Text("Team", "top", 760, 420, 300, 44, words.Text(Units.TextIds.Team, ("number", Number)), "label", "right");
            var team = Team;
            for (var i = 0; i < team.Length; i++)
            {
                var x = 11 + 267 * i;
                if (!(team[i] is { } unit))
                {
                    if (Desk.Player.Loaded) yield return Make.Part("Free/" + i, "panel", "top", x, 509, 257, 1021, e => (e.Text, e.State) = (words.Text(Units.TextIds.Free), State.Normal));
                    continue;
                }
                yield return UnitsPage.Member(Desk, "Member/" + i, unit, i == 0, 509, 351, null);
                yield return Make.Part("Column/" + i, "panel", "top", x, 870, 257, 672);
                _worn.TryGetValue(unit.Id, out var worn);
                _stats.TryGetValue(unit.Id, out var stats);
                var rows = new[]
                {
                    (Units.TextIds.Hp, stats?.Hp, UnitPage.Sum(worn, n => n.Hp)), (Units.TextIds.Atk, stats?.Atk, UnitPage.Sum(worn, n => n.Atk)), (Units.TextIds.Def, stats?.Def, UnitPage.Sum(worn, n => n.Def)),
                };
                for (var row = 0; row < rows.Length; row++)
                {
                    var ((name, value, more), y) = (rows[row], 974 + 40 * row);
                    var id = "Value/" + i + "/" + row;
                    yield return Make.Text(id + "/Name", "top", x + 12, y, 60, 40, words.Text(name), "small");
                    yield return Make.Text(id, "top", x + 66, y, 104, 40, value is { } v ? Written.Number(v) : null, "number", "right");
                    yield return Make.Text(id + "/Worn", "top", x + 176, y, 76, 40, more > 0 ? "+" + Written.Number(more) : null, "gain");
                }
                for (var slot = 0; slot < Slots; slot++)
                {
                    var at = Make.Part("Slot/" + i + "/" + slot, "item-card", "top", x + 9, 1101 + 144 * slot, 239, 139);
                    if (worn == null) at.State = State.Loading;
                    else if (slot >= worn.Slots.Length) continue;
                    else if (worn.Slots[slot].Item is { } item)
                    {
                        var card = ItemCards.Small(Desk, item.Item);
                        (at.Icon, at.Tint, at.Text, at.Count, at.On) = (card.Icon, card.Tint, Things.Name(words, item.Item.Item), card.Count, card.On);
                    }
                    else
                    {
                        var free = worn.Slots[slot];
                        (at.Part, at.Icon, at.Tint) = ("icon-button", UnitPage.ItemIcon(free.Type), ItemCards.Word(free.Type));
                        at.Text = words.Text(TextIds.UpTo, ("stars", free.Stars));
                    }
                    yield return at;
                }
            }
            yield return Make.Part("Auto", "second-button", "bottom", 16, 1826, 300, 118, e => (e.Text, e.State) = (words.Text(TextIds.Auto), _works ? State.Loading : State.Normal));
            yield return Make.Part("Finish", "main-button", "bottom", 349, 1812, 382, 132, e => e.Text = words.Text(TextIds.Finish));
            yield return Make.Part("Reset", "second-button", "bottom", 764, 1826, 300, 118, e =>
            {
                e.Text = words.Text(TextIds.Reset);
                if (!Changed().Any()) e.Tint = "off";
            });
        }

        public override void Tapped(string id)
        {
            var step = id.Split('/');
            if (step[0] == "Finish")
            {
                Desk.Back();
                return;
            }
            if (_works) return;
            switch (step[0])
            {
                case "Member":
                    if (Team[int.Parse(step[1])] is { } who) Desk.Go(new UnitPage(who.Id, Team.Where(u => u != null).Select(u => u!.Id).ToArray()));
                    break;
                case "Slot":
                    if (Team[int.Parse(step[1])] is { } unit) Desk.Go(new WearPage(unit.Id, int.Parse(step[2]), Took));
                    break;
                case "Auto":
                    if (Desk.Player.Loaded) _ = WorkAsync(AutoAsync);
                    break;
                case "Reset":
                    if (!Changed().Any()) break;
                    Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.Reset), Desk.Words.Text(TextIds.ResetAsk), Desk.Words.Text(Units.TextIds.Shut), Desk.Words.Text(Units.TextIds.Yes), () => _ = WorkAsync(ResetAsync)));
                    break;
            }
        }

        /// <summary>What still runs ends after the call that is on its way.</summary>
        public override void Left() => _gone = true;

        private void Remember(long unit, int slot, long item)
        {
            if (!_before.ContainsKey((unit, slot))) _before.Add((unit, slot), item);
        }

        /// <summary>A unit that is not in this team may lose something to it. Reset gives that back too.</summary>
        private void Took(long unit, int slot, long item) => Remember(unit, slot, item);

        /// <summary>Slots in which something else is worn now.</summary>
        private IEnumerable<KeyValuePair<(long Unit, int Slot), long>> Changed() => _before.Where(b => Worn(b.Key.Unit, b.Key.Slot) != b.Value);

        private long Worn(long unit, int slot) => Desk.Player.Items.FirstOrDefault(i => i.WornBy == unit && i.Slot == slot)?.Id ?? 0;

        /// <summary>Several steps after each other, while the page stands there. What fails is told, and nothing is sent after it.</summary>
        private async Task WorkAsync(Func<Task> work)
        {
            if (_works || Desk.Busy) return;
            _works = true;
            Show();
            try { await work(); }
            catch (Grpc.Core.RpcException)
            {
                // A question got no answer. The load below asks again, and says why if there is still none.
            }
            finally
            {
                _works = false;
                if (!_gone) Show();
            }
            if (!_gone) Desk.Load(this);
        }

        /// <summary>
        /// Each unit gets the best that is free and that the server lets it wear, from its first slot on. Nothing is taken from another unit, and what
        /// is worn stays when it is as good.
        /// </summary>
        private async Task AutoAsync()
        {
            foreach (var unit in Team)
            {
                if (unit == null) continue;
                for (var slot = 0; slot < Slots; slot++)
                {
                    // What is free, and what goes with what else is worn, is another thing after each step.
                    var now = await Desk.Server.Service<IEquipmentService>().GetUnitEquipment(new GetUnitEquipmentRequest { UnitId = unit.Id });
                    if (_gone) return;
                    if (slot >= now.Unit.Slots.Length) break;
                    var best = now.Choices.Where(c => c.Slots[slot] == null).Select(c => c.Item).OrderByDescending(Worth).ThenBy(i => i.Item.Id).FirstOrDefault();
                    if (best == null || now.Unit.Slots[slot].Item is { } has && Worth(has).CompareTo(Worth(best)) >= 0) continue;
                    if (!await PutAsync(unit.Id, slot, best.Item.Id, false)) return;
                }
            }
        }

        private static (int, int, int) Worth(ItemLook item) => (item.Stars, item.Item.Level, item.Item.Breaks);

        private async Task ResetAsync()
        {
            var changed = Changed().ToArray();
            // First everything off that was not there, so that nothing stands in the way of another.
            foreach (var (at, item) in changed.Select(c => (c.Key, c.Value)))
                if (Worn(at.Unit, at.Slot) != 0 && !await PutAsync(at.Unit, at.Slot, 0, false)) return;
            foreach (var (at, item) in changed.Select(c => (c.Key, c.Value)))
                if (item != 0 && Worn(at.Unit, at.Slot) != item && !await PutAsync(at.Unit, at.Slot, item, false)) return;
        }

        /// <summary>False: stop here. A step that the server does not take was told.</summary>
        private async Task<bool> PutAsync(long unit, int slot, long item, bool take)
        {
            var request = Wearing.Request(unit, slot, item, take);
            var preview = await Desk.Server.Service<IEquipmentService>().GetEquipPreview(request);
            if (_gone) return false;
            if (preview.Refused is { } code)
            {
                Desk.Say(code);
                return false;
            }
            return await Wearing.SendAsync(Desk, request, preview.Seen, step =>
            {
                _worn[step.Unit.UnitId] = step.Unit;
                Show();
            }, true) && !_gone;
        }
    }
}
