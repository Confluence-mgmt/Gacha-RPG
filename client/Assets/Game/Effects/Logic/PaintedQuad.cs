namespace Game.Effects
{
    /// <summary>One corner of a piece of a painted picture. In units of the canvas, y from the top.</summary>
    public struct PaintedCorner
    {
        public float X, Y;

        /// <summary>Where in the atlas.</summary>
        public float U, V;

        /// <summary>How strong the bright heart of the picture is here, and how strong the rest of it.</summary>
        public float Heart, Body;
    }

    /// <summary>
    /// What a quad has in addition when it is a piece of a painted picture. A picture is laid in pieces, so that it can be fainter in one place than in
    /// another. How much of it there is on the whole, for the limits of light, stands in the quad itself.
    /// </summary>
    public struct PaintedQuad
    {
        /// <summary>Which atlas, from 1. 0: it is no painted one.</summary>
        public int Page;

        /// <summary>The row of its light. Below 0: as it is painted.</summary>
        public int Light;

        /// <summary>Upper left, lower left, lower right and upper right of the picture, wherever that is turned to.</summary>
        public PaintedCorner A, B, C, D;

        internal void Dim(float share)
        {
            Dim(ref A, share);
            Dim(ref B, share);
            Dim(ref C, share);
            Dim(ref D, share);
        }

        private static void Dim(ref PaintedCorner corner, float share) => (corner.Heart, corner.Body) = (corner.Heart * share, corner.Body * share);
    }
}
