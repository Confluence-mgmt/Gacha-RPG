using System;
using Game.Sim;

namespace Game.BattleOverlay
{
    public enum EndPhase
    {
        Fighting,
        /// <summary>The party stands in the bright field, or lies in it.</summary>
        Standing,
        Word,
        /// <summary>After a defeat: go on for crystals, or not.</summary>
        Offer,
        /// <summary>The answer of the server is on its way.</summary>
        Asking,
        /// <summary>The word is gone, the light goes down.</summary>
        Darkening,
        Results,
    }

    /// <summary>
    /// What comes after the last blow, and when (docs/REFERENCE_TOUR.md). On a real clock: at 2x nobody wants half a victory. A tap goes on
    /// to the next step, but not in the first moment: the thumbs are still at work then.
    /// </summary>
    public sealed class EndFlow
    {
        public const float StandsAfterVictory = 2.2f, StandsAfterDefeat = 1.4f, WordStays = 1.2f, StandsAgain = 1.8f, DarkSeconds = 0.5f, DeafSeconds = 0.6f;

        public EndPhase Phase { get; private set; }
        public BattleOutcome Outcome { get; private set; }

        /// <summary>Seconds since this phase began.</summary>
        public float Since { get; private set; }

        /// <summary>After a defeat it can go on: solo, and somebody can take the crystals.</summary>
        public bool MayContinue { get; set; }

        /// <summary>The last try to go on did not work.</summary>
        public bool Failed { get; private set; }

        public event Action<EndPhase>? Changed;

        /// <summary>For the word: seconds since it began, below 0 when it is not its time.</summary>
        public float WordSince => Phase == EndPhase.Word ? Since : -1;

        /// <summary>How dark the field is, 0 to 1. The results lie over the field, which stays visible.</summary>
        public float Dark => Phase == EndPhase.Darkening ? Math.Min(1, Math.Max(0, (Since - StandsAgain * (Outcome == BattleOutcome.Victory ? 1 : 0)) / DarkSeconds))
            : Phase >= EndPhase.Offer ? 1 : 0;

        internal void Pass(float seconds, BattleOutcome outcome)
        {
            Since += seconds;
            if (outcome == BattleOutcome.Running)
            {
                if (Phase != EndPhase.Fighting) Go(EndPhase.Fighting); // it went on
                return;
            }
            Outcome = outcome;
            var isWon = outcome == BattleOutcome.Victory;
            switch (Phase)
            {
                case EndPhase.Fighting:
                    Failed = false;
                    Go(EndPhase.Standing);
                    break;
                case EndPhase.Standing when Since >= (isWon ? StandsAfterVictory : StandsAfterDefeat):
                    Go(EndPhase.Word);
                    break;
                case EndPhase.Word when Since >= BigWord.Length(WordStays):
                    AfterTheWord();
                    break;
                case EndPhase.Darkening when Since >= (isWon ? StandsAgain : 0) + DarkSeconds:
                    Go(EndPhase.Results);
                    break;
            }
        }

        /// <summary>A tap anywhere.</summary>
        public void Skip()
        {
            if (Since < DeafSeconds) return;
            if (Phase == EndPhase.Standing) Go(EndPhase.Word);
            else if (Phase == EndPhase.Word) AfterTheWord();
            else if (Phase == EndPhase.Darkening) Go(EndPhase.Results);
        }

        /// <summary>The player wants to go on. True once: then ask the server.</summary>
        public bool Ask()
        {
            if (Phase != EndPhase.Offer) return false;
            Failed = false;
            Go(EndPhase.Asking);
            return true;
        }

        /// <summary>The server says no, or cannot be reached. A yes needs no call: the fight runs again.</summary>
        public void Refused()
        {
            if (Phase != EndPhase.Asking) return;
            Failed = true;
            Go(EndPhase.Offer);
        }

        public void GiveUp()
        {
            if (Phase == EndPhase.Offer) Go(EndPhase.Results);
        }

        private void AfterTheWord() => Go(Outcome == BattleOutcome.Defeat && MayContinue ? EndPhase.Offer : EndPhase.Darkening);

        private void Go(EndPhase phase)
        {
            Phase = phase;
            Since = 0;
            Changed?.Invoke(phase);
        }
    }
}
