using System;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Net;
using NUnit.Framework;
using NUnit.Framework.Interfaces;

[assembly: Game.Client.Tests.AsInTheEditor]

namespace Game.Client.Tests
{
    /// <summary>
    /// Before each test the windows of Apple and Google are there, as in Unity's editor: there MoveAccountFeature.Register brings them before the first test, and in plain dotnet nobody calls it. So
    /// a test that starts the app has to say which windows its phone has. Without this, thirty tests were green here and red in Unity (run 52299310318).
    /// </summary>
    [AttributeUsage(AttributeTargets.Assembly)]
    public sealed class AsInTheEditorAttribute : Attribute, ITestAction
    {
        public ActionTargets Targets => ActionTargets.Test;

        /// <summary>It comes before SetUp: AsInTheEditorTests.</summary>
        public void BeforeTest(ITest test) => LoginWindows.Use(new Windows());

        public void AfterTest(ITest test) { }

        /// <summary>As EditorOnlySignIn: both are there. A test that opens one has forgotten to bring its own.</summary>
        private sealed class Windows : ILoginWindows
        {
            public bool Has(LoginProvider provider) => true;
            public Task<LoginAnswer> AskAsync(LoginProvider provider, SignInNumber number, DateTimeOffset serverNow) => throw new InvalidOperationException("a test opened the real window of " + provider);
            public void Cancel() { }
        }
    }

    public sealed class AsInTheEditorTests
    {
        private bool _wasThere;

        [SetUp]
        public void Look() => _wasThere = LoginWindows.Now.Has(LoginProvider.Apple) && LoginWindows.Now.Has(LoginProvider.Google);

        [Test]
        public void TheWindowsAreThereBeforeSetUp() => Assert.IsTrue(_wasThere);
    }
}
