using System;
using System.IO;
using Game.Contracts;
using Game.Sim;
using MessagePack;
using NUnit.Framework;

namespace Game.App.Tests
{
    /// <summary>
    /// The same file runs in dotnet and in Unity. So it shows two things: Unity compiled the one source of /sim and /shared,
    /// and it comes to the same result as the server (law 3).
    /// </summary>
    public sealed class SharedCodeTests
    {
        /// <summary>Written by dotnet in client/ci/prepare.sh, read by Unity. Not committed: every change of the sim changes it.</summary>
        private const string DotnetSays = "Dotnet/sim-result.txt";

        [Test]
        public void SimRunsInUnity()
        {
            var hash = Play(20261225).ToString("x16");
            Assert.AreEqual(hash, Play(20261225).ToString("x16"));
            Assert.AreNotEqual(hash, Play(20261226).ToString("x16"));
#if UNITY_5_3_OR_NEWER
            FileAssert.Exists(DotnetSays, "Run client/ci/prepare.sh first");
            Assert.AreEqual(File.ReadAllText(DotnetSays).Trim(), hash, "Unity and dotnet play the same battle differently");
#else
            var project = Environment.GetEnvironmentVariable("WRITE_SIM_RESULT_FOR_UNITY");
            if (!string.IsNullOrEmpty(project)) File.WriteAllText(Path.Combine(project, DotnetSays), hash);
#endif
        }

        [Test]
        public void ContractsTravelTheSame()
        {
            var sent = new LoginRequest { RequestId = new Guid("00112233-4455-6677-8899-aabbccddeeff"), DeviceSecret = new byte[] { 1, 2, 3 } };
            var bytes = MessagePackSerializer.Serialize(sent);
            Assert.AreEqual(
                "92-D9-24-30-30-31-31-32-32-33-33-2D-34-34-35-35-2D-36-36-37-37-2D-38-38-39-39-2D-61-61-62-62-63-63-64-64-65-65-66-66-C4-03-01-02-03",
                BitConverter.ToString(bytes));
            var back = MessagePackSerializer.Deserialize<LoginRequest>(bytes);
            Assert.AreEqual(sent.RequestId, back.RequestId);
            Assert.AreEqual(sent.DeviceSecret, back.DeviceSecret);
        }

        private static ulong Play(ulong seed)
        {
            var battle = Battle.Create(new BattleConfig(), Fight(), seed);
            for (var tick = 0; tick < 300; tick++) battle.Step();
            Assert.Greater(battle.State.Tick, 0);
            return battle.StateHash();
        }

        private static BattleSetup Fight()
        {
            var swing = new ActionConfig { Id = 100, DurationTicks = 10, Hits = new[] { new HitConfig { RateBp = SimInfo.FullBp } } };
            var hero = new UnitConfig { Id = 1, MaxHealth = 1_000, Attack = 5_000, Actions = new[] { swing } };
            var enemy = new UnitConfig { Id = 2, MaxHealth = 100_000, Attack = 5_000 };
            return new BattleSetup
            {
                Players = new[] { new UnitSetup { Unit = hero, StartX = 2_000, UnitSlot = 0 } },
                Waves = new[] { new WaveSetup { Enemies = new[] { new UnitSetup { Unit = enemy, StartX = 18_000 } } } },
            };
        }
    }
}
