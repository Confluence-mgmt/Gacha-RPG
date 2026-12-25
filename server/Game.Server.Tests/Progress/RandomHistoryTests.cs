using Game.Server.Progress;
using Game.Server.Summon;
using static Game.Server.Tests.Progress.ProgressSamples;

namespace Game.Server.Tests.Progress;

/// <summary>
/// Players who tap anything in any order, while the config changes under them, beside a second plain model of the rules that
/// shares no code with the first: lists and flags, and all conditions written out by hand.
/// </summary>
public sealed class RandomHistoryTests
{
    private const int Players = 400;
    private const int Taps = 160;

    /// <summary>Two configs of one small game. The second puts a stage in between, asks for more and pays more.</summary>
    private static readonly StoryStage[] Before =
    [
        new("a", 1, null, [], Goals(2, 3)), new("b", 1, null, ["a"], Goals(1, 3)), new("c", 1, null, ["b"], []),
        new("a_hard", 1, "a", ["c"], Goals(2, 5)), new("d", 2, null, ["c"], Goals(1, 7)),
    ];

    private static readonly StoryStage[] After =
    [
        new("a", 1, null, [], Goals(3, 4)), new("b", 1, null, ["a"], Goals(1, 9)), new("new", 1, null, ["b"], []), new("c", 2, null, ["new"], []),
        new("d", 2, null, ["c", "new"], Goals(2, 7)), new("a_hard", 1, "a", ["d", "a"], Goals(2, 5)),
    ];

    /// <summary>The second config makes both steps with battles shorter.</summary>
    private static readonly FirstSessionRules Session = new(["p", "q", "r"], OddSummon, ["a", "b"], ["c"]);

    private static readonly FirstSessionRules Shorter = Session with { FirstStages = ["a"], LaterStages = ["b"] };

    [Fact]
    public void SameAsThePlainModel()
    {
        var seen = new Dictionary<string, int>();
        for (var seed = 0; seed < Players; seed++)
        {
            var random = new Random(seed);
            ProgressBook[] books = [Small(Before, Session, 1, 6), Small(After, Shorter, 2, 8)];
            var model = new Model();
            var state = ProgressState.New;
            var facts = new PlayerFacts(1);
            var now = Noon;
            for (var tap = 0; tap < Taps; tap++)
            {
                var late = tap > Taps / 2 && seed % 3 != 0;
                var book = books[late ? 1 : 0];
                now = now.AddMinutes(random.Next(0, 900));
                if (random.Next(20) == 0) facts = new(facts.Rank + 1, random.Next(2) == 0, random.Next(2) == 0);
                var stage = new[] { "a", "b", "new", "c", "d", "a_hard", "m", "s", "nowhere" }[random.Next(9)];
                var draw = random.Next(3) == 0 ? random.Next(5) : model.Draw;
                string[] goals = stage is "m" or "s" or "new" or "c" or "nowhere" ? [] : random.Next(2) == 0 ? ["goal1"] : [];
                string[] starters = ["p", "q", "r", "x"];
                var starter = starters[random.Next(4)];
                var feature = new[] { Feature.Shop, Feature.GiantBosses, Feature.WeeklyRaid }[random.Next(3)];
                // Mostly what comes next, so that some get far.
                var step = random.Next(4) == 0 ? (FirstStep)random.Next(10) : state.Session.Next;
                var (name, answer, expected) = random.Next(9) switch
                {
                    0 or 1 => ("pass", book.Pass(state, facts, step), model.Pass((int)step, late)),
                    2 => ("starter", book.ChooseStarter(state, facts, starter), model.Choose(starter)),
                    3 => ("draw", book.Draw(state, facts, draw, _ => 0), model.Roll(draw)),
                    4 => ("keep", book.Keep(state, facts, draw), model.Take(draw)),
                    5 => ("grow", new(null, book.Report(state, facts, (GrowthDeed)(tap % 2))), model.Grow(tap % 2 == 0)),
                    6 => ("use", book.Use(state, facts, feature), model.Use(feature, facts, late)),
                    7 => ("enter", book.Enter(state, facts, stage, now), model.Battle(stage, null, now, late)),
                    _ => ("win", book.Win(state, facts, stage, goals, now), model.Battle(stage, goals, now, late)),
                };
                Assert.Equal((seed, tap, name, expected), (seed, tap, name, answer.Refused?.ToString() ?? "ok"));
                seen[$"{name} {expected}"] = seen.GetValueOrDefault($"{name} {expected}") + 1;
                if (answer.Change is { } change)
                {
                    model.Settle(facts, late);
                    Assert.Equal(model.Paid, change.Gets.Sum(line => line.Count));
                    Assert.Equal(model.Units, change.Units);
                    Assert.True(state.Features.IsSubsetOf(change.After.Features) && state.Story.Opened.IsSubsetOf(change.After.Story.Opened) && state.Story.Chapters.IsSubsetOf(change.After.Story.Chapters));
                    state = Saved(change.After);
                }
                Assert.Equal(model.Text(), Text(state));
                // What Home names can be done at once, also right after the config has changed and before anybody settled.
                foreach (var home in books) Follow(home, state, facts, now);
            }
        }
        // The histories came everywhere, or this test would prove little.
        string[] all =
        [
            "pass ok", "pass StepDone", "pass StepNotYet", "pass StepNeedsItsDeed", "starter ok", "starter StarterChosen", "starter UnknownStarter", "starter StepNotYet",
            "draw ok", "draw OldDraw", "draw NoRedrawLeft", "draw AlreadyKept", "draw StepNotYet", "keep ok", "keep OldDraw", "keep NothingDrawn", "keep AlreadyKept", "keep StepNotYet",
            "grow ok", "use ok", "use FeatureLocked", "enter ok", "enter StepNotYet", "enter StageClosed", "enter NotToday", "enter UnknownStage", "win ok", "win StepNotYet", "win StageClosed", "win NotToday", "win UnknownStage",
        ];
        Assert.Equal(all.Order(StringComparer.Ordinal), seen.Keys.Order(StringComparer.Ordinal));
        Assert.All(seen, line => Assert.True(line.Value >= 20, $"{line.Key} only {line.Value} times"));
    }

