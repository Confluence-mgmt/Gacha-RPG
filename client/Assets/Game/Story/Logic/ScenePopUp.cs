using System;
using System.Collections.Generic;
using System.Linq;
using Game.App;
using Game.Menu;
using Game.Strings;
using Game.UiKit;
using GameConfig = Game.Config.GameConfig;

namespace Game.Story
{
    /// <summary>
    /// Two large figures, one name, one line. A tap anywhere is the next line, Skip and the back gesture of the phone end it. It lies over a page of the menus and knows
    /// nothing of fights, energy or rewards.
    /// </summary>
    public sealed class ScenePopUp : MenuPopUp
    {
        private const string Next = "Anywhere", Everything = "All", OnTheLeft = "Left", OnTheRight = "Right";

        /// <summary>Where the figures end, behind the box, and where the bodies stand from the left.</summary>
        private const float Floor = 2110, LeftMiddle = 262, RightMiddle = 760, Edge = 10;

        private readonly StoryFile _file;
        private readonly (Scene Scene, Line Line)[] _lines;
        private readonly PlayerStory _mine;
        private readonly HashSet<string> _pictures;
        private readonly Action _seen;
        private readonly Action<Exception> _failed;
        private int _at;

        /// <param name="mine">Of the player who is here at the opening.</param>
        /// <param name="hasPicture">Asked once for each picture.</param>
        /// <param name="seen">After the last line, and after Skip. Not when another scene of the app comes in the middle.</param>
        /// <param name="failed">A line could not be shown. It is closed then.</param>
        public ScenePopUp(StoryFile file, IEnumerable<Scene> scenes, PlayerStory mine, Func<string, bool> hasPicture, Action seen, Action<Exception> failed)
        {
            (_file, _mine, _seen, _failed) = (file, mine, seen, failed);
            _lines = scenes.SelectMany(s => s.Lines.Select(l => (s, l))).ToArray();
            _pictures = new HashSet<string>(_lines.SelectMany(l => new[] { l.Scene.Left, l.Scene.Right }).Where(w => w != null).Distinct().Select(w => file.Who(w!).Picture?.Id).Where(p => p != null && hasPicture(p)).Select(p => p!), StringComparer.Ordinal);
        }

        /// <summary>Fails when one of its lines cannot be shown: better now than in the middle.</summary>
        public void Try(MenuDesk desk)
        {
            foreach (var (scene, line) in _lines) _ = PartsOf(desk.Words, desk.Config, scene, line).Count();
        }

        public override Track? Music => Track.StoryCalm;

        public override IEnumerable<Element> Parts() => PartsOf(Desk.Words, Desk.Config, _lines[_at].Scene, _lines[_at].Line);

        public override void Tapped(string id)
        {
            if (id == Everything) _mine.SkipsAll = !_mine.SkipsAll;
            else if (id == Next && _at + 1 < _lines.Length) _at++;
            else if (id == Next || id == MenuFrame.Close)
            {
                var desk = Desk;
                desk.Close(this);
                desk.Open(new BreathPopUp());
                _seen();
                return;
            }
            try { Show(); }
            catch (Exception e)
            {
                Desk.Close(this);
                _failed(e);
            }
        }

        private IEnumerable<Element> PartsOf(StringTable words, GameConfig config, Scene scene, Line line)
        {
            // Everything under the row at the top takes the tap. Nothing else that can be touched lies there.
            yield return Make.Part(Next, "art", "fill", 0, 0, 1080, 2340, e =>
            {
                (e.Art, e.Form) = ("place", "cover");
                e.Means = line.Text; // the second tap of a quick finger does not run past the next line
                e.HitNumbers = new[] { 0f, 350, 1080, 1990 };
            });
            var (right, left) = (Figure(words, config, OnTheRight, scene.Right, RightMiddle, line), Figure(words, config, OnTheLeft, scene.Left, LeftMiddle, line, scene.LeftBehind, scene.LeftMayLeave));
            foreach (var part in scene.LeftBehind == null ? right.Concat(left) : left.Concat(right)) yield return part;
            var speaker = _file.Who(line.Who);
            yield return Make.Part("Box", "panel", "bottom", 20, 1776, 1040, 344);
            yield return Make.Part("Name", "name-plate", "bottom", 148, 1680, 560, 92, e => (e.Text, e.Tint, e.Role) = (NameOf(words, config, speaker), "title", "section"));
            yield return Make.Part("Sign", "element-badge", "bottom", 22, 1652, 120, 120, e => e.Icon = speaker.Element);
            yield return Make.Text("Words", "bottom", 76, 1822, 888, 240, words.Text(line.Text), "section", "left", true);
            yield return Make.Part("More", "art", "bottom", 978, 2030, 48, 56, e => (e.Art, e.Tint) = ("icon_next", "ready"));
            // The switch of the options, and its words on one plate with it: over a bright sky they are to be read too.
            yield return Make.Part("AllPlate", "name-plate", "top", 20, 160, 490, 124);
            yield return Make.Part(Everything, "switch", "top", 44, 182, 180, 80, e => e.On = _mine.SkipsAll);
            yield return Make.Text("AllWords", "top", 236, 186, 258, 72, words.Text(TextIds.SkipAll), "label");
            yield return Make.Part(MenuFrame.Close, "second-button", "top", 800, 160, 260, 124, e => e.Text = words.Text(TextIds.Skip));
        }

        /// <summary>Who does not speak stands there darker. Nobody without a picture leaves an empty place.</summary>
        private IEnumerable<Element> Figure(StringTable words, GameConfig config, string id, string? who, float middle, Line line, Behind? behind = null, bool mayLeave = false)
        {
            if (who == null) yield break;
            var (speaker, speaks) = (_file.Who(who), line.Who == who);
            if (speaker.Picture is { } p && _pictures.Contains(p.Id))
            {
                var share = (behind?.Percent ?? 100) / 100;
                // All of him above the waist lies on the glass; the box hides the rest.
                var x = middle - p.Middle * share;
                if (!mayLeave && p.From is { } from && p.To is { } to) x = Math.Max(Edge - from * share, Math.Min(1080 - Edge - to * share, x));
                yield return Make.Part(id, "art", "bottom", x, Floor - (behind?.Up ?? 0) - p.Height * share, p.Width * share, p.Height * share, e => (e.Art, e.Tint) = (p.Id, speaks ? null : "off"));
            }
            else
            {
                yield return Make.Part(id + "Sign", "element-badge", "bottom", middle - 180, 1000, 360, 360, e => e.Icon = speaker.Element);
                yield return Make.Part(id + "Name", "name-plate", "bottom", middle - 235, 1390, 470, 84, e => e.Text = NameOf(words, config, speaker));
            }
        }

        /// <summary>A unit has the name that all screens call it. Who is none yet has one in the words of the story.</summary>
        private static string NameOf(StringTable words, GameConfig config, Speaker speaker) =>
            config.Tables.UnitTable.TryFindById(speaker.Id, out _) ? words.Name("unit." + speaker.Id) : words.Text(TextIds.Name + speaker.Id);
    }
}
