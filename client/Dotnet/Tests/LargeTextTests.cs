using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// Every page of the app with the largest words (spec 14.4), on every glass. Nobody has to add a page here: each test that writes a page
    /// down for the preview is found by itself, run once with words as drawn and once with the largest, and the two are compared.
    /// </summary>
    [NonParallelizable]
    public sealed class LargeTextTests
    {
        private const float Largest = 1.3f;

        private static readonly MethodInfo Writes = typeof(PreviewFile).GetMethod(nameof(PreviewFile.Write))!;

        private sealed record Page(string Name, IReadOnlyList<Piece> Pieces, Look Look, Glass Glass);

        /// <summary>The tests of all features that come by at PreviewFile.Write, however deep inside.</summary>
        public static IEnumerable<TestCaseData> Tests() =>
            typeof(LargeTextTests).Assembly.GetTypes().Where(t => t != typeof(LargeTextTests) && !t.IsAbstract).SelectMany(t => t.GetMethods())
                .Where(m => m.IsDefined(typeof(TestAttribute)) && Reaches(m)).OrderBy(m => m.DeclaringType!.FullName + m.Name, StringComparer.Ordinal)
                .Select(m => new TestCaseData(m).SetArgDisplayNames(m.DeclaringType!.Namespace!.Split('.')[1] + "." + m.DeclaringType.Name + "." + m.Name));

        [TestCaseSource(nameof(Tests))]
        public async Task EveryPageFits(MethodInfo test)
        {
            var drawn = await PagesOf(test, 1);
            var large = await PagesOf(test, Largest);
            CollectionAssert.IsSubsetOf(drawn.Keys, large.Keys); // a longer list may have an end of its own
            Assert.IsNotEmpty(large);
            CollectionAssert.IsEmpty(large.Values.SelectMany(p => Faults(p, drawn.GetValueOrDefault(p.Name))).Distinct().ToArray());
            foreach (var page in large.Values) TestContext.Out.WriteLine(Grown(page));
        }

        [Test]
        public void EveryFeatureWithPagesIsHere() =>
            CollectionAssert.IsSubsetOf(new[] { "ArenaScreens", "Boot", "Equip", "Home", "MenuPages", "MoneyPages", "MoveAccount", "PlayerNameScreen", "Quests", "RaidScreens", "Results", "RoomScreens", "ShopScreens", "Story", "SummonScreens", "TestBuild", "Town", "UiKit", "Units" },
                Tests().Select(t => ((MethodInfo)t.Arguments[0]!).DeclaringType!.Namespace!.Split('.')[1]).Distinct());

        private static string Grown(Page page)
        {
            var words = page.Pieces.Where(p => p.Kind == PieceKind.Word && p.Text.Any(char.IsLetter)).ToArray();
            return $"GROWN {page.Name} {words.Length} words, mean {(words.Length == 0 ? 1 : words.Average(w => w.Scale)):0.00}, as drawn: {string.Join(" | ", words.Where(w => w.Scale == 1).Select(w => w.Id + "=" + w.Text).Take(6))}";
        }

        private static IEnumerable<string> Faults(Page page, Page? drawn)
        {
            var before = new Dictionary<string, Piece>();
            foreach (var p in drawn?.Pieces ?? Array.Empty<Piece>()) before.TryAdd(p.Id, p);
            var words = page.Pieces.Where(p => p.Kind == PieceKind.Word && p.Text != "" && p.Box.Width > 0).ToArray();
            foreach (var w in words)
            {
                if (w.Scale < 1) yield return $"{page.Name}: {w.Id} is smaller than drawn";
                if (w.Scale > 1 && !Larger.Fits(w, page.Look.Role(w), Letters.Width)) yield return $"{page.Name}: {w.Id} is cut off: {w.Text}";
            }
            // Where two words lie on each other now, they did so before.
            for (var i = 0; i < words.Length; i++)
                for (var j = 0; j < i; j++)
                    if (words[i].Window != null == (words[j].Window != null) && Touch(Ink(words[i], page.Look), Ink(words[j], page.Look)) && before.TryGetValue(words[i].Id, out var a) && before.TryGetValue(words[j].Id, out var b)
                        && !Touch(Ink(a, drawn!.Look), Ink(b, drawn.Look)) && !IsHidden(words[j], words[i], page)) yield return $"{page.Name}: {words[i].Id} '{words[i].Text}' lies on {words[j].Id} '{words[j].Text}'";
            // Only what lies on top of the last dark sheet takes a finger.
            var top = page.Pieces.ToList().FindLastIndex(p => p.Counts == "scrim");
            var hits = page.Pieces.Skip(top + 1).Where(p => p.Hit != null).Select(p => (p.Id, Box: p.Window is { } w ? p.Hit!.Value.Within(w) : p.Hit)).Where(h => h.Box != null).ToArray();
            for (var i = 0; i < hits.Length; i++)
                for (var j = 0; j < i; j++)
                    if (hits[i].Box!.Value.Within(hits[j].Box!.Value) is { Width: > 1, Height: > 1 } && Old(hits[i].Id) is { } a && Old(hits[j].Id) is { } b && a.Within(b) is not { Width: > 1, Height: > 1 })
                        yield return $"{page.Name}: a finger on {hits[i].Id} is on {hits[j].Id} too";

            // Without the window: in the taller list another row may stand under Back.
            Box? Old(string id) => before.TryGetValue(id, out var p) && p.Window == null ? p.Hit : null;
        }

        /// <summary>Something is painted over the first one before the other comes: a dark sheet, a pop-up, a picture as large as the glass.</summary>
        private static bool IsHidden(Piece under, Piece over, Page page) =>
            Ink(under, page.Look) is { } ink && page.Pieces.SkipWhile(p => p != under).TakeWhile(p => p != over)
                .Any(p => p.Kind == PieceKind.Picture && (p.Cover || p.Counts is "box" or "scrim") && p.Box.Holds(ink.X, ink.Y) && p.Box.Holds(ink.Right, ink.Bottom));

        private static bool Touch(Box? a, Box? b) => a is { } x && b is { } y && x.Within(y) is { Width: > 2, Height: > 2 };

        /// <summary>Where the letters are: from the top of the capitals to a little under the line.</summary>
        private static Box? Ink(Piece p, Look look)
        {
            var role = look.Role(p);
            var lines = p.Lines ? Wrap.Lines(p.Text, p.Box.Width, s => Letters.Width(s, role)) : new[] { p.Text };
            var wide = lines.Max(l => Letters.Width(l, role));
            var high = role.Size * (.7f + (lines.Count - 1) * Wrap.Lead);
            var top = p.Lines ? p.Box.Y + role.Size * .25f : p.Box.MiddleY - high / 2;
            var ink = new Box(p.Align == "left" ? p.Box.X : p.Align == "right" ? p.Box.Right - wide : p.Box.MiddleX - wide / 2, top, wide, high);
            return p.Window is { } w ? ink.Within(w) : ink;
        }

        private static async Task<Dictionary<string, Page>> PagesOf(MethodInfo test, float letters)
        {
            var pages = new Dictionary<string, Page>();
            KitFiles.LetterScale = letters;
            PreviewFile.Reader = (screen, glass, pieces, look, size) => pages[look.Name + " " + screen + " " + glass] = new Page(screen + " " + glass, pieces, look, size);
            var fixture = Activator.CreateInstance(test.DeclaringType!)!;
            try
            {
                foreach (var m in Around<SetUpAttribute>(test)) await Run(m, fixture, null);
                foreach (var with in With(test)) await Run(test, fixture, with);
            }
            finally
            {
                foreach (var m in Around<TearDownAttribute>(test)) await Run(m, fixture, null);
                (KitFiles.LetterScale, PreviewFile.Reader) = (1, null);
                (fixture as IDisposable)?.Dispose();
            }
            return pages.Values.ToDictionary(p => p.Name + (p.Look.Name == Look.Plain ? "" : " " + p.Look.Name), p => p with { Name = p.Name + (p.Look.Name == Look.Plain ? "" : " " + p.Look.Name) });
        }

        private static IEnumerable<MethodInfo> Around<T>(MethodInfo test) where T : Attribute =>
            test.DeclaringType!.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Where(m => m.IsDefined(typeof(T)));

        private static IEnumerable<object?[]?> With(MethodInfo test)
        {
            var cases = test.GetCustomAttributes<TestCaseAttribute>().Select(c => (object?[]?)c.Arguments).ToArray();
            return cases.Length > 0 ? cases : new object?[]?[] { null };
        }

        private static async Task Run(MethodInfo method, object fixture, object?[]? with)
        {
            try { if (method.Invoke(fixture, with) is Task task) await task; }
            catch (TargetInvocationException e) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException!).Throw(); }
        }

        /// <summary>Follows every method of our own that this one names, down to PreviewFile.Write.</summary>
        private static bool Reaches(MethodBase from)
        {
            var seen = new HashSet<MethodBase>();
            var next = new Stack<MethodBase>();
            next.Push(from);
            while (next.Count > 0)
            {
                var m = next.Pop();
                if (!seen.Add(m)) continue;
                if (m == Writes) return true;
                if (m.GetCustomAttribute<StateMachineAttribute>() is { } machine) next.Push(machine.StateMachineType.GetMethod("MoveNext", BindingFlags.Instance | BindingFlags.NonPublic)!);
                foreach (var named in Named(m)) next.Push(named);
            }
            return false;
        }

        private static readonly Dictionary<MethodBase, MethodBase[]> Known = new();

        /// <summary>The methods whose token stands in its code. A number that looks like one only makes us run a test too many.</summary>
        private static MethodBase[] Named(MethodBase method)
        {
            if (Known.TryGetValue(method, out var known)) return known;
            var found = new List<MethodBase>();
            var code = method.GetMethodBody()?.GetILAsByteArray() ?? Array.Empty<byte>();
            for (var i = 1; i + 4 <= code.Length; i++)
            {
                if (code[i + 3] is not (0x06 or 0x2B) || code[i - 1] is not (0x28 or 0x6F or 0x73 or 0x06)) continue; // call, callvirt, newobj, ldftn
                try
                {
                    var to = method.Module.ResolveMethod(BitConverter.ToInt32(code, i), method.DeclaringType!.GetGenericArguments(), method.IsGenericMethod ? method.GetGenericArguments() : null)!;
                    if (to.Module == method.Module) found.Add(to is MethodInfo { IsGenericMethod: true } g ? g.GetGenericMethodDefinition() : to);
                }
                catch (Exception e) when (e is ArgumentException or BadImageFormatException) { }
            }
            return Known[method] = found.ToArray();
        }
    }
}
