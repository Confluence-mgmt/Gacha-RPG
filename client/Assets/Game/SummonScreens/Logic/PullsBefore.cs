using System;
using System.Threading.Tasks;
using Game.App;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Grpc.Core;

namespace Game.SummonScreens
{
    /// <summary>
    /// A pull whose answer never came, or whose reveal the app did not live to show, is shown when the player is at the bell again:
    /// the same one, for the same crystals. Nothing here can begin a new pull. A quiet matter: whatever goes wrong, it is tried
    /// again the next time.
    /// </summary>
    internal static class PullsBefore
    {
        public static Guid Player => SignIn.IsIn ? SignIn.Player : Guid.Empty;

        /// <summary>The server said no to this very request, and always will. What is switched off or broke can still have an answer.</summary>
        public static bool NeverHappened(RpcException e) =>
            ServerFaults.Of(e) == ServerFault.Refused && SwitchedOff.Of(e) == null && ServerFaults.CodeOf(e) != ErrorCodes.Internal;

        public static async Task ShowAsync(MenuDesk desk, PullMemory memory)
        {
            foreach (var kept in memory.Of(Player))
            {
                if (desk.PopUp != null || desk.Busy) return; // it is being shown, or the next one is on its way
                var age = desk.Now - DateTimeOffset.FromUnixTimeMilliseconds(kept.AtMs);
                if (age >= PullMemory.Longest)
                {
                    memory.Forget(kept.Request.RequestId);
                    continue;
                }
                var server = desk.Server.Service<ISummonService>();
                BannerInfo? info = null;
                try
                {
                    info = (await server.GetBanner(new GetBannerRequest { BannerId = kept.Request.BannerId })).Info;
                    if (info.Counters.Pulls == kept.Request.SeenPulls)
                    {
                        // It never happened. The net code may still send it for a day, so till then it is remembered.
                        if (age >= PullMemory.MayStillArrive) memory.Forget(kept.Request.RequestId);
                        continue;
                    }
                }
                catch (RpcException e)
                {
                    // A banner that is gone takes no new pull, and still knows the answers it gave.
                    if (ServerFaults.Of(e) != ServerFault.Refused || SwitchedOff.Of(e) != null) return;
                }
                PullReply reply;
                try { reply = await server.Pull(kept.Request); }
                catch (RpcException e)
                {
                    // Refused: the counts moved by another pull, and this one never happened. The server refuses it for ever.
                    if (NeverHappened(e)) memory.Forget(kept.Request.RequestId);
                    continue;
                }
                if (Open(desk, memory, kept, reply, info, null)) return;
            }
        }

        /// <summary>From here on the player sees it. It is forgotten when all of it was seen.</summary>
        public static bool Open(MenuDesk desk, PullMemory memory, KeptPull kept, PullReply reply, BannerInfo? info, Action? again)
        {
            var cards = RevealCard.Of(reply, desk.Player);
            if (cards.Length == 0) return false;
            return desk.Open(new RevealPopUp(cards, info is { SureAt: > 0 } ? (reply.Counters.SinceBest, info.SureAt) : ((long, long)?)null, () =>
            {
                memory.Forget(kept.Request.RequestId);
                desk.Refresh(); // the sign at the tab goes
            }, again));
        }
    }
}
