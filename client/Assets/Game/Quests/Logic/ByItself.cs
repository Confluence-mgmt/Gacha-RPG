using System;
using System.Collections.Generic;
using System.Linq;
using Game.App;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Grpc.Core;
using Unlock = Game.Contracts.Unlock;

namespace Game.Quests
{
    /// <summary>
    /// One stage again and again, or a chapter stage after stage, without a tap (spec 6.9). Who begins one calls Begin. Results/ counts each fight, asks
    /// WhyStop after it and begins the next one. What it may cost, what is open and what was won only the server decides, fight by fight.
    /// </summary>
    public static class ByItself
    {
        /// <summary>A free week that ends so soon counts as over: the next fight must not cost what the player was told is free.</summary>
        public const long FreeMarginMs = 60_000;

        private static ByItselfKeeper _keeper = new ByItselfKeeper(null, _ => { });

        /// <summary>Results sets one that lasts, a test its own.</summary>
        public static ByItselfKeeper Keeper
        {
            get => _keeper;
            set
            {
                _keeper = value;
                AccountPlaces.AddMemory("ByItself", value.ForgetMemory);
            }
        }

        /// <summary>Told with every change whether fights follow by themselves now: nobody touches the glass then, and it must not go dark. Results sets it.</summary>
        public static Action<bool>? Awake { get; set; }

        /// <summary>The one of this player: it goes on, or he has not seen yet what it brought. Null: there is none.</summary>
        public static ByItselfRun? Now => Keeper.Of(SignIn.Player);

        /// <summary>The one that this fight belongs to.</summary>
        public static ByItselfRun? Of(Guid token) => Now is { } run && run.Token == token ? run : null;

        /// <summary>Something about it is new.</summary>
        public static void Keep(ByItselfRun run)
        {
            Keeper.Keep(run);
            Awake?.Invoke(run.GoesOn);
        }

        public static void Forget(ByItselfRun run)
        {
            if (Keeper.Of(run.Player) != run) return;
            Keeper.Forget(run.Player);
            Awake?.Invoke(false);
        }

        /// <summary>The fight that runs ends as always, and no other one comes.</summary>
        public static void Stop(ByItselfRun run, string why, long count = 0, string what = "")
        {
            run.Stop(why, count, what);
            Keep(run);
        }

        /// <summary>Nothing was fought yet, so there is nothing to tell. Otherwise it ends here.</summary>
        public static void Drop(ByItselfRun? run, string why)
        {
            if (run == null) return;
            if (run.Fights == 0) Forget(run);
            else Stop(run, why);
        }

        /// <summary>Another player signed in, or nobody is. What went on for the one before is over, and the glass may go dark.</summary>
        public static void PlayerChanged()
        {
            if (SignIn.IsIn)
                foreach (var run in Keeper.Others(SignIn.Player)) Drop(run, TextIds.StopLeft);
            Awake?.Invoke(SignIn.IsIn && Now is { GoesOn: true });
        }

        /// <summary>In the first session every page has one thing to do, and this would be another one.</summary>
        public static bool IsOffered(MenuDesk desk) => desk.Player.Loaded && desk.Player.Progress.Session.Step == SessionStep.Finished;

        /// <summary>The first fight of many. Whoever calls it has looked whether that one can begin.</summary>
        public static void Begin(MenuDesk desk, string stage, long[] team, bool next, int most, string config, Action otherConfig)
        {
            if (IsBoxFull(desk))
            {
                desk.Open(new MessagePopUp(desk.Words.Text(TextIds.KeepGoing), desk.Words.Text(TextIds.StopBoxFull), desk.Words.Text(TextIds.Ok)));
                return;
            }
            var run = new ByItselfRun(SignIn.Player, stage, team, next, most, desk.Player.Rank.Rank, Unlocked(desk).ToArray(), Stages.Row(desk, stage)?.Story != null && Stages.IsFree(desk), config);
            Keep(run);
            QuestFight.Start(desk, stage, team, true, config, otherConfig, run);
        }

