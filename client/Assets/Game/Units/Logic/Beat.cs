namespace Game.Units
{
    /// <summary>
    /// A page that moves by itself takes a step every 50 ms and not in every picture: one sees no difference, and the pictures between two steps make nothing for the bin. By time and not by pictures, or a
    /// phone that draws 30 in a second would take its steps half as often and twice as far.
    /// </summary>
    public struct Beat
    {
        public const float Every = 50;
        private float _since;

        /// <summary>True: a step is due.</summary>
        public bool Tick(float milliseconds)
        {
            _since += milliseconds;
            if (_since < Every - .1f) return false; // three pictures of a sixtieth are not exactly 50
            _since = _since < Every ? 0 : _since % Every;
            return true;
        }
    }
}
