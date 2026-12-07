using CargoFlow.Gameplay.Feel;
using CargoFlow.Gameplay.UI;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using UnityEngine;
using UnityEngine.UI;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Procedural HUD: level header, status line, and a bottom tray whose buttons depend on the mode.
    /// Plan mode: STRAIGHT, UNDO, RESET, RUN; a level that offers corners adds CORNER and, while a belt is selected,
    /// ROTATE, in two rows. While a placed piece is selected, ROTATE and UNDO say that they act on that piece. Run mode: PAUSE/RESUME, STOP. When a run ends, a result panel explains
    /// the outcome. Buttons only call PlanSession / RunController; the HUD redraws on their Changed events.
    /// Portrait, safe-area aware, large touch targets. The responsive layout (used with a framed perspective camera) has
    /// a compact header and a result panel no taller than the tray, and on screens wider than tall moves everything into
    /// a column on the right.
    /// </summary>
    public sealed class PlanHud : MonoBehaviour
    {
        // the workshop palette, by role: wooden tools, the chosen one in safety yellow, kraft for the plain actions,
        // green to go, terracotta to stop or warn, marker-brown ink on light faces and paper ink on dark ones
        private static readonly Color Tool = CozySkin.Wood, Picked = CozySkin.Safety, Plain = CozySkin.KraftLight;
        private static readonly Color GoFace = CozySkin.Go, Terracotta = CozySkin.Terracotta;
        private static readonly Color Ink = CozySkin.Marker, Pale = CozySkin.Paper;

        /// <summary>HUD layout in reference pixels, on a 1080 x 1920 reference screen.</summary>
        public const float HeaderHeight = 220f, TrayHeight = 420f;
        public const float ReferenceWidth = 1080f, ReferenceHeight = 1920f;
        /// <summary>How the HUD scale blends screen width (0) and height (1) in portrait.</summary>
        public const float PortraitMatch = 0.5f;

        /// <summary>The result panel's words on a level that drops lost parcels.</summary>
        public const string LostTitle = "PARCEL LOST!", LostBody = "Your conveyor route is incomplete.";

        /// <summary>Screen pixels per reference pixel, as CanvasScaler computes it.</summary>
        public static float ScaleFactor(float width, float height, float match)
        {
            return Mathf.Pow(width / ReferenceWidth, 1f - match) * Mathf.Pow(height / ReferenceHeight, match);
        }

        /// <summary>Responsive layout: portrait header height, and the right-hand column on a 1080-tall reference.</summary>
        public const float CompactHeaderHeight = 150f;
        public const float ColumnWidth = 440f, ColumnHeaderHeight = 200f, WideReferenceHeight = 1080f;

        public static bool IsWide(float width, float height)
        {
            return width > height;
        }

        /// <summary>Screen pixels per reference pixel in the responsive layout.</summary>
        public static float ResponsiveScale(float width, float height)
        {
            return IsWide(width, height) ? height / WideReferenceHeight : ScaleFactor(width, height, PortraitMatch);
        }

        /// <summary>The part of the screen, in pixels, that the responsive HUD never covers.</summary>
        public static Rect FreeArea(int width, int height, Rect safeArea)
        {
            float scale = ResponsiveScale(width, height);
            if (IsWide(width, height))
                return Rect.MinMaxRect(safeArea.xMin, safeArea.yMin, safeArea.xMax - ColumnWidth * scale, safeArea.yMax);
            return Rect.MinMaxRect(safeArea.xMin, safeArea.yMin + TrayHeight * scale,
                safeArea.xMax, safeArea.yMax - CompactHeaderHeight * scale);
        }

        private bool _responsive;
        private Vector2Int _layoutSize;
        private RectTransform _header, _tray;
        private Text _title, _goal;

        /// <summary>Arranges the responsive HUD for a screen of this size; the fixed layout ignores it.</summary>
        public void ApplyLayout(int width, int height)
        {
            if (!_responsive || width <= 0 || height <= 0) return;
            _layoutSize = new Vector2Int(width, height);
            bool wide = IsWide(width, height);

            var scaler = GetComponent<CanvasScaler>();
            scaler.referenceResolution = wide
                ? new Vector2(ReferenceHeight, WideReferenceHeight)
                : new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.matchWidthOrHeight = wide ? 1f : PortraitMatch;

            // the narrow column needs its full width for three buttons abreast; portrait has room to keep clear of the stitching
            InsetSides(_planRow, wide ? 0f : RowSideInset);
            InsetSides(_runRow, wide ? 0f : RowSideInset);
            if (wide)
            {
                Dock(_header, new Vector2(1f, 1f), Vector2.one, new Vector2(1f, 1f), new Vector2(ColumnWidth, ColumnHeaderHeight));
                foreach (RectTransform lower in new[] { _tray, _resultPanel })
                {
                    lower.anchorMin = new Vector2(1f, 0f);
                    lower.anchorMax = Vector2.one;
                    lower.pivot = new Vector2(1f, 0f);
                    lower.offsetMin = new Vector2(-ColumnWidth, 0f);
                    lower.offsetMax = new Vector2(0f, -ColumnHeaderHeight);
                }
                Place(_title, 0.50f, 0.96f, 48);
                Place(_goal, 0.05f, 0.50f, 28);
                _goal.resizeTextMinSize = 16; // a long goal line shrinks rather than losing its end
                Place(_status, 0.80f, 0.99f, 26);
                if (_session.OffersShapes && OffersPalette)
                {
                    // five rows are all the column can give and keep every control big enough to tap
                    for (int i = 0; i < PaletteButtons.Length; i++)
                    {
                        float x = 0.015f + i % 3 * 0.33f, y = i < 3 ? 0.624f : 0.470f;
                        Place(_planRow, PaletteButtons[i], x, y, x + 0.31f, y + 0.150f);
                    }
                    PlaceSortRow(0.015f, 0.470f, 0.985f, 0.774f);
                    Place(_planRow, "RotateButton", 0.04f, 0.316f, 0.96f, 0.466f);
                    Place(_planRow, "UndoButton", 0.04f, 0.162f, 0.49f, 0.312f);
                    Place(_planRow, "ResetButton", 0.51f, 0.162f, 0.96f, 0.312f);
                    Place(_planRow, "RunButton", 0.04f, 0.008f, 0.96f, 0.158f);
                }
                else if (_session.OffersShapes)
                {
                    if (OffersAJunction)
                    {
                        Place(_planRow, "StraightButton", 0.04f, 0.60f, 0.34f, 0.78f);
                        Place(_planRow, "CornerButton", 0.35f, 0.60f, 0.65f, 0.78f);
                        Place(_planRow, "JunctionButton", 0.66f, 0.60f, 0.96f, 0.78f);
                        PlaceSortRow(0.04f, 0.60f, 0.96f, 0.78f);
                    }
                    else
                    {
                        Place(_planRow, "StraightButton", 0.04f, 0.60f, 0.49f, 0.78f);
                        Place(_planRow, "CornerButton", 0.51f, 0.60f, 0.96f, 0.78f);
                    }
                    Place(_planRow, "RotateButton", 0.04f, 0.40f, 0.96f, 0.58f);
                    Place(_planRow, "UndoButton", 0.04f, 0.20f, 0.49f, 0.38f);
                    Place(_planRow, "ResetButton", 0.51f, 0.20f, 0.96f, 0.38f);
                    Place(_planRow, "RunButton", 0.04f, 0.015f, 0.96f, 0.18f);
                }
                else
                {
                    Place(_planRow, "StraightButton", 0.06f, 0.60f, 0.94f, 0.78f);
                    Place(_planRow, "UndoButton", 0.06f, 0.40f, 0.94f, 0.58f);
                    Place(_planRow, "ResetButton", 0.06f, 0.20f, 0.94f, 0.38f);
                    Place(_planRow, "RunButton", 0.06f, 0.015f, 0.94f, 0.18f);
                }
                PlaceRunRow();
                Place(_resultTitle, 0.80f, 0.98f, 44);
                Place(_resultBody, 0.50f, 0.80f, 32);
                PlaceLedger(0.40f, 0.50f);
                Place(_resultPanel, "EditRouteButton", 0.06f, 0.22f, 0.94f, 0.39f);
                Place(_resultPanel, "RunAgainButton", 0.06f, 0.025f, 0.94f, 0.195f);
            }
            else
            {
                var bottom = new Vector2(0.5f, 0f);
                var top = new Vector2(0.5f, 1f);
                Dock(_header, new Vector2(0f, 1f), Vector2.one, top, new Vector2(0f, CompactHeaderHeight));
                Dock(_tray, Vector2.zero, new Vector2(1f, 0f), bottom, new Vector2(0f, TrayHeight));
                Dock(_resultPanel, Vector2.zero, new Vector2(1f, 0f), bottom, new Vector2(0f, TrayHeight));
                Place(_title, 0.46f, 0.97f, 46);
                Place(_goal, 0.05f, 0.46f, 32);
                _goal.resizeTextMinSize = 16; // a long goal line shrinks rather than losing its end
                Place(_status, 0.70f, 0.97f, 32);
                if (_session.OffersShapes)
                {
                    PlaceCornerRows();
                }
                else
                {
                    Place(_planRow, "StraightButton", 0.02f, 0.08f, 0.27f, 0.66f);
                    Place(_planRow, "UndoButton", 0.29f, 0.08f, 0.51f, 0.66f);
                    Place(_planRow, "ResetButton", 0.53f, 0.08f, 0.75f, 0.66f);
                    Place(_planRow, "RunButton", 0.77f, 0.08f, 0.98f, 0.66f);
                }
                PlaceRunRow();
                Place(_resultTitle, 0.80f, 0.98f, 50);
                Place(_resultBody, 0.48f, 0.80f, 34);
                PlaceLedger(0.37f, 0.48f);
                Place(_resultPanel, "EditRouteButton", 0.03f, 0.04f, 0.48f, 0.36f);
                Place(_resultPanel, "RunAgainButton", 0.52f, 0.04f, 0.97f, 0.36f);
            }
            SyncStatusBubble();
        }

        /// <summary>How far the drawn cards sit inside the HUD's panels, in reference pixels.</summary>
        public const float CardMargin = 10f;

        private RectTransform _statusBubble;
        private GlowPulse _runGlow;
        private string _shownStatus;

        // The status line sits on a soft, darker bubble that follows it wherever the layout puts it.
        private void SyncStatusBubble()
        {
            if (_statusBubble == null || _status == null) return;
            RectTransform status = _status.rectTransform;
            _statusBubble.anchorMin = new Vector2(0.03f, status.anchorMin.y);
            _statusBubble.anchorMax = new Vector2(0.97f, status.anchorMax.y);
            _statusBubble.offsetMin = new Vector2(8f, 8f);
            _statusBubble.offsetMax = new Vector2(-8f, -4f);
        }

        /// <summary>How far the button rows stay in from the tray's sides in portrait, clear of its stitching.</summary>
        public const float RowSideInset = 10f;

        private static void InsetSides(RectTransform row, float inset = RowSideInset)
        {
            row.offsetMin = new Vector2(inset, 0f);
            row.offsetMax = new Vector2(-inset, 0f);
        }

        // A small icon riding on a label, left of its centre, so it moves with the label when the button is pushed.
        private static void AddIcon(RectTransform label, Sprite sprite, Color colour, float x, float size)
        {
            Image icon = CozySkin.AddImage(label, "Icon", sprite, colour, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            icon.rectTransform.sizeDelta = new Vector2(size, size);
            icon.rectTransform.anchoredPosition = new Vector2(x, 0f);
        }

        // Portrait and the fixed layout: the belts and their rotation above, the plan actions below.
        private void PlaceCornerRows()
        {
            if (OffersPalette) // two rows of three, the rotation beside them
            {
                for (int i = 0; i < PaletteButtons.Length; i++)
                {
                    float x = 0.015f + i % 3 * 0.245f, y = i < 3 ? 0.525f : 0.36f;
                    Place(_planRow, PaletteButtons[i], x, y, x + 0.235f, y + 0.16f);
                }
                Place(_planRow, "RotateButton", 0.75f, 0.36f, 0.985f, 0.685f);
                PlaceSortRow(0.015f, 0.36f, 0.74f, 0.685f);
            }
            else if (OffersAJunction)
            {
                Place(_planRow, "StraightButton", 0.015f, 0.36f, 0.25f, 0.68f);
                Place(_planRow, "CornerButton", 0.26f, 0.36f, 0.495f, 0.68f);
                Place(_planRow, "JunctionButton", 0.505f, 0.36f, 0.74f, 0.68f);
                Place(_planRow, "RotateButton", 0.75f, 0.36f, 0.985f, 0.68f);
                PlaceSortRow(0.015f, 0.36f, 0.74f, 0.68f);
            }
            else
            {
                Place(_planRow, "StraightButton", 0.02f, 0.36f, 0.33f, 0.68f);
                Place(_planRow, "CornerButton", 0.35f, 0.36f, 0.65f, 0.68f);
                Place(_planRow, "RotateButton", 0.67f, 0.36f, 0.98f, 0.68f);
            }
            Place(_planRow, "UndoButton", 0.02f, 0.02f, 0.33f, 0.33f);
            Place(_planRow, "ResetButton", 0.35f, 0.02f, 0.65f, 0.33f);
            Place(_planRow, "RunButton", 0.67f, 0.02f, 0.98f, 0.33f);
        }

        private static void Dock(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 size)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;
        }

        private static void Place(Text text, float bottom, float top, int size)
        {
            RectTransform rect = text.rectTransform;
            SetAnchors(rect, new Vector2(rect.anchorMin.x, bottom), new Vector2(rect.anchorMax.x, top));
            text.fontSize = size;
            text.resizeTextForBestFit = true; // long messages shrink instead of running over their neighbours
            text.resizeTextMinSize = 22;
            text.resizeTextMaxSize = size;
            text.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private static void Place(RectTransform row, string button, float xMin, float yMin, float xMax, float yMax)
        {
            SetAnchors((RectTransform)row.Find(button), new Vector2(xMin, yMin), new Vector2(xMax, yMax));
        }

        private void LateUpdate()
        {
            if (_responsive && (Screen.width != _layoutSize.x || Screen.height != _layoutSize.y))
                ApplyLayout(Screen.width, Screen.height);
        }

        private PlanSession _session;
        private RunController _run;

        private Text _status;
        private RectTransform _planRow;
        private RectTransform _runRow;

        private Text _straightLabel;
        private Text _junctionLabel;
        private Image _junctionImage;
        private Image _straightImage;
        private Text _cornerLabel;   // corner levels only, as are the three below
        private Image _cornerImage;
        private Button _rotateButton;
        private Text _rotateLabel;
        private Button _undoButton;
        private Image _undoImage;
        private Text _undoLabel;
        private Button _pauseButton;
        private Text _pauseLabel;
        private Button[] _branchButtons;             // junction levels only: LEFT, STRAIGHT, RIGHT
        private Text[] _branchLabels;
        private int _offered;                        // which of them the run row is laid out with, one bit each
        private static readonly string[] BranchNames = { "LeftButton", "AheadButton", "RightButton" };

        private RectTransform _resultPanel;
        private Text _resultTitle;
        private Text _resultBody;
        private Text _resultSecondaryLabel;
        private LedgerStrip _resultLedger;
        private RunSession _ledgerRun;
        private int _ledgerTick = -1;
        private RunState _ledgerState;

        public static PlanHud Create(PlanSession session, RunController run, string title, string subtitle,
            bool responsive = false)
        {
            var go = new GameObject("PlanHudCanvas");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = PortraitMatch;

            go.AddComponent<GraphicRaycaster>();

            var hud = go.AddComponent<PlanHud>();
            hud.Build(session, run, title, subtitle);
            hud._responsive = responsive;
            hud.ApplyLayout(Screen.width, Screen.height);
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
            var header = _header = NewRect("Header", safe);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.sizeDelta = new Vector2(0f, HeaderHeight);
            header.anchoredPosition = Vector2.zero;
            AddImage(header, Plain);
            CozySkin.Card(header, Plain, CardMargin, new Color(CozySkin.WoodDark.r, CozySkin.WoodDark.g, CozySkin.WoodDark.b, 0.4f));
            // inside the card's stitching
            // the level number, centred; the level's name is on the loading shutter
            _title = AddText(header, "Title", ShortTitle(title), 58, FontStyle.Bold, Ink, new Vector2(0.065f, 0.5f), new Vector2(0.935f, 0.95f));
            _title.alignment = TextAnchor.MiddleCenter;
            _goal = AddText(header, "Goal", subtitle, 40, FontStyle.Normal, CozySkin.WoodDark, new Vector2(0.22f, 0.08f), new Vector2(0.935f, 0.5f));
            _goal.alignment = TextAnchor.MiddleLeft;
            // a hint bulb before the goal line
            RectTransform icons = NewRect("GoalIcons", _goal.rectTransform);
            icons.anchorMin = new Vector2(-0.2f, 0.04f);
            icons.anchorMax = new Vector2(-0.03f, 0.96f);
            icons.offsetMin = icons.offsetMax = Vector2.zero;
            CozySkin.AddImage(icons, "Glow", FeelSprites.Circle, new Color(CozySkin.Gold.r, CozySkin.Gold.g, CozySkin.Gold.b, 0.28f), Vector2.zero, Vector2.one);
            CozySkin.AddImage(icons, "Bulb", CozySkin.Bulb, CozySkin.Gold, new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.92f));
        }

        /// <summary>"LEVEL 07 — SORT IT OUT" → "LEVEL 7": the HUD shows only the number; anything else is kept as is.</summary>
        public static string ShortTitle(string title)
        {
            if (string.IsNullOrEmpty(title)) return string.Empty;
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(title, @"^\s*LEVEL\s+0*(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return m.Success ? "LEVEL " + m.Groups[1].Value : title;
        }

        private void BuildTray(RectTransform safe)
        {
            var tray = _tray = NewRect("Tray", safe);
            tray.anchorMin = new Vector2(0f, 0f);
            tray.anchorMax = new Vector2(1f, 0f);
            tray.pivot = new Vector2(0.5f, 0f);
            tray.sizeDelta = new Vector2(0f, TrayHeight);
            tray.anchoredPosition = Vector2.zero;
            AddImage(tray, CozySkin.Steel);
            Image plate = CozySkin.Card(tray, CozySkin.Steel, CardMargin); // a riveted steel plate, hazard-striped along the top
            plate.sprite = CozySkin.Plate;
            var hazard = NewRect("Hazard", plate.rectTransform);
            hazard.anchorMin = new Vector2(0f, 1f);
            hazard.anchorMax = Vector2.one;
            hazard.offsetMin = new Vector2(22f, -28f);
            hazard.offsetMax = new Vector2(-22f, -14f);
            var stripes = hazard.gameObject.AddComponent<Image>();
            stripes.sprite = CozySkin.Hazard;
            stripes.type = Image.Type.Tiled;
            stripes.raycastTarget = false;

            _statusBubble = NewRect("StatusBubble", tray);
            var bubble = _statusBubble.gameObject.AddComponent<Image>();
            bubble.sprite = CozySkin.Panel;
            bubble.type = Image.Type.Sliced;
            bubble.color = new Color(CozySkin.SteelDark.r, CozySkin.SteelDark.g, CozySkin.SteelDark.b, 0.7f);
            bubble.raycastTarget = false;
            _status = AddText(tray, "Status", string.Empty, 40, FontStyle.Normal, Pale, new Vector2(0.03f, 0.70f), new Vector2(0.97f, 0.97f));
            SyncStatusBubble();

            // Plan mode row: STRAIGHT, UNDO, RESET, RUN.
            _planRow = NewRect("PlanRow", tray);
            SetAnchors(_planRow, Vector2.zero, Vector2.one);
            InsetSides(_planRow);

            Image unusedImage;
            Text unusedLabel;
            Button straight = AddButton(_planRow, "StraightButton", new Vector2(0.02f, 0.08f), new Vector2(0.27f, 0.66f),
                Tool, Pale, 34, out _straightImage, out _straightLabel);
            straight.onClick.AddListener(() => _session.ToggleTool(PlanTool.Straight));
            DressTool(PlanTool.Straight, _straightLabel);

            _undoButton = AddButton(_planRow, "UndoButton", new Vector2(0.29f, 0.08f), new Vector2(0.51f, 0.66f),
                Plain, Ink, 36, out _undoImage, out _undoLabel);
            _undoLabel.text = "UNDO";
            _undoIcon = IconOverWord(_undoLabel, CozySkin.Undo, Ink);
            _undoButton.onClick.AddListener(() =>
            {
                if (OffersUndoAd) WatchForUndo();
                else _session.Undo();
            });

            Button reset = AddButton(_planRow, "ResetButton", new Vector2(0.53f, 0.08f), new Vector2(0.75f, 0.66f),
                Plain, Ink, 36, out unusedImage, out unusedLabel);
            unusedLabel.text = "RESET";
            IconOverWord(unusedLabel, CozySkin.Reset, Ink);
            reset.onClick.AddListener(() => _session.Reset());

            Button runButton = AddButton(_planRow, "RunButton", new Vector2(0.77f, 0.08f), new Vector2(0.98f, 0.66f),
                GoFace, Pale, 44, out unusedImage, out unusedLabel);
            unusedLabel.text = "RUN";
            runButton.onClick.AddListener(() => _run.StartRun());
            _runGlow = runButton.gameObject.AddComponent<GlowPulse>();
            _runGlow.Init(Pale);
            AddIcon(unusedLabel.rectTransform, CozySkin.Play, Pale, -78f, 40f);

            if (_session.OffersShapes) BuildCornerControls();
            if (_session.OffersShapes && _session.OffersDiverters && _session.PackageTypes.Count > 0) BuildSortControls();

            // Run mode row: PAUSE / RESUME and STOP.
            _runRow = NewRect("RunRow", tray);
            SetAnchors(_runRow, Vector2.zero, Vector2.one);
            InsetSides(_runRow);

            _pauseButton = AddButton(_runRow, "PauseButton", new Vector2(0.03f, 0.08f), new Vector2(0.48f, 0.66f),
                Picked, Ink, 52, out unusedImage, out _pauseLabel);
            _pauseIcon = IconOverWord(_pauseLabel, CozySkin.Pause, Ink);
            _pauseButton.onClick.AddListener(() => _run.TogglePause());

            Button stop = AddButton(_runRow, "StopButton", new Vector2(0.52f, 0.08f), new Vector2(0.97f, 0.66f),
                Terracotta, Pale, 52, out unusedImage, out unusedLabel);
            unusedLabel.text = "STOP";
            IconOverWord(unusedLabel, CozySkin.Stop, Pale);
            stop.onClick.AddListener(() => _run.StopToPlan());

            if (!OffersAJunction) return;
            _branchButtons = new Button[3];
            _branchLabels = new Text[3];
            for (int i = 0; i < 3; i++)
            {
                int way = i;
                _branchButtons[i] = AddButton(_runRow, BranchNames[i], Vector2.zero, Vector2.one,
                    Plain, Ink, 44, out unusedImage, out _branchLabels[i]);
                _branchLabels[i].resizeTextForBestFit = true; // three can share the row
                _branchLabels[i].resizeTextMinSize = 18;
                _branchLabels[i].resizeTextMaxSize = 44;
                _branchLabels[i].verticalOverflow = VerticalWrapMode.Truncate;
                _branchButtons[i].onClick.AddListener(() =>
                {
                    BranchChoice choice = _run.Choice;
                    if (choice != null) _run.ChooseBranch(SideOf(choice, way));
                });
                _branchButtons[i].gameObject.SetActive(false);
            }
        }

        private bool OffersAJunction => _session.OffersJunctions || _session.OffersCrossJunctions || _session.OffersDiverters ||
            _session.OffersMergers;

        // A board that hands out more than one kind of junction or merger shows every conveyor, each with its own control.
        private bool OffersPalette => (_session.OffersJunctions ? 1 : 0) + (_session.OffersCrossJunctions ? 1 : 0) +
            (_session.OffersDiverters ? 1 : 0) + (_session.OffersMergers ? 1 : 0) > 1;

        // Otherwise the one kind handed out takes the third place in the belt row. In the palette that place is the T's.
        private PlanTool JunctionTool => OffersPalette ? PlanTool.TJunction
            : _session.OffersMergers ? PlanTool.Merger
            : _session.OffersDiverters ? PlanTool.Diverter
            : _session.OffersCrossJunctions ? PlanTool.CrossJunction : PlanTool.TJunction;

        private static readonly string[] PaletteButtons =
            { "StraightButton", "CornerButton", "JunctionButton", "CrossButton", "DiverterButton", "MergerButton" };
        private static readonly PlanTool[] ExtraTools = { PlanTool.CrossJunction, PlanTool.Diverter, PlanTool.Merger };
        private readonly Text[] _extraLabels = new Text[3];   // the palette's controls beyond the first three
        private readonly Image[] _extraImages = new Image[3];

        private static Side SideOf(BranchChoice choice, int way)
        {
            return way == 0 ? choice.Left : way == 1 ? choice.Straight : choice.Right;
        }

        // The run row: PAUSE and STOP, and while a junction asks, its ways above them. Only the tray changes, so nothing
        // on the board is covered.
        private void PlaceRunRow()
        {
            bool wide = _responsive && IsWide(_layoutSize.x, _layoutSize.y);
            int count = 0;
            for (int i = 0; _branchButtons != null && i < 3; i++)
            {
                bool shown = (_offered & (1 << i)) != 0;
                _branchButtons[i].gameObject.SetActive(shown);
                if (shown) count++;
            }
            if (count == 0)
            {
                if (wide)
                {
                    Place(_runRow, "PauseButton", 0.06f, 0.46f, 0.94f, 0.70f);
                    Place(_runRow, "StopButton", 0.06f, 0.18f, 0.94f, 0.42f);
                }
                else
                {
                    Place(_runRow, "PauseButton", 0.03f, 0.08f, 0.48f, 0.66f);
                    Place(_runRow, "StopButton", 0.52f, 0.08f, 0.97f, 0.66f);
                }
                return;
            }
            // the column is narrow, so three ways need less air between them than two to stay big enough to tap
            float from = wide ? 0.035f : 0.03f, gap = wide ? 0.015f : 0.035f;
            float width = (1f - 2f * from - gap * (count - 1)) / count;
            for (int i = 0, at = 0; i < 3; i++)
            {
                if ((_offered & (1 << i)) == 0) continue;
                float x = from + at++ * (width + gap);
                Place(_runRow, BranchNames[i], x, wide ? 0.58f : 0.36f, x + width, wide ? 0.78f : 0.68f);
                // three abreast in the column leaves room for STRAIGHT only at a smaller size, so all three take it
                _branchLabels[i].resizeTextMaxSize = wide && count > 2 ? 24 : 44;
            }
            if (wide)
            {
                Place(_runRow, "PauseButton", 0.06f, 0.34f, 0.94f, 0.52f);
                Place(_runRow, "StopButton", 0.06f, 0.12f, 0.94f, 0.30f);
            }
            else
            {
                Place(_runRow, "PauseButton", 0.03f, 0.02f, 0.48f, 0.33f);
                Place(_runRow, "StopButton", 0.52f, 0.02f, 0.97f, 0.33f);
            }
        }

        private void BuildCornerControls()
        {
            Image unused;
            Button corner = AddButton(_planRow, "CornerButton", Vector2.zero, Vector2.one,
                Tool, Pale, 34, out _cornerImage, out _cornerLabel);
            corner.onClick.AddListener(() => _session.ToggleTool(PlanTool.Corner));
            DressTool(PlanTool.Corner, _cornerLabel);

            _rotateButton = AddButton(_planRow, "RotateButton", Vector2.zero, Vector2.one,
                Plain, Ink, 34, out unused, out _rotateLabel);
            _rotateButton.onClick.AddListener(() => _session.Rotate());
            _rotateLabel.text = "ROTATE";
            IconOverWord(_rotateLabel, CozySkin.Rotate, Ink);

            var ringed = new System.Collections.Generic.List<Image> { _straightImage, _cornerImage };
            if (OffersAJunction)
            {
                Button junction = AddButton(_planRow, "JunctionButton", Vector2.zero, Vector2.one,
                    Tool, Pale, 34, out _junctionImage, out _junctionLabel);
                junction.onClick.AddListener(() => _session.ToggleTool(JunctionTool));
                DressTool(JunctionTool, _junctionLabel);
                ringed.Add(_junctionImage);
            }
            for (int i = 0; OffersPalette && i < ExtraTools.Length; i++)
            {
                PlanTool tool = ExtraTools[i];
                Button extra = AddButton(_planRow, PaletteButtons[3 + i], Vector2.zero, Vector2.one,
                    Tool, Pale, 34, out _extraImages[i], out _extraLabels[i]);
                extra.onClick.AddListener(() => _session.ToggleTool(tool));
                DressTool(tool, _extraLabels[i]);
                ringed.Add(_extraImages[i]);
            }

            foreach (Image image in ringed)
            {
                var outline = image.gameObject.AddComponent<Outline>(); // the selected belt is ringed, not only recoloured
                outline.effectColor = Pale;
                outline.effectDistance = new Vector2(7f, 7f);
                outline.useGraphicAlpha = false;
            }
            PlaceCornerRows();
            foreach (Text label in _planRow.GetComponentsInChildren<Text>(true))
            {
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = OffersPalette ? 18 : 22;
                label.resizeTextMaxSize = label.fontSize;
                label.verticalOverflow = VerticalWrapMode.Truncate;
                UI.OneLineFit.On(label, label.fontSize); // "STRAIGHT" shrinks a little rather than breaking in two
            }
        }

        // ---------- A sorting diverter's rule ----------

        private RectTransform _sortRow;
        private Button[] _sortButtons;
        private Text[] _sortLabels;
        private string[] _sortTypes;

        // One button per package type of the level, in its colour. They stand where the belt tools are and replace them
        // while a sorting diverter is selected: choosing a tool would end that selection anyway.
        private void BuildSortControls()
        {
            _sortRow = NewRect("SortRow", _planRow);
            SetAnchors(_sortRow, Vector2.zero, Vector2.one);
            int count = _session.PackageTypes.Count;
            _sortTypes = new string[count];
            _sortButtons = new Button[count];
            _sortLabels = new Text[count];
            float gap = 0.03f, width = (1f - gap * (count - 1)) / count;
            for (int i = 0; i < count; i++)
            {
                string id = _sortTypes[i] = _session.PackageTypes[i];
                PackageType type = PackageCatalogue.Standard.Find(id);
                Image image;
                float x = i * (width + gap);
                _sortButtons[i] = AddButton(_sortRow, "Sort_" + id, new Vector2(x, 0f), new Vector2(x + width, 1f),
                    type != null ? type.Colour : Tool, Pale, 34, out image, out _sortLabels[i]);
                _sortLabels[i].resizeTextForBestFit = true;
                _sortLabels[i].resizeTextMinSize = 18;
                _sortLabels[i].resizeTextMaxSize = 34;
                _sortLabels[i].verticalOverflow = VerticalWrapMode.Truncate;
                var outline = image.gameObject.AddComponent<Outline>();
                outline.effectColor = Pale;
                outline.effectDistance = new Vector2(4f, 4f);
                outline.useGraphicAlpha = false;
                _sortButtons[i].onClick.AddListener(() => _session.FlipSort(id));
            }
            _sortRow.gameObject.SetActive(false);
            PlaceCornerRows(); // the fixed layout, now with the sort row in it
        }

        private void PlaceSortRow(float xMin, float yMin, float xMax, float yMax)
        {
            if (_sortRow == null) return;
            SetAnchors(_sortRow, new Vector2(xMin, yMin), new Vector2(xMax, yMax));
        }

        /// <summary>The label of a sort button: the type, then the way it goes, with an arrow on that side.</summary>
        public static string SortLabel(string typeId, SortTurn turn)
        {
            return "TYPE " + typeId + "\n" + (turn == SortTurn.Left ? "\u25C0 LEFT" : "RIGHT \u25B6");
        }

        private void RefreshSort()
        {
            if (_sortRow == null) return;
            SortRule rule = _session.SelectedSort;
            bool sorting = rule != null;
            _sortRow.gameObject.SetActive(sorting);
            foreach (string name in PaletteButtons)
            {
                Transform tool = _planRow.Find(name);
                if (tool != null) tool.gameObject.SetActive(!sorting);
            }
            if (!sorting) return;
            for (int i = 0; i < _sortTypes.Length; i++)
            {
                SortTurn? turn = rule.TurnFor(_sortTypes[i]);
                _sortButtons[i].gameObject.SetActive(turn.HasValue);
                if (turn.HasValue) _sortLabels[i].text = SortLabel(_sortTypes[i], turn.Value);
            }
        }

        // ---------- Pictures ----------

        private readonly System.Collections.Generic.Dictionary<PlanTool, Image> _pictures = new System.Collections.Generic.Dictionary<PlanTool, Image>();
        private readonly System.Collections.Generic.Dictionary<PlanTool, Text> _counts = new System.Collections.Generic.Dictionary<PlanTool, Text>();
        private Image _undoIcon, _pauseIcon;

        /// <summary>A tool's word under its picture: short, so every tile can say it at a readable size.</summary>
        public static string ToolName(PieceKind kind)
        {
            switch (kind)
            {
                case PieceKind.TJunction: return "T-SPLIT";
                case PieceKind.CrossJunction: return "CROSS";
                default: return PlanFeedback.Name(kind).ToUpperInvariant();
            }
        }

        private Text _undoCount;

        // on a level with few undos, a badge on UNDO says how many are left
        private void ShowUndosLeft()
        {
            int? left = _session.UndosLeft;
            if (!left.HasValue)
            {
                if (_undoCount != null) _undoCount.transform.parent.gameObject.SetActive(false);
                return;
            }
            if (_undoCount == null)
            {
                RectTransform badge = CozySkin.NewRect("UndoCount", _undoButton.transform);
                badge.anchorMin = badge.anchorMax = new Vector2(1f, 1f);
                badge.pivot = new Vector2(1f, 1f);
                badge.sizeDelta = new Vector2(46f, 36f);
                badge.anchoredPosition = new Vector2(-3f, -3f);
                var disc = badge.gameObject.AddComponent<Image>();
                disc.sprite = CozySkin.Panel;
                disc.type = Image.Type.Sliced;
                disc.raycastTarget = false;
                _undoCount = AddText(badge, "Text", string.Empty, 22, FontStyle.Bold, Ink, Vector2.zero, Vector2.one);
            }
            _undoCount.transform.parent.gameObject.SetActive(true);
            _undoCount.text = CountText(left.Value);
            _undoCount.color = left.Value > 0 ? Ink : Pale;
            _undoCount.transform.parent.GetComponent<Image>().color = left.Value > 0 ? CozySkin.KraftLight : Terracotta;
        }

        /// <summary>
        /// Out of undos with something built: UNDO offers one more for watching an ad, if one is ready. The player
        /// chooses it; nothing happens unless they tap, and the badge says AD so it is never a surprise.
        /// </summary>
        public bool OffersUndoAd => _session.UndosLeft == 0 && _session.Plan.CanUndo &&
            Economy.StoreServices.CanOfferRewarded(Economy.RewardedOffer.ExtraUndo);

        private void ShowUndoOffer()
        {
            _undoLabel.text = "+1 UNDO";
            _undoLabel.color = Ink;
            _undoImage.color = Plain;
            _undoIcon.sprite = CozySkin.Play;
            _undoIcon.color = Ink;
            _undoCount.text = "AD";
            _undoCount.color = Ink;
            _undoCount.transform.parent.GetComponent<Image>().color = CozySkin.Gold;
        }

        private void WatchForUndo()
        {
            Economy.StoreServices.ShowRewarded(Economy.RewardedOffer.ExtraUndo, earned =>
            {
                if (this == null) return;
                if (earned) _session.GrantUndo();
                else Refresh();
            });
        }

        private RouteProbe _probe;

        /// <summary>
        /// True when the plan, run as it stands, would deliver every parcel (a silent dry run of the real simulation).
        /// RUN only breathes then, so a half-finished or wrong route is never invited to run. A test bench that is not
        /// a level keeps the old rule: something is built.
        /// </summary>
        public bool RouteReady
        {
            get
            {
                if (_run == null || _run.Level == null) return _session.Plan.CanUndo;
                if (_probe == null) _probe = new RouteProbe(_session, _run.Level);
                return _probe.Ready;
            }
        }

        /// <summary>How many undos the UNDO badge shows, or null when it is hidden.</summary>
        public string UndoBadge => _undoCount != null && _undoCount.transform.parent.gameObject.activeSelf ? _undoCount.text : null;

        /// <summary>A count badge's text: how many of a piece are left.</summary>
        public static string CountText(int remaining) { return "\u00D7" + remaining; }

        // A tool tile: the piece drawn as it will be laid (turned to the tool's current rotation), its name under it,
        // and a round badge with how many are left.
        private void DressTool(PlanTool tool, Text label)
        {
            PieceKind kind = PlanSession.KindOf(tool);
            label.fontSize = 26;
            label.alignment = TextAnchor.LowerCenter;
            RectTransform area = CozySkin.NewRect("PictureArea", label.rectTransform); // the fitter fills this, not the face
            area.anchorMin = new Vector2(0.04f, 0.3f); // leaves the top-right corner to the count badge
            area.anchorMax = new Vector2(0.8f, 0.96f);
            area.offsetMin = area.offsetMax = Vector2.zero;
            RectTransform holder = CozySkin.NewRect("PictureFrame", area);
            var fitter = holder.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 1f;
            Image picture = CozySkin.AddImage(holder, "Picture", CozySkin.Piece(kind), Pale, Vector2.zero, Vector2.one);
            picture.raycastTarget = false;
            _pictures[tool] = picture;

            RectTransform badge = CozySkin.NewRect("Count", label.rectTransform);
            badge.anchorMin = badge.anchorMax = new Vector2(1f, 1f);
            badge.pivot = new Vector2(1f, 1f);
            badge.sizeDelta = new Vector2(46f, 36f);
            badge.anchoredPosition = new Vector2(-3f, -3f);
            var disc = badge.gameObject.AddComponent<Image>();
            disc.sprite = CozySkin.Panel;
            disc.type = Image.Type.Sliced;
            disc.color = CozySkin.KraftLight;
            disc.raycastTarget = false;
            Text count = AddText(badge, "Text", string.Empty, 22, FontStyle.Bold, Ink, Vector2.zero, Vector2.one);
            _counts[tool] = count;
        }

        private void ShowTool(PlanTool tool, bool selected)
        {
            if (!_pictures.TryGetValue(tool, out Image picture)) return;
            PieceKind kind = PlanSession.KindOf(tool);
            int remaining = _session.Plan.GetRemaining(kind);
            _session.GetOrientation(tool, out Side entry, out Side exit);
            CozySkin.Orient(picture.rectTransform, kind, entry, exit);
            picture.color = selected ? Ink : new Color(Pale.r, Pale.g, Pale.b, remaining > 0 ? 1f : 0.45f);
            Text count = _counts[tool];
            count.text = CountText(remaining);
            count.color = remaining > 0 ? Ink : Pale;
            count.transform.parent.GetComponent<Image>().color = remaining > 0 ? CozySkin.KraftLight : Terracotta;
        }

        /// <summary>The picture on a tool tile (for tests and the tutorial).</summary>
        public RectTransform ToolPicture(PlanTool tool) { return _pictures.TryGetValue(tool, out Image i) ? i.rectTransform : null; }

        /// <summary>The count badge text on a tool tile.</summary>
        public string ToolCount(PlanTool tool) { return _counts.TryGetValue(tool, out Text t) ? t.text : null; }

        // An action button that reads as a picture first: the icon fills the top of the face, its word sits under it.
        private static Image IconOverWord(Text label, Sprite icon, Color ink)
        {
            label.alignment = TextAnchor.LowerCenter;
            label.fontSize = Mathf.Min(label.fontSize, 30);
            Image mark = CozySkin.AddImage(label.rectTransform, "Icon", icon, ink, new Vector2(0.2f, 0.36f), new Vector2(0.8f, 0.96f));
            mark.raycastTarget = false;
            return mark;
        }

        private void RefreshBelt(PlanTool tool, Text label, Image image)
        {
            bool selected = _session.SelectedTool == tool && !_session.SelectedPiece.HasValue;
            PieceKind kind = PlanSession.KindOf(tool);
            label.text = ToolName(kind);
            label.color = selected ? Ink : Pale;
            image.color = selected ? Picked : Tool;
            image.GetComponent<Outline>().enabled = selected;
            ShowTool(tool, selected);
            image.GetComponent<Button>().interactable = Offers(tool); // one this board has none of is dim
        }


        private bool Offers(PlanTool tool)
        {
            switch (tool)
            {
                case PlanTool.TJunction: return _session.OffersJunctions;
                case PlanTool.CrossJunction: return _session.OffersCrossJunctions;
                case PlanTool.Diverter: return _session.OffersDiverters;
                case PlanTool.Merger: return _session.OffersMergers;
                case PlanTool.Corner: return _session.OffersCorners;
                default: return true;
            }
        }

        // Result panel: replaces the tray when a run has finished (the fixed layout is taller and covers the bottom rim).
        private void BuildResultPanel(RectTransform safe)
        {
            _resultPanel = NewRect("ResultPanel", safe);
            _resultPanel.anchorMin = new Vector2(0f, 0f);
            _resultPanel.anchorMax = new Vector2(1f, 0f);
            _resultPanel.pivot = new Vector2(0.5f, 0f);
            _resultPanel.sizeDelta = new Vector2(0f, 600f);
            _resultPanel.anchoredPosition = Vector2.zero;
            AddImage(_resultPanel, Plain);
            CozySkin.Card(_resultPanel, Plain, CardMargin, new Color(CozySkin.WoodDark.r, CozySkin.WoodDark.g, CozySkin.WoodDark.b, 0.4f));

            _resultTitle = AddText(_resultPanel, "ResultTitle", string.Empty, 64, FontStyle.Bold, Ink, new Vector2(0.04f, 0.74f), new Vector2(0.96f, 0.97f));
            _resultBody = AddText(_resultPanel, "ResultBody", string.Empty, 40, FontStyle.Normal, Ink, new Vector2(0.06f, 0.38f), new Vector2(0.94f, 0.74f));

            Image unusedImage;
            Text editLabel;
            Button edit = AddButton(_resultPanel, "EditRouteButton", new Vector2(0.03f, 0.06f), new Vector2(0.48f, 0.34f),
                Tool, Pale, 46, out unusedImage, out editLabel);
            editLabel.text = "EDIT ROUTE";
            edit.onClick.AddListener(() => _run.StopToPlan());

            Button again = AddButton(_resultPanel, "RunAgainButton", new Vector2(0.52f, 0.06f), new Vector2(0.97f, 0.34f),
                GoFace, Pale, 46, out unusedImage, out _resultSecondaryLabel);
            again.onClick.AddListener(() => _run.RunAgain());

            _resultLedger = LedgerStrip.Create(_resultPanel, "ResultLedger", new Vector2(0.04f, 0.40f), new Vector2(0.96f, 0.50f));
            _resultPanel.gameObject.SetActive(false);
        }

        private void PlaceLedger(float bottom, float top)
        {
            if (_resultLedger == null) return;
            var rect = (RectTransform)_resultLedger.transform;
            rect.anchorMin = new Vector2(0.04f, bottom);
            rect.anchorMax = new Vector2(0.96f, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        // The chips are rebuilt only when the run's result changes, not on every refresh.
        private void ShowLedger(RunSession run)
        {
            if (_resultLedger == null || (run == _ledgerRun && run.Ticks == _ledgerTick && run.State == _ledgerState)) return;
            _ledgerRun = run;
            _ledgerTick = run.Ticks;
            _ledgerState = run.State;
            _resultLedger.Show(run.Ledger);
        }

        private void OnDestroy()
        {
            if (_session != null) _session.Changed -= Refresh;
            if (_run != null) _run.Changed -= Refresh;
        }

        private void Refresh()
        {
            bool running = _run.Mode == PlayMode.Run;
            if (!running && _offered != 0)
            {
                _offered = 0;
                PlaceRunRow();
            }
            _planRow.gameObject.SetActive(!running);
            _runRow.gameObject.SetActive(running);

            if (!running)
            {
                if (_session.OffersShapes)
                {
                    RefreshBelt(PlanTool.Straight, _straightLabel, _straightImage);
                    RefreshBelt(PlanTool.Corner, _cornerLabel, _cornerImage);
                    if (OffersAJunction) RefreshBelt(JunctionTool, _junctionLabel, _junctionImage);
                    for (int i = 0; OffersPalette && i < ExtraTools.Length; i++)
                        RefreshBelt(ExtraTools[i], _extraLabels[i], _extraImages[i]);
                    PlanTool tool = _session.SelectedTool;
                    PlacedPiece piece = _session.SelectedPiece.HasValue ? _session.Plan.GetPiece(_session.SelectedPiece.Value) : null;
                    _rotateButton.gameObject.SetActive(tool != PlanTool.None || piece != null);
                    _rotateLabel.text = piece != null ? "ROTATE PIECE" : "ROTATE";
                    RefreshSort();
                    _undoLabel.text = piece != null ? "REMOVE" : "UNDO";
                    _undoLabel.color = piece != null ? Pale : Ink;
                    _undoImage.color = piece != null ? Terracotta : Plain;
                    _undoIcon.sprite = piece != null ? CozySkin.Trash : CozySkin.Undo;
                    _undoIcon.color = _undoLabel.color;
                }
                else
                {
                    int remaining = _session.Plan.GetRemaining(PieceKind.Straight);
                    bool selected = _session.SelectedTool == PlanTool.Straight;
                    _straightLabel.text = ToolName(PieceKind.Straight);
                    _straightImage.color = selected ? Picked : Tool;
                    _straightLabel.color = selected ? Ink : Pale;
                    ShowTool(PlanTool.Straight, selected);
                }
                bool offer = OffersUndoAd;
                _undoButton.interactable = _session.Plan.CanUndo && (_session.UndosLeft != 0 || offer);
                ShowUndosLeft();
                if (offer) ShowUndoOffer();
                _runGlow.On = RouteReady; // the route would deliver everything: invite a run
                SetStatus(_session.Message);
                _resultPanel.gameObject.SetActive(false);
                return;
            }

            RunSession run = _run.Session;
            _pauseLabel.text = _run.IsPaused ? "RESUME" : "PAUSE";
            _pauseIcon.sprite = _run.IsPaused ? CozySkin.Play : CozySkin.Pause;
            _pauseButton.interactable = _run.CanPause;
            _runGlow.On = false;
            string runStatus = _run.IsFalling ? DescribeFall(_run.IsPaused)
                : _run.IsSwitching && !_run.IsPaused ? DescribeSwitch(_run.SwitchingTo) : DescribeRun(run);

            BranchChoice choice = _run.Choice;
            int offered = 0;
            for (int i = 0; choice != null && i < 3; i++)
                if (choice.Offers(SideOf(choice, i))) offered |= 1 << i;
            if (_offered != offered)
            {
                _offered = offered;
                PlaceRunRow();
            }
            if (choice != null)
            {
                if (!_run.IsPaused) runStatus = choice.Explanation;
                _branchLabels[0].text = "\u25C0 LEFT\n" + choice.Left;
                _branchLabels[1].text = "\u25B2 STRAIGHT\n" + choice.Straight;
                _branchLabels[2].text = "RIGHT \u25B6\n" + choice.Right;
                foreach (Button button in _branchButtons) button.interactable = !_run.IsPaused;
            }

            SetStatus(runStatus, false);
            bool showResult = _run.ResultVisible;
            _resultPanel.gameObject.SetActive(showResult);
            if (showResult) FillResultPanel(run);
        }

        // A new plan message gives its bubble a little nudge so the eye goes to it; the ticking run line does not.
        private void SetStatus(string message, bool nudge = true)
        {
            _status.text = message;
            if (message == _shownStatus) return;
            _shownStatus = message;
            if (nudge && Application.isPlaying && _statusBubble != null) FeelTweens.PunchScale(_statusBubble, 0.035f, 0.3f);
        }

        private static string DescribeFall(bool paused)
        {
            return paused ? "Paused. Press RESUME to continue." : "The parcel is off its route!";
        }

        private static string DescribeSwitch(DiverterPosition position)
        {
            return "Diverter switching " + (position == DiverterPosition.Left ? "LEFT" : "RIGHT") + "...";
        }

        private static string DescribeRun(RunSession run)
        {
            switch (run.State)
            {
                case RunState.Paused: return "Paused at tick " + run.Ticks + ". Press RESUME to continue.";
                case RunState.Won: return "Delivered in " + run.Ticks + " ticks.";
                case RunState.Failed: return "The run stopped. Read the explanation below.";
                case RunState.AwaitingChoice: return "Waiting at the junction...";
                default: return "Running... tick " + run.Ticks;
            }
        }

        public const string WrongPackageTitle = "WRONG PACKAGE!", WrongDestinationTitle = "WRONG DESTINATION!",
            DestinationFullTitle = "DESTINATION FULL!";

        /// <summary>The result text for a parcel a dock refused: wrong package type, wrong destination or a full dock.
        /// False for every other failure, which keeps its own text.</summary>
        public static bool DockRefusal(RunSession run, out string title, out string body)
        {
            title = body = null;
            TickResult failure = run != null ? run.LastResult : null;
            if (failure == null || run.State != RunState.Failed) return false;
            if (failure.Outcome == OutcomeKind.DockFull)
            {
                title = DestinationFullTitle;
                body = "This depot has no remaining capacity.";
                return true;
            }
            if (failure.Outcome != OutcomeKind.WrongDock) return false;
            if (failure.Rejection == DockRejection.WrongDestination)
            {
                title = WrongDestinationTitle;
                body = "This parcel was assigned to another depot.";
                return true;
            }
            if (failure.Rejection != DockRejection.WrongPackageType) return false;
            string type = null;
            foreach (ParcelState parcel in run.CurrentState.Parcels)
                if (parcel.Id == failure.ParcelId) type = parcel.PackageTypeId;
            title = WrongPackageTitle;
            body = type == null ? "This destination does not accept this parcel."
                : "This destination does not accept package " + type + ".";
            return true;
        }

        /// <summary>The win line a player reads: no internal IDs or tick counts.</summary>
        public static string WinBody(int parcels)
        {
            return parcels <= 1 ? "Your parcel made it to the depot!" : "All " + parcels + " parcels made it home!";
        }

        private void FillResultPanel(RunSession run)
        {
            ShowLedger(run);
            if (run.State == RunState.Won)
            {
                _resultTitle.text = RunFeedback.Title(OutcomeKind.Won);
                _resultTitle.color = Ink;
                _resultBody.text = WinBody(run.CurrentState.Parcels.Count);
                _resultSecondaryLabel.text = "REPLAY";
            }
            else if (DockRefusal(run, out string refusalTitle, out string refusalBody))
            {
                _resultTitle.text = refusalTitle;
                _resultTitle.color = Terracotta;
                _resultBody.text = refusalBody;
                _resultSecondaryLabel.text = "TRY AGAIN";
            }
            else if (_run.Level != null && _run.Level.DropsLostParcels && run.LastResult.Outcome == OutcomeKind.RouteError)
            {
                _resultTitle.text = LostTitle;
                _resultTitle.color = Terracotta;
                _resultBody.text = LostBody;
                _resultSecondaryLabel.text = "TRY AGAIN";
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
            text.fontSize = size;
            CozySkin.StyleText(text, style == FontStyle.Bold);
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
            CozySkin.StyleButton(image, label);
            return button;
        }
    }
}
