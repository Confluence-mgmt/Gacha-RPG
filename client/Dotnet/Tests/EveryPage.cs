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
    /// Every page of the app, as its own tests build it. Nobody has to add one here: each test of a feature that writes a page down for the
    /// preview (PreviewFile.Write) is found by itself, and run again for a player with other settings.
    /// </summary>
    internal static class EveryPage
    {
        /// <summary>Tall-Quests-list and so on, what is painted there from the back to the front, and for which look.</summary>
        internal sealed record Page(string Name, IReadOnlyList<Piece> Pieces, Look Look, Glass Glass);

        private const float Largest = 1.3f;
        private static readonly MethodInfo Writes = typeof(PreviewFile).GetMethod(nameof(PreviewFile.Write))!;
        private static readonly Dictionary<(MethodInfo, bool), Dictionary<string, Page>> Walked = new();

        public static IEnumerable<TestCaseData> Tests() =>
            typeof(EveryPage).Assembly.GetTypes().Where(t => t.Namespace != typeof(EveryPage).Namespace && !t.IsAbstract).SelectMany(t => t.GetMethods())
                .Where(m => m.IsDefined(typeof(TestAttribute)) && Reaches(m)).OrderBy(m => m.DeclaringType!.FullName + m.Name, StringComparer.Ordinal)
                .Select(m => new TestCaseData(m).SetArgDisplayNames(FeatureOf(m) + "." + m.DeclaringType!.Name + "." + m.Name));

        public static string FeatureOf(MethodInfo test) => test.DeclaringType!.Namespace!.Split('.')[1];

        /// <summary>The pages of one test. comfort: with the largest words and the shapes of the elements. Walked once, for whoever asks.</summary>
        public static async Task<Dictionary<string, Page>> Of(MethodInfo test, bool comfort) =>
            Walked.TryGetValue((test, comfort), out var pages) ? pages : Walked[(test, comfort)] = await Walk(test, comfort);

        private static async Task<Dictionary<string, Page>> Walk(MethodInfo test, bool comfort)
        {
            var pages = new Dictionary<string, Page>();
            (KitFiles.LetterScale, KitFiles.ElementShapes) = (comfort ? Largest : 1, comfort);
            PreviewFile.Reader = (screen, glass, pieces, look, size) => pages[NameOf(screen, glass, look)] = new Page(NameOf(screen, glass, look), pieces, look, size);
            var fixture = Activator.CreateInstance(test.DeclaringType!)!;
            try
            {
                foreach (var m in Around<SetUpAttribute>(test)) await Run(m, fixture, null);
                foreach (var with in With(test)) await Run(test, fixture, with);
            }
            finally
            {
                foreach (var m in Around<TearDownAttribute>(test)) await Run(m, fixture, null);
                (KitFiles.LetterScale, KitFiles.ElementShapes, PreviewFile.Reader) = (1, false, null);
                (fixture as IDisposable)?.Dispose();
            }
            return pages;
        }

        private static string NameOf(string screen, string glass, Look look) => screen + " " + glass + (look.Name == Look.Plain ? "" : " " + look.Name);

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
