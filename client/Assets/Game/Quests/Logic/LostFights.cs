using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.App;
using Game.Contracts;
using Game.Menu;
using Game.Units;

namespace Game.Quests
{
    /// <summary>
    /// The fight that a player has lost last, on this phone, in a small file for each player that goes with the account. So the glowing button does not lead into it once more while books lie
    /// there that would help, and then goes by the Practice Yard, which gives more of them (T-235). One that cannot be read counts as none: then the button leads where it always did.
    /// </summary>
    public static class LostFights
    {
        private const string Ending = ".lost";
        /// <summary>The way by the yard is offered so often, and then the fight again. For a boss far above the team it would else never end.</summary>
        private const int MostTraining = 3;

        /// <summary>A team wins in a yard that is made for so many levels more. And so many more it wants when it lost with the very level that the stage is made for.</summary>
        private const int Above = 5;

        private const string Books = "d_xp";

        private static readonly Dictionary<Guid, Defeat?> Known = new Dictionary<Guid, Defeat?>();
        private static string? _folder;
        private static Action<string> _report = _ => { };

        /// <param name="folder">Null: only as long as the app runs.</param>
        public static void Use(string? folder, Action<string> report)
        {
            (_folder, _report) = (folder, report);
            AfterTheStory.Use(folder, report);
            Known.Clear();
            AccountPlaces.AddMemory("Quests/Lost", Known.Clear);
        }

        public static void Lost(string stage, long[] team)
        {
            AfterTheStory.Fought(stage);
            if (!HasTrained(stage)) Keep(new Defeat(stage, team, 0, 0));
        }

        /// <summary>It is won now. Another one that was lost stays.</summary>
        public static void Won(string stage)
        {
            AfterTheStory.Fought(stage);
            if (!HasTrained(stage) && Of(SignIn.Player)?.Stage == stage) Keep(null);
        }

        /// <summary>In the yard, on the way back to the fight that was lost. However it ended, that one stays the one that matters.</summary>
        private static bool HasTrained(string stage)
        {
            if (Stages.KindOf(stage) != Books || !(Of(SignIn.Player) is { } lost) || lost.Stage == stage) return false;
            Keep(new Defeat(lost.Stage, lost.Team, lost.Trained + 1, lost.Level));
            return true;
        }

        /// <summary>Whom to train before this stage is tried again, and the team he is of. Null: it was not the last one that was lost, or no book helps.</summary>
        public static (UnitInfo Weakest, long[] Team)? Help(MenuDesk desk, string stage) =>
            Noted(desk, stage) is { } lost && TeamBooks.Weakest(desk, lost.Team) is { } weakest ? (weakest, lost.Team) : ((UnitInfo, long[])?)null;

        /// <summary>It lost with the level that the stage is made for, or above it: then it is not the level of the stage that is too high.</summary>
        public static bool HadTheLevel(MenuDesk desk, string stage) => Noted(desk, stage) is { } lost && Stages.Row(desk, stage)?.Level is { } made && lost.Level >= made;

        /// <summary>
        /// The defeat at this stage, with the level that the team had. The page of the result comes before the player does, so the level is noted with the first question about it, whichever that is:
        /// nobody has grown before. Null: another one was lost last, or none.
        /// </summary>
        private static Defeat? Noted(MenuDesk desk, string stage)
        {
            if (!desk.Player.Loaded || !(Of(SignIn.Player) is { } lost) || lost.Stage != stage) return null;
            if (lost.Level == 0 && (int)Average(desk, lost.Team) is > 0 and var level) Keep(lost = new Defeat(lost.Stage, lost.Team, lost.Trained, level));
            return lost;
        }

        private static double Average(MenuDesk desk, long[] team) => team.Select(desk.Player.Unit).Where(u => u != null).Select(u => u!.Level).DefaultIfEmpty(0).Average();

