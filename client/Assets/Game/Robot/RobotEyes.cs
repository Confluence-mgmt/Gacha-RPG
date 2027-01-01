#if GAME_ROBOT
using System.Collections.Generic;
using System.Linq;
using Game.App;
using Game.BattleOverlay;
using Game.Boot;
using Game.FirstSession;
using Game.Menu;
using Game.UiKit;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Box = Game.UiKit.Box;

namespace Game.Robot
{
    /// <summary>What is there: the name of the page, and what a finger reaches, asked of Unity's own hit test. For the alarm and the script. Whoever plays step by step is not told any of it.</summary>
    internal static class RobotEyes
    {
        private static readonly List<RaycastResult> Hits = new List<RaycastResult>();

        public static string Page()
        {
            var parts = new List<string> { SceneManager.GetActiveScene().name };
            if (BootFeature.Flow.Step != StartStep.Ready) parts.Add(BootFeature.Flow.Step.ToString());
            if (Desk is { } desk)
            {
                if (desk.Page != null) parts.Add(desk.Page.GetType().Name);
                if (desk.PopUp != null) parts.Add(desk.PopUp.GetType().Name);
            }
            parts.AddRange(Screens().Select(s => s.Name).Where(n => n != ""));
            return string.Join(" / ", parts.Distinct());
        }

        /// <summary>How many things a finger reaches now that lead somewhere. The cards of a fight count as one.</summary>
        public static int Ways() => Screens().Sum(s => s.Ways().Count(w => !w.IsDull && IsReached(s, w.Id, Middle(w.At)))) + (Cards() is { } cards && cards.Any() ? 1 : 0);

        /// <summary>Another number whenever a fight has gone on.</summary>
        public static long Moves() => Fight is { } fight ? fight.State.Tick + (long)fight.Clock.Time : 0;

        public static JObject Look()
        {
            var said = new JObject();
            said["ways"] = new JArray(Screens().SelectMany(s => s.Ways().Select(w => new JObject
            {
                ["screen"] = s.Name,
                ["id"] = w.Id,
                ["at"] = new JArray(Points(w.At)),
                ["text"] = s.Part(w.Id).Text,
                ["dull"] = w.IsDull,
                ["reached"] = IsReached(s, w.Id, Middle(w.At)),
            })));
            // As the pictures of every run describe a page, so the same code measures it: client/ci/places.py.
            said["layouts"] = new JArray(Screens().Where(s => s.Ready).Select(s => new JObject { ["screen"] = s.Name, ["layout"] = JObject.Parse(s.Describe()) }));
            if (Overlay is { } overlay)
            {
                var fight = new JObject { ["tick"] = overlay.Fight.State.Tick, ["over"] = overlay.Fight.IsOver, ["holds"] = overlay.Fight.Clock.Holds.ToString(), ["auto"] = overlay.IsAuto, ["cards"] = new JArray(Cards().Select(c => new JArray(c.x, c.y))) };
                if (Button(overlay, FightButton.Auto) is { } auto) fight["autoAt"] = new JArray(auto.x, auto.y);
                if (Object.FindAnyObjectByType<CoachScreen>() is { } coach && coach.Lessons is { } lessons) fight["lesson"] = new JObject { ["now"] = lessons.Now.ToString(), ["waits"] = lessons.Waits, ["column"] = lessons.Column };
                said["fight"] = fight;
            }
            return said;
        }

        private static MenuDesk? Desk => Object.FindAnyObjectByType<MenuRoot>() is { } root ? root.Desk : null;

        /// <summary>Null also for the moment in which it is there and not yet laid out: then nothing in it has a place.</summary>
        private static Overlay? Overlay => Object.FindAnyObjectByType<OverlayScreen>() is { Overlay: { Sheet: not null } overlay } ? overlay : null;

        private static BattleView.Fight? Fight => Overlay?.Fight;

        /// <summary>The one in front first.</summary>
        private static IEnumerable<KitScreen> Screens() => Object.FindObjectsByType<KitScreen>(FindObjectsSortMode.None).Where(s => s.Ready).OrderByDescending(s => s.Layer).ThenByDescending(s => s.transform.GetSiblingIndex());

        private static float Scale => Screen.width / Glass.x;

        /// <summary>The canvas, in its own units.</summary>
        private static Vector2 Glass => Object.FindAnyObjectByType<SceneFrame>() is { } frame ? ((RectTransform)frame.Safe.parent).rect.size : SceneFrame.CanvasSize;

        private static float[] Points(Box b) => new[] { b.X * Scale, b.Y * Scale, b.Width * Scale, b.Height * Scale };

        private static Vector2 Middle(Box b) => new Vector2((b.X + b.Width / 2) * Scale, (b.Y + b.Height / 2) * Scale);

        /// <summary>Does a finger on this point of the glass, from its top left, get this part and not something that lies over it? Asked as Unity asks it for a real finger.</summary>
        private static bool IsReached(KitScreen screen, string id, Vector2 at)
        {
            if (EventSystem.current == null || at.x < 0 || at.y < 0 || at.x >= Screen.width || at.y >= Screen.height) return false;
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = new Vector2(at.x, Screen.height - at.y) }, Hits);
            if (Hits.Count == 0 || Hits[0].gameObject == null) return false;
            var hit = Hits[0].gameObject;
            if (hit.GetComponent<PanelEventHandler>() == null) return screen.DrawnBy == KitSystem.Battle && hit.name == "Touch" && hit.transform.parent.name == id;
            if (screen.DrawnBy != KitSystem.Menu || Object.FindAnyObjectByType<SceneFrame>() is not { } frame) return false;
            var panel = frame.Menu.panel;
            return panel.Pick(RuntimePanelUtils.ScreenToPanel(panel, at)) is { name: "Touch" } picked && picked.parent.name == id;
        }

        /// <summary>The middle of each card, in points of the glass: where the fight itself says that a finger means it.</summary>
        private static IEnumerable<(int x, int y)> Cards() =>
            Overlay is { } overlay && !overlay.Fight.IsOver ? Enumerable.Range(0, overlay.Mine.Count).Select(c => Where(overlay, p => p.Kind == PlaceKind.Card && p.Column == c)).Where(p => p != null).Select(p => p!.Value) : Enumerable.Empty<(int, int)>();

        private static (int x, int y)? Button(Overlay overlay, FightButton which) => Where(overlay, p => p.Kind == PlaceKind.Button && p.Row == (int)which);

        private static (int x, int y)? Where(Overlay overlay, System.Func<TouchPlace, bool> wanted)
        {
            const int step = 24;
            long x = 0, y = 0, count = 0;
            var glass = Glass;
            // From below: the cards are there, and the field above answers nothing.
            for (var down = glass.y * .4f; down < glass.y; down += step)
                for (var right = step / 2f; right < glass.x; right += step)
                    if (wanted(overlay.Under(right, down))) (x, y, count) = (x + (long)right, y + (long)down, count + 1);
            return count == 0 ? ((int, int)?)null : ((int)(x / count * Scale), (int)(y / count * Scale));
        }
    }
}
#endif
