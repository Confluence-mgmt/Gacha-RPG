using System;
using Game.Impact;
using Game.MenuPages;

namespace Game.CutInOptions
{
    /// <summary>What the page of the options says about cut-ins, in the words of the fights. One object for both, so the next cut-in is already the new one.</summary>
    public sealed class CutInChoice : ICutInChoice
    {
        private readonly Func<SeenCutIns> _seen;

        public CutInChoice(Func<SeenCutIns> seen) => _seen = seen;

        public CutInLength Length
        {
            get => _seen().Mode switch { CutInMode.Full => CutInLength.Long, CutInMode.Short => CutInLength.Short, _ => CutInLength.Off };
            set
            {
                _seen().Mode = value switch { CutInLength.Long => CutInMode.Full, CutInLength.Short => CutInMode.Short, _ => CutInMode.Off };
                _seen().Save(); // no fight runs while a menu stands there
            }
        }
    }
}
