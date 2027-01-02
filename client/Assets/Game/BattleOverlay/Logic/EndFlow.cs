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

        /// <summary>So long the server has time to answer. Then the buttons work again, and its yes still counts when it comes.</summary>
        public const float AnswerSeconds = 10f;

        public EndPhase Phase { get; private set; }
        public BattleOutcome Outcome { get; private set; }

        /// <summary>Seconds since this phase began.</summary>
        public float Since { get; private set; }

        /// <summary>After a defeat it can go on: solo, and somebody can take the crystals.</summary>
        public bool MayContinue { get; set; }

        /// <summary>The last try to go on did not work.</summary>
        public bool Failed { get; private set; }

        /// <summary>The last try got no answer in time. Nobody knows whether it was paid.</summary>
        public bool IsLate { get; private set; }

        /// <summary>
        /// The name of this defeat for the server, the same one at every try. So an answer that was lost costs nothing: the server sees that
        /// it has taken the crystals already, and says yes. Another defeat has another one.
        /// </summary>
        public string RequestId { get; private set; } = "";

        /// <summary>Which try it is, from 1.</summary>
        public int Try { get; private set; }

        public event Action<EndPhase>? Changed;

        /// <summary>For the word: seconds since it began, below 0 when it is not its time.</summary>
        public float WordSince => Phase == EndPhase.Word ? Since : -1;

        /// <summary>The same, and while the party still stands: how long until then, below 0.</summary>
        internal float WordComes => Phase == EndPhase.Standing ? Since - (Outcome == BattleOutcome.Victory ? StandsAfterVictory : StandsAfterDefeat) : WordSince;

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
                    Failed = IsLate = false;
                    if (!isWon) (RequestId, Try) = (Guid.NewGuid().ToString("N"), 0);
                    Go(EndPhase.Standing);
                    break;
                case EndPhase.Standing when Since >= (isWon ? StandsAfterVictory : StandsAfterDefeat):
                    Go(EndPhase.Word);
                    break;
                case EndPhase.Word when Since >= BigWord.Length(WordStays, isWon ? WordWay.Spin : WordWay.Sink):
                    AfterTheWord();
                    break;
                case EndPhase.Asking when Since >= AnswerSeconds:
                    NoAnswer();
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
            Failed = IsLate = false;
            Try++;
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

        /// <summary>
        /// The answer to the try with this name and number, however late. True: it is paid, and the fight has to go on. A yes for this defeat
        /// always counts, also when the player has given up waiting. A no counts for the newest try only, and nothing for a defeat that is over.
        /// </summary>
        /// <param name="isYes">Null: the server could not be reached, or its answer was lost. Nobody knows whether it was paid.</param>
        public bool Answered(string requestId, int number, bool? isYes)
        {
            if (Phase == EndPhase.Fighting || Outcome != BattleOutcome.Defeat || requestId != RequestId) return false;
            if (isYes == false && number == Try) Refused();
            if (isYes == null && number == Try && Phase == EndPhase.Asking) NoAnswer();
            return isYes == true;
        }

        public void GiveUp()
        {
            if (Phase == EndPhase.Offer) Go(EndPhase.Results);
        }

        private void NoAnswer()
        {
            IsLate = true;
            Go(EndPhase.Offer);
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