        /// <summary>
        /// Where the team wins the books that it lacks for this stage: the best yard that is open and not beyond it. Null: this stage was not the last one lost, the team has the level that the stage is
        /// made for (or has grown past the one with which it lost all the same: the same team would run into the same wall), no book helps any of them any more, it was there often enough, or there is no energy for it. Who lost a yard itself is only led to a lower one.
        /// </summary>
        public static string? Yard(MenuDesk desk, string stage)
        {
            if (!(Noted(desk, stage) is { } lost) || lost.Trained >= MostTraining || !TeamBooks.CanGrow(desk, lost.Team)) return null;
            var level = Average(desk, lost.Team);
            if (!(Stages.Row(desk, stage)?.Level is { } made)) return null;
            // Whoever is far above the stage lost it for another reason, and the yard has little for him.
            if (level >= (lost.Level >= made && lost.Level < made + Above ? lost.Level + Above : made)) return null;
            var isYard = Stages.KindOf(stage) == Books;
            var yards = desk.Player.Progress.Daily.Where(d => Stages.KindOf(d.Id) == Books).Select(d => Stages.Row(desk, d.Id)).Where(s => s != null && (!isYard || s.Level < made) && Stages.WhyNot(desk, s) == null)
                .OrderBy(s => s!.Level).ToArray();
            var best = yards.LastOrDefault(s => s!.Level <= level + Above) ?? yards.FirstOrDefault();
            return best != null && desk.Player.EnergyAt(desk.Now).Points >= Stages.Cost(desk, best) ? best.Id : null;
        }

        /// <summary>To Enhance, and behind it lies the page with Battle of this stage: from there it goes on.</summary>
        public static void Train(MenuDesk desk, string stage, UnitInfo weakest, long[] team)
        {
            desk.Way.Push(desk.Way.Place, new PreparePage(stage));
            desk.Go(EnhancePage.AfterDefeat(weakest.Id, team, () => Yard(desk, stage) is { } yard ? (desk.Words.Text(TextIds.WinBooks), () => desk.Go(new PreparePage(yard))) : ((string, Action)?)null));
        }

        private static Defeat? Of(Guid player)
        {
            if (Known.TryGetValue(player, out var known)) return known;
            Defeat? lost = null;
            Try(folder =>
            {
                var file = PathOf(folder, player);
                if (File.Exists(file) && File.ReadAllText(file).Split(' ') is { Length: > 2 } words) lost = Read(words);
            });
            return Known[player] = lost;
        }

        /// <summary>The stage, how often he has trained since, with the level after a stroke, and the team. A file from before has no level: it is noted anew.</summary>
        private static Defeat Read(string[] words)
        {
            var numbers = words[1].Split('/').Select(int.Parse).ToArray();
            return new Defeat(words[0], words.Skip(2).Select(long.Parse).ToArray(), numbers[0], numbers.ElementAtOrDefault(1));
        }

        private static void Keep(Defeat? lost)
        {
            var player = SignIn.Player;
            Known[player] = lost;
            Try(folder =>
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(PathOf(folder, player), lost == null ? "" : lost.Stage + " " + lost.Trained + "/" + lost.Level + " " + string.Join(" ", lost.Team));
            });
        }

        private static string PathOf(string folder, Guid player) => Path.Combine(folder, player.ToString("N") + Ending);

        private sealed class Defeat
        {
            public Defeat(string stage, long[] team, int trained, int level) => (Stage, Team, Trained, Level) = (stage, team, trained, level);

            public string Stage { get; }
            public long[] Team { get; }

            /// <summary>So many fights in a yard since then.</summary>
            public int Trained { get; }

            /// <summary>Of the team, on the average, when it lost. 0: not noted yet.</summary>
            public int Level { get; }
        }

        /// <summary>A full phone, or a file that is half written, takes nothing from the player.</summary>
        private static void Try(Action<string> action)
        {
            if (_folder == null) return;
            try { action(_folder); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException || e is OverflowException) { _report("the last lost fight: " + e.GetType().Name); }
        }
    }
}