        /// <summary>The stage of the next fight after this one was won.</summary>
        public static string? After(MenuDesk desk, ByItselfRun run) => run.Next ? NextOf(desk, run.Stage) : run.Stage;

        /// <summary>After a win, when everything about the player was asked for anew. Null: the next fight can begin.</summary>
        public static (string Why, long Count, string What)? WhyStop(MenuDesk desk, ByItselfRun run)
        {
            foreach (var what in Unlocked(desk))
                if (!run.Open.Contains(what)) return (TextIds.StopUnlock, 0, TextIds.Unlock + what.ToString().ToLowerInvariant());
            if (run.RankAfter > run.RankBefore) return (TextIds.StopRankUp, run.RankAfter, "");
            if (run.InMail || IsBoxFull(desk)) return (TextIds.StopBoxFull, 0, "");
            if (run.Most > 0 && run.Fights >= run.Most) return (TextIds.StopDone, run.Fights, "");
            if (!(After(desk, run) is { } next)) return (TextIds.StopChapterEnd, 0, "");
            var stage = Stages.Row(desk, next)!;
            if (stage.Story != null && Stages.Known(desk, next) == null) return (TextIds.StopNotOpen, 0, "");
            if (run.Free && stage.Energy > 0 && desk.Player.Daily.Energy.StoryFreeUntilMs <= desk.Now.ToUnixTimeMilliseconds() + FreeMarginMs) return (TextIds.StopNotFree, 0, "");
            if (desk.Player.EnergyAt(desk.Now).Points < Stages.Cost(desk, stage)) return (TextIds.StopEnergy, 0, "");
            return null;
        }

        /// <summary>The sentence.</summary>
        public static string? Says(MenuDesk desk, ByItselfRun run) => run.Why == null ? null
            : desk.Words.Text(run.Why, ("stage", Stages.Name(desk, run.Stage)), ("count", Written.Number(run.WhyCount)), ("what", run.WhyWhat.Length == 0 ? "" : desk.Words.Text(run.WhyWhat)));

        /// <summary>No fight came of a start. About the first one the player hears as always, and nothing of the run stays.</summary>
        internal static void NotBegun(ByItselfRun? run, RpcException fault)
        {
            if (run == null) return;
            if (run.Fights == 0)
            {
                // Without an answer the player has Retry, and it may still begin. Whatever else the server says, it did not.
                if (ServerFaults.Of(fault) != ServerFault.NoAnswer) Forget(run);
                return;
            }
            Stop(run, ServerFaults.Of(fault) == ServerFault.NoAnswer ? TextIds.StopNoLine : ServerFaults.CodeOf(fault) == DailyErrorCodes.NotEnoughEnergy ? TextIds.StopEnergy : TextIds.StopNotBegun);
        }

        /// <summary>The one after it in its chapter, a Hard one after a Hard one. Null: it is the last, or a stage without a chapter.</summary>
        public static string? NextOf(MenuDesk desk, string id)
        {
            if (!(Stages.Row(desk, id)?.Story is { } story)) return null;
            return Stages.Of(desk, story.Chapter).Where(s => s.Story!.HardOf != null == (story.HardOf != null)).FirstOrDefault(s => s.Story!.Number > story.Number)?.Id;
        }

        /// <summary>The stages in their order, from this one on: as many as fights are asked for, or up to the end of the chapter.</summary>
        public static IReadOnlyList<Stage> Way(MenuDesk desk, string first, bool next, int most)
        {
            var way = new List<Stage>();
            for (var id = first; id != null && Stages.Row(desk, id) is { } stage && (most == 0 || way.Count < most); id = next ? NextOf(desk, id) : id)
            {
                way.Add(stage);
                if (!next && most == 0) break; // it has no end
            }
            return way;
        }

        private static bool IsBoxFull(MenuDesk desk) => desk.Player.Units.Count >= desk.Player.Box.UnitPlaces || desk.Player.Items.Count >= desk.Player.Box.ItemPlaces;

        private static IEnumerable<Unlock> Unlocked(MenuDesk desk) => desk.Player.Progress.Unlocks.Where(u => u.Open).Select(u => u.What);
    }
}
