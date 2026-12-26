using System;

namespace Game.Impact
{
    /// <summary>Whatever is only beside the fight must never stop it: when making it fails, it is taken back, said, and the fight goes on.</summary>
    public sealed class Beside
    {
        private readonly Action<Exception> _say;
        private readonly Action[] _takeBack;

        /// <param name="takeBack">One after the other. That one of them fails stops none of the others.</param>
        public Beside(Action<Exception> say, params Action[] takeBack) => (_say, _takeBack) = (say, takeBack);

        /// <summary>It was taken back, for good.</summary>
        public bool IsGone { get; private set; }

        /// <summary>One step of it. The first one that fails is the last one: then all of it is taken back, once.</summary>
        /// <param name="step">Kept by the caller, so that no picture makes a new one.</param>
        /// <returns>False: it is not there any more.</returns>
        public bool Try(Action step)
        {
            if (IsGone) return false;
            try
            {
                step();
                return true;
            }
            catch (Exception e) { _say(e); }
            End();
            return false;
        }

        /// <summary>Also when nothing failed: the scene goes.</summary>
        public void End()
        {
            if (IsGone) return;
            IsGone = true;
            foreach (var one in _takeBack)
                try { one(); }
                catch (Exception e) { _say(e); }
        }

        /// <param name="takeBack">Undoes whatever was made until then. It may find half of it.</param>
        /// <returns>False: it is not there.</returns>
        public static bool TryMake(Action make, Action takeBack, Action<Exception> say)
        {
            try
            {
                make();
                return true;
            }
            catch (Exception e) { say(e); }
            try { takeBack(); }
            catch (Exception e) { say(e); }
            return false;
        }
    }
}
