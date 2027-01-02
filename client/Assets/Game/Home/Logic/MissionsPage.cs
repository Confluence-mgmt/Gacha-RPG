using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;
using GameConfig = Game.Config.GameConfig;
using MissionCount = Game.Config.MissionCount;

namespace Game.Home
{
    /// <summary>What to do and what it brings. A finished one is claimed here, the others have a button that leads to where they are done.</summary>
    public sealed class MissionsPage : MenuPage
    {
        private const string Row = "Mission/", GoTo = "Go/", ClaimOne = "Claim/";
        private readonly bool _starter;
        private bool _claimed;

        /// <param name="starter">Only those of a new player.</param>
        public MissionsPage(bool starter = false) => _starter = starter;

        /// <summary>There once for each account too, but nobody can do anything for them today: they stand among the missions alone. A test holds these to config/missions.json.</summary>
        public static readonly IReadOnlyList<string> DaysOfPlay = new[] { "first_return", "first_two_weeks", "first_four_weeks" };

        /// <summary>It stands on the page "Missions", and its reward waits.</summary>
        public static bool IsReadyHere(MissionInfo m) => !IsStep(m) && m.State == MissionProgress.Ready;

        /// <summary>One of the first steps: there once for each account, and done by doing something.</summary>
        private static bool IsStep(MissionInfo m) => m.Repeat == MissionRepeat.Once && !DaysOfPlay.Contains(m.Id);

        /// <summary>One of the first steps, and its reward still waits.</summary>
        public static bool IsStarter(MissionInfo m) => IsStep(m) && m.State != MissionProgress.Claimed;

        private static (string Hue, string Word, string Flag) KindOf(MissionInfo m) => m.Repeat switch
        {
            MissionRepeat.Daily => ("hue_quests", TextIds.MissionDaily, "button"),
            MissionRepeat.Weekly => ("hue_units", TextIds.MissionWeekly, "support"),
            _ => ("hue_equip", TextIds.MissionOnce, "heal"),
        };

        /// <summary>
        /// Each page shows its own (T-276): "Starter" the first steps, "Missions" those that come again and the days of play. Until then "Missions" had the steps too, and both looked the same. When the last step is
        /// claimed "Starter" is gone, and what was claimed there is kept here.
        /// </summary>
        private IEnumerable<MissionInfo> Shown => Desk.Player.Daily.Missions.Where(m => (m.State == MissionProgress.Claimed) == _claimed
            && (_starter ? IsStep(m) : !IsStep(m) || _claimed && !Desk.Player.Daily.Missions.Any(IsStarter)));

        public override string? Title => Desk.Words.Text(_starter ? TextIds.Starter : TextIds.Missions);

