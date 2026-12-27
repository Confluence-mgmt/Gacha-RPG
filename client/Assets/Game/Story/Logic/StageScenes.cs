using System;
using System.Linq;
using System.Threading.Tasks;
using Game.Menu;

namespace Game.Story
{
    /// <summary>
    /// When a scene comes. The one before a fight comes on the page with Battle, so before anything is begun or paid; the one after it on the list that leads on from the
    /// result. Only these pages ask: a fight that begins without them, as Again or one after the other, never meets a scene. Nothing in here may stop a page:
    /// what goes wrong is reported, and the story is quiet until the app is started again.
    /// </summary>
    public sealed class StageScenes
    {
        private readonly Func<Task<string>> _read;
        private readonly StoryMemory _memory;
        private readonly Action<Exception> _report;
        private StoryFile? _file;
        private bool _asked, _quiet;

        /// <summary>Battle was tapped here before the file came: the one before the fight comes too late now.</summary>
        private MenuPage? _begun;

        /// <param name="read">The text of config/story.json.</param>
        public StageScenes(Func<Task<string>> read, StoryMemory memory, Action<Exception> report) => (_read, _memory, _report) = (read, memory, report);

        /// <summary>With every picture of a page. stage: the one it can begin. Null: it is a list.</summary>
        public void Tick(MenuDesk desk, MenuPage page, string? stage)
        {
            if (!_asked) _ = LoadAsync();
            if (desk.Busy) _begun = page;
            if (_file == null || _quiet || desk.PopUp != null || desk.Busy || !desk.Player.Loaded || !desk.Stands(page)) return;
            try
            {
                foreach (var scene in _file.Scenes)
                {
                    if (scene.When == Scene.After ? !_memory.Waits(scene.Id) && scene.Stage != stage : scene.Stage != stage) continue;
                    if (_memory.Seen(scene.Id) || !(IsWon(desk, scene.Stage) is { } won)) continue;
                    if (scene.When == Scene.After && !won) _memory.SetWaits(scene.Id, true);
                    else if (scene.When == Scene.After && _memory.SkipsAll) _memory.SetWaits(scene.Id, false);
                    else if (scene.When == Scene.After ? _memory.Waits(scene.Id) : !won && !_memory.SkipsAll && page != _begun)
                    {
                        Open(desk, new[] { scene }, () => _memory.SetSeen(scene.Id));
                        return;
                    }
                }
            }
            catch (Exception e) { Quiet(e); }
        }

        /// <summary>Reads the scenes of a stage again: the one before the fight, and the one after it when it was won. Null: it has none.</summary>
        public Action? ReadAgain(MenuDesk desk, string stage)
        {
            if (_file == null || _quiet) return null;
            var scenes = _file.Scenes.Where(s => s.Stage == stage && (s.When == Scene.Before || IsWon(desk, stage) == true)).OrderByDescending(s => s.When == Scene.Before).ToArray();
            if (scenes.Length == 0) return null;
            return () =>
            {
                try { Open(desk, scenes, () => { }); }
                catch (Exception e) { Quiet(e); }
            };
        }

        private void Open(MenuDesk desk, Scene[] scenes, Action seen)
        {
            var popUp = new ScenePopUp(_file!, scenes, _memory, seen, Quiet);
            try
            {
                popUp.Try(desk);
                desk.Open(popUp);
            }
            catch
            {
                desk.Close(popUp); // or an empty box would lie over the page for ever
                throw;
            }
        }

        private void Quiet(Exception e)
        {
            _quiet = true;
            _report(e);
        }

        /// <summary>Null: the player has not come so far.</summary>
        private static bool? IsWon(MenuDesk desk, string stage) => desk.Player.Progress.Stages.FirstOrDefault(s => s.Id == stage)?.Won;

        /// <summary>Nobody waits for it: the pages look with their next picture whether it is there.</summary>
        private async Task LoadAsync()
        {
            _asked = true;
            try { _file = StoryFile.Parse(await _read()); }
            catch (Exception e) { Quiet(e); }
        }
    }
}
