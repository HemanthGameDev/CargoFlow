using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using UnityEngine;
using UnityEngine.UI;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Procedural Plan Mode HUD: level header, status line, and a bottom tray with Straight / Undo / Reset buttons.
    /// Buttons call the PlanSession; the HUD redraws only when the session reports a change. Portrait, safe-area aware.
    /// </summary>
    public sealed class PlanHud : MonoBehaviour
    {
        private static readonly Color Cream = new Color32(0xF2, 0xE8, 0xD5, 0xFF);
        private static readonly Color Sage = new Color32(0x8F, 0xA6, 0x7A, 0xFF);
        private static readonly Color Teal = new Color32(0x3F, 0x6F, 0x73, 0xFF);
        private static readonly Color DeepTeal = new Color32(0x2B, 0x4D, 0x50, 0xFF);
        private static readonly Color Terracotta = new Color32(0xC8, 0x6F, 0x4A, 0xFF);

        private PlanSession _session;
        private Text _status;
        private Text _straightLabel;
        private Image _straightImage;
        private Button _undoButton;

        public static PlanHud Create(PlanSession session, string title, string subtitle)
        {
            var go = new GameObject("PlanHudCanvas");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>();

            var hud = go.AddComponent<PlanHud>();
            hud.Build(session, title, subtitle);
            return hud;
        }

        private void Build(PlanSession session, string title, string subtitle)
        {
            _session = session;

            var safe = NewRect("SafeArea", transform);
            SetAnchors(safe, Vector2.zero, Vector2.one);
            safe.gameObject.AddComponent<SafeAreaFitter>();

            // Header: level title and goal.
            var header = NewRect("Header", safe);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.sizeDelta = new Vector2(0f, 220f);
            header.anchoredPosition = Vector2.zero;
            AddImage(header, new Color(Cream.r, Cream.g, Cream.b, 0.95f));
            AddText(header, "Title", title, 58, FontStyle.Bold, DeepTeal, new Vector2(0.04f, 0.5f), new Vector2(0.96f, 0.95f));
            AddText(header, "Goal", subtitle, 40, FontStyle.Normal, Teal, new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.5f));

            // Bottom tray: status line above three large buttons.
            var tray = NewRect("Tray", safe);
            tray.anchorMin = new Vector2(0f, 0f);
            tray.anchorMax = new Vector2(1f, 0f);
            tray.pivot = new Vector2(0.5f, 0f);
            tray.sizeDelta = new Vector2(0f, 420f);
            tray.anchoredPosition = Vector2.zero;
            AddImage(tray, Teal);

            _status = AddText(tray, "Status", string.Empty, 40, FontStyle.Normal, Cream, new Vector2(0.03f, 0.70f), new Vector2(0.97f, 0.97f));

            Button straight = AddButton(tray, "StraightButton", new Vector2(0.03f, 0.08f), new Vector2(0.43f, 0.66f),
                Sage, DeepTeal, 46, out _straightImage, out _straightLabel);
            straight.onClick.AddListener(() => _session.ToggleTool(PlanTool.Straight));

            Image undoImage;
            Text undoLabel;
            _undoButton = AddButton(tray, "UndoButton", new Vector2(0.46f, 0.08f), new Vector2(0.70f, 0.66f),
                Cream, DeepTeal, 48, out undoImage, out undoLabel);
            undoLabel.text = "UNDO";
            _undoButton.onClick.AddListener(() => _session.Undo());

            Image resetImage;
            Text resetLabel;
            Button reset = AddButton(tray, "ResetButton", new Vector2(0.73f, 0.08f), new Vector2(0.97f, 0.66f),
                Cream, DeepTeal, 48, out resetImage, out resetLabel);
            resetLabel.text = "RESET";
            reset.onClick.AddListener(() => _session.Reset());

            _session.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (_session != null) _session.Changed -= Refresh;
        }

        private void Refresh()
        {
            int remaining = _session.Plan.GetRemaining(PieceKind.Straight);
            bool selected = _session.SelectedTool == PlanTool.Straight;

            _straightLabel.text = "STRAIGHT\nx" + remaining + (selected ? "\nSELECTED" : string.Empty);
            _straightImage.color = selected ? Terracotta : Sage;
            _undoButton.interactable = _session.Plan.CanUndo;
            _status.text = _session.Message;
        }

        // ---------- UI construction helpers ----------

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static Image AddImage(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = true; // panels block board taps underneath them
            return image;
        }

        private static Text AddText(RectTransform parent, string name, string content, int size, FontStyle style,
            Color color, Vector2 anchorMin, Vector2 anchorMax)
        {
            var rect = NewRect(name, parent);
            SetAnchors(rect, anchorMin, anchorMax);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }

        private static Button AddButton(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            Color background, Color labelColor, int labelSize, out Image image, out Text label)
        {
            var rect = NewRect(name, parent);
            SetAnchors(rect, anchorMin, anchorMax);
            image = AddImage(rect, background);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            label = AddText(rect, "Label", string.Empty, labelSize, FontStyle.Bold, labelColor, Vector2.zero, Vector2.one);
            return button;
        }
    }
}
