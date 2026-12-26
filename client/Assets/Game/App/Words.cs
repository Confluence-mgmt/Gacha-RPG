using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Strings;
using UnityEngine;

namespace Game.App
{
    /// <summary>Every word a player sees, from /strings: the two common files and one of each feature (WordFiles).</summary>
    public static class Words
    {
        private static Task<StringTable>? _table;

        /// <summary>Never fails. Without the files every text shows as [[missing:id]], and the log says why.</summary>
        public static Task<StringTable> LoadAsync() => _table ??= ReadAsync();

        private static async Task<StringTable> ReadAsync()
        {
            try { return await WordFiles.LoadAsync(await FilesAsync(), PackedFiles.TextAsync, Debug.LogError); }
            catch (Exception e)
            {
                Debug.LogException(e);
                return StringTable.Load("{}", "{}");
            }
        }

        private static async Task<IReadOnlyList<string>> FilesAsync()
        {
#if UNITY_EDITOR
            await Task.CompletedTask;
            return WordFiles.In(PackedFiles.Repo);
#else
            return (await PackedFiles.TextAsync(WordFiles.ListFile)).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget() => _table = null;
    }
}
