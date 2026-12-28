using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Contracts;

namespace Game.Quests
{
    /// <summary>
    /// Fights that follow each other by themselves: with which team, on which stages, how often, what came in, and why it ended. The server knows
    /// nothing of it. Each fight is begun and ended as any other one, so this holds nothing of value: only what is shown, and whether to go on.
    /// </summary>
    public sealed class ByItselfRun
    {
        private const string Format = "by-itself-1";

        private readonly List<KeyValuePair<string, long>> _things = new List<KeyValuePair<string, long>>();
        private int _cost;

        /// <param name="next">True: after each win on to the next stage. False: this one again.</param>
        /// <param name="most">So many fights. 0: until something ends it.</param>
        /// <param name="open">What was unlocked at the start.</param>
        /// <param name="free">The story cost nothing when the player began it, and that is what he was told.</param>
        /// <param name="config">The one that the prices he saw came with.</param>
        public ByItselfRun(Guid player, string stage, long[] team, bool next, int most, int rank, Unlock[] open, bool free = false, string config = "") =>
            (Player, Stage, Team, Next, Most, RankBefore, RankAfter, Open, Free, Config) = (player, stage, team, next, most, rank, rank, open, free, config);

        public Guid Player { get; }

        /// <summary>The one of the fight that runs, or that was over last.</summary>
        public string Stage { get; private set; }
        public long[] Team { get; }
        public bool Next { get; }
        public int Most { get; }
        public Unlock[] Open { get; }
        public bool Free { get; }
        public string Config { get; }

        /// <summary>The fight that runs, or that was over last. Empty: the first one has not begun.</summary>
        public Guid Token { get; private set; }

        /// <summary>The end of that fight is counted below.</summary>
        public bool Counted { get; private set; }

        /// <summary>Those whose end is counted.</summary>
        public int Fights { get; private set; }
        public int Won { get; private set; }

        /// <summary>Which one runs, or was over last, from 1.</summary>
        public int Number => Counted ? Fights : Fights + 1;

        /// <summary>What the server took, less what he gave back.</summary>
        public long Energy { get; private set; }
        public long Xp { get; private set; }
        public int RankBefore { get; }
        public int RankAfter { get; private set; }

        /// <summary>Everything that came in, by its id, also what the goals gave. Without what was sold at once.</summary>
        public IReadOnlyList<KeyValuePair<string, long>> Things => _things;
        public int Sold { get; private set; }
        public long SoldGold { get; private set; }
        public bool InMail { get; private set; }

        /// <summary>The id of the sentence that says why no other fight comes. Null: it goes on. The first reason stays, but a fight that was not won says more.</summary>
        public string? Why { get; private set; }

        /// <summary>For that sentence: a number, and the id of a word.</summary>
        public long WhyCount { get; private set; }
        public string WhyWhat { get; private set; } = "";

        public bool GoesOn => Why == null;

        public long Count(string thing) => _things.FirstOrDefault(t => t.Key == thing).Value;

        /// <summary>The server has begun a fight. The same answer twice is one fight.</summary>
        internal void Began(BattleInfo battle)
        {
            if (Token == battle.Token) return;
            (Stage, Token, Counted, _cost) = (battle.Stage, battle.Token, false, battle.CostBack);
            if (Free && battle.CostBack > 0) Stop(TextIds.StopNotFree); // the clocks were not at one: at least no other one
        }

        /// <summary>False: another fight, or its end was counted before, as after the app was closed on that page.</summary>
        public bool Add(Guid token, FinishBattleReply reply)
        {
            if (!Close(token)) return false;
            Energy += _cost - reply.CostBack;
            if (reply.Result != BattleResult.Won)
            {
                if (reply.Result == BattleResult.Lost) Overrule(TextIds.StopLost);
                else Overrule(reply.CostBack > 0 ? TextIds.StopNotCountedBack : TextIds.StopNotCounted, reply.CostBack);
                return true;
            }
            Won++;
            foreach (var line in reply.Received.Lines)
            {
                Put(line.Id, line.As == ReceivedAs.UnitAsTokens ? 1 : line.Count);
                InMail |= line.MailId != 0;
            }
            if (reply.Rank != null) (Xp, RankAfter) = (Xp + reply.Rank.Gained, reply.Rank.After.Rank);
            if (reply.Sold != null) (Sold, SoldGold) = (Sold + reply.Sold.Items.Sum(i => i.Count), SoldGold + reply.Sold.Gold);
            return true;
        }