    private static void Follow(ProgressBook book, ProgressState state, PlayerFacts facts, DateTimeOffset now)
    {
        var goal = book.Next(state, now);
        if (goal.Stage != null)
        {
            Good(book.Enter(state, facts, goal.Stage, now));
            Good(book.Win(state, facts, goal.Stage, [], now));
            return;
        }
        var after = goal.Step switch
        {
            FirstStep.Starter => Good(book.ChooseStarter(state, facts, "p")).After,
            FirstStep.FreeSummon when state.Session.Summon.Number == 0 => Good(book.Draw(state, facts, 0, _ => 0)).After,
            FirstStep.FreeSummon => Good(book.Keep(state, facts, state.Session.Summon.Number)).After,
            FirstStep.Grow => book.Report(book.Report(state, facts, GrowthDeed.LeveledUp).After, facts, GrowthDeed.Equipped).After,
            _ => Good(book.Pass(state, facts, goal.Step!.Value)).After,
        };
        Assert.True(after.Session.Next > goal.Step || after.Session.Summon.Number == 1);
    }

    private static ProgressBook Small(StoryStage[] stages, FirstSessionRules session, int chapter, int rank) => Book(
        stages,
        [.. Enum.GetValues<Feature>().Select(feature => feature switch
        {
            Feature.Shop => new UnlockRow(feature, Stage: "b"),
            Feature.GiantBosses => new(feature, Chapter: chapter),
            Feature.WeeklyRaid => new(feature, Rank: rank, Unit: UnitNeed.AwakenedUnit),
            _ => new(feature, Rank: rank + 100),
        })],
        session,
        [new("m", "moon"), new("s", "sun")],
        Enum.GetValues<DayOfWeek>().ToDictionary(day => day, day => (IReadOnlyList<string>)(day is DayOfWeek.Monday or DayOfWeek.Friday ? ["moon"] : ["sun"])));

    private sealed class Model
    {
        private readonly SortedSet<string> won = new(StringComparer.Ordinal);
        private readonly SortedSet<string> open = new(StringComparer.Ordinal);
        private readonly SortedSet<string> paidGoals = new(StringComparer.Ordinal);
        private readonly SortedSet<int> chapters = [];
        private readonly SortedSet<Feature> features = [];
        private int step;
        private string? starter;
        private bool kept, leveled, equipped;

        public int Draw { get; private set; }

        public long Paid { get; private set; }

        public List<string> Units { get; private set; } = [];

        public string Pass(int which, bool late)
        {
            Clear();
            var at = StepNow(late);
            if (which is not (0 or 1 or 2 or 8)) return "StepNeedsItsDeed";
            if (which != at) return which < at ? "StepDone" : "StepNotYet";
            step = at + 1;
            return "ok";
        }

        public string Choose(string id)
        {
            Clear();
            if (starter != null) return "StarterChosen";
            if (step < 3) return "StepNotYet";
            if (id == "x") return "UnknownStarter";
            (starter, step) = (id, 4);
            Units = [id];
            return "ok";
        }

