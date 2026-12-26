using System;
#if UNITY_EDITOR || !UNITY_5_3_OR_NEWER
using System.Diagnostics;
#endif

namespace Game.BuildInfo
{
    /// <summary>The commit that a build was made from. A phone has no git, so a build takes it along: Editor/CommitIntoTheBuild.cs.</summary>
    public static class GitCommit
    {
        /// <summary>Where a build keeps it, in its streaming assets.</summary>
        public const string File = "build-info/commit.txt";

        private const int Shown = 8;

        /// <summary>The first eight letters, or "?" when that is no commit.</summary>
        public static string Short(string? text)
        {
            var commit = (text ?? "").Trim();
            if (commit.Length < Shown) return "?";
            foreach (var letter in commit)
                if ((letter < '0' || letter > '9') && (letter < 'a' || letter > 'f')) return "?";
            return commit.Substring(0, Shown);
        }

#if UNITY_EDITOR || !UNITY_5_3_OR_NEWER
        /// <summary>Asks git. Empty when it does not know, and report says why. Never throws: no feature may stop a build or the game.</summary>
        public static string Read(string folder, Action<string> report)
        {
            try
            {
                using var git = Process.Start(new ProcessStartInfo("git", "rev-parse HEAD")
                {
                    WorkingDirectory = folder,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                })!;
                // Both are a line or two, so neither can fill up while the other one is read.
                var commit = git.StandardOutput.ReadToEnd().Trim();
                var fault = git.StandardError.ReadToEnd().Trim();
                git.WaitForExit();
                if (git.ExitCode == 0 && Short(commit) != "?") return commit;
                report("git does not know the commit: " + fault);
            }
            catch (Exception e) { report("git does not know the commit: " + e.Message); }
            return "";
        }
#endif
    }
}
