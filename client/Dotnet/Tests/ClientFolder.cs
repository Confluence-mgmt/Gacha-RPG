using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>The files of the Unity project, and the scripts in client/ci.</summary>
    internal static class ClientFolder
    {
        public static string Path { get; } = Find();

        public static string Read(string path) => File.ReadAllText(System.IO.Path.Combine(Path, path));

        public static (int Code, string Text) Python(string script, string input, Dictionary<string, string>? environment, params string[] arguments) =>
            Run("python3", input, environment, new[] { "-I", System.IO.Path.Combine(Path, "ci", script) }.Concat(arguments).ToArray());

        public static (int Code, string Text) Run(string program, string input, Dictionary<string, string>? environment, params string[] arguments)
        {
            var start = new ProcessStartInfo(program) { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in arguments) start.ArgumentList.Add(argument);
            foreach (var pair in environment ?? new Dictionary<string, string>()) start.Environment[pair.Key] = pair.Value;
            using var run = Process.Start(start)!;
            // Both at once: a program that fills one of them while we wait for the other would stand still.
            var errors = Task.Run(() => run.StandardError.ReadToEnd());
            run.StandardInput.Write(input);
            run.StandardInput.Close();
            var text = run.StandardOutput.ReadToEnd() + errors.Result;
            run.WaitForExit();
            return (run.ExitCode, text);
        }

        private static string Find()
        {
            var folder = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (folder != null && !Directory.Exists(System.IO.Path.Combine(folder.FullName, "ProjectSettings"))) folder = folder.Parent;
            return folder?.FullName ?? throw new InvalidOperationException("no ProjectSettings folder above the tests");
        }
    }
}
