using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.MenuPages;
using Game.Net;
using Game.Quests;
using Game.RoomScreens;
using Game.Sim;
using Game.UiKit;
using Game.Units;
using Element = Game.UiKit.Element;

namespace Game.ArenaScreens
{
    /// <summary>Before the fight: the team of the opponent above, the own one below, and the button that takes a try.</summary>
    public sealed class ArenaTeamPage : MenuPage
    {
        private readonly ArenaOpponent _against;
        private long[]? _team;
        private string? _config;

        public ArenaTeamPage(ArenaOpponent against) => _against = against;

        public override string? Title => Desk.Words.Text(TextIds.TeamTitle);
        public override string? Main => Desk.Words.Text(TextIds.Fight);
        public override bool MainReady => _config != null && Team().Length > 0;

        /// <summary>Back to the list, which is asked for anew there.</summary>
        private NameReport? Report => ArenaPlaces.ReportOf(Desk, _against, _against.Id, () =>
        {
            if (Stands) Desk.Back();
        });

        /// <summary>The one that was chosen, without units that are gone since. At first the team of the quests.</summary>
        private long[] Team()
        {
            var chosen = (_team ?? Array.Empty<long>()).Where(id => Desk.Player.Unit(id) != null).ToArray();
            return chosen.Length > 0 ? chosen : RoomPlaces.Team(Desk, ArenaPlaces.TeamSize(Desk));
        }

        /// <summary>The server plays the fight with this one, and the app has to have the same.</summary>
        public override async Task LoadAsync()
        {
            var version = await Desk.Server.Service<IPlayerService>().GetConfigVersion();
            _config = version.ContentHash;
            Show();
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            // With a button beside it the plate is as wide as the own one below.
            var wide = Report == null ? 800 : 590;
            var power = words.Text(TextIds.Power, ("power", Written.Number(_against.Power)));
            yield return Make.Part("Theirs/Name", "name-plate", "top", 140, 496, wide, 84, e => (e.Text, e.Role, e.Tint) = (ArenaPlaces.NameOf(Desk, _against), ArenaPlaces.RoleOf(Desk, _against, "title", wide - 12), "danger"));
            if (Report != null) yield return Make.Part(NameReport.Button, "second-button", "top", 746, 484, 316, 108, e => e.Text = words.Text(MenuPages.TextIds.ReportPlayer));
            yield return Make.Text("Theirs/Power", "top", 140, 586, wide, 52, Report == null ? power : PlayerNames.Line(words, power, _against.Name, _against.Tag), "number", "center");
            foreach (var e in ArenaPlaces.Team(Desk, "Theirs", _against.Units, 644, still: true)) yield return e;
            yield return Make.Text("Versus", "top", 340, 1012, 400, 72, words.Text(TextIds.Versus), "title", "center");
            yield return Make.Part("Mine/Name", "name-plate", "top", 140, 1090, 590, 84, e => (e.Text, e.Role) = (words.Text(TextIds.Team), "title"));
            var team = Team().Select(id => Desk.Player.Unit(id)!).ToArray();
            foreach (var e in ArenaPlaces.Team(Desk, "Mine", team.Select(u => u.Unit).ToArray(), 1184, i => words.Text(Quests.TextIds.UnitLevel, ("level", team[i].Level)))) yield return e;
            yield return Make.Part("Change", "second-button", "top", 746, 1064, 316, 108, e => (e.Icon, e.Text) = ("units", words.Text(TextIds.Change)));
            yield return Make.Part("Auto", "tick-box", "over", 826, 1892, 132, 132, e => (e.Text, e.On) = (words.Text(TextIds.Auto), QuestPlaces.ChoiceOf(Desk).Auto));
        }

        /// <summary>The list is another one since a refusal brought it, and this opponent is not in it.</summary>
        public override void Tick(float milliseconds)
        {
            if (Desk.PopUp == null && !Desk.Busy && ArenaPlaces.Info is { } info && info.Opponents.All(o => o.Id != _against.Id)) Desk.Back();
        }

        public override void Tapped(string id)
        {
            if (id == MenuFrame.Main) Begin();
            else if (id == NameReport.Button) Report?.Ask();
            else if (id == "Auto")
            {
                QuestPlaces.ChoiceOf(Desk).Auto ^= true;
                Show();
            }
            else if ((id == "Change" || id.StartsWith("Mine/", StringComparison.Ordinal)) && Desk.Player.Loaded)
                ArenaPlaces.Choose(Desk, Team(), units =>
                {
                    _team = units;
                    Show();
                });
        }

        private void Begin()
        {
            if (!Desk.Player.Loaded) return;
            if (_config == null)
            {
                Desk.Load(this); // the question failed, or the config is another one by now
                return;
            }
            var team = Team();
            if (team.Length == 0) return;
            var request = new StartArenaRequest
            {
                RequestId = Guid.NewGuid(),
                OpponentId = _against.Id,
                Units = team,
                Auto = QuestPlaces.ChoiceOf(Desk).Auto ? Array.Empty<BattleAuto?>() : team.Select(_ => (BattleAuto?)Off()).ToArray(),
                ConfigHash = _config,
                SimVersion = SimInfo.Version,
            };
            _ = Desk.ChangeAsync(request, (s, r) => s.Service<IArenaService>().StartArena(r), info =>
            {
                if (Stands) ArenaFights.Enter(Desk, info, Desk.Now.ToUnixTimeMilliseconds() + info.FinishWithinMs, false); // else it stays open, and the Arena says so
                if (info.Now != null) ArenaPlaces.Take(info.Now);
            }, refusal =>
            {
                if (ServerFaults.CodeOf(refusal) == BattleErrorCodes.OtherConfig) _config = null;
                return ArenaPlaces.Refused(refusal);
            });
        }

        /// <summary>Nothing happens by itself, as in the quests without the tick.</summary>
        private static BattleAuto Off() => new BattleAuto { Modes = Enum.GetValues(typeof(AutoSlot)).Cast<AutoSlot>().Select(_ => (int)AutoMode.Off).ToArray() };
    }
}
