using Game.Contracts;
using Game.Menu;
using Game.Quests;
using Game.Server.Tests;
using Game.Sim;
using Xunit.Abstractions;

namespace Game.Client.RealServer;

/// <summary>
/// The first seven days of the calendar, from 29 December 2026, so that the first event comes on the last of them. Somebody who does what the game offers:
/// takes what waits, summons, shares the books, plays the story by the one button of Home, and spends the energy on training when the story is too hard.
/// </summary>
[Collection(RobotDays.Name)]
public sealed class FirstWeekTests(PostgresFixture postgres, ITestOutputHelper output)
{
    /// <summary>Ten minutes each evening. ROBOT_WEEK=8,13,20/30 makes it three visits a day of half an hour: docs/playtest/first-week.md has three such weeks.</summary>
    [Fact]
    public async Task SevenDays()
    {
        var plan = (Environment.GetEnvironmentVariable("ROBOT_WEEK") ?? "20/10").Split('/');
        var (hours, minutes) = (plan[0].Split(',').Select(int.Parse).ToArray(), float.Parse(plan[1]));
        await using var world = await World.StartAsync(postgres);
        using var box = new PhoneCase();
        await OneThread.RunAsync(() =>
        {
            var won = 0;
            for (var day = 0; day < 7; day++)
                foreach (var hour in hours)
                {
                    using var phone = new Phone(world, box);
                    var until = new DateTimeOffset(World.FirstMorning.Date, TimeSpan.Zero).AddDays(day).AddHours(hour) - world.Now;
                    if (until > TimeSpan.Zero) phone.Wait(world.PassAsync(until));
                    phone.Start();
                    if (phone.HasFight || phone.Desk.Player.Progress.Session.Step != SessionStep.Finished) phone.FirstSession();
                    output.WriteLine($"Day {day + 1}, {hour}:00 | " + new Visit(phone).Play(minutes));
                    Assert.Empty(phone.Faults);
                    won = phone.Desk.Player.Progress.Stages.Count(stage => stage.Won);
                }
            // The first two worlds, whatever heroes the free summon brought. It said 11 while a player without a healer stood at 2-10 for five days: point 2 of docs/playtest/first-week.md, mended by T-237.
            Assert.InRange(won, 20, 60);
        });
        Assert.Empty(world.Wrong.Said);
    }

    /// <summary>
    /// T-237: no end of a chapter asks for a healer, on the real server too. The weakest team without one, twenty minutes each evening, gets past 2-10 and 3-10 within the week, with no more than eight tries at
    /// either. Before that a robot without a healer stood at 2-10 for five evenings and lost 66 fights.
    /// </summary>
    [Fact]
    public async Task WithoutAHealer()
    {
        await using var world = await World.StartAsync(postgres);
        using var box = new PhoneCase();
        var fights = new List<string>();
        var isThrough = false; // as the server says it
        await OneThread.RunAsync(() =>
        {
            using (var first = new Phone(world, box))
            {
                first.Start();
                first.FirstSession();
                Assert.Equal(4, first.Desk.Player.Team.Count);
                first.Wait(world.TakeTheHealersAsync(first.Net.Player, [.. first.Desk.Player.Team.Select(u => u.Id)]));
            }
            for (var day = 0; day < 7 && !isThrough; day++)
            {
                using var phone = new Phone(world, box);
                var until = new DateTimeOffset(World.FirstMorning.Date, TimeSpan.Zero).AddDays(day).AddHours(20) - world.Now;
                if (until > TimeSpan.Zero) phone.Wait(world.PassAsync(until));
                phone.Start();
                Assert.Equal(["u08", "u10", "u14", "u15"], phone.Desk.Player.Team.Select(u => u.Unit).Order());
                output.WriteLine($"Day {day + 1} | " + new Visit(phone, fights).Play(20));
                Assert.Empty(phone.Faults);
                Assert.Equal(["u08", "u10", "u14", "u15"], phone.Desk.Player.Team.Select(u => u.Unit).Order());
                isThrough = phone.Desk.Player.Progress.Stages.Any(stage => stage.Id == "s3_10" && stage.Won);
            }
        });
        output.WriteLine(string.Join(", ", fights));
        Assert.True(isThrough, "3-10 is not won after a week");
        foreach (var stage in new[] { "s2_10", "s3_10" })
        {
            var tries = fights.Where(fight => fight.StartsWith(stage)).ToList();
            Assert.True(tries.Any(fight => fight.EndsWith("won")) && tries.FindIndex(fight => fight.EndsWith("won")) < 8, $"{stage}: {string.Join(", ", tries)}");
        }
        Assert.Empty(world.Wrong.Said);
    }

