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
        public void RunStarted(ITest testsToRun) { }
        public void RunFinished(ITestResult testResults) { }
        public void TestFinished(ITestResult result) { }

        public void TestStarted(ITest test)
        {
            // Without its arguments, as in ci/handover.py.
            if (!test.IsSuite) Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "test begins: {0}.{1}", test.ClassName, test.MethodName);
        }
    }
}
