using System;
using System.Collections.Generic;
using Game.Contracts;
using Game.Net.Tests;

namespace Game.PlayerNameScreen.Tests
{
    /// <summary>The server's side of choosing a name, for a player who may.</summary>
    public sealed class NameCalls
    {
        public const long Days30 = 30 * 86_400_000L;

        public NameCalls(FakePlayer player)
        {
            player.Server.Change<ChooseNameRequest, MyNameReply>("IPlayerNameService/ChooseName", r =>
            {
                Sent.Add(r.Name);
                if (Refuses != null) throw FakeServer.Refused(Refuses);
                var now = player.Server.TimeMs;
                var first = player.Name.Name == "";
                return player.Name = new MyNameReply { Name = r.Name.Trim(), Tag = player.Name.Tag, NowMs = now, Refused = first ? null : PlayerNamesErrorCodes.TooSoon, NextChangeAtMs = first ? 0 : now + Days30 };
            });
        }

        /// <summary>The code with which it refuses every name.</summary>
        public string? Refuses { get; set; }

        public List<string> Sent { get; } = new List<string>();
    }
}
