using System;
using System.Collections.Generic;
using System.Linq;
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

        /// <summary>
        /// The server decided about this very request and said no, so nothing was pulled and nothing paid. Only these prove it. Anything
        /// else can also come from the phone itself, from a server that broke, or from a switch, which stands before the answers it remembers.
        /// </summary>
        private static readonly HashSet<string> Final = new HashSet<string>
        {
            SummonErrorCodes.BannerChanged, SummonErrorCodes.CountersMoved, SummonErrorCodes.BannerClosed, ErrorCodes.NotFound, WalletErrorCodes.NotEnough,
            PrivacyErrorCodes.Closed, PrivacyErrorCodes.NotForThisAccount, PrivacyErrorCodes.CountryClosed, PrivacyErrorCodes.AccountLeaves,
        };

        public static bool NeverHappened(RpcException e) => ServerFaults.Of(e) == ServerFault.Refused && ServerFaults.CodeOf(e) is { } code && Final.Contains(code);

        /// <summary>
        /// page: the one that asks. When the player has left it, nothing opens any more. True: something else is in front, or there is one
        /// more to see, so ask again when nothing is in front.
        /// </summary>
        public static async Task<bool> ShowAsync(MenuPage page, MenuDesk desk, PullMemory memory)
        {
            foreach (var kept in memory.Of(Player))
            {
                if (!desk.Stands(page)) return false;
                if (Hidden(desk)) return true;
                var age = desk.Now - DateTimeOffset.FromUnixTimeMilliseconds(kept.AtMs);
                if (age >= PullMemory.Longest)
                {
                    memory.Forget(kept.Request.RequestId);
                    continue;
                }
                var server = desk.Server.Service<ISummonService>();
                BannerInfo? info = null;
                try { info = (await server.GetBanner(new GetBannerRequest { BannerId = kept.Request.BannerId })).Info; }
                catch (RpcException e)
                {
                    // A banner that is gone takes no new pull, and still knows the answers it gave.
                    if (!NeverHappened(e)) return false;
                }
                if (!desk.Stands(page)) return false;
                if (Hidden(desk)) return true;
                var rests = info != null && info.Counters.Pulls == kept.Request.SeenPulls;
                var news = memory.LetRest(kept, rests);
                if (rests)
                {
                    // It never happened. The net code may still send it for a day, so till then it is remembered.
                    if (age >= PullMemory.MayStillArrive) memory.Forget(kept.Request.RequestId);
                    if (news) desk.Refresh(); // the sign at the tab goes
                    continue;
                }
                PullReply reply;
                try { reply = await server.Pull(kept.Request); }
                catch (RpcException e)
                {
                    // Refused: the counts moved by another pull, and this one never happened. The server refuses it for ever.
                    if (NeverHappened(e)) memory.Forget(kept.Request.RequestId);
                    continue;
                }
                if (!desk.Stands(page)) return false;
                if (!memory.Of(Player).Contains(kept)) continue; // the page may ask twice at the same time, and the other one was faster: he has seen it
                if (Hidden(desk) || !Open(desk, memory, kept, reply, info, null)) return true;
                return memory.Of(Player).Count > 1;
            }
            return false;
        }

        /// <summary>A bell would lie over what the player does now, or look like the answer to a pull that is on its way.</summary>
        private static bool Hidden(MenuDesk desk) => desk.PopUp != null || desk.Busy;

        /// <summary>From here on the player sees it. It is forgotten when all of it was seen. False: something is in front.</summary>
        public static bool Open(MenuDesk desk, PullMemory memory, KeptPull kept, PullReply reply, BannerInfo? info, Action? again)
        {
            var cards = RevealCard.Of(reply, desk.Player);
            if (cards.Length == 0)
            {
                memory.Forget(kept.Request.RequestId); // an answer without anything in it: there is nothing to see
                return true;
            }
            return desk.Open(new RevealPopUp(cards, info is { SureAt: > 0 } ? (reply.Counters.SinceBest, info.SureAt) : ((long, long)?)null, () =>
            {
                memory.Forget(kept.Request.RequestId);
                desk.Refresh(); // the sign at the tab goes
            }, again));
        }
    }
}