    private sealed class Visit(Phone phone, List<string>? bosses = null)
    {
        private readonly List<string> _notes = [];
        private int _won, _lost;

        private PlayerStore Me => phone.Desk.Player;
        private int Energy => Me.EnergyAt(phone.Desk.Now).Points;

        public string Play(float minutes)
        {
            Take();
            var (from, energy) = (Me.Progress.Next.Stage, Energy);
            var (lostHere, giants, end) = (0, 0, "the time is over");
            while (phone.Seconds < minutes * 60)
            {
                var next = Me.Progress.Next;
                if (next.Kind == NextKind.Story && lostHere < 2 && Cost(next.Stage!) <= Energy)
                {
                    var level = string.Join("/", Me.Team.Select(u => u.Level));
                    var won = Story();
                    // After a defeat the button leads by the Practice Yard, and that one is no boss.
                    var isBoss = next.Stage!.EndsWith("_10") && phone.Fought == next.Stage;
                    if (isBoss) bosses?.Add($"{next.Stage} at {level} {(won ? "won" : "lost")}");
                    if (isBoss) _notes.Add($"boss {next.Stage} at level {level}: {(won ? "won" : "lost")}");
                    if (won) lostHere = 0;
                    else
                    {
                        if (!next.Stage.EndsWith("_10")) _notes.Add($"lost {next.Stage} at level {level}");
                        lostHere++;
                        phone.GrowTogether();
                    }
                    continue;
                }
                if (next.Kind == NextKind.BonusGoals && !_goalsAreOut && Cost(next.Stage!) <= Energy)
                {
                    Goals(next.Stage!);
                    continue;
                }
                if (next.Kind != NextKind.Story && giants < 2 && Energy >= 14 && Me.Team.Min(u => u.Level) >= 60)
                {
                    if (Giant()) giants = 0;
                    else giants++;
                    continue;
                }
                if (Energy < 10)
                {
                    end = "NO ENERGY";
                    break;
                }
                if (!Train())
                {
                    end = "NOTHING LEFT THAT CAN BE WON";
                    break;
                }
                phone.GrowTogether();
                lostHere = 0;
            }
            Take();
            var goods = Me.Progress;
            return $"{phone.Seconds / 60:0} min, {_won} won, {_lost} lost, story {from} -> {goods.Next.Kind} {goods.Next.Stage}, rank {Me.Rank.Rank}, energy {energy} -> {Energy}, crystals {Me.Crystals}, team {string.Join(" ", Me.Team.Select(u => $"{u.Unit}:{u.Level}"))}, ends: {end}. {string.Join("; ", _notes)}";
        }

        /// <summary>What waits: the reward of the day, the missions, the mail, and a summon for the crystals.</summary>
        private void Take()
        {
            if (Me.Daily.Login.CanClaim)
            {
                phone.FromHome("Tabs/Menu");
                phone.Tap("Column/LoginRewards");
                phone.Tap(MenuFrame.Main);
            }
            foreach (var page in new[] { "Starter", "Missions" }) // each shows its own, and the first steps are gone when they are done
            {
                phone.GoHome();
                phone.Pass(1.5f);
                if (!phone.Has(page)) continue;
                phone.FromHome(page);
                if (phone.Has(MenuFrame.Main)) phone.Tap(MenuFrame.Main);
            }
            if (Me.Box.MailWaiting > 0) phone.TakeGifts();
            if (Me.Crystals >= 50)
            {
                phone.Pull("ba_limited_01");
                _notes.Add("11 summons");
                phone.WearTheBest();
            }
            phone.GrowTogether();
        }

