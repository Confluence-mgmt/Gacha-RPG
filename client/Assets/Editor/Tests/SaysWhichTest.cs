using System;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework.Interfaces;
using UnityEngine;
using UnityEngine.TestRunner;

[assembly: TestRunCallback(typeof(Game.Editor.Tests.SaysWhichTest))]

namespace Game.Editor.Tests
{
    /// <summary>
    /// Writes the name of each test into Unity's log before it runs, in edit and in play mode. When one hangs there is no report, and
    /// ci/unity-tests.sh takes the name from here.
    /// </summary>
    public sealed class SaysWhichTest : ITestRunCallback
    {
        private StackTraceLogType _before;

        /// <summary>A Debug.Log brings 30 lines of stack with it, and the end of the log is all there is of a run that hangs.</summary>
        public void RunStarted(ITest testsToRun)
        {
            _before = Application.GetStackTraceLogType(LogType.Log);
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            // ci/unity-tests.sh holds this against the report, and has it when a call is cut off or crashes and leaves none.
            var assemblies = Told("-assemblyNames");
            var without = (Told("-testFilter") ?? Array.Empty<string>()).Select(w => w.TrimStart('!')).ToArray();
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "tests there are: {0}", Count(testsToRun, assemblies, without, Environment.GetEnvironmentVariable("GAME_PICTURES") == "1", false));
        }

        private static string[]? Told(string what)
        {
            var told = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(told, what);
            return at >= 0 && at + 1 < told.Length ? told[at + 1].Split(';') : null;
        }

        /// <summary>Those of this call: Unity hands over the tests of all assemblies, with pictures and without, before its own filter (PlaymodeTestsController). The script only ever leaves tests out by a filter with "!".</summary>
        private static int Count(ITest test, string[]? assemblies, string[] without, bool pictures, bool isPicture)
        {
            isPicture |= test.Properties.ContainsKey("Category") && test.Properties["Category"].Contains("Pictures");
            if (test.IsSuite) return test.Tests.Sum(t => Count(t, assemblies, without, pictures, isPicture));
            return isPicture == pictures && (assemblies == null || assemblies.Contains(test.TypeInfo?.Assembly.GetName().Name)) && !without.Any(w => Regex.IsMatch(test.FullName, w)) ? 1 : 0;
        }

        public void RunFinished(ITestResult testResults) => Application.SetStackTraceLogType(LogType.Log, _before);

        public void TestFinished(ITestResult result) { }

        public void TestStarted(ITest test)
        {
            // Without its arguments, as in ci/handover.py.
            if (!test.IsSuite) Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "test begins: {0}.{1}", test.ClassName, test.MethodName);
        }
    }
}
