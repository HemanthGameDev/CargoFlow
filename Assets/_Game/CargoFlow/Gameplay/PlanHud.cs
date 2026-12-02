using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using UnityEngine;
using UnityEngine.UI;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Procedural HUD: level header, status line, and a bottom tray whose buttons depend on the mode.
    /// Plan mode: STRAIGHT, UNDO, RESET, RUN. Run mode: PAUSE/RESUME, STOP. When a run ends, a result panel explains
    /// the outcome. Buttons only call PlanSession / RunController; the HUD redraws on their Changed events.
    /// Portrait, safe-area aware, large touch targets.
    /// </summary>
    public sealed class PlanHud : MonoBehaviour
    {
        private static readonly Color Cream = new Color32(0xF2, 0xE8, 0xD5, 0xFF);
        private static readonly Color Sage = new Color32(0x8F, 0xA6, 0x7A, 0xFF);
        private static readonly Color Teal = new Color32(0x3F, 0x6F, 0x73, 0xFF);
        private static readonly Color DeepTeal = new Color32(0x2B, 0x4D, 0x50, 0xFF);
        private static readonly Color Terracotta = new Color32(0xC8, 0x6F, 0x4A, 0xFF);

        private PlanSession _session;
        private RunController _run;

        private Text _status;
        private RectTransform _planRow;
        private RectTransform _runRow;

        private Text _straightLabel;
        private Image _straightImage;
        private Button _undoButton;
        private Button _pauseButton;
        private Text _pauseLabel;

        private RectTransform _resultPanel;
        private Text _resultTitle;
        private Text _resultBody;
        private Text _resultSecondaryLabel;

        public static PlanHud Create(PlanSession session, RunController run, string title, string subtitle)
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
            hud.Build(session, run, title, subtitle);
            return hud;
        }

        private void Build(PlanSession session, RunController run, string title, string subtitle)
        {
            _session = session;
            _run = run;

            var safe = NewRect("SafeArea", transform);
            SetAnchors(safe, Vector2.zero, Vector2.one);
            safe.gameObject.AddComponent<SafeAreaFitter>();

            BuildHeader(safe, title, subtitle);
            BuildTray(safe);
            BuildResultPanel(safe);

            _session.Changed += Refresh;
            _run.Changed += Refresh;
            Refresh();
        }

        private void BuildHeader(RectTransform safe, string title, string subtitle)
        {
            var header = NewRect("Header", safe);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.sizeDelta = new Vector2(0f, 220f);
            header.anchoredPosition = Vector2.zero;
            AddImage(header, new Color(Cream.r, Cream.g, Cream.b, 0.95f));
            AddText(header, "Title", title, 58, FontStyle.Bold, DeepTeal, new Vector2(0.04f, 0.5f), new Vector2(0.96f, 0.95f));
            AddText(header, "Goal", subtitle, 40, FontStyle.Normal, Teal, new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.5f));
        }

        private void BuildTray(RectTransform safe)
        {
            var tray = NewRect("Tray", safe);
            tray.anchorMin = new Vector2(0f, 0f);
            tray.anchorMax = new Vector2(1f, 0f);
            tray.pivot = new Vector2(0.5f, 0f);
            tray.sizeDelta = new Vector2(0f, 420f);
            tray.anchoredPosition = Vector2.zero;
            AddImage(tray, Teal);

            _status = AddText(tray, "Status", string.Empty, 40, FontStyle.Normal, Cream, new Vector2(0.03f, 0.70f), new Vector2(0.97f, 0.97f));

            // Plan mode row: STRAIGHT, UNDO, RESET, RUN.
            _planRow = NewRect("PlanRow", tray);
            SetAnchors(_planRow, Vector2.zero, Vector2.one);

            Image unusedImage;
            Text unusedLabel;
            Button straight = AddButton(_planRow, "StraightButton", new Vector2(0.02f, 0.08f), new Vector2(0.27f, 0.66f),
                Sage, DeepTeal, 34, out _straightImage, out _straightLabel);
            straight.onClick.AddListener(() => _session.ToggleTool(PlanTool.Straight));

            _undoButton = AddButton(_planRow, "UndoButton", new Vector2(0.29f, 0.08f), new Vector2(0.51f, 0.66f),
                Cream, DeepTeal, 36, out unusedImage, out unusedLabel);
            unusedLabel.text = "UNDO";
            _undoButton.onClick.AddListener(() => _session.Undo());

            Button reset = AddButton(_planRow, "ResetButton", new Vector2(0.53f, 0.08f), new Vector2(0.75f, 0.66f),
                Cream, DeepTeal, 36, out unusedImage, out unusedLabel);
            unusedLabel.text = "RESET";
            reset.onClick.AddListener(() => _session.Reset());

            Button runButton = AddButton(_planRow, "RunButton", new Vector2(0.77f, 0.08f), new Vector2(0.98f, 0.66f),
                Terracotta, Cream, 44, out unusedImage, out unusedLabel);
            unusedLabel.text = "RUN";
            runButton.onClick.AddListener(() => _run.StartRun());

            // Run mode row: PAUSE / RESUME and STOP.
            _runRow = NewRect("RunRow", tray);
            SetAnchors(_runRow, Vector2.zero, Vector2.one);

            _pauseButton = AddButton(_runRow, "PauseButton", new Vector2(0.03f, 0.08f), new Vector2(0.48f, 0.66f),
                Sage, DeepTeal, 52, out unusedImage, out _pauseLabel);
            _pauseButton.onClick.AddListener(() => _run.TogglePause());

            Button stop = AddButton(_runRow, "StopButton", new Vector2(0.52f, 0.08f), new Vector2(0.97f, 0.66f),
                Terracotta, Cream, 52, out unusedImage, out unusedLabel);
            unusedLabel.text = "STOP";
            stop.onClick.AddListener(() => _run.StopToPlan());
        }

        // Result panel: sits over the tray (and the board's bottom rim) when a run has finished.
        private void BuildResultPanel(RectTransform safe)
        {
            _resultPanel = NewRect("ResultPanel", safe);
            _resultPanel.anchorMin = new Vector2(0f, 0f);
            _resultPanel.anchorMax = new Vector2(1f, 0f);
            _resultPanel.pivot = new Vector2(0.5f, 0f);
            _resultPanel.sizeDelta = new Vector2(0f, 600f);
            _resultPanel.anchoredPosition = Vector2.zero;
            AddImage(_resultPanel, Cream);

            _resultTitle = AddText(_resultPanel, "ResultTitle", string.Empty, 64, FontStyle.Bold, DeepTeal, new Vector2(0.04f, 0.74f), new Vector2(0.96f, 0.97f));
            _resultBody = AddText(_resultPanel, "ResultBody", string.Empty, 40, FontStyle.Normal, DeepTeal, new Vector2(0.06f, 0.38f), new Vector2(0.94f, 0.74f));

            Image unusedImage;
            Text editLabel;
            Button edit = AddButton(_resultPanel, "EditRouteButton", new Vector2(0.03f, 0.06f), new Vector2(0.48f, 0.34f),
                Sage, DeepTeal, 46, out unusedImage, out editLabel);
            editLabel.text = "EDIT ROUTE";
            edit.onClick.AddListener(() => _run.StopToPlan());

            Button again = AddButton(_resultPanel, "RunAgainButton", new Vector2(0.52f, 0.06f), new Vector2(0.97f, 0.34f),
                Terracotta, Cream, 46, out unusedImage, out _resultSecondaryLabel);
            again.onClick.AddListener(() => _run.RunAgain());

            _resultPanel.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_session != null) _session.Changed -= Refresh;
            if (_run != null) _run.Changed -= Refresh;
        }

        private void Refresh()
        {
            bool running = _run.Mode == PlayMode.Run;
            _planRow.gameObject.SetActive(!running);
            _runRow.gameObject.SetActive(running);

            if (!running)
            {
                int remaining = _session.Plan.GetRemaining(PieceKind.Straight);
                bool selected = _session.SelectedTool == PlanTool.Straight;
                _straightLabel.text = "STRAIGHT\nx" + remaining + (selected ? "\nON" : string.Empty);
                _straightImage.color = selected ? Terracotta : Sage;
                _undoButton.interactable = _session.Plan.CanUndo;
                _status.text = _session.Message;
                _resultPanel.gameObject.SetActive(false);
                return;
            }

            RunSession run = _run.Session;
            _pauseLabel.text = run.State == RunState.Paused ? "RESUME" : "PAUSE";
            _pauseButton.interactable = run.State == RunState.Running || run.State == RunState.Paused;
            _status.text = DescribeRun(run);

            bool showResult = _run.ResultVisible;
            _resultPanel.gameObject.SetActive(showResult);
            if (showResult) FillResultPanel(run);
        }

        private static string DescribeRun(RunSession run)
        {
            switch (run.State)
            {
                case RunState.Paused: return "Paused at tick " + run.Ticks + ". Press RESUME to continue.";
                case RunState.Won: return "Delivered in " + run.Ticks + " ticks.";
                case RunState.Failed: return "The run stopped. Read the explanation below.";
                default: return "Running... tick " + run.Ticks;
            }
        }

        private void FillResultPanel(RunSession run)
        {
            if (run.State == RunState.Won)
            {
                _resultTitle.text = RunFeedback.Title(OutcomeKind.Won);
                _resultTitle.color = DeepTeal;
                _resultBody.text = RunFeedback.DescribeWin(run.CurrentState);
                _resultSecondaryLabel.text = "REPLAY";
            }
            else
            {
                TickResult failure = run.LastResult;
                _resultTitle.text = RunFeedback.Title(failure.Outcome);
                _resultTitle.color = Terracotta;
                _resultBody.text = RunFeedback.Describe(failure);
                _resultSecondaryLabel.text = "TRY AGAIN";
            }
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
