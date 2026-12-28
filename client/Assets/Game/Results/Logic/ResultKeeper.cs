using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Contracts;
using MessagePack;

namespace Game.Results
{
    /// <summary>
    /// Keeps the end of a fight on the phone until the player has the answer to it, one file for each player. WaitingRequests
    /// also sends it again after a new start, but nobody reads that answer: here it is asked for once more, with the same id.
    /// </summary>
    public sealed class ResultKeeper
    {
        private const string Format = "result-2", Ending = ".result", New = ".new";

        private readonly string? _folder;
        private readonly Action<string> _report;
        private readonly Dictionary<Guid, FightResult?> _kept = new Dictionary<Guid, FightResult?>();

        /// <param name="folder">Null: only as long as the app runs.</param>
        public ResultKeeper(string? folder, Action<string> report) => (_folder, _report) = (folder, report);

        /// <summary>The newest one is the only one: the server has one open battle for a player.</summary>
        public void Keep(FightResult result)
        {
            _kept[result.Player] = result;
            // A full phone must not stop the game: then it is kept only as long as the app runs.
            Try("keep", folder => Write(folder, result));
        }

        /// <summary>Null: there is none.</summary>
        public FightResult? Of(Guid player)
        {
            if (!_kept.TryGetValue(player, out var result))
            {
                // One that is whole and has not come to its place yet is the newer one: the app died in between.
                Try("read", folder => result = Read(PathOf(folder, player) + New, player) ?? Read(PathOf(folder, player), player));
                _kept[player] = result;
            }
            return result;
        }

        /// <summary>The player has seen how it ended. A newer one stays.</summary>
        public void Forget(FightResult result)
        {
            if (Of(result.Player) is { } kept && kept.End.RequestId != result.End.RequestId) return;
            _kept[result.Player] = null;
            Try("remove", folder =>
            {
                var path = PathOf(folder, result.Player);
                if (File.Exists(path + New)) File.Delete(path + New);
                if (File.Exists(path)) File.Delete(path);
            });
        }

        /// <summary>The account is gone. Boot takes the files away.</summary>
        public void ForgetMemory() => _kept.Clear();

        private static string PathOf(string folder, Guid player) => Path.Combine(folder, player.ToString("N") + Ending);

        private static void Write(string folder, FightResult result)
        {
            Directory.CreateDirectory(folder);
            var path = PathOf(folder, result.Player);
            // Under another name first: what has the right name is whole.
            using (var file = new FileStream(path + New, FileMode.Create))
            {
                using var writer = new BinaryWriter(file);
                writer.Write(Format);
                writer.Write(result.Player.ToByteArray());
                writer.Write(result.Stage);
                writer.Write(result.Team.Length);
                foreach (var unit in result.Team) writer.Write(unit);
                writer.Write(result.Units.Length);
                foreach (var unit in result.Units)
                {
                    writer.Write(unit.Unit);
                    foreach (var sum in unit.Sums) writer.Write(sum);
                }
                var end = MessagePackSerializer.Serialize(result.End);
                writer.Write(end.Length);
                writer.Write(end);
                writer.Write(result.UntilMs);
                writer.Write(result.WithinMs);
                writer.Write(Format); // whole up to here
                writer.Flush();
                file.Flush(true);
            }
            if (!File.Exists(path)) File.Move(path + New, path);
            else File.Replace(path + New, path, null);
        }

        /// <summary>Null: there is none, or it is broken.</summary>
        private static FightResult? Read(string path, Guid player)
        {
            if (!File.Exists(path)) return null;
            try
            {
                using var file = File.OpenRead(path);
                using var reader = new BinaryReader(file);
                if (reader.ReadString() != Format || new Guid(reader.ReadBytes(16)) != player) return null;
                var stage = reader.ReadString();
                var team = Many(reader, () => reader.ReadInt64());
                var units = Many(reader, () => new UnitSums(reader.ReadString(), Enumerable.Range(0, Game.BattleOverlay.Tally.Counts).Select(_ => reader.ReadInt64()).ToArray()));
                var end = MessagePackSerializer.Deserialize<FinishBattleRequest>(reader.ReadBytes(reader.ReadInt32()));
                var (until, within) = (reader.ReadInt64(), reader.ReadInt64());
                return reader.ReadString() == Format ? new FightResult(player, stage, team, end, units, until, within) : null;
            }
            catch (Exception) { return null; }
        }

        private static T[] Many<T>(BinaryReader reader, Func<T> one)
        {
            var count = reader.ReadInt32();
            if (count < 0 || count > 100) throw new FormatException("so many cannot be");
            return Enumerable.Range(0, count).Select(_ => one()).ToArray();
        }

        /// <summary>Whatever goes wrong here, the fight and what is in memory stay.</summary>
        private void Try(string what, Action<string> action)
        {
            if (_folder == null) return;
            try { action(_folder); }
            catch (Exception e) { _report($"could not {what} a result: {e.GetType().Name}"); }
        }
    }
}
