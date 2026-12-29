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
    /// there that would help (T-235). One that cannot be read counts as none: then the button leads where it always did.
    /// </summary>
    public static class LostFights
    {
        private const string Ending = ".lost";
        private static readonly Dictionary<Guid, (string Stage, long[] Team)?> Known = new Dictionary<Guid, (string, long[])?>();
        private static string? _folder;
        private static Action<string> _report = _ => { };

        /// <param name="folder">Null: only as long as the app runs.</param>
        public static void Use(string? folder, Action<string> report)
        {
            (_folder, _report) = (folder, report);
            Known.Clear();
            AccountPlaces.AddMemory("Quests/Lost", Known.Clear);
        }

        public static void Lost(string stage, long[] team) => Keep((stage, team));

        /// <summary>It is won now. Another one that was lost stays.</summary>
        public static void Won(string stage)
        {
            if (Of(SignIn.Player)?.Stage == stage) Keep(null);
        }

        /// <summary>Whom to train before this stage is tried again, and the team he is of. Null: it was not the last one that was lost, or no book helps.</summary>
        public static (UnitInfo Weakest, long[] Team)? Help(MenuDesk desk, string stage) =>
            desk.Player.Loaded && Of(SignIn.Player) is { } lost && lost.Stage == stage && TeamBooks.Weakest(desk, lost.Team) is { } weakest ? (weakest, lost.Team) : ((UnitInfo, long[])?)null;

        /// <summary>To Enhance, and behind it lies the page with Battle of this stage: from there it goes on.</summary>
        public static void Train(MenuDesk desk, string stage, UnitInfo weakest, long[] team)
        {
            desk.Way.Push(desk.Way.Place, new PreparePage(stage));
            desk.Go(EnhancePage.AfterDefeat(weakest.Id, team));
        }

        private static (string Stage, long[] Team)? Of(Guid player)
        {
            if (Known.TryGetValue(player, out var known)) return known;
            (string, long[])? lost = null;
            Try(folder =>
            {
                var file = PathOf(folder, player);
                if (File.Exists(file) && File.ReadAllText(file).Split(' ') is { Length: > 1 } words) lost = (words[0], words.Skip(1).Select(long.Parse).ToArray());
            });
            return Known[player] = lost;
        }

        private static void Keep((string Stage, long[] Team)? lost)
        {
            var player = SignIn.Player;
            Known[player] = lost;
            Try(folder =>
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(PathOf(folder, player), lost is { } it ? it.Stage + " " + string.Join(" ", it.Team) : "");
            });
        }

        private static string PathOf(string folder, Guid player) => Path.Combine(folder, player.ToString("N") + Ending);

        /// <summary>A full phone, or a file that is half written, takes nothing from the player.</summary>
        private static void Try(Action<string> action)
        {
            if (_folder == null) return;
            try { action(_folder); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException || e is OverflowException) { _report("the last lost fight: " + e.GetType().Name); }
        }
    }
}
