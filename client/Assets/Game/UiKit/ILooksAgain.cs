namespace Game.UiKit
{
    /// <summary>
    /// Who lays screens out by the size of the glass. While pictures are taken everything of the game sleeps between the three sizes, so that all show one moment. But whoever sleeps does not see that the glass
    /// is another one, and the small phone was measured with the page of the tall one. So these are asked between the sizes (Captures).
    /// </summary>
    public interface ILooksAgain
    {
        /// <summary>One picture goes by and no time.</summary>
        void LookAgain();
    }
}
