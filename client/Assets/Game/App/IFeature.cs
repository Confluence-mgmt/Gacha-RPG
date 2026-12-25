namespace Game.App
{
    /// <summary>One part of the game, in its own folder with its own assembly. How to add one: client/README.md.</summary>
    public interface IFeature : IFeatureInfo
    {
        /// <summary>Called once for each scene that starts. Build what belongs there, or do nothing.</summary>
        void OnScene(SceneFrame frame);
    }
}
