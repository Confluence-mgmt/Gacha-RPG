using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.HandOver;

namespace Game.MenuPages.Tests
{
    /// <summary>
    /// A stand-in for the phone's own window that asks where to put a file. It behaves as the native parts in Plugins/HandOver do: when
    /// it is over the file is gone, but for a phone that forgets it (Forgets). Give the page Files, and call Tick as Unity does.
    /// </summary>
    public sealed class PaperWindow : IPhoneWindow, IDisposable
    {
        private readonly Func<FileHandOver?>? _before;

        public PaperWindow()
        {
            Files = Start();
            (_before, PersonalDataPage.HandOver) = (PersonalDataPage.HandOver, () => Files);
        }

        public FileHandOver Files { get; private set; }
        public Guid? Player { get; set; } = Guid.NewGuid();
        public string Folder { get; } = Path.Combine(Path.GetTempPath(), "hand-over-" + Guid.NewGuid().ToString("N"), "export");
        public WindowSays Says { get; set; }

        /// <summary>Everything that was handed over: the name that the player saw, and what was in it.</summary>
        public List<(string Name, string Content)> Asked { get; } = new List<(string, string)>();

        /// <summary>The native part does not take the file away.</summary>
        public bool Forgets { get; set; }

        public Exception? Trouble { get; set; }
        public int Closed { get; private set; }
        public List<string> Reported { get; } = new List<string>();

        /// <summary>What lies in the private folder now.</summary>
        public string[] There => Directory.Exists(Folder) ? Directory.GetFileSystemEntries(Folder).Select(f => Path.GetFileName(f)!).ToArray() : Array.Empty<string>();

        public void Open(string file)
        {
            Asked.Add((Path.GetFileName(file), File.ReadAllText(file)));
            if (Path.GetDirectoryName(file) != Folder) throw new InvalidOperationException("not in the private folder");
            if (Trouble != null) throw Trouble;
            Says = WindowSays.Open;
        }

        /// <summary>The player has chosen a slow place already: Close comes too late, and it writes on until Ends.</summary>
        public bool Writes { get; set; }

        public void Close()
        {
            Closed++;
            if (!Writes) Says = WindowSays.Cancelled;
        }

        /// <summary>The player chose, or not, and Unity goes on.</summary>
        public void Ends(WindowSays with)
        {
            if (Says != WindowSays.Open) throw new InvalidOperationException("no window is open");
            Writes = false;
            if (!Forgets && Directory.Exists(Folder)) Directory.Delete(Folder, true);
            Says = with;
            Files.Tick();
        }

        /// <summary>The app is started: the same phone, and nothing in memory.</summary>
        public FileHandOver Start() => Files = new FileHandOver(this, () => Player, Reported.Add);

        public void Dispose()
        {
            PersonalDataPage.HandOver = _before;
            var own = Path.GetDirectoryName(Folder)!;
            if (Directory.Exists(own)) Directory.Delete(own, true);
        }
    }
}