        public string Roll(int seen)
        {
            Clear();
            if (step < 4) return "StepNotYet";
            if (kept) return "AlreadyKept";
            if (seen != Draw) return "OldDraw";
            if (Draw == 3) return "NoRedrawLeft";
            Draw++;
            return "ok";
        }

        public string Take(int seen)
        {
            Clear();
            if (step < 4) return "StepNotYet";
            if (kept) return "AlreadyKept";
            if (Draw == 0) return "NothingDrawn";
            if (seen != Draw) return "OldDraw";
            (kept, step) = (true, 5);
            Units = ["x", "x", "x"];
            return "ok";
        }

        public string Grow(bool level)
        {
            Clear();
            if (level) leveled = true;
            else equipped = true;
            return "ok";
        }

        public string Use(Feature feature, PlayerFacts facts, bool late)
        {
            Clear();
            return features.Contains(feature) || OpenNow(facts, late).Contains(feature) ? "ok" : "FeatureLocked";
        }

        public string Battle(string stage, string[]? goals, DateTimeOffset now, bool late)
        {
            Clear();
            if (stage == "nowhere" || (stage == "new" && !late)) return "UnknownStage";
            var at = StepNow(late);
            if (at < 5 || (at < 7 && stage != "a" && (late || stage != "b") && !won.Contains(stage))) return "StepNotYet";
            if (stage is "m" or "s")
            {
                var moon = now.AddHours(-4).UtcDateTime.DayOfWeek is DayOfWeek.Monday or DayOfWeek.Friday;
                return moon == (stage == "m") ? "ok" : "NotToday";
            }
            string[] before = [.. open];
            Open(late);
            if (!open.Contains(stage))
            {
                open.IntersectWith(before); // refused, so nothing is written down
                return "StageClosed";
            }
            if (goals == null) return "ok";
            won.Add(stage);
            foreach (var goal in goals.Where(goal => paidGoals.Add($"{stage}/{goal}")))
                Paid += (stage, late) switch { ("a", false) or ("b", false) => 3, ("a", true) => 4, ("b", true) => 9, ("a_hard", _) => 5, _ => 7 };
            return "ok";
        }

        public void Settle(PlayerFacts facts, bool late)
        {
            Open(late);
            step = StepNow(late);
            string[] first = late ? ["a", "b", "new"] : ["a", "b", "c"], second = late ? ["c", "d"] : ["d"];
            if (won.IsSupersetOf(first)) chapters.Add(1);
            if (chapters.Contains(1) && won.IsSupersetOf(second)) chapters.Add(2);
            features.UnionWith(OpenNow(facts, late));
        }

        public string Text()
        {
            var drawn = Enumerable.Repeat(new DrawnUnit("x", PullTier.Ascended), Draw == 0 ? 0 : 3).ToArray();
            return System.Text.Json.JsonSerializer.Serialize(new
            {
                Session = new FirstSessionState((FirstStep)step, starter, new(Draw, drawn, kept, Draw, 0), leveled, equipped),
                Won = won,
                Goals = paidGoals,
                Opened = open,
                Chapters = chapters,
                Features = features,
            });
        }

        private int StepNow(bool late)
        {
            var at = step;
            if (at == 5 && won.Contains("a") && (late || won.Contains("b"))) at = 6;
            if (at == 6 && leveled && equipped) at = 7;
            if (at == 7 && won.Contains(late ? "b" : "c")) at = 8;
            return at;
        }

        private List<Feature> OpenNow(PlayerFacts facts, bool late)
        {
            List<Feature> now = [];
            if (won.Contains("b")) now.Add(Feature.Shop);
            if (late ? won.Contains("c") && won.Contains("d") : won.Contains("a") && won.Contains("b") && won.Contains("c")) now.Add(Feature.GiantBosses);
            if (facts.Rank >= (late ? 8 : 6) && facts.HasAwakenedUnit) now.Add(Feature.WeeklyRaid);
            return now;
        }

        private void Open(bool late)
        {
            open.Add("a");
            if (won.Contains("a")) open.Add("b");
            if (late && won.Contains("b")) open.Add("new");
            if (late ? won.Contains("new") : won.Contains("b")) open.Add("c");
            if (won.Contains("c") && (!late || won.Contains("new"))) open.Add("d");
            if (late ? won.Contains("d") && won.Contains("a") : won.Contains("c")) open.Add("a_hard");
        }

        private void Clear() => (Paid, Units) = (0, []);
    }
}
