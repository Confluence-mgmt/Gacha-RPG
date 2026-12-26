using System;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;

namespace Game.Equip
{
    /// <summary>Puts one item into one slot, as the server wants it: first the preview, then the step with its mark.</summary>
    public static class Wearing
    {
        public static EquipRequest Request(long unit, int slot, long item, bool take) => new EquipRequest { RequestId = Guid.NewGuid(), UnitId = unit, Slot = slot, ItemId = item, TakeFromOther = take };

        /// <summary>False: it did not happen. Why is told only when tell is true, and always when there was no answer.</summary>
        public static async Task<bool> SendAsync(MenuDesk desk, EquipRequest request, string seen, Action<EquipStep> done, bool tell)
        {
            var worn = false;
            request.Seen = seen;
            await desk.ChangeAsync(request, (s, r) => s.Service<IEquipmentService>().Equip(r), step =>
            {
                worn = true;
                foreach (var moved in step.Moved) desk.Player.Take(moved.Item);
                done(step);
            }, _ => !tell);
            return worn;
        }
    }
}
