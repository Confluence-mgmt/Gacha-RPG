using System;
using System.Linq;
using Game.App;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Contracts;
using Game.Menu;
using Game.Quests;
using Game.Sim;

namespace Game.Results
{
    /// <summary>From the last blow to the pages: takes the end of a fight that the server gave, and puts its result before everything else.</summary>
    public static class AfterTheFight
    {
        /// <summary>ResultsFeature sets one that lasts, a test its own.</summary>
        public static ResultKeeper Keeper
        {
            get => _keeper;
            set
            {
                _keeper = value;
                AccountPlaces.AddMemory("Results", () =>
                {
                    value.ForgetMemory();
                    QuickAnswer.Forget();
                });
            }
        }

        private static ResultKeeper _keeper = new ResultKeeper(null, _ => { });

        public static string AppVersion { get; set; } = "";

        /// <summary>
        /// For BattleOverlayFeature.Ended, in every phase after the last blow. A victory is kept at once, so that it is safe when somebody
        /// closes the app now. A defeat only when the results are due: until then the fight could still go on.
        /// </summary>
        /// <param name="given">Hears of what the server gave for a victory, if he answers while the party still stands there. Null: nobody wants to know.</param>
        /// <returns>False: this fight is not the server's, so there is nothing to show here.</returns>
        public static bool Ended(FightOrder order, Fight fight, Tally tally, EndPhase phase, Action<LootGiven>? given)
        {
            if (!(QuestFight.Now is { } battle) || battle.Stage != order.Stage || battle.Seed != order.Seed || !fight.IsOver) return false;
            var won = fight.State.Outcome == BattleOutcome.Victory;
            // The results are the last chance: a victory that is kept already stays as it is, with its id.
            if ((phase == EndPhase.Results || won && phase == EndPhase.Standing) && Keeper.Of(SignIn.Player)?.End.Token != battle.Token)
            {
                var end = Of(battle, fight, tally, won);
                Keeper.Keep(end); // first of all: whatever happens now, this win is safe
                // One of many has a page of its own right after this, which counts it and stops where there is no line.
                if (won && given != null && ByItself.Of(battle.Token) == null) _ = QuickAnswer.AskAsync(end, given);
            }
            return true;
        }

        /// <summary>For BattleOverlayFeature.Ended: the overlay over the fight counts what was given.</summary>
        public static bool Ended(FightOrder order, Overlay overlay, EndPhase phase) => Ended(order, overlay.Fight, overlay.Tally, phase, overlay.Give);

        /// <summary>The same where nobody shows what was given before the pages do.</summary>
        public static bool Ended(FightOrder order, Fight fight, Tally tally, EndPhase phase) => Ended(order, fight, tally, phase, null);

        /// <summary>For MenuPlaces.First. The page asks the server; a result that nobody saw comes back here after every start.</summary>
        public static MenuPage? First(MenuDesk desk)
        {
            var kept = Keeper.Of(SignIn.Player);
            var run = ByItself.Now;
            while (desk.Way.Now is AfterPage page && (kept != null || run != null || page.Over)) desk.Way.Pop();
            if (kept != null) return new ResultPage(kept);
            // The menus are here and no end of its fight is: he left it, or the app was closed. No other one begins by itself then.
            ByItself.Drop(run, Quests.TextIds.StopLeft);
            return ByItself.Now is { } over ? new SumPage(over) : null;
        }

        /// <summary>For QuestFight.Result.</summary>
        public static MenuPage? Waiting(Guid? token) => Keeper.Of(SignIn.Player) is { } kept && (token == null || kept.End.Token == token) ? new ResultPage(kept) : null;

        private static FightResult Of(BattleInfo battle, Fight fight, Tally tally, bool won) => new FightResult(SignIn.Player, battle.Stage, battle.Units.Select(u => u.Id).ToArray(), new FinishBattleRequest
        {
            RequestId = Guid.NewGuid(),
            Token = battle.Token,
            Taps = fight.Inputs.Select(i => new BattleTap { Tick = i.Tick, UnitSlot = i.UnitSlot, Action = (int)i.Action, Target = i.TargetSlot }).ToArray(),
            Won = won,
            Ticks = fight.State.Tick,
            EndHash = fight.Hash,
            // For the log of the server, and he takes no more than this.
            AppVersion = new string(AppVersion.Where(c => c < 128 && char.IsLetterOrDigit(c) || c == '.' || c == '+' || c == '-').Take(32).ToArray()),
        }, battle.Units.Select((u, place) => new UnitSums(u.Unit, Sums(tally, place))).ToArray(), QuestFight.UntilMs, battle.FinishWithinMs);

        /// <summary>Only to look at. A fault in there must not cost the win.</summary>
        private static long[] Sums(Tally tally, int place)
        {
            try { return Enumerable.Range(0, Tally.Counts).Select(c => tally.Of(place, (Count)c)).ToArray(); }
            catch (Exception) { return new long[Tally.Counts]; }
        }
    }
}