        private bool _goalsAreOut;

        /// <summary>The button of Home leads to a stage with goals that are left. First as it is, then with a team of three, which is one of the goals.</summary>
        private void Goals(string stage)
        {
            Story();
            if (Me.Progress.Next.Stage != stage) return;
            if (Me.Team.Count > 3)
            {
                _notes.Add($"goals of {stage} stay open with four");
                phone.FromHome("Tabs/Units");
                phone.Tap("Member/1/3");
                phone.Tap("Empty");
                return;
            }
            _goalsAreOut = true;
            _notes.Add($"goals of {stage} stay open with three too");
        }

        /// <summary>The first giant, with the four strongest: he has what wakes a hero.</summary>
        private bool Giant()
        {
            phone.FromHome("Tabs/Units");
            phone.Tap("Auto");
            while (phone.Desk.PopUp != null && phone.Has("Yes")) phone.Tap("Yes");
            phone.WearTheBest();
            var won = Count(phone.Giant("fire_giant_first"));
            _notes.Add($"giant {(won ? "won" : "lost")}, {Me.Count("soul")} embers");
            if (Me.Count("soul") < 30 || Me.Team.FirstOrDefault(u => u.Level == 70 && u.Tier < (int)Config.Tier.Awakened) is not { } ready || Me.Count("gold") < 200_000) return won;
            _notes.Add(phone.TryAwaken(ready.Id) ? $"{ready.Unit} IS AWAKE" : $"{ready.Unit} cannot wake: {phone.Own.FirstOrDefault(e => e.Id == "Box")?.Text2}");
            return won;
        }

        private int Cost(string stage) => phone.Config.Tables.StageTable.FindById(stage) is { } row ? Stages.Cost(phone.Desk, row) : 0;

        private bool Story()
        {
            phone.FromHome("Continue");
            phone.ReadScenes();
            phone.Settle();
            // After the story the button leads to a hero who can wake before it leads to a fight (T-237).
            for (var i = 0; i < 4 && phone.Desk.Page is Units.EvolvePage; i++)
            {
                var asleep = Me.Units.Count(u => u.Tier < (int)Config.Tier.Awakened);
                phone.Tap(MenuFrame.Main);
                while (phone.Desk.PopUp != null && phone.Has("Yes")) phone.Tap("Yes");
                phone.Settle();
                Assert.True(Me.Units.Count(u => u.Tier < (int)Config.Tier.Awakened) == asleep - 1, "the button led to a hero who cannot wake: " + phone.Where);
                _notes.Add("the button woke a hero");
                phone.FromHome("Continue");
                phone.Settle();
            }
            phone.UpToTheFight();
            return Count(phone.Battle());
        }

        private bool Count(BattleOutcome end)
        {
            if (end == BattleOutcome.Victory) _won++;
            else _lost++;
            return end == BattleOutcome.Victory;
        }

        /// <summary>The hardest yard that is not lost.</summary>
        private bool Train()
        {
            for (var level = 3; level >= 1; level--)
            {
                phone.FromHome("Exploring");
                phone.Tap("Pages/training");
                phone.Tap(phone.Own.First(e => e.Id.StartsWith("Daily/")).Id);
                var stage = phone.Own.Where(e => e.Id.StartsWith("Stage/") && e.Id.EndsWith("_" + level)).Select(e => e.Id).FirstOrDefault();
                if (stage == null || Me.Team.Min(u => u.Level) < level * 20 - 10) continue; // he can read how hard it is
                phone.Tap(stage);
                if (Energy < 10) return false;
                if (Count(phone.Battle())) return true;
            }
            // Too weak for the yard: a stage of the story that is won already. In the first week it costs no energy.
            var before = Me.Progress.Stages.Where(s => s.Won && s.HardOf == null).Select(s => s.Id).LastOrDefault();
            return before != null && Count(phone.Stage(before));
        }
    }
}
