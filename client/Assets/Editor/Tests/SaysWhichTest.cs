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
