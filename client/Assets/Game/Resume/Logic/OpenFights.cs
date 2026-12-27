using System;
using System.Threading.Tasks;
using Game.App;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Contracts;
using Game.Menu;
using Game.Quests;

namespace Game.Resume
{
    /// <summary>What this phone knows about the fight that the server has open: keeps its taps while it runs, and brings it back to where it stood.</summary>
    public sealed class OpenFights
    {
        private readonly SavedFights _files;
        private readonly string _appVersion;
        private readonly Func<Func<Ready?>, Task<Ready?>> _aside;
        private Ready? _ready;

        /// <param name="aside">For tests. Null: catching up runs beside the game, on another thread.</param>
        public OpenFights(SavedFights files, string appVersion, Func<Func<Ready?>, Task<Ready?>>? aside = null) => (_files, _appVersion, _aside) = (files, appVersion, aside ?? Task.Run);

        /// <summary>A fight that has caught up and goes on from its file.</summary>
        public sealed class Ready
        {
            internal Ready(Fight fight, SavedFight saved, Tally tally) => (Fight, Saved, Tally) = (fight, saved, tally);
            internal Fight Fight { get; }
            internal SavedFight Saved { get; }
            internal Tally Tally { get; }
        }

        /// <summary>For QuestFight.GoOn.</summary>
        /// <param name="order">Null: this app has other numbers than the server.</param>
        public async Task<(FightOrder? Order, MenuPopUp? Instead)> GoOnAsync(MenuDesk desk, BattleInfo battle, FightOrder? order)
        {
            _ready = null;
            var name = new FightName(SignIn.Player, battle, _appVersion);
            var config = desk.Config;
            bool isKept = false, isBusy = false;
            Ready? ready = null;
            if (order != null)
                ready = await _aside(() =>
                {
                    isKept = _files.TryRead(name, out var saved, out isBusy);
                    if (saved == null) return null;
                    try
                    {
                        var fight = order.Start(config);
                        return CatchUp.Play(fight, saved) is { } tally ? new Ready(fight, saved, tally) : null;
                    }
                    catch (Exception e) // taps that nobody can tap
                    {
                        _files.Report(e);
                        return null;
                    }
                });
            // Nothing here: it never began on this phone, as when the answer to its start was lost.
            if (order != null && !isKept) return (order, null);
            if (isBusy) return (null, NotYet(desk));
            if (ready == null) return (null, Stuck(desk, battle));
            _ready = ready;
            return (new FightOrder(order!.Stage, order.Party, order.Seed, ready.Fight), null);
        }

        /// <summary>The fight stands on the screen. Null: it is not the server's, such as the test fight, and nobody keeps it.</summary>
        public FightRecorder? Began(FightOrder? order, Fight fight)
        {
            if (order == null || !(QuestFight.Now is { } battle) || battle.Stage != order.Stage || battle.Seed != order.Seed) return null;
            return _files.Record(fight, new FightName(SignIn.Player, battle, _appVersion), _ready?.Fight == fight ? _ready!.Saved : null);
        }

        /// <summary>For BattleOverlayFeature.TallyOf. Null: the fight is at its start.</summary>
        public Tally? TallyOf(Fight fight) => _ready?.Fight == fight ? _ready!.Tally : null;

        /// <summary>For QuestFight.Over.</summary>
        public void Over(Guid token) => _files.Forget(SignIn.Player, token);

        /// <summary>Nothing is wrong with the fight, so there is no word of giving it up. Try again asks the server anew: its time may be over meanwhile.</summary>
        private static MessagePopUp NotYet(MenuDesk desk) => new MessagePopUp(desk.Words.Text(TextIds.BusyTitle), desk.Words.Text(TextIds.BusyBody),
            desk.Words.Text(Menu.TextIds.Close), desk.Words.Text(TextIds.TryAgain), () => desk.Open(new OpenBattlePopUp()));

        private static MessagePopUp Stuck(MenuDesk desk, BattleInfo battle) => new MessagePopUp(
            desk.Words.Text(TextIds.Title), desk.Words.Text(battle.CostBack > 0 ? TextIds.BodyBack : TextIds.Body, ("stage", Stages.Name(desk, battle.Stage)), ("energy", battle.CostBack)),
            desk.Words.Text(Menu.TextIds.Close), desk.Words.Text(Quests.TextIds.GiveUp), () => QuestFight.GiveUp(desk, battle));
    }
}
