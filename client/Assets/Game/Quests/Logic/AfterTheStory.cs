using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.App;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Game.Units;

namespace Game.Quests
{
    /// <summary>Where the glowing button leads when the story is won: a hero who can wake, or a fight.</summary>
    public sealed class NextStep
    {
        public NextStep(string? stage, long wakes = 0, int way = 0, BonusGoal? goal = null, bool isGiant = false) => (Stage, Wakes, Way, Goal, IsGiant) = (stage, wakes, way, goal, isGiant);

        /// <summary>Null: no fight, a hero wakes.</summary>
        public string? Stage { get; }
        public long Wakes { get; }

        /// <summary>The price that lies there for it, by its place in growth.json.</summary>
        public int Way { get; }

        /// <summary>The first goal there that is open.</summary>
        public BonusGoal? Goal { get; }
        public bool IsGiant { get; }
    }

    /// <summary>
    /// The server names one stage with an open goal, and names it until the goal is met: a robot stood 35 fights in a row before the same one (T-237). So the app looks what helps most: whoever can wake,
    /// the giant that has what wakes the others, a goal that was not tried twice yet, the best of the daily stages. And never the same fight more than three times in a row.
    /// What was fought last stands in a small file for each player, as in <see cref="LostFights"/>. One that cannot be read counts as none.
    /// </summary>
    public static class AfterTheStory
    {
        private const string Ending = ".way";
        private const int MostInARow = 3, TriesForAGoal = 2;

        /// <summary>A team wins at a daily stage that is made for so many levels more.</summary>
        private const int Above = 5;

        private static readonly Dictionary<Guid, Trail> Known = new Dictionary<Guid, Trail>();
        private static string? _folder;
        private static Action<string> _report = _ => { };

        /// <param name="folder">Null: only as long as the app runs.</param>
        public static void Use(string? folder, Action<string> report)
        {
            (_folder, _report) = (folder, report);
            Known.Clear();
            AccountPlaces.AddMemory("Quests/Way", Known.Clear);
        }

        /// <summary>A fight there has ended, however it ended.</summary>
        public static void Fought(string stage)
        {
            var trail = Of(SignIn.Player);
            trail.InARow = trail.Last == stage ? trail.InARow + 1 : 1;
            trail.Last = stage;
            trail.Tries[stage] = trail.Tries.GetValueOrDefault(stage) + 1;
            Keep(trail);
        }

        /// <summary>Null: the story still goes on, and the way is what the server names.</summary>
        public static NextStep? Next(MenuDesk desk)
        {
            var progress = desk.Player.Progress;
            if (!desk.Player.Loaded || (progress.Next.Kind != NextKind.BonusGoals && progress.Next.Kind != NextKind.DailyStage) || progress.Next.Stage == null || Stages.Row(desk, progress.Next.Stage) == null) return null;
            var trail = Of(SignIn.Player);
            var steps = Steps(desk, trail).Where(s => s.Stage == null || s.Stage != trail.Last || trail.InARow < MostInARow).ToArray();
            var energy = desk.Player.EnergyAt(desk.Now).Points;
            return steps.FirstOrDefault(s => s.Stage == null || Stages.Cost(desk, Stages.Row(desk, s.Stage)!) <= energy) ?? steps.FirstOrDefault();
        }

        /// <summary>The page of this step. The caller has asked for the energy.</summary>
        public static void Go(MenuDesk desk, NextStep step)
        {
            if (step.Stage == null) desk.Go(new EvolvePage(step.Wakes, step.Way));
            else desk.Go(new PreparePage(step.Stage));
        }

