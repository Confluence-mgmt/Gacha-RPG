using System;
using System.Collections.Generic;
using Game.App;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Game.FramePlayer.ArtLab
{
    /// <summary>Draws a LabState: the figure in the upper half, the buttons in the lower one. What the buttons do is in LabState.</summary>
    public sealed class ArtLabScreen : MonoBehaviour
    {
        private static readonly Color Dark = new Color32(24, 28, 40, 255);
        private static readonly Color Light = new Color32(222, 214, 198, 255);
        private static readonly Color Chosen = new Color32(240, 200, 112, 255);
        private static readonly Color Idle = new Color32(70, 80, 110, 255);

        private readonly List<(Button Button, Func<bool> On, Func<string>? Text)> _buttons = new List<(Button, Func<bool>, Func<string>?)>();
        private SceneFrame _frame = null!;
        private Label _words = null!;
        private VisualElement _actions = null!;
        private Transform _stage = null!;
        private SpriteRenderer _line = null!;
        private FigureView? _figure;
        private FigureView? _before;
        private FigureView? _after;
        private string? _next;
        private int _cleared;

        public LabState State { get; private set; } = null!;

        public void Begin(SceneFrame frame)
        {
            _frame = frame;
            _stage = new GameObject("Stage").transform;
            _stage.SetParent(transform, false);
            _stage.localPosition = new Vector3(0, 0.2f, 0);
            _line = MakeLine();
            State = new LabState(UnitLibrary.Names, Load);
            BuildMenu();
            ShowUnit();
            Draw();
        }

        private static Figure Load(string unit) => (UnitLibrary.Load(unit) ?? throw new FormatException("its folder is gone")).Figure;

        /// <summary>One unit at a time: the next one is loaded in the next frame, when the one before is gone.</summary>
        private void GoTo(string unit)
        {
            DropViews();
            _next = unit;
            _cleared = Time.frameCount;
            UnitLibrary.Clear();
        }

        private void Update()
        {
            if (_next != null)
            {
                if (Time.frameCount == _cleared) return;
                State.PickUnit(_next);
                _next = null;
                ShowUnit();
            }
            State.Advance(Time.deltaTime);
            Draw();
        }

        private void OnDestroy()
        {
            UnitLibrary.Clear();
            if (_line != null) Destroy(_line.sprite);
        }

        private void DropViews()
        {
            foreach (var old in new[] { _figure, _before, _after })
                if (old != null) Destroy(old.gameObject);
            _figure = _before = _after = null;
        }

        private void ShowUnit()
        {
            DropViews();
            if (State.Fault != null) Debug.LogWarning($"ArtLab: {State.Unit}: {State.Fault}", this);
            _buttons.RemoveAll(b => b.Button.parent == _actions);
            _actions.Clear();
            foreach (var action in State.Actions)
                AddButton(_actions, "action-" + action, action, () => State.PickAction(action), () => State.Player?.Action?.Name == action);
            if (State.Player == null || State.Unit == null || !(UnitLibrary.Load(State.Unit) is { } pictures)) return;
            _before = Make(pictures, "Before", -2, new Color(0.4f, 0.7f, 1, 0.35f));
            _after = Make(pictures, "After", -1, new Color(1, 0.5f, 0.4f, 0.35f));
            _figure = Make(pictures, "Figure", 0, Color.white);
        }

        private FigureView Make(UnitPictures pictures, string viewName, int order, Color color)
        {
            var view = FigureView.Create(pictures, _stage);
            view.name = viewName;
            view.SortingOrder = order;
            view.Color = color;
            return view;
        }

        private void Draw()
        {
            // One unit of the scene is 100 units of the canvas, which is at least 1080 x 1920 (SceneFrame.CanvasSize).
            var canvas = SceneFrame.CanvasSize / 100;
            var aspect = _frame.Camera.aspect;
            // Without a screen it can be 0, and an endless picture is no size.
            _frame.Camera.orthographicSize = (aspect > 0 ? Mathf.Max(canvas.y, canvas.x / aspect) : canvas.y) / 2;
            _frame.Camera.backgroundColor = State.LightGround ? Light : Dark;
            _line.color = State.LightGround ? Dark : Light;
            _stage.localScale = Vector3.one * (float)State.Scale;

            if (_figure != null && State.Player?.Action is { } action)
            {
                _figure.Draw(action.Name, State.Player.Frame);
                var (before, after) = State.Ghosts;
                DrawGhost(_before!, action.Name, before);
                DrawGhost(_after!, action.Name, after);
            }
            _words.text = State.Words();
            foreach (var (button, on, text) in _buttons)
            {
                button.style.backgroundColor = on() ? Chosen : Idle;
                button.style.color = on() ? Dark : Color.white;
                if (text != null) button.text = text();
            }
        }

        private static void DrawGhost(FigureView ghost, string action, int? frame)
        {
            ghost.gameObject.SetActive(frame != null);
            if (frame != null) ghost.Draw(action, frame.Value);
        }

        private void BuildMenu()
        {
            var menu = new ScrollView { name = "art-lab" };
            menu.style.position = Position.Absolute;
            menu.style.left = menu.style.right = 24;
            menu.style.top = Length.Percent(52);
            menu.style.bottom = 0;
            _frame.Menu.Add(menu);

            _words = new Label { name = "words" };
            _words.style.fontSize = 34;
            _words.style.color = Color.white;
            _words.style.backgroundColor = Dark;
            _words.style.whiteSpace = WhiteSpace.Normal;
            menu.Add(_words);

            var controls = Row(menu, "controls");
            AddButton(controls, "speed", "", State.NextSpeed, () => State.Speed != 1, () => FormattableString.Invariant($"Speed {State.Speed}x"));
            AddButton(controls, "pause", "", State.TogglePause, () => State.Paused, () => State.Paused ? "Play" : "Pause");
            AddButton(controls, "back", "- 1 frame", () => State.Step(-1), () => false);
            AddButton(controls, "next", "+ 1 frame", () => State.Step(1), () => false);
            AddButton(controls, "onion", "Onion skin", State.ToggleOnionSkin, () => State.OnionSkin);
            AddButton(controls, "ground", "Light ground", State.ToggleGround, () => State.LightGround);
            AddButton(controls, "size", "Thumb size", State.ToggleSize, () => State.ThumbSize);
            AddButton(controls, "home", "Home", () => SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single), () => false);
            _actions = Row(menu, "actions");
            var units = Row(menu, "units");
            foreach (var unit in State.Units)
                AddButton(units, "unit-" + unit, unit, () => GoTo(unit), () => State.Unit == unit);
        }

        private static VisualElement Row(VisualElement menu, string rowName)
        {
            var row = new VisualElement { name = rowName };
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            row.style.marginTop = 20;
            menu.Add(row);
            return row;
        }

        private void AddButton(VisualElement row, string buttonName, string text, Action pressed, Func<bool> on, Func<string>? changing = null)
        {
            var button = new Button(pressed) { name = buttonName, text = text };
            button.style.minHeight = 96;
            button.style.minWidth = 160;
            button.style.fontSize = 32;
            row.Add(button);
            _buttons.Add((button, on, changing));
        }

        /// <summary>The ground, a line as wide as any screen.</summary>
        private SpriteRenderer MakeLine()
        {
            var white = Texture2D.whiteTexture;
            var line = new GameObject("Ground").AddComponent<SpriteRenderer>();
            line.transform.SetParent(transform, false);
            line.transform.localPosition = new Vector3(0, 0.2f, 0);
            line.transform.localScale = new Vector3(40, 0.03f, 1);
            line.sprite = Sprite.Create(white, new Rect(0, 0, white.width, white.height), new Vector2(0.5f, 1), white.width);
            line.sortingOrder = -10;
            return line;
        }
    }
}
