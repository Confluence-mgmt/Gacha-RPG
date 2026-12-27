#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.HandOver
{
    /// <summary>A STAND-IN for the editor on a computer: its own window for saving. The whole file is inside #if UNITY_EDITOR, so it cannot get into an app.</summary>
    internal sealed class EditorOnlyWindow : IPhoneWindow
    {
        public string Folder { get; } = Path.Combine(Application.temporaryCachePath, "export");

        public WindowSays Says { get; private set; }

        /// <summary>The editor stands still until the window is closed.</summary>
        public void Open(string file)
        {
            var to = EditorUtility.SaveFilePanel("Where to put it", "", Path.GetFileName(file), "json");
            if (to.Length > 0) File.Copy(file, to, true);
            Says = to.Length > 0 ? WindowSays.Kept : WindowSays.Cancelled;
        }

        public void Close() { }
    }
}
#endif