        /// <summary>The server takes the end of this fight no more. False: as in Add.</summary>
        public bool Lose(Guid token, string why)
        {
            if (!Close(token)) return false;
            Energy += _cost;
            Overrule(why);
            return true;
        }

        public void Stop(string why, long count = 0, string what = "")
        {
            if (Why == null) (Why, WhyCount, WhyWhat) = (why, count, what);
        }

        private void Overrule(string why, long count = 0) => (Why, WhyCount, WhyWhat) = (why, count, "");

        private bool Close(Guid token)
        {
            if (token != Token || Counted) return false;
            Counted = true;
            Fights++;
            return true;
        }

        private void Put(string id, long count)
        {
            var at = _things.FindIndex(t => t.Key == id);
            if (at < 0) _things.Add(new KeyValuePair<string, long>(id, count));
            else _things[at] = new KeyValuePair<string, long>(id, _things[at].Value + count);
        }

        internal void Write(BinaryWriter to)
        {
            to.Write(Format);
            to.Write(Player.ToByteArray());
            to.Write(Stage);
            to.Write(Team.Length);
            foreach (var unit in Team) to.Write(unit);
            to.Write(Next);
            to.Write(Most);
            to.Write(RankBefore);
            to.Write(Open.Length);
            foreach (var what in Open) to.Write((int)what);
            to.Write(Free);
            to.Write(Config);
            to.Write(Token.ToByteArray());
            to.Write(Counted);
            to.Write(_cost);
            to.Write(Fights);
            to.Write(Won);
            to.Write(Energy);
            to.Write(Xp);
            to.Write(RankAfter);
            to.Write(_things.Count);
            foreach (var thing in _things)
            {
                to.Write(thing.Key);
                to.Write(thing.Value);
            }
            to.Write(Sold);
            to.Write(SoldGold);
            to.Write(InMail);
            to.Write(Why ?? "");
            to.Write(WhyCount);
            to.Write(WhyWhat);
            to.Write(Format); // whole up to here
        }

        /// <summary>Null: it is of somebody else, or of another version. One that is broken throws.</summary>
        internal static ByItselfRun? Read(BinaryReader from, Guid player)
        {
            if (from.ReadString() != Format || new Guid(from.ReadBytes(16)) != player) return null;
            var stage = from.ReadString();
            var team = Many(from, from.ReadInt64);
            var (next, most, rank) = (from.ReadBoolean(), from.ReadInt32(), from.ReadInt32());
            var run = new ByItselfRun(player, stage, team, next, most, rank, Many(from, () => (Unlock)from.ReadInt32()), from.ReadBoolean(), from.ReadString());
            (run.Token, run.Counted, run._cost) = (new Guid(from.ReadBytes(16)), from.ReadBoolean(), from.ReadInt32());
            (run.Fights, run.Won, run.Energy, run.Xp, run.RankAfter) = (from.ReadInt32(), from.ReadInt32(), from.ReadInt64(), from.ReadInt64(), from.ReadInt32());
            run._things.AddRange(Many(from, () => new KeyValuePair<string, long>(from.ReadString(), from.ReadInt64())));
            (run.Sold, run.SoldGold, run.InMail) = (from.ReadInt32(), from.ReadInt64(), from.ReadBoolean());
            var why = from.ReadString();
            (run.Why, run.WhyCount, run.WhyWhat) = (why.Length == 0 ? null : why, from.ReadInt64(), from.ReadString());
            return from.ReadString() == Format ? run : null;
        }

        private static T[] Many<T>(BinaryReader from, Func<T> one)
        {
            var count = from.ReadInt32();
            if (count < 0 || count > 10_000) throw new FormatException("so many cannot be");
            var all = new T[count];
            for (var i = 0; i < count; i++) all[i] = one();
            return all;
        }
    }
}
