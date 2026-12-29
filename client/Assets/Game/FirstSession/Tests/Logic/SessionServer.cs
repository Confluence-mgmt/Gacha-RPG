using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Contracts;
using Game.Net.Tests;
using GameConfig = Game.Config.GameConfig;

namespace Game.FirstSession.Tests
{
    /// <summary>
    /// A new player behind the usual calls, led as the real server leads him (Progress/FirstSession.cs): each step once, in its order, with the mark of what was
    /// seen, and a draw that is saved before its answer goes out. The calls of the quests, of growing and of the equipment have to be there already.
    /// </summary>
    public sealed class SessionServer
    {
        public static readonly string[] Pool = { "u04", "u05", "u07", "u08", "u10", "u14", "u15" };

        private readonly FakePlayer _player;
        private readonly GameConfig _config;
        private int _seen = 1;

        public SessionServer(FakePlayer player, GameConfig config, SessionStep at, bool age = true)
        {
            (_player, _config, HasAge) = (player, config, age);
            player.Units.Clear();
            player.Teams.Clear();
            player.Wallet.Clear();
            player.Wallet["crystals"] = 30;
            (player.Rank, player.Mail.Capacity) = (new RankProgress { Rank = 1, Need = 100 }, 10);
            player.Mail.Clear();
            player.Energy.Points = 50;
            player.Energy.StoryFreeUntilMs = player.Server.TimeMs + 7 * 86_400_000L;
            player.Progress.Stages = Array.Empty<StageInfo>();
            Info.Step = SessionStep.AgeQuestion;
            player.Server
                .Change<PassStepRequest, ProgressReply>("IProgressService/PassStep", r => Once(r.Step, r.Seen, () =>
                {
                    if (r.Step == SessionStep.AgeQuestion && !HasAge) throw No(ProgressErrorCodes.AgeNotAnswered);
                    Info.Step++;
                    return new Received(); // like the real one: with no word about crystals
                }))
                .Change<ChooseStarterRequest, ProgressReply>("IProgressService/ChooseStarter", r => Once(SessionStep.Starter, r.Seen, () =>
                {
                    if (!Info.Starters.Contains(r.Unit)) throw No(ProgressErrorCodes.UnknownStarter);
                    (Info.Starter, Info.Step) = (r.Unit, SessionStep.FreeSummon);
                    return Got(new[] { r.Unit });
                }))
                .Change<DrawFreeRequest, ProgressReply>("IProgressService/DrawFree", r => Once(SessionStep.FreeSummon, r.Seen, () =>
                {
                    if (Free.RedrawsLeft == 0 && Free.Draws > 0 && !Free.Lost) throw No(ProgressErrorCodes.NoRedrawLeft);
                    if (!Free.Lost && Free.Draws++ > 0) Free.RedrawsLeft--;
                    (Free.Lost, Free.Roll) = (false, Free.Roll + 1);
                    Free.Drawn = Enumerable.Range(0, 11).Select(i => new PulledOne { Id = Pool[(i * 3 + Free.Roll) % Pool.Length], Tier = SummonTier.Star5 }).ToArray();
                    return new Received();
                }))
                .Change<KeepFreeRequest, ProgressReply>("IProgressService/KeepFree", r => Once(SessionStep.FreeSummon, r.Seen, () =>
                {
                    if (Free.Lost) throw No(ProgressErrorCodes.DrawLost);
                    Info.Step = SessionStep.FirstStages;
                    return Got(Free.Drawn.Select(d => d.Id));
                }));
            // After every answer it looks whether a deed ends a step, as the real one does when it is asked.
            var slow = player.Server.Slow;
            player.Server.Slow = async () =>
            {
                Settle();
                if (slow != null) await slow();
                else await System.Threading.Tasks.Task.Yield();
            };
            To(at);
        }

        public bool HasAge { get; set; }

        /// <summary>Items that somebody had on before this step: they end it not.</summary>
        public HashSet<long> WornBefore { get; } = new HashSet<long>();

        public FirstSessionInfo Info => _player.Progress.Session;
        public FreeSummonInfo Free { get; } = new FreeSummonInfo
        {
            RedrawsLeft = 10,
            MultiCount = 11,
            Odds = new ChanceRow { FromPull = 1, Each = Chances(), LastOfMulti = Chances() },
        };

        /// <summary>What a phone has seen until now is old.</summary>
        public void Older() => _seen++;

