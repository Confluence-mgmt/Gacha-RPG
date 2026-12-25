using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UnityEngine.UIElements;

namespace Game.App
{
    /// <summary>
    /// The one thing in every scene file. It makes the camera, the uGUI canvas and, when somebody asks, the UI Toolkit
    /// document, and then lets every feature add its part. So scene files stay as they are.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SceneFrame : MonoBehaviour
    {
        /// <summary>The canvas everything is drawn for: 1080 x 1920, portrait. Taller or wider screens get more room, never less.</summary>
        public static readonly Vector2 CanvasSize = new Vector2(1080, 1920);

        private UIDocument? _document;
        private PanelSettings? _panel;

        public string SceneName => gameObject.scene.name;

        public Camera Camera { get; private set; } = null!;

        /// <summary>uGUI under everything, up to the edges of the glass: backgrounds only.</summary>
        public RectTransform Background { get; private set; } = null!;

        /// <summary>uGUI inside the safe area: battle, summon, results, celebrations.</summary>
        public RectTransform Safe { get; private set; } = null!;

        /// <summary>UI Toolkit inside the safe area: ordinary menus. Made at the first use.</summary>
        public VisualElement Menu => (_document != null ? _document : _document = MakeDocument()).rootVisualElement;

        private void Awake()
        {
            Camera = Child("Camera").AddComponent<Camera>();
            Camera.tag = "MainCamera";
            Camera.orthographic = true;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = Color.black;
            Camera.transform.localPosition = new Vector3(0, 0, -10);

            var canvas = Child("Canvas").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = CanvasSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            Background = Area("Background", canvas.transform);
            Safe = Area("Safe", canvas.transform);
            Safe.gameObject.AddComponent<SafeArea>();

            var events = Child("Events");
            events.AddComponent<EventSystem>();
            events.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        private void Start()
        {
            foreach (var feature in Features.All)
            {
                // One broken feature must not take the others with it.
                try { feature.OnScene(this); }
                catch (Exception e) { Debug.LogException(e, this); }
            }
        }

        private void OnDestroy()
        {
            if (_panel != null) Destroy(_panel);
        }

        private GameObject Child(string childName)
        {
            var child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            return child;
        }

        private static RectTransform Area(string areaName, Transform parent)
        {
            var rect = new GameObject(areaName, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private UIDocument MakeDocument()
        {
            _panel = ScriptableObject.CreateInstance<PanelSettings>();
            _panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("GameTheme");
            _panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panel.referenceResolution = new Vector2Int((int)CanvasSize.x, (int)CanvasSize.y);
            _panel.screenMatchMode = PanelScreenMatchMode.Expand;
            var holder = Child("Menu");
            holder.SetActive(false);
            var document = holder.AddComponent<UIDocument>();
            document.panelSettings = _panel;
            holder.AddComponent<SafeArea>();
            holder.SetActive(true);
            return document;
        }
    }
}
