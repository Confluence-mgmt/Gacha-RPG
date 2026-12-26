using System;
using System.Collections.Generic;
using MasterMemory;
using MessagePack;

namespace Game.Config
{
    /// <summary>How a hit and a cut-in look and sound: impact.json. For the screen only, no fight reads it. Units: config/README.md.</summary>
    [MemoryTable("impact"), MessagePackObject(true)]
    public sealed record ImpactRules
    {
        public const string OnlyId = "impact";
        /// <summary>What is slower than a quarter looks like standing still.</summary>
        private const int SlowestBp = 2500;
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        public StrikeTable Strikes { get; init; } = new StrikeTable();
        /// <summary>No figure is ever shown later than this, however many hits come.</summary>
        public int LatestMs { get; init; }
        public int ShakeStepMs { get; init; }
        public int SparksStayMs { get; init; }
        public DarkRules Dark { get; init; } = new DarkRules();
        public FlashRules Flashes { get; init; } = new FlashRules();
        public ComfortRules Comfort { get; init; } = new ComfortRules();
        public SoundRules Sound { get; init; } = new SoundRules();
        public CutInTable CutIns { get; init; } = new CutInTable();

        /// <summary>What nobody could look at. Empty: it is good.</summary>
        /// <param name="lengths">combat.cutIn, which says how long each one is.</param>
        public IReadOnlyList<string> Problems(CutInRules lengths)
        {
            var problems = new List<string>();
            foreach (var (name, strike) in new[] { ("basic", Strikes.Basic), ("skill", Strikes.Skill), ("critical", Strikes.Critical), ("arts", Strikes.Arts), ("break", Strikes.Break), ("last", Strikes.Last) })
            {
                // The last one may take longer, because it is slow motion: the figures still move.
                if (strike.FreezeMs > LatestMs && name != "last") problems.Add($"strikes.{name}.freezeMs is above latestMs");
                if (strike.FreezeMs > LatestMs && name == "last" && strike.SlowBp < SlowestBp) problems.Add($"strikes.{name} stands still for {strike.FreezeMs} ms, longer than latestMs");
                if (strike.SparksMin > strike.SparksMax) problems.Add($"strikes.{name}.sparksMin is above sparksMax");
            }
            foreach (var (name, cutIn, length) in new[] { ("arts", CutIns.Arts, lengths.ArtsMs), ("trueArts", CutIns.TrueArts, lengths.TrueArtsMs), ("superArts", CutIns.SuperArts, lengths.SuperArtsMs) })
            {
                var shortest = (int)((long)length * CutIns.ShortBp / 10_000);
                if (cutIn.StrikeMs + cutIn.EntryMs + cutIn.ExitMs > shortest) problems.Add($"cutIns.{name}: a short one of {shortest} ms is over before it has come and gone");
                if (cutIn.StrikeMs + cutIn.EntryMs > CutIns.WaitingStopMs) problems.Add($"cutIns.{name} would be cut off before it stands: waitingStopMs");
            }
            return problems;
        }
    }

    [MessagePackObject(true)]
    public sealed record StrikeTable
    {
        public StrikeRules Basic { get; init; } = new StrikeRules();
        public StrikeRules Skill { get; init; } = new StrikeRules();
        public StrikeRules Critical { get; init; } = new StrikeRules();
        /// <summary>The last hit of an Arts. Those before it count as skill or critical.</summary>
        public StrikeRules Arts { get; init; } = new StrikeRules();
        public StrikeRules Break { get; init; } = new StrikeRules();
        /// <summary>The last enemy of the last battle falls.</summary>
        public StrikeRules Last { get; init; } = new StrikeRules();
    }