        /// <summary>To this step, with what the player would have by then.</summary>
        public void To(SessionStep step)
        {
            var player = _player;
            if (step > SessionStep.Starter && Info.Starter == null)
            {
                Info.Starter = "u08";
                Got(new[] { "u08" });
            }
            if (step > SessionStep.FreeSummon && player.Units.Count < 5) Got(Pool);
            if (step > SessionStep.FirstStages && !Won("s1_1"))
            {
                Win("s1_1");
                player.Wallet["xp_small"] = 40;
                Drop();
            }
            if (step > SessionStep.Grow)
            {
                Info.LeveledUp = Info.Equipped = true;
                if (player.Teams.Count == 0) player.Teams.Add(new TeamInfo { Number = 1, Units = player.Units.Take(4).Select(u => u.Id).ToArray() });
            }
            if (step > SessionStep.LaterStages)
                foreach (var stage in new[] { "s1_2", "s1_3" }) Win(stage);
            Info.Step = step;
            Settle();
        }

        /// <summary>The two worn items that the first stage always brings.</summary>
        public void Drop()
        {
            var items = _player.Items;
            foreach (var item in new[] { "eq_worn_clapper_spear", "eq_worn_storm_glass" }) items.Add(new ItemInfo { Id = 301 + items.Count, Item = item, Level = 1 });
        }

        private Received Got(IEnumerable<string> units) => _player.Got(units.Select(u => new ItemCount { Item = u, Count = 1 }).ToArray());

        private ProgressReply Once(SessionStep step, string seen, Func<Received> act)
        {
            Settle();
            if (Info.Step != step) throw No(Info.Step > step ? ProgressErrorCodes.StepDone : ProgressErrorCodes.StepNotYet);
            if (seen != Info.Seen) throw No(ProgressErrorCodes.Changed);
            var received = act();
            _seen++;
            Settle();
            return new ProgressReply { Received = received, Progress = _player.Progress };
        }

        private Grpc.Core.RpcException No(string code) => FakeServer.Refused(code, ProgressRefused.Trailer, new ProgressRefused { Now = Info });

        private bool Won(string stage) => _player.Progress.Stages.Any(s => s.Id == stage && s.Won);
        private void Win(string stage)
        {
            Settle(stage);
            _player.Progress.Stages.Single(s => s.Id == stage).Won = true;
        }

        private void Settle(string? open = null)
        {
            var progress = _player.Progress;
            Info.LeveledUp |= _player.Units.Any(u => u.Level > 1);
            Info.Equipped |= _player.Items.Any(i => i.WornBy != 0 && !WornBefore.Contains(i.Id));
            if (Info.Step == SessionStep.FirstStages && Won("s1_1")) Info.Step = SessionStep.Grow;
            if (Info.Step == SessionStep.Grow && Info.LeveledUp && Info.Equipped) Info.Step = SessionStep.LaterStages;
            if (Info.Step == SessionStep.LaterStages && Won("s1_2") && Won("s1_3")) Info.Step = SessionStep.Home;
            Info.Starters = Info.Step == SessionStep.Starter ? new[] { "u07", "u08", "u10" } : Array.Empty<string>();
            Info.Free = Info.Step == SessionStep.FreeSummon ? Free : null;
            Info.Seen = Info.Step + "." + _seen + "." + Info.LeveledUp + Info.Equipped;
            // Only what can be played, as the real one says it.
            var last = Info.Step < SessionStep.FirstStages ? 0 : !Won("s1_1") || Info.Step < SessionStep.LaterStages ? 1 : !Won("s1_2") ? 2 : !Won("s1_3") ? 3 : 4;
            progress.Stages = _config.Tables.StageTable.All.Where(s => s.Story is { Chapter: 1, HardOf: null } && (s.Story.Number <= last || s.Id == open)).OrderBy(s => s.Story!.Number)
                .Select(s => progress.Stages.FirstOrDefault(k => k.Id == s.Id && k.Won) ?? new StageInfo { Id = s.Id, Chapter = 1, Goals = s.Story!.Goals.Select(g => new StageGoalInfo { Id = g.Id }).ToArray() }).ToArray();
            var next = progress.Stages.FirstOrDefault(s => !s.Won)?.Id;
            if (Info.Step != SessionStep.Finished) progress.Next = new NextInfo { Kind = NextKind.FirstSession, Stage = Info.Step is SessionStep.FirstStages or SessionStep.LaterStages ? next : null };
            else if (progress.Next.Kind == NextKind.FirstSession) progress.Next = new NextInfo { Kind = NextKind.Story, Stage = "s1_4" };
        }

        private static TierChance[] Chances() => new[]
        {
            new TierChance { Tier = SummonTier.Star5, Percent = "100.00", Items = Pool.Select(u => new ItemChance { Id = u, Percent = "20.00" }).ToArray() },
        };
    }
}
