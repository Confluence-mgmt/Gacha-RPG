#if UNITY_EDITOR || !UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Game.Net;
using Newtonsoft.Json;

namespace Game.BuildInfo
{
    /// <summary>
    /// What a build for phones is told on the command line, checked before Unity begins: -kind test|store, -as apk|aab, -number (always a
    /// higher one), -server https://... (without one a test build looks for the server that a tester runs at home, tools/playtest, and only a test build may say http). Never in an app: the whole file is for the editor.
    /// </summary>
    public sealed class BuildOrder
    {
        /// <summary>For tests only. It is never used in a store, so it can lie on a phone beside the real game.</summary>
        public const string TestId = "dev.gacharpg.test";

        /// <summary>OPEN: the person chooses it, once. A later change is another app, and what the old one kept on the phone is lost.</summary>
        public const string StoreId = "";

        /// <summary>With this word the code of the test fight is compiled in: Assets/Game/TestBuild.</summary>
        private const string TestDefine = "GAME_TEST_BUILD";

        /// <summary>The highest that Google Play takes: https://developer.android.com/studio/publish/versioning</summary>
        private const int HighestNumber = 2_100_000_000;

        private BuildOrder(bool isTest, string id, bool isBundle, int number, string settings) =>
            (IsTest, Id, Defines, IsBundle, Number, Settings) = (isTest, id, isTest ? new[] { TestDefine } : Array.Empty<string>(), isBundle, number, settings);

        /// <summary>For testers. Else for the store.</summary>
        public bool IsTest { get; }

        public string Id { get; }
        public string[] Defines { get; }

        /// <summary>An .aab, which Google Play wants. Else an .apk, which a phone can install.</summary>
        public bool IsBundle { get; }

        public int Number { get; }

        /// <summary>For Net/Resources/app-settings.json.</summary>
        public string Settings { get; }

        /// <exception cref="FormatException">With the reason.</exception>
        public static BuildOrder Read(IReadOnlyList<string> arguments, string storeId = StoreId)
        {
            string? Word(string name)
            {
                var places = Enumerable.Range(0, arguments.Count).Where(i => arguments[i] == name).ToArray();
                if (places.Length == 0) return null;
                if (places.Length > 1 || places[0] + 1 >= arguments.Count) throw new FormatException($"{name} needs one value, once");
                return arguments[places[0] + 1];
            }

            var isTest = Word("-kind") switch { "test" => true, "store" => false, _ => throw new FormatException("say for whom: -kind test or -kind store") };
            var isBundle = Word("-as") switch { "aab" => true, "apk" => false, _ => throw new FormatException("say what: -as apk or -as aab") };
            if (!int.TryParse(Word("-number"), NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number < 1 || number > HighestNumber)
                throw new FormatException($"say which build it is: -number, from 1 to {HighestNumber}");
            if (!isTest && (storeId == "" || storeId == TestId))
                throw new FormatException("the id for the store is not chosen yet, and it can never change later. The person decides: BuildOrder.StoreId");
            var server = Word("-server") ?? (isTest ? HouseServer.Usual : throw new FormatException("a build for the store needs the address of the server: -server https://..."));
            var settings = JsonConvert.SerializeObject(new { server, store = "" });
            AppSettings.ReadForBuild(settings, isTest);
            return new BuildOrder(isTest, isTest ? TestId : storeId, isBundle, number, settings);
        }
    }
}
#endif
