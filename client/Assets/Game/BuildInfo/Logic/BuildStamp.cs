namespace Game.BuildInfo
{
    /// <summary>Which build this is, in one small line without a word to translate.</summary>
    public static class BuildStamp
    {
        /// <summary>Where a build keeps its number, in its streaming assets, beside GitCommit.File.</summary>
        public const string NumberFile = "build-info/number.txt";

        /// <summary>"v0.1.0 · 12 · 1a2b3c4d": version, number of the build, commit. "?" is not known.</summary>
        public static string Line(string version, string? number, string? commit) =>
            $"v{version} · {(string.IsNullOrWhiteSpace(number) ? "?" : number!.Trim())} · {GitCommit.Short(commit)}";
    }
}