        /// <summary>Claims what is ready on this page, and nothing that stands on the other one.</summary>
        public override string? Main => !_claimed && Shown.Count(m => m.State == MissionProgress.Ready) > 0 ? Desk.Words.Text(TextIds.ClaimAll) : null;

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("Turn", "second-button", "top", 718, 375, 290, 104, e => (e.Text, e.Icon) = (words.Text(_claimed ? TextIds.ToOpen : TextIds.ToClaimed), _claimed ? "mission" : "tick"));
            yield return Make.Part("Today", "banner-card", "top", 8, 518, 1064, 300, e =>
            {
                (e.Form, e.Role, e.Text, e.Art) = ("place", "title", words.Text(_starter ? TextIds.StarterAbout : TextIds.MissionsToday), BannerArt.Missions);
                if (Desk.Player.Loaded && !_starter) e.Text2 = words.Text(TextIds.MissionsNew, ("time", Desk.Left(Desk.Player.Daily.DayEndsAtMs)));
            });
            // The rows end over Back and Claim all, and never lie under them.
            yield return Make.Room("Above", "bottom", 1892 - 8);
            var y = 845f;
            if (!Desk.Player.Loaded)
            {
                for (var i = 0; i < 3; i++) yield return Make.Part("Coming " + i, "list-row", "list", 62, y + 254 * i, 956, 233, e => (e.Text, e.State) = ("", State.Loading));
                yield break;
            }
            // One id can be there twice, that of an older day first. What can be claimed stands at the top, and what cannot be done yet at the end.
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var m in Shown.OrderBy(m => m.State == MissionProgress.Ready ? 0 : !IsShut(m) ? 1 : 2))
            {
                seen[m.Id] = seen.TryGetValue(m.Id, out var n) ? n + 1 : 1;
                var id = seen[m.Id] == 1 ? m.Id : m.Id + "#" + seen[m.Id];
                var reward = m.Rewards.FirstOrDefault();
                yield return Make.Part(Row + id, "list-row", "list", 62, y, 956, 233, e =>
                {
                    e.Form = "button";
                    // Each kind has its color and says its name. What is ready stands at the top and has the golden button.
                    (e.Tint, e.Flag, e.FlagTint) = (KindOf(m).Hue, words.Text(KindOf(m).Word), KindOf(m).Flag);
                    e.Icon = "mission";
                    if (reward != null) Things.Show(Desk.Config, e, reward.Item);
                    // Words of its own, or those of what it counts, or of a newer server that knows more than this app.
                    e.Text = Things.Words(words, TextIds.Mission + ".", m.Id, ("goal", m.Goal)) ?? Things.Words(words, TextIds.Mission + ".", Does(Desk.Config, m.Id), ("goal", m.Goal)) ?? words.Text(TextIds.Mission);
                    e.Text2 = Contents.Of(words, 1, m.Rewards.Select(r => (r.Item, r.Count)).ToArray());
                    e.Role = e.Text2.Length <= 20 ? "section" : "number"; // what it brings is the largest thing in the row
                });
                if (m.State != MissionProgress.Claimed)
                    yield return Make.Text("Done/" + id, "list", 780, y + 170, 212, 46, words.Text(TextIds.Done, ("done", m.Done), ("goal", m.Goal)), "label", "center");
                if (m.State == MissionProgress.Ready)
                    yield return Make.Part(ClaimOne + id, "main-button", "list", 790, y + 24, 200, 142, e => e.Text = words.Text(TextIds.Claim));
                else if (m.State == MissionProgress.Open && MenuPlaces.ForMission(Does(Desk.Config, m.Id)) != null)
                    yield return Make.Part(GoTo + id, "second-button", "list", 800, y + 24, 180, 142, e => (e.Text, e.Tint) = (words.Text(TextIds.Go), IsShut(m) ? "off" : "defense")); // a tap says when it opens
                y += 254;
            }
            if (y == 845f) yield return Make.Text("None", "list", 80, 960, 920, 60, words.Text(_claimed ? TextIds.MissionsNoneClaimed : TextIds.MissionsNone), "body", "center");
        }

        public override void Tapped(string id)
        {
            if (id == "Turn")
            {
                _claimed = !_claimed;
                Desk.ToTop(this);
                Show();
            }
            else if (id == MenuFrame.Main)
                _ = Desk.ChangeAsync(new ClaimAllMissionsRequest { RequestId = Guid.NewGuid(), Missions = Shown.Where(m => m.State == MissionProgress.Ready).Select(m => m.Id).Distinct().ToArray() }, (s, r) => s.Service<IDailyService>().ClaimAllMissions(r),
                    reply => Got(reply, Shown.Where(m => m.State == MissionProgress.Ready).Select(m => Row + m.Id).ToArray()));
            else if (id.StartsWith(ClaimOne, StringComparison.Ordinal))
                _ = Desk.ChangeAsync(new ClaimMissionRequest { RequestId = Guid.NewGuid(), Mission = Mission(id, ClaimOne) }, (s, r) => s.Service<IDailyService>().ClaimMission(r),
                    reply => Got(reply, Row + id.Substring(ClaimOne.Length)));
            else if (id.StartsWith(GoTo, StringComparison.Ordinal) && MenuPlaces.ForMission(Does(Desk.Config, Mission(id, GoTo))) is { } place) Desk.Go(place.Id);
        }

        /// <summary>The place where it is done is not open for this player.</summary>
        private bool IsShut(MissionInfo m) => m.State == MissionProgress.Open && MenuPlaces.ForMission(Does(Desk.Config, m.Id)) is { } place && Desk.WhyNot(place) != null;

        private void Got(DailyReply reply, params string[] from)
        {
            Desk.Fly(reply.Received, from);
            Desk.Player.Take(reply);
        }

        /// <summary>What is to do for it, as the places call it: "stage_won" for day_stages. One that this app's config does not have: its id.</summary>
        public static string Does(GameConfig config, string mission) =>
            config.Daily?.Missions.FirstOrDefault(m => m.Id == mission)?.Counts is { } counts ? WordOf(counts) : mission;

        /// <summary>As the config writes it.</summary>
        public static string WordOf(MissionCount counts) => Regex.Replace(counts.ToString(), "(?<=.)([A-Z])", "_$1").ToLowerInvariant();

        private static string Mission(string id, string prefix) => id.Substring(prefix.Length).Split('#')[0];
    }
}