    [MessagePackObject(true)]
    public sealed record StrikeRules
    {
        public int FreezeMs { get; init; }
        /// <summary>How fast a frozen figure still moves. 0: not at all.</summary>
        public int SlowBp { get; init; }
        public int ShakeMs { get; init; }
        /// <summary>The first and widest step, in units of the canvas (1080 wide).</summary>
        public int ShakeSize { get; init; }
        public int FlashMs { get; init; }
        /// <summary>Of the light on the target, in units of the canvas.</summary>
        public int FlashSize { get; init; }
        /// <summary>How strong the light over the whole field is. 0: only on the target.</summary>
        public int ScreenBp { get; init; }
        /// <summary>The same for a light round the edge.</summary>
        public int EdgeBp { get; init; }
        public int SparksMin { get; init; }
        public int SparksMax { get; init; }
        /// <summary>How far the picture of the target jumps back.</summary>
        public int PushSize { get; init; }
        public int ZoomBp { get; init; }
        /// <summary>So long the place stays dark after the hit.</summary>
        public int DarkMs { get; init; }
        /// <summary>Light on the ground under the target.</summary>
        public int FloorMs { get; init; }
        /// <summary>Silence before its sound.</summary>
        public int QuietMs { get; init; }
    }

    /// <summary>The place behind the figures while an Arts works.</summary>
    [MessagePackObject(true)]
    public sealed record DarkRules
    {
        /// <summary>From the start of an Arts to its end. 10,000 is black.</summary>
        public int ArtsBp { get; init; }
        /// <summary>From its first hit on.</summary>
        public int StrikeBp { get; init; }
        public int InMs { get; init; }
        public int OutMs { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record FlashRules
    {
        /// <summary>Never more, whatever happens. 3 is the limit of WCAG 2.3.1.</summary>
        public int PerSecond { get; init; }
        /// <summary>Of those, the ones that fill a large part of the glass. Two are one less than WCAG 2.3.1 has.</summary>
        public int WholePerSecond { get; init; }
        /// <summary>Things that cover the whole field at the same time.</summary>
        public int ScreenLayers { get; init; }
        /// <summary>A basic attack flashes only if there were fewer than so many. The rest is kept for what counts more.</summary>
        public int BasicMost { get; init; }
        /// <summary>The same for skills and critical hits.</summary>
        public int SkillMost { get; init; }
    }

    /// <summary>What is left when the player has asked for less.</summary>
    [MessagePackObject(true)]
    public sealed record ComfortRules
    {
        public int FlashBp { get; init; }
        public int ShakeBp { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record SoundRules
    {
        /// <summary>Up or down by so much, so that two hits never sound the same.</summary>
        public int PitchBp { get; init; }
        public int LoudBp { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record CutInTable
    {
        /// <summary>One that another one waits for is over after this.</summary>
        public int WaitingStopMs { get; init; }
        /// <summary>After so many times the player has seen it, the same one is short.</summary>
        public int HalfAfter { get; init; }
        /// <summary>How long a short one is, as a share of the whole.</summary>
        public int ShortBp { get; init; }
        /// <summary>So long its picture waits for the next one, so that the field does not blink between two.</summary>
        public int HandOverMs { get; init; }
        public CutInSteps Arts { get; init; } = new CutInSteps();
        public CutInSteps TrueArts { get; init; } = new CutInSteps();
        public CutInSteps SuperArts { get; init; } = new CutInSteps();
    }

    /// <summary>The steps inside a cut-in. Its whole length stands in combat.cutIn. All times but the last two from its beginning.</summary>
    [MessagePackObject(true)]
    public sealed record CutInSteps
    {
        public int StrikeMs { get; init; }
        /// <summary>How long the figure takes to come, after the strike.</summary>
        public int EntryMs { get; init; }
        /// <summary>When the name stands.</summary>
        public int NameMs { get; init; }
        /// <summary>When the figure has its own colors.</summary>
        public int ColorMs { get; init; }
        public int FlashAtMs { get; init; }
        public int FlashMs { get; init; }
        public int ExitMs { get; init; }
        /// <summary>After it, before the fight goes on.</summary>
        public int StillMs { get; init; }
        /// <summary>How large the figure is when it comes.</summary>
        public int ComesAtBp { get; init; }
        /// <summary>By how much it grows while it stands.</summary>
        public int GrowsBp { get; init; }
    }
}
