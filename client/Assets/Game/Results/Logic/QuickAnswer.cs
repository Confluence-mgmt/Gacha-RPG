using System;
using System.Linq;
using System.Threading.Tasks;
using Game.BattleOverlay;
using Game.Contracts;
using Game.Menu;
using Game.Net;

namespace Game.Results
{
    /// <summary>
    /// A victory is told to the server right after the last blow, and not only when the menus are back: so the fight can show what he gave while the party still stands there (T-219). It is the very
    /// request that ResultPage would send, with the same id, and that page takes this answer. What goes wrong here is no fault: then the page asks, as it always did.
    /// </summary>
    public static class QuickAnswer
    {
        private static Guid _id;
        private static Task<FinishBattleReply>? _answer;

        /// <summary>The connection of this phone. ResultsFeature sets it, a test its own. Null: nothing is asked early.</summary>
        public static Func<GameConnection>? Server { get; set; }

        /// <param name="given">Hears of what the server gave, and of nothing else. In the thread that asked.</param>
        public static async Task AskAsync(FightResult fight, Action<LootGiven> given)
        {
            if (Server == null) return;
            try
            {
                var answer = Send(Server(), fight.End);
                (_id, _answer) = (fight.End.RequestId, answer);
                var reply = await answer;
                if (reply.Result == BattleResult.Won) given(Of(reply));
            }
            catch (Exception) { } // no line, no session, a refusal: ResultPage meets the same and says so
        }

        /// <summary>The answer to this request, there or on its way. Null: it was not asked, or that went wrong.</summary>
        public static Task<FinishBattleReply>? To(Guid request) => _id == request && _answer is { IsFaulted: false, IsCanceled: false } ? _answer : null;

        /// <summary>The account is gone.</summary>
        public static void Forget() => (_id, _answer) = (default, null);

        /// <summary>
        /// Each unit, piece and pile of material is a chest, as on the page of the drops. Gold and crystals are all that came, also those of the goals. A copy that the player lets the game sell
        /// (ruling R61) came as gold and not as a piece: so it is no chest, and its gold counts. What waits in the mail is not his yet.
        /// </summary>
        public static LootGiven Of(FinishBattleReply reply)
        {
            long Sum(string id) => reply.Received.Lines.Where(l => l.As == ReceivedAs.Goods && l.Id == id).Sum(l => l.Count);
            bool IsSold(DropThing t) => t.Kind == DropKind.Equipment && reply.Sold != null && reply.Sold.Items.Any(s => s.Item == t.Id); // all of its kind, or none
            var chests = reply.Loot == null ? 0 : reply.Loot.Own.Concat(reply.Loot.Luck).Count(t => t.Kind != DropKind.Nothing && t.Kind != DropKind.Currency && !IsSold(t));
            return new LootGiven(chests, Sum("crystals"), Sum(PlayerStore.Gold) + (reply.Sold?.Gold ?? 0));
        }

        private static async Task<FinishBattleReply> Send(GameConnection server, FinishBattleRequest request) => await server.Service<IBattleService>().FinishBattle(request);
    }
}
