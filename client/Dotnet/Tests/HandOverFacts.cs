using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Game.App;
using Game.Audio;
using Game.Audio.Tests;
using Game.BattleOverlay.Tests;
using Game.Impact;
using Game.UiKit;
using Newtonsoft.Json.Linq;
using Piece = Game.UiKit.Piece;

namespace Game.Client.Tests
{
    /// <summary>
    /// What only the running code knows about our pictures and sounds, for the folder that is handed to artists (tools/handover/README.md): on which page a picture stands, how large, which part
    /// of it is cut off, in which colors, and what the stand-ins of the sounds are like. Nobody adds a page here: EveryPage finds them. Written to client/Build/handover, which is not in the repo.
    /// </summary>
    internal static class HandOverFacts
    {
        public static readonly string Repo = Path.GetFullPath(Path.Combine(ClientFolder.Path, ".."));
        public static readonly string Folder = Path.Combine(ClientFolder.Path, "Build", "handover", "facts");

        /// <summary>The samples of the kit and the page of a test build are no pages of the game.</summary>
        private static readonly string[] NoPages = { "UiKit", "TestBuild" };

        private static Task<JObject>? _made;

        public static Task<JObject> Get() => _made ??= Make();

        private static async Task<JObject> Make()
        {
            var uses = new Dictionary<string, Use>();
            foreach (var test in EveryPage.Tests().Select(t => (MethodInfo)t.Arguments[0]!))
            {
                var feature = EveryPage.FeatureOf(test);
                if (NoPages.Contains(feature)) continue;
                foreach (var page in (await EveryPage.Of(test, false)).Values.Where(p => p.Look.Name == Look.Plain)) Take(uses, feature + "/" + page.Name.Split(' ')[0], page.Pieces, page.Glass);
            }
            // The fight is no page of the menus and finds its own way to the glass.
            for (var glass = 0; glass < 3; glass++)
            {
                var desk = new Desk(Fights.Start(1), glass);
                desk.Until(() => desk.Overlay.Bosses[0].AreRulesShown);
                Take(uses, "BattleOverlay/Fight", desk.Overlay.Sheet.Pieces(), desk.Glass);
                desk.Until(() => OverlayPictures.Ready(desk.Overlay)); // a big move can be had: the frames of gold
                Take(uses, "BattleOverlay/Fight", desk.Overlay.Sheet.Pieces(), desk.Glass);
            }

            var facts = new JObject
            {
                ["pictures"] = new JObject(uses.OrderBy(u => u.Key, StringComparer.Ordinal).Select(u => new JProperty(u.Key, u.Value.Json()))),
                ["sounds"] = new JArray(Cues().Concat(Blows()).Concat(Tracks())),
            };
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, "facts.json"), facts.ToString());
            return facts;
        }

        private static void Take(Dictionary<string, Use> uses, string page, IEnumerable<Piece> pieces, Glass glass)
        {
            var all = pieces.Where(p => p.Box.Width > 0 && p.Box.Height > 0).ToArray();
            for (var i = 0; i < all.Length; i++)
            {
                if (all[i].Kind == PieceKind.Word || all[i].Picture == "") continue;
                if (!uses.TryGetValue(all[i].Picture, out var use)) uses[all[i].Picture] = use = new Use();
                use.Take(page, all[i], glass, all.Skip(i + 1).Any(w => w.Kind == PieceKind.Word && w.Text != "" && Lies(w.Box, all[i].Box)));
            }
        }

        private static bool Lies(Box word, Box on) => word.MiddleX > on.X && word.MiddleX < on.Right && word.MiddleY > on.Y && word.MiddleY < on.Bottom;

        /// <summary>The menus and the moments beside a blow: each file that is there, and a name for the first one where none is.</summary>
        private static IEnumerable<JObject> Cues() => ((Cue[])Enum.GetValues(typeof(Cue))).SelectMany(c => Enumerable.Range(0, CueFiles.Most).Where(v => v == 0 || File.Exists(Meter.FileOf(c, v)))
            .Select(v => Heard("cue", "Cue." + c + (v == 0 ? "" : " " + (v + 1)), CueFiles.Of(c, v), Meter.FileOf(c, v))));

        /// <summary>The blows, the portal, and what swells before an Arts: each file under the kind of blow that plays it.</summary>
        private static IEnumerable<JObject> Blows() => BlowSounds.Families.SelectMany(f => Enumerable.Range(0, BlowSounds.CountOf(f)).Select(v =>
            Heard("blow", KindOf(f) + " " + f.Replace('_', ' ') + " " + (v + 1), BlowSounds.FileOf(f, v), Meter.Folder("Impact", "Resources", BlowSounds.FileOf(f, v) + ".wav"))));

        private static string KindOf(string family)
        {
            foreach (var sound in ((Sound[])Enum.GetValues(typeof(Sound))).Where(s => s != Sound.None))
                foreach (var element in (Game.Sim.Element[])Enum.GetValues(typeof(Game.Sim.Element)))
                    foreach (var touch in (Touch[])Enum.GetValues(typeof(Touch)))
                        if (BlowSounds.FamilyOf(sound, element, touch) == family) return "Sound." + sound;
            return "Sound.Rise";
        }

        private static IEnumerable<JObject> Tracks() => ((Track[])Enum.GetValues(typeof(Track))).SelectMany(t => new[] { false, true }.Where(upper => !upper || t == Track.GiantBoss).Select(upper =>
            new JObject { ["kind"] = "music", ["id"] = "Track." + t + (upper ? " upper" : ""), ["file"] = MusicMix.FileOf(t, upper), ["loops"] = MusicMix.GoesRound(t) }));

        /// <summary>A copy of ours to hear. In one channel, as the game wants a file from a person, so its level is the one that such a file must have.</summary>
        private static JObject Heard(string kind, string id, string file, string ours)
        {
            Directory.CreateDirectory(Path.Combine(Folder, "stand-ins"));
            var wav = "stand-ins/" + id.Replace('.', '_').Replace(' ', '_') + ".wav";
            var wave = Meter.Of(ours);
            File.WriteAllBytes(Path.Combine(Folder, wav), Wav(wave.Left.Zip(wave.Right, (l, r) => (l + r) / 2).ToArray(), Wave.Rate));
            return new JObject { ["kind"] = kind, ["id"] = id, ["file"] = file, ["standIn"] = wav, ["seconds"] = Math.Round(wave.Seconds, 2) };
        }

        /// <summary>One channel, 16 bits.</summary>
        internal static byte[] Wav(float[] wave, int rate)
        {
            using var stream = new MemoryStream();
            using var to = new BinaryWriter(stream, Encoding.ASCII);
            to.Write(Encoding.ASCII.GetBytes("RIFF"));
            to.Write(36 + wave.Length * 2);
            to.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            to.Write(16);
            to.Write((short)1);
            to.Write((short)1);
            to.Write(rate);
            to.Write(rate * 2);
            to.Write((short)2);
            to.Write((short)16);
            to.Write(Encoding.ASCII.GetBytes("data"));
            to.Write(wave.Length * 2);
            foreach (var v in wave) to.Write((short)Math.Round(Math.Clamp(v, -1, 1) * 32767));
            to.Flush();
            return stream.ToArray();
        }

        /// <summary>One picture over all pages.</summary>
        private sealed class Use
        {
            private readonly SortedSet<string> _pages = new(StringComparer.Ordinal), _tints = new(StringComparer.Ordinal);
            private (float W, float H) _least = (float.MaxValue, 0), _most;
            private float _left, _top, _right = 1, _bottom = 1;
            private bool _isPlain, _hasWords, _isTurned, _isCut;
            private float _pulled;

            public void Take(string page, Piece piece, Glass glass, bool words)
            {
                _pages.Add(page);
                if (piece.Tint == "") _isPlain = true;
                else _tints.Add(piece.Tint);
                _hasWords |= words;
                _isTurned |= piece.Turn != 0;
                var (w, h) = (piece.Box.Width, piece.Box.Height);
                if (w * h < _least.W * _least.H || _least.H == 0) _least = (w, h);
                if (w * h > _most.W * _most.H) _most = (w, h);
                if (piece.Cover) Cut(piece.Picture, w, h);
                else if (Size(piece.Picture) is { } size) _pulled = Math.Max(_pulled, Math.Abs((float)Math.Log(w / h * size.H / size.W)));
                _isCut |= piece.Cover;
                // A ground behind everything: the notch and the bar at the foot lie on it.
                if (h >= glass.Height * .9f && w >= glass.Width * .9f)
                {
                    _top = Math.Max(_top, (glass.Above - piece.Box.Y) / h);
                    _bottom = Math.Min(_bottom, (glass.Height - glass.Below - piece.Box.Y) / h);
                }
            }

            /// <summary>It keeps its shape and fills its place from the middle, so two sides are cut: CanvasSurface does the same.</summary>
            private void Cut(string picture, float w, float h)
            {
                if (Size(picture) is not { } size) return;
                var scale = Math.Max(w / size.W, h / size.H);
                float x = (1 - w / scale / size.W) / 2, y = (1 - h / scale / size.H) / 2;
                (_left, _right, _top, _bottom) = (Math.Max(_left, x), Math.Min(_right, 1 - x), Math.Max(_top, y), Math.Min(_bottom, 1 - y));
            }

            public JObject Json() => new()
            {
                ["pages"] = new JArray(_pages),
                ["tints"] = new JArray(_tints),
                ["plain"] = _isPlain,
                ["words"] = _hasWords,
                ["turned"] = _isTurned,
                ["cut"] = _isCut,
                ["pulled"] = Math.Round(Math.Exp(_pulled) - 1, 3), // how far its place is from its own shape: .1 is a tenth
                ["least"] = new JArray(Math.Round(_least.W), Math.Round(_least.H)),
                ["most"] = new JArray(Math.Round(_most.W), Math.Round(_most.H)),
                ["seen"] = new JArray(new[] { _left, _top, _right, _bottom }.Select(v => Math.Round(v, 4))),
            };
        }

        private static readonly Lazy<Dictionary<string, string>> Files = new(() => Directory.GetFiles(Path.Combine(ClientFolder.Path, "Assets"), "*.png", SearchOption.AllDirectories)
            .Where(f => f.Replace('\\', '/').Contains("/Resources/Looks/Plain/Pictures/", StringComparison.Ordinal)).GroupBy(f => Path.GetFileNameWithoutExtension(f)!).ToDictionary(f => f.Key, f => f.First()));

        public static (int W, int H)? Size(string picture) => Files.Value.TryGetValue(picture, out var file) && File.ReadAllBytes(file) is var png && !IsPointer(png) ? SizeOf(png) : null;

        /// <summary>Git LFS has not brought it: the check on GitHub fetches no large pictures.</summary>
        public static bool IsPointer(byte[] file) => file.Length < 300 && Encoding.ASCII.GetString(file).StartsWith("version https://git-lfs", StringComparison.Ordinal);

        public static (int W, int H) SizeOf(byte[] png) => (png[16] << 24 | png[17] << 16 | png[18] << 8 | png[19], png[20] << 24 | png[21] << 16 | png[22] << 8 | png[23]);
    }
}