        /// <summary>All that could be next, what helps most first.</summary>
        private static IEnumerable<NextStep> Steps(MenuDesk desk, Trail trail)
        {
            var player = desk.Player;
            var asleep = player.Team.Where(u => IsAsleep(desk, u)).ToArray();
            foreach (var hero in asleep)
                if (WayToWake(desk, hero) is { } way) yield return new NextStep(null, hero.Id, way);

            var level = player.Team.Select(u => u.Level).DefaultIfEmpty(0).Average();
            if (asleep.Length > 0 && Stages.Giants(desk).Where(g => g.Level <= level && Stages.WhyNot(desk, g) == null).OrderBy(g => g.Level).ThenBy(g => g.Energy).FirstOrDefault() is { } giant)
                yield return new NextStep(giant.Id, isGiant: true);

            // The one that the server names first, whatever this app knows about its goals.
            var named = player.Progress.Next.Kind == NextKind.BonusGoals ? player.Progress.Next.Stage : null;
            foreach (var stage in new[] { named ?? "" }.Concat(player.Progress.Stages.Where(s => s.Won && s.Goals.Any(g => !g.Done)).Select(s => s.Id)).Distinct())
                if (Stages.Row(desk, stage) is { } row && trail.Tries.GetValueOrDefault(stage) < TriesForAGoal) yield return new NextStep(stage, goal: OpenGoal(desk, row));

            // Of each kind the best one that is not beyond the team, and first the kind that the server names.
            foreach (var kind in player.Progress.Daily.Select(d => Stages.Row(desk, d.Id)).Where(s => s != null && Stages.WhyNot(desk, s) == null).GroupBy(s => Stages.KindOf(s!.Id))
                .OrderBy(k => k.Key != Stages.KindOf(player.Progress.Next.Stage!)))
            {
                var hard = kind.OrderBy(s => s!.Level).ToArray();
                yield return new NextStep((hard.LastOrDefault(s => s!.Level <= level + Above) ?? hard[0])!.Id);
            }
        }

        private static BonusGoal? OpenGoal(MenuDesk desk, Stage row)
        {
            var open = Stages.Known(desk, row.Id)?.Goals.FirstOrDefault(g => !g.Done)?.Id;
            return row.Story?.Goals.FirstOrDefault(g => g.Id == open);
        }

        /// <summary>He could be awake one day and is not.</summary>
        private static bool IsAsleep(MenuDesk desk, UnitInfo unit) => unit.Tier < (int)Tier.Awakened && desk.Config.Tables.UnitTable.TryFindById(unit.Unit, out var row) && row.Tier >= Tier.Awakened;

        /// <summary>He has the level, and this one of the prices lies there. Null: none does. The page asks the server, which has the last word.</summary>
        private static int? WayToWake(MenuDesk desk, UnitInfo unit)
        {
            if (unit.Tier != (int)Tier.Awakened - 1 || !(desk.Config.Growth?.Tiers.FirstOrDefault(t => (int)t.Tier == unit.Tier) is { } tier) || unit.Level < tier.LevelCap) return null;
            var fragment = desk.Config.Tables.UnitTable.FindById(unit.Unit).Fragment;
            bool IsThere(IReadOnlyList<Cost> price) => price.GroupBy(c => c.OfUnit ? fragment ?? "" : c.Id, c => (long)c.Count).All(thing => thing.Key != "" && desk.Player.Count(thing.Key) >= thing.Sum());
            var step = desk.Config.Tables.GrowthStepTable.All.FirstOrDefault(s => (int?)s.From == unit.Tier);
            var paid = step == null ? -1 : Array.FindIndex(step.OrCosts.Prepend(step.Costs).ToArray(), IsThere);
            return paid < 0 ? (int?)null : paid;
        }

        private static Trail Of(Guid player)
        {
            if (Known.TryGetValue(player, out var known)) return known;
            var trail = new Trail();
            Try(folder =>
            {
                var file = PathOf(folder, player);
                if (!File.Exists(file) || !(File.ReadAllText(file).Split(' ') is { Length: > 1 } words)) return;
                var read = new Trail { Last = words[0], InARow = int.Parse(words[1]) };
                foreach (var tried in words.Skip(2).Select(word => word.Split(':'))) read.Tries[tried[0]] = int.Parse(tried[tried.Length - 1]);
                trail = read;
            });
            return Known[player] = trail;
        }

        private static void Keep(Trail trail)
        {
            var player = SignIn.Player;
            Known[player] = trail;
            Try(folder =>
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(PathOf(folder, player), string.Join(" ", new[] { trail.Last, trail.InARow.ToString() }.Concat(trail.Tries.Select(t => t.Key + ":" + t.Value))));
            });
        }

        private static string PathOf(string folder, Guid player) => Path.Combine(folder, player.ToString("N") + Ending);

        private sealed class Trail
        {
            public string Last { get; set; } = "";
            public int InARow { get; set; }

            /// <summary>So many fights at each stage, won or lost.</summary>
            public Dictionary<string, int> Tries { get; } = new Dictionary<string, int>();
        }

        /// <summary>A full phone, or a file that is half written, takes nothing from the player.</summary>
        private static void Try(Action<string> action)
        {
            if (_folder == null) return;
            try { action(_folder); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException || e is OverflowException) { _report("the last fights: " + e.GetType().Name); }
        }
    }
}
