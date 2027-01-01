using System;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Grpc.Core;
using MagicOnion;

namespace Game.Equip
{
    /// <summary>Puts one item into one slot, as the server wants it: first the preview, then the step with its mark.</summary>
    public static class Wearing
    {
        public static EquipRequest Request(long unit, int slot, long item, bool take) => new EquipRequest { RequestId = Guid.NewGuid(), UnitId = unit, Slot = slot, ItemId = item, TakeFromOther = take };

        /// <summary>
        /// False: it did not happen, and why was told. Without an answer this waits as long as the player does: Retry sends the same step again,
        /// and whoever has more steps to make goes on after it.
        /// </summary>
        /// <param name="lost">Nobody can say any more what became of it. Called before this is false.</param>
        public static async Task<bool> SendAsync(MenuDesk desk, EquipRequest request, string seen, Action<EquipStep> done, Action? lost = null)
        {
            var (worn, sent) = (new TaskCompletionSource<bool>(), false);
            async UnaryResult<EquipStep> Call(GameConnection server, EquipRequest r)
            {
                sent = true;
                try { return await server.Service<IEquipmentService>().Equip(r); }
                catch (Exception e)
                {
                    if (e is RpcException gone && ServerFaults.CodeOf(gone) == ErrorCodes.RequestIdReused) lost?.Invoke();
                    if (!(e is RpcException fault && ServerFaults.Of(fault) == ServerFault.NoAnswer)) worn.TrySetResult(false);
                    throw;
                }
            }
            request.Seen = seen;
            await desk.ChangeAsync(request, Call, step =>
            {
                var whole = false;
                try
                {
                    foreach (var moved in step.Moved) desk.Player.Take(moved.Item);
                    done(step);
                    whole = true;
                }
                finally { worn.TrySetResult(whole); } // the desk tells what went wrong
            });
            // Not sent: something else is on its way just now.
            return sent && await worn.Task;
        }
    }
}
