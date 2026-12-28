using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Game.Quests;
using Game.UiKit;
using Grpc.Core;
using MagicOnion;

namespace Game.Results
{
    /// <summary>
    /// The same page when the fight is one of many that follow by themselves: what this one brought, how long it is until the next one, and Stop.
    /// It counts the fight, begins the next one once, and leads to the sum when something has ended it.
    /// </summary>
    public sealed partial class ResultPage
    {
        /// <summary>So long the page stands before the next fight begins, and before the sum comes after a win that was the last.</summary>
        public const float StandMs = 4000, LastMs = 1600;

        /// <summary>The numbers run up quicker here.</summary>
        public const float ShortRunMs = 900;

        public const string Stop = "Stop";

        private readonly ByItselfRun? _run;
        private bool _begun;
        private float _stood;

        private float Long => _run == null ? RunMs : ShortRunMs;

        private IEnumerable<Element> Between(ByItselfRun run)
        {
            var words = Desk.Words;
            yield return Place(false);
            yield return Make.Part("Head", "name-plate", "top", 284, 400, 512, 84, e => (e.Text, e.Role, e.Tint) = (NumberOf(run, words), "title", "title"));
            foreach (var e in Strip("Stage", 520, 60, Stages.Name(Desk, Fight.Stage))) yield return e;
            if (IsWaiting)
            {
                foreach (var e in Waits()) yield return e;
                yield break;
            }
            if (!Won) yield break; // the sum comes at once and says why
            var share = Math.Min(1, _ran / Long);
            var gold = _reply!.Received.Lines.Where(l => l.As == ReceivedAs.Goods && l.Id == PlayerStore.Gold).Sum(l => l.Count);
            foreach (var e in Sum("Gold", 620, TextIds.Gold, gold, share)) yield return e;
            if (_reply.Rank is { } rank)
            {
                foreach (var e in Sum("Xp", 710, TextIds.Xp, rank.Gained, share)) yield return e;
                yield return Rank(rank, share, 804);
            }
            var drops = Drops(_reply).ToArray();
            foreach (var e in Strip("Drops", 930, 68, words.Text(TextIds.Drops), "section")) yield return e;
            if (drops.Length == 0) yield return Make.Text("Drops/None", "top", 90, 1040, 900, 60, words.Text(TextIds.DropsNone), "quiet", "center");
            foreach (var e in Tiles("Drop", 1022, 2, drops)) yield return e;
            yield return Make.Part("Band", "panel", "bottom", 10, 1800, 1060, 224);
            if (run.GoesOn) foreach (var e in Coming(run)) yield return e;
            else yield return Make.Text("Why", "bottom", 60, 1830, 960, 164, ByItself.Says(Desk, run), "number", "center", true);
            if (run.GoesOn) yield return Make.Part(Stop, "danger-button", "bottom", 330, 2072, 420, 130, e => e.Text = words.Text(TextIds.RunStop));
        }

        /// <summary>The clock that runs down, and where it goes then.</summary>
        private IEnumerable<Element> Coming(ByItselfRun run)
        {
            var words = Desk.Words;
            yield return Clock();
            yield return Make.Text("Coming", "bottom", 270, 1826, 500, 60, words.Text(TextIds.RunNext), "section");
            if (!_known || !(ByItself.After(Desk, run) is { } next) || !(Stages.Row(Desk, next) is { } stage)) yield break;
            var cost = Stages.Cost(Desk, stage);
            yield return Make.Text("Coming/Stage", "bottom", 270, 1890, 760, 52, Stages.Name(Desk, next), "body");
            yield return Make.Text("Coming/Energy", "bottom", 270, 1946, 760, 48, cost == 0 ? words.Text(TextIds.RunFree) : words.Text(TextIds.RunEnergy, ("energy", cost)), "label");
        }

        private Element Clock() => Make.Part("Clock", "progress-ring", "bottom", 50, 1822, 180, 180, e =>
        {
            var left = Math.Max(0, StandMs - _stood);
            (e.Value, e.Text) = (left / StandMs, ((int)Math.Ceiling(left / 1000)).ToString(System.Globalization.CultureInfo.InvariantCulture));
        });

        internal static string NumberOf(ByItselfRun run, Game.Strings.StringTable words) =>
            words.Text(run.Most > 0 ? TextIds.RunNumberOf : TextIds.RunNumber, ("number", run.Number), ("count", run.Most));

        /// <summary>The same things together. Gold has a row of its own.</summary>
        private static IEnumerable<KeyValuePair<string, long>> Drops(FinishBattleReply reply) => reply.Loot == null ? Array.Empty<KeyValuePair<string, long>>()
            : reply.Loot.Own.Concat(reply.Loot.Luck).Where(t => t.Kind != DropKind.Nothing && t.Id != PlayerStore.Gold).GroupBy(t => t.Id).Select(g => new KeyValuePair<string, long>(g.Key, g.Sum(t => (long)t.Count)));

        private UnaryResult<FinishBattleReply> AskBetween(ByItselfRun run, GameConnection server, FinishBattleRequest request)
        {
            return Asked();

            async UnaryResult<FinishBattleReply> Asked()
            {
                try { return await server.Service<IBattleService>().FinishBattle(request); }
                catch (RpcException)
                {
                    // Whatever comes of a later try, and that one is a tap: fights without a line are not begun by themselves.
                    ByItself.Stop(run, Quests.TextIds.StopNoLine);
                    throw;
                }
            }
        }

        /// <summary>Everything about the player is new now: does it go on?</summary>
        private void Decide()
        {
            if (_run is { GoesOn: true } run && Won && ByItself.WhyStop(Desk, run) is { } stop) ByItself.Stop(run, stop.Why, stop.Count, stop.What);
        }

        /// <summary>With every picture, after the answer. Nothing goes on under a window or while something is on its way.</summary>
        private void Follow(ByItselfRun run, float milliseconds)
        {
            if (!Stands || Desk.Busy || Desk.PopUp != null) return;
            _stood += milliseconds;
            if (_begun) ByItself.Stop(run, Quests.TextIds.StopNotBegun); // the start is over and no fight came
            if (!run.GoesOn)
            {
                if (!_begun && Won && _stood < LastMs) return;
                Desk.Way.Pop(); // nothing leads back here
                Desk.Go(new SumPage(run, Fight));
            }
            else if (!_known) _stood = 0;
            else if (_stood < StandMs) Change(Clock());
            else BeginNext(run);
        }

        /// <summary>Once for this page, whatever comes of it.</summary>
        private void BeginNext(ByItselfRun run)
        {
            _begun = true;
            var next = ByItself.After(Desk, run);
            if (run.Team.Any(u => Desk.Player.Unit(u) == null)) ByItself.Stop(run, Quests.TextIds.StopTeamGone);
            else if (next == null || Config == null || QuestPlaces.IsShut(Desk, next)) ByItself.Stop(run, Quests.TextIds.StopNotBegun);
            else
            {
                AfterTheFight.Keeper.Forget(Fight); // it is counted
                QuestFight.Start(Desk, next, run.Team, true, Config, () => Config = null, run);
            }
        }

        private void TappedBetween(ByItselfRun run, string id)
        {
            if (id == Stop && run.GoesOn)
            {
                ByItself.Stop(run, Quests.TextIds.StopTapped);
                Show();
            }
            else TellOf(id, "Drop", _reply == null ? Array.Empty<KeyValuePair<string, long>>() : Drops(_reply).ToArray());
        }
    }
}
