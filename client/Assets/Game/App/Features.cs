namespace Game.App
{
    /// <summary>
    /// Where features make themselves known, so that no shared file lists them. Each does this in its own folder:
    /// <code>
    /// [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    /// private static void Register() => Features.Add(new ComfortFeature());
    /// </code>
    /// Unity calls such methods before the first scene and keeps them when it strips unused code.
    /// </summary>
    public static class Features
    {
        private static readonly FeatureList<IFeature> List = new FeatureList<IFeature>();

        public static System.Collections.Generic.IReadOnlyList<IFeature> All => List.All;

        public static void Add(IFeature feature) => List.Add(feature);
    }
}
