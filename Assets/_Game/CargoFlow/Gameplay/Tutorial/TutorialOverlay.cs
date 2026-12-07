using System.Collections.Generic;
using CargoFlow.Gameplay.Feel;
using CargoFlow.Gameplay.UI;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using UnityEngine;
using UnityEngine.UI;

namespace CargoFlow.Gameplay.Tutorial
{
    /// <summary>
    /// Shows a new player how the game works, on top of the real level: a welcome card, then a hand that points at the
    /// belt tile, each cell to build on and RUN, with a spotlight around the target and one short caption. It waits for
    /// the player to really do each thing (it never acts for them and never catches a touch outside its cards), so Undo,
    /// Reset and anything else keep working. Later levels get one "new piece" card the first time a mechanic appears.
    /// Presentation only: it reads the plan and the run and changes neither.
    /// </summary>
    public sealed class TutorialOverlay : MonoBehaviour
    {
        public const string Level01Id = "Level01_FirstDelivery";
        private const float ReferenceWidth = 1920f, ReferenceHeight = 1080f;
        private const float HandSize = 150f, DimAlpha = 0.6f, TapPeriod = 1.25f;
        private static readonly Color Ink = CozySkin.Ink;

        private PlanSession _session;
        private RunController _run;
        private PlanHud _hud;
        private Camera _camera;
        private float _floor;
        private TutorialGuide _guide;
        private PieceLesson _lesson;
        private LessonStage? _shownStage;
        private Image _spot;   // the round light around the target; the four dims cover the rest of the screen
        private readonly Queue<PieceKind> _tips = new Queue<PieceKind>();
        private FeelAudio _audio;

        private Canvas _canvas;
        private RectTransform _root;
        private CanvasGroup _group;
        private Image _blocker;
        private readonly Image[] _dim = new Image[4];
        private RectTransform _frame;
        private Image _frameImage;
        private RectTransform _hand;
        private CanvasGroup _handGroup;
        private RectTransform _ripple;
        private Image _rippleImage;
        private RectTransform _caption;
        private CanvasGroup _captionGroup;
        private Text _captionText;
        private Image _captionIcon;
        private Image[] _dots;
        private RectTransform _card;

        private Rect _hole;
        private bool _holeSet;
        private float _dim01;
        private Vector2 _handAt, _handVelocity;
        private bool _handPlaced;
        private float _tapClock;
        private TutorialStep? _shownStep;
        private string _shownCaption;
        private bool _finished;

        /// <summary>The walkthrough's logic, or null when this level only shows new-piece cards.</summary>
        public TutorialGuide Guide => _guide;
        /// <summary>The hand-guided lesson for this level's new piece, or null.</summary>
        public PieceLesson Lesson => _lesson;
        /// <summary>The card on show (welcome or new piece), or null.</summary>
        public RectTransform Card => _card;
        /// <summary>Where the hand points now, in screen pixels, or null when it is hidden.</summary>
        public Rect? Target { get; private set; }
        public bool Finished => _finished;

        /// <summary>
        /// Adds what this level should teach, if anything: the walkthrough on Level 1 until it has been finished or skipped,
        /// and a card for each piece the level offers that has not been introduced yet. Benches outside the journey get
        /// nothing. Returns null when there is nothing to show.
        /// </summary>
        public static TutorialOverlay Attach(PlanSession session, RunController run, PlanHud hud, Camera camera, float floor,
            LevelDefinition level)
        {
            if (level == null || LevelCatalogue.IndexOf(level.Id) < 0) return null;
            bool basics = level.Id == Level01Id && !TutorialProgress.BasicsDone;
            List<PieceKind> tips = TutorialGuide.NewPieces(session.Plan.Setup, TutorialProgress.PieceSeen);
            bool sorting = TutorialGuide.Sorts(session.Plan.Setup) && !TutorialProgress.SortingSeen;
            // the first chapter teaches each new piece with the hand on the board, not with a card
            LessonHint? lesson = null;
            if (level.Lesson.HasValue)
            {
                LessonHint hint = level.Lesson.Value;
                bool sorts = hint.SortType != null;
                if (sorts ? sorting : tips.Contains(hint.Kind))
                {
                    lesson = hint;
                    tips.Remove(hint.Kind);
                    if (sorts) sorting = false;
                }
            }
            if (!basics && tips.Count == 0 && !sorting && !lesson.HasValue) return null;
            return Create(session, run, hud, camera, floor, basics, tips, sorting, lesson);
        }

        /// <summary>Builds the overlay with exactly these lessons (tests use this directly).</summary>
        public static TutorialOverlay Create(PlanSession session, RunController run, PlanHud hud, Camera camera, float floor,
            bool basics, IEnumerable<PieceKind> tips, bool sorting = false, LessonHint? lesson = null)
        {
            var go = new GameObject("Tutorial");
            var overlay = go.AddComponent<TutorialOverlay>();
            overlay._session = session;
            overlay._run = run;
            overlay._hud = hud;
            overlay._camera = camera;
            overlay._floor = floor;
            if (basics) overlay._guide = new TutorialGuide(session);
            foreach (PieceKind kind in tips) overlay._tips.Enqueue(kind);
            overlay._sortingTip = sorting;
            // the hand only moves on to RUN once the route would really deliver every parcel
            if (lesson.HasValue)
                overlay._lesson = new PieceLesson(session, lesson.Value, hud != null ? () => hud.RouteReady : (System.Func<bool>)null);
            overlay.Build();
            overlay.NextCard();
            return overlay;
        }

        // ---------- the player's choices ----------

        /// <summary>LET'S GO on the welcome card.</summary>
        public void LetsGo()
        {
            if (_guide == null) return;
            _audio.Play(Sfx.UiTap, 0.8f, 1.1f);
            CloseCard();
            _guide.Begin();
            Tick();
        }

        /// <summary>SKIP: the walkthrough is over for good (Settings can bring it back).</summary>
        public void Skip()
        {
            _audio.Play(Sfx.UiTap, 0.6f, 0.9f);
            if (_guide != null) TutorialProgress.BasicsDone = true;
            if (_lesson != null) LearnLesson();
            CloseCard();
            _guide = null;
            _lesson = null;
            FinishSoon(0f);
        }

        /// <summary>GOT IT on a new-piece card.</summary>
        public void DismissTip(PieceKind kind)
        {
            _audio.Play(Sfx.UiTap, 0.8f, 1.1f);
            TutorialProgress.MarkPieceSeen(kind);
            CloseCard();
            NextCard();
        }

        private void NextCard()
        {
            if (_guide != null && _guide.Step == TutorialStep.Welcome && !_guideBegun) { ShowWelcome(); _guideBegun = true; return; }
            if (_tips.Count > 0) { ShowTip(_tips.Dequeue()); return; }
            if (_sortingTip) { _sortingTip = false; ShowSortingTip(); return; }
            if (_guide == null && _lesson == null) FinishSoon(0f);
            else if (_lesson != null) Tick();
        }

        // the lesson's piece (and its sorting rule) count as taught
        private void LearnLesson()
        {
            TutorialProgress.MarkPieceSeen(_lesson.Hint.Kind);
            if (_lesson.Hint.SortType != null) TutorialProgress.SortingSeen = true;
        }

        private bool _guideBegun, _sortingTip;

        /// <summary>GOT IT on the sorting card.</summary>
        public void DismissSortingTip()
        {
            _audio.Play(Sfx.UiTap, 0.8f, 1.1f);
            TutorialProgress.SortingSeen = true;
            CloseCard();
            NextCard();
        }

        // ---------- each frame ----------

        private void Update()
        {
            if ((_guide != null || _lesson != null) && _card == null && !_finished) Tick();
            Animate(Mathf.Min(Time.unscaledDeltaTime, 0.05f));
        }

        /// <summary>Reads the plan and the run and points at whatever is needed now.</summary>
        public void Tick()
        {
            if (_lesson != null && !_finished && _card == null)
            {
                TickLesson();
                return;
            }
            if (_guide == null || _finished) return;
            RunState state = _run != null && _run.Session != null ? _run.Session.State : RunState.Stopped;
            PlayMode mode = _run != null ? _run.Mode : PlayMode.Plan;
            TutorialStep step = _guide.Evaluate(mode, state, _run != null && _run.ResultVisible);
            string caption = _guide.Caption(step);
            if (step != _shownStep || caption != _shownCaption) ShowStep(step, caption);
            Target = TargetOf(step);
            if (step == TutorialStep.Done && !_finished)
            {
                TutorialProgress.BasicsDone = true;
                FinishSoon(4f);
            }
        }

        private void TickLesson()
        {
            RunState state = _run != null && _run.Session != null ? _run.Session.State : RunState.Stopped;
            PlayMode mode = _run != null ? _run.Mode : PlayMode.Plan;
            LessonStage stage = _lesson.Evaluate(mode, state, _run != null && _run.ResultVisible);
            string caption = _lesson.Caption(stage);
            if (stage != _shownStage || caption != _shownCaption)
            {
                bool changed = _shownStage.HasValue && stage != _shownStage.Value;
                _shownStage = stage;
                ShowLine(caption, LessonIcon(stage), PieceLesson.DotIndex(stage), changed, stage == LessonStage.Done);
            }
            string button = _lesson.TargetButton;
            Target = button != null ? ButtonRect(button) : _lesson.TargetCell.HasValue ? CellRect(_lesson.TargetCell.Value) : (Rect?)null;
            if (stage == LessonStage.Done && !_finished)
            {
                LearnLesson();
                FinishSoon(3.5f);
            }
        }

        private Sprite LessonIcon(LessonStage stage)
        {
            switch (stage)
            {
                case LessonStage.TurnPiece: return CozySkin.Rotate;
                case LessonStage.PlacePiece:
                case LessonStage.SelectSorter:
                case LessonStage.SetSort: return CozySkin.Piece(_lesson.Hint.Kind);
                case LessonStage.FinishRoute: return CozySkin.Piece(PieceKind.Straight);
                case LessonStage.PressRun: return CozySkin.Play;
                case LessonStage.Watch: return CozySkin.Box;
                case LessonStage.TryAgain: return CozySkin.Undo;
                case LessonStage.Done: return CozySkin.Check;
                default: return CozySkin.Hand;
            }
        }

        private Rect? TargetOf(TutorialStep step)
        {
            switch (step)
            {
                case TutorialStep.PickBelt: return ButtonRect("SafeArea/Tray/PlanRow/StraightButton");
                case TutorialStep.LayBelts: return _guide.TargetCell.HasValue ? CellRect(_guide.TargetCell.Value) : (Rect?)null;
                case TutorialStep.PressRun: return ButtonRect("SafeArea/Tray/PlanRow/RunButton");
                default: return null;
            }
        }

        private Rect? ButtonRect(string path)
        {
            if (_hud == null) return null;
            var rect = _hud.transform.Find(path) as RectTransform;
            if (rect == null || !rect.gameObject.activeInHierarchy) return null;
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners); // an overlay canvas: world is screen pixels
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        private Rect? CellRect(GridPos cell)
        {
            if (_camera == null) return null;
            GridMapper.CellCenter(cell, out float x, out float z);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < 4; i++)
            {
                var corner = new Vector3(x + ((i & 1) == 0 ? -0.5f : 0.5f), _floor, z + ((i & 2) == 0 ? -0.5f : 0.5f));
                Vector3 p = _camera.WorldToScreenPoint(corner);
                if (p.z <= 0f) return null;
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        // ---------- building ----------

        private void Build()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 30; // over the HUD; its own cards are the only things here that take a touch
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = Screen.width >= Screen.height ? 1f : 0f;
            gameObject.AddComponent<GraphicRaycaster>();
            _audio = FeelAudio.Create(transform, false);

            _root = CozySkin.NewRect("Root", transform);
            Stretch(_root);
            _group = _root.gameObject.AddComponent<CanvasGroup>();

            for (int i = 0; i < 4; i++)
            {
                _dim[i] = CozySkin.AddImage(_root, "Dim" + i, null, new Color(Ink.r, Ink.g, Ink.b, 0f), Vector2.zero, Vector2.zero);
                _dim[i].raycastTarget = false;
                Corner(_dim[i].rectTransform);
            }

            _frame = CozySkin.NewRect("Frame", _root);
            Corner(_frame);
            _spot = CozySkin.AddImage(_root, "Spot", SpotSprite, new Color(Ink.r, Ink.g, Ink.b, 0f), Vector2.zero, Vector2.zero);
            _spot.preserveAspect = false;
            _spot.raycastTarget = false;
            Corner(_spot.rectTransform);
            _frame.SetAsLastSibling();
            _frameImage = _frame.gameObject.AddComponent<Image>();
            _frameImage.sprite = CozySkin.Ring;
            _frameImage.color = new Color(CozySkin.Safety.r, CozySkin.Safety.g, CozySkin.Safety.b, 0f);
            _frameImage.raycastTarget = false;

            _ripple = CozySkin.NewRect("Ripple", _root);
            Corner(_ripple);
            _rippleImage = _ripple.gameObject.AddComponent<Image>();
            _rippleImage.sprite = CozySkin.Ring;
            _rippleImage.color = new Color(1f, 1f, 1f, 0f);
            _rippleImage.raycastTarget = false;

            BuildHand();
            BuildCaption();

            _blocker = CozySkin.AddImage(_root, "Blocker", null, new Color(Ink.r, Ink.g, Ink.b, 0f), Vector2.zero, Vector2.one);
            _blocker.raycastTarget = false;
        }

        private void BuildHand()
        {
            _hand = CozySkin.NewRect("Hand", _root);
            Corner(_hand);
            _hand.sizeDelta = new Vector2(HandSize, HandSize);
            _hand.pivot = new Vector2(54f / 128f, 122f / 128f); // the fingertip
            _handGroup = _hand.gameObject.AddComponent<CanvasGroup>();
            _handGroup.alpha = 0f;
            _handGroup.blocksRaycasts = false;
            Image shadow = CozySkin.AddImage(_hand, "Shadow", CozySkin.Hand, new Color(0f, 0f, 0f, 0.25f), Vector2.zero, Vector2.one);
            shadow.rectTransform.offsetMin = new Vector2(8f, -12f);
            shadow.rectTransform.offsetMax = new Vector2(8f, -12f);
            Image outline = CozySkin.AddImage(_hand, "Outline", CozySkin.Hand, Ink, Vector2.zero, Vector2.one);
            outline.rectTransform.offsetMin = new Vector2(-7f, -7f);
            outline.rectTransform.offsetMax = new Vector2(7f, 7f);
            Image body = CozySkin.AddImage(_hand, "Body", CozySkin.Hand, CozySkin.Paper, Vector2.zero, Vector2.one);
            foreach (Image i in new[] { shadow, outline, body }) i.raycastTarget = false;
        }

        private void BuildCaption()
        {
            _caption = CozySkin.NewRect("Caption", _root);
            Corner(_caption);
            _caption.sizeDelta = new Vector2(740f, 124f); // a short, light card: the board stays the star
            _captionGroup = _caption.gameObject.AddComponent<CanvasGroup>();
            _captionGroup.alpha = 0f;
            CozySkin.Card(_caption, CozySkin.Paper, 0f, new Color(CozySkin.WoodDark.r, CozySkin.WoodDark.g, CozySkin.WoodDark.b, 0.45f));

            RectTransform disc = CozySkin.NewRect("IconDisc", _caption);
            disc.anchorMin = disc.anchorMax = new Vector2(0f, 0.5f);
            disc.sizeDelta = new Vector2(84f, 84f);
            disc.anchoredPosition = new Vector2(64f, 6f);
            var discImage = disc.gameObject.AddComponent<Image>();
            discImage.sprite = FeelSprites.Circle;
            discImage.color = CozySkin.Safety;
            discImage.raycastTarget = false;
            _captionIcon = CozySkin.AddImage(disc, "Icon", CozySkin.Hand, Ink, new Vector2(0.2f, 0.2f), new Vector2(0.8f, 0.8f));
            _captionIcon.raycastTarget = false;

            _captionText = Label(_caption, "Text", string.Empty, 32, true, Ink, new Vector2(0f, 0.3f), new Vector2(1f, 0.95f));
            _captionText.rectTransform.offsetMin = new Vector2(124f, 0f);
            _captionText.rectTransform.offsetMax = new Vector2(-170f, 0f);
            _captionText.alignment = TextAnchor.MiddleLeft;
            Fit(_captionText, 22, 32);

            RectTransform dots = CozySkin.NewRect("Dots", _caption);
            dots.anchorMin = new Vector2(0f, 0.08f);
            dots.anchorMax = new Vector2(0f, 0.3f);
            dots.offsetMin = new Vector2(124f, 0f);
            dots.offsetMax = new Vector2(124f + 4 * 30f, 0f);
            _dots = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                _dots[i] = CozySkin.AddImage(dots, "Dot" + i, FeelSprites.Circle, CozySkin.Kraft,
                    new Vector2(i / 4f, 0f), new Vector2(i / 4f, 1f));
                _dots[i].rectTransform.sizeDelta = new Vector2(20f, 0f);
                _dots[i].rectTransform.anchoredPosition = new Vector2(10f, 0f);
                _dots[i].preserveAspect = true;
                _dots[i].raycastTarget = false;
            }

            Button skip = SmallButton(_caption, "SkipButton", "SKIP", CozySkin.Wood, CozySkin.Paper);
            var skipRect = (RectTransform)skip.transform;
            skipRect.anchorMin = skipRect.anchorMax = new Vector2(1f, 0.5f);
            skipRect.sizeDelta = new Vector2(120f, 74f);
            skipRect.anchoredPosition = new Vector2(-80f, 0f);
            skip.onClick.AddListener(Skip);
            // only SKIP takes a touch: the caption never stands between the player and the board
            foreach (Graphic g in _caption.GetComponentsInChildren<Graphic>(true))
                g.raycastTarget = g.transform.IsChildOf(skip.transform) && g.gameObject == skip.gameObject;
        }

        // ---------- steps ----------

        private void ShowStep(TutorialStep step, string caption)
        {
            bool stepChanged = _shownStep.HasValue && step != _shownStep.Value;
            _shownStep = step;
            ShowLine(caption, IconOf(step), TutorialGuide.DotIndex(step), stepChanged, step == TutorialStep.Done);
        }

        private bool _lineDone;

        private void ShowLine(string caption, Sprite icon, int dot, bool changed, bool done)
        {
            _shownCaption = caption;
            _lineDone = done;
            _captionText.text = caption;
            _captionIcon.sprite = icon;
            for (int i = 0; i < _dots.Length; i++)
                _dots[i].color = i < dot ? CozySkin.Go : i == dot ? CozySkin.Safety : CozySkin.Kraft;
            if (changed)
            {
                _audio.Play(done ? Sfx.Star : Sfx.Select, 0.45f, done ? 1.2f : 1.05f);
                if (Moves) FeelTweens.PunchScale(_caption, 0.06f, 0.35f);
            }
            _caption.Find("SkipButton").gameObject.SetActive(!done);
        }

        private static Sprite IconOf(TutorialStep step)
        {
            switch (step)
            {
                case TutorialStep.LayBelts: return CozySkin.Piece(PieceKind.Straight);
                case TutorialStep.PressRun: return CozySkin.Play;
                case TutorialStep.Watch: return CozySkin.Box;
                case TutorialStep.TryAgain: return CozySkin.Undo;
                case TutorialStep.Done: return CozySkin.Check;
                default: return CozySkin.Hand;
            }
        }

        private void FinishSoon(float delay)
        {
            if (_finished) return;
            _finished = true;
            Target = null;
            if (!Application.isPlaying) return;
            FeelTweens.Run(this, 0.45f, t => _group.alpha = 1f - t, delay, () => Destroy(gameObject));
        }

        // ---------- cards ----------

        private void ShowWelcome()
        {
            RectTransform card = OpenCard("WelcomeCard", new Vector2(980f, 600f), "HOW TO PLAY");
            RectTransform strip = CozySkin.NewRect("Story", card);
            strip.anchorMin = new Vector2(0.1f, 0.47f);
            strip.anchorMax = new Vector2(0.9f, 0.8f);
            strip.offsetMin = strip.offsetMax = Vector2.zero;
            // the whole game in one line of pictures: parcel, belt, depot
            StoryIcon(strip, "Parcel", CozySkin.Box, Color.white, 0f, 0.24f);
            StoryIcon(strip, "Arrow1", CozySkin.Play, CozySkin.Kraft, 0.265f, 0.335f);
            StoryIcon(strip, "Belt", CozySkin.Piece(PieceKind.Straight), CozySkin.Steel, 0.36f, 0.64f).rectTransform.localEulerAngles =
                new Vector3(0f, 0f, -90f);
            StoryIcon(strip, "Arrow2", CozySkin.Play, CozySkin.Kraft, 0.665f, 0.735f);
            StoryIcon(strip, "Depot", CozySkin.Depot, CozySkin.Steel, 0.76f, 1f);

            Text body = Label(card, "Body", "Lay belts so the parcel can ride from the machine to the depot. Then press RUN!",
                36, false, Ink, new Vector2(0.08f, 0.26f), new Vector2(0.92f, 0.47f));
            Fit(body, 24, 36);

            Button go = SmallButton(card, "LetsGoButton", "LET'S GO", CozySkin.Go, CozySkin.Paper);
            Place((RectTransform)go.transform, new Vector2(0.3f, 0.05f), new Vector2(0.7f, 0.22f));
            go.onClick.AddListener(LetsGo);
            Button skip = SmallButton(card, "SkipButton", "SKIP", CozySkin.Wood, CozySkin.Paper);
            Place((RectTransform)skip.transform, new Vector2(0.74f, 0.07f), new Vector2(0.92f, 0.2f));
            skip.onClick.AddListener(Skip);
        }

        private void ShowTip(PieceKind kind)
        {
            RectTransform card = OpenCard("NewPieceCard", new Vector2(900f, 560f), "NEW PIECE");
            RectTransform plate = CozySkin.NewRect("Plate", card);
            Place(plate, new Vector2(0.07f, 0.3f), new Vector2(0.4f, 0.8f));
            var plateImage = plate.gameObject.AddComponent<Image>();
            plateImage.sprite = CozySkin.Panel;
            plateImage.type = Image.Type.Sliced;
            plateImage.color = CozySkin.Wood;
            plateImage.raycastTarget = false;
            RectTransform inset = CozySkin.NewRect("PictureArea", plate);
            Place(inset, new Vector2(0.12f, 0.12f), new Vector2(0.88f, 0.88f));
            RectTransform holder = CozySkin.NewRect("PictureFrame", inset);
            var fitter = holder.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 1f;
            Image picture = CozySkin.AddImage(holder, "Picture", CozySkin.Piece(kind), CozySkin.Paper, Vector2.zero, Vector2.one);
            picture.raycastTarget = false;
            if (Moves)
                FeelTweens.Run(this, 0.6f, t => picture.rectTransform.localEulerAngles = new Vector3(0f, 0f, (1f - Ease.OutBack(t)) * 90f), 0.15f);

            Text name = Label(card, "Name", PlanHud.ToolName(kind), 64, true, Ink, new Vector2(0.44f, 0.6f), new Vector2(0.94f, 0.8f));
            name.alignment = TextAnchor.MiddleLeft;
            Text body = Label(card, "Body", TutorialGuide.PieceTip(kind), 34, false, Ink, new Vector2(0.44f, 0.28f), new Vector2(0.94f, 0.6f));
            body.alignment = TextAnchor.UpperLeft;
            Fit(body, 22, 34);

            Button ok = SmallButton(card, "GotItButton", "GOT IT", CozySkin.Go, CozySkin.Paper);
            Place((RectTransform)ok.transform, new Vector2(0.3f, 0.05f), new Vector2(0.7f, 0.22f));
            ok.onClick.AddListener(() => DismissTip(kind));
        }

        // The first sorting level: the diverter reads each parcel's tag, and each type has its own way to go.
        private void ShowSortingTip()
        {
            RectTransform card = OpenCard("SortingCard", new Vector2(900f, 560f), "SORTING");
            RectTransform plate = CozySkin.NewRect("Plate", card);
            Place(plate, new Vector2(0.07f, 0.3f), new Vector2(0.4f, 0.8f));
            var plateImage = plate.gameObject.AddComponent<Image>();
            plateImage.sprite = CozySkin.Panel;
            plateImage.type = Image.Type.Sliced;
            plateImage.color = CozySkin.Wood;
            plateImage.raycastTarget = false;
            RectTransform inset = CozySkin.NewRect("PictureArea", plate);
            Place(inset, new Vector2(0.12f, 0.12f), new Vector2(0.88f, 0.88f));
            RectTransform holder = CozySkin.NewRect("PictureFrame", inset);
            var fitter = holder.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 1f;
            Image picture = CozySkin.AddImage(holder, "Picture", CozySkin.Piece(PieceKind.Diverter), CozySkin.Paper, Vector2.zero, Vector2.one);
            picture.raycastTarget = false;
            // the two tags it tells apart, in their own colours, either side of the blade
            RectTransform a = TagChip(holder, PackageCatalogue.A, new Vector2(-0.14f, 0.66f), new Vector2(0.24f, 1.04f));
            RectTransform b = TagChip(holder, PackageCatalogue.B, new Vector2(0.76f, 0.66f), new Vector2(1.14f, 1.04f));
            if (Moves) FeelTweens.Run(this, 0.8f, t =>
            {
                float s = 1f + 0.15f * Mathf.Sin(t * Mathf.PI);
                a.localScale = b.localScale = new Vector3(s, s, 1f);
            }, 0.2f);

            Text name = Label(card, "Name", "SORT BY TAG", 60, true, Ink, new Vector2(0.44f, 0.6f), new Vector2(0.94f, 0.8f));
            name.alignment = TextAnchor.MiddleLeft;
            Text body = Label(card, "Body", TutorialGuide.SortingTip, 34, false, Ink, new Vector2(0.44f, 0.28f), new Vector2(0.94f, 0.6f));
            body.alignment = TextAnchor.UpperLeft;
            Fit(body, 22, 34);

            Button ok = SmallButton(card, "GotItButton", "GOT IT", CozySkin.Go, CozySkin.Paper);
            Place((RectTransform)ok.transform, new Vector2(0.3f, 0.05f), new Vector2(0.7f, 0.22f));
            ok.onClick.AddListener(DismissSortingTip);
        }

        private static RectTransform TagChip(RectTransform parent, string typeId, Vector2 min, Vector2 max)
        {
            PackageType type = PackageCatalogue.Standard.Find(typeId);
            Image chip = CozySkin.AddImage(parent, "Tag" + typeId, CozySkin.RoundButton, type != null ? type.Colour : CozySkin.Wood, min, max);
            Label(chip.rectTransform, "Letter", typeId, 40, true, CozySkin.Paper, new Vector2(0f, 0.08f), new Vector2(1f, 1f));
            return chip.rectTransform;
        }

        private RectTransform OpenCard(string name, Vector2 size, string ribbon)
        {
            _blocker.raycastTarget = true; // a card is a choice: the board waits behind it
            _card = CozySkin.NewRect(name, _root);
            Corner(_card);
            _card.sizeDelta = size;
            Rect free = FreeArea();
            _card.anchoredPosition = ToCanvas(free.center);
            CozySkin.Card(_card, CozySkin.Paper, 0f, new Color(CozySkin.WoodDark.r, CozySkin.WoodDark.g, CozySkin.WoodDark.b, 0.45f), 16f);

            RectTransform band = CozySkin.NewRect("Ribbon", _card);
            band.anchorMin = band.anchorMax = new Vector2(0.5f, 1f);
            band.sizeDelta = new Vector2(Mathf.Min(560f, size.x * 0.62f), 96f);
            band.anchoredPosition = new Vector2(0f, -6f);
            var bandImage = band.gameObject.AddComponent<Image>();
            bandImage.sprite = CozySkin.Ribbon;
            bandImage.type = Image.Type.Sliced;
            bandImage.color = CozySkin.Terracotta;
            bandImage.raycastTarget = false;
            Label(band, "Title", ribbon, 44, true, CozySkin.Paper, Vector2.zero, Vector2.one);

            _audio.Play(Sfx.Select, 0.5f, 0.95f);
            if (Moves) FeelTweens.PopIn(_card, 0.7f, 0.32f);
            return _card;
        }

        private void CloseCard()
        {
            if (_card == null) return;
            RectTransform card = _card;
            _card = null;
            _blocker.raycastTarget = false;
            foreach (Graphic g in card.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
            if (!Application.isPlaying) { DestroyImmediate(card.gameObject); return; }
            if (FeelSettings.ReducedMotion) { Destroy(card.gameObject); return; }
            FeelTweens.Run(this, 0.18f, t => card.localScale = Vector3.one * (1f - 0.25f * t), 0f, () => Destroy(card.gameObject));
        }

        private Image StoryIcon(RectTransform strip, string name, Sprite sprite, Color colour, float x0, float x1)
        {
            RectTransform slot = CozySkin.NewRect(name, strip);
            Place(slot, new Vector2(x0, 0f), new Vector2(x1, 1f));
            slot = CozySkin.NewRect("Square", slot); // the fitter fills its parent, so it gets one of its own
            var fitter = slot.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 1f;
            Image image = CozySkin.AddImage(slot, "Image", sprite, colour, Vector2.zero, Vector2.one);
            image.raycastTarget = false;
            return image;
        }

        // ---------- motion ----------

        private void Animate(float dt)
        {
            bool cardUp = _card != null;
            _blocker.color = new Color(Ink.r, Ink.g, Ink.b, Mathf.MoveTowards(_blocker.color.a, cardUp ? 0.55f : 0f, dt * 2.5f));

            bool guiding = (_guide != null && _shownStep.HasValue || _lesson != null && _shownStage.HasValue) && !cardUp && !_finished;
            _captionGroup.alpha = Mathf.MoveTowards(_captionGroup.alpha, guiding || (_finished && _lineDone) ? 1f : 0f, dt * 4f);
            _captionGroup.blocksRaycasts = _captionGroup.interactable = _captionGroup.alpha > 0.5f;
            Rect free = FreeArea();
            // at the top while guiding; the last line sits at the bottom, clear of the win card
            float half = _caption.sizeDelta.y * 0.5f + 24f;
            _caption.anchoredPosition = _lineDone
                ? ToCanvas(new Vector2(free.center.x, free.yMin)) + new Vector2(0f, half)
                : ToCanvas(new Vector2(free.center.x, free.yMax)) - new Vector2(0f, half);

            Rect? target = guiding ? Target : null;
            float k = 1f - Mathf.Exp(-12f * dt);
            if (target.HasValue)
            {
                Rect t = Pad(target.Value, 10f * Scale);
                if (!_holeSet) { _hole = Grow(t, 3f); _holeSet = true; }
                _hole = Rect.MinMaxRect(Mathf.Lerp(_hole.xMin, t.xMin, k), Mathf.Lerp(_hole.yMin, t.yMin, k),
                    Mathf.Lerp(_hole.xMax, t.xMax, k), Mathf.Lerp(_hole.yMax, t.yMax, k));
            }
            _dim01 = Mathf.MoveTowards(_dim01, target.HasValue ? 1f : 0f, dt * 3f);
            LayDim();

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
            _frame.anchoredPosition = ToCanvas(_hole.center);
            _frame.sizeDelta = Vector2.one * (ToCanvas(Vector2.one * SpotRadius(_hole) * 2f).x + 10f + 10f * pulse);
            _frameImage.color = new Color(CozySkin.Safety.r, CozySkin.Safety.g, CozySkin.Safety.b, _dim01 * (0.75f + 0.25f * pulse));

            AnimateHand(target, dt);
        }

        private void AnimateHand(Rect? target, float dt)
        {
            _handGroup.alpha = Mathf.MoveTowards(_handGroup.alpha, target.HasValue ? 1f : 0f, dt * 4f);
            if (!target.HasValue) { _rippleImage.color = new Color(1f, 1f, 1f, 0f); return; }

            Rect r = target.Value;
            // the hand sits below-right of the spot and points up at it; near the bottom it comes from above, near the
            // right edge from the left
            bool fromAbove = r.center.y < HandSize * Scale * 1.15f;
            bool fromLeft = r.center.x > Screen.width * 0.72f;
            Vector2 tip = r.center + new Vector2(fromLeft ? -r.width * 0.12f : r.width * 0.12f, fromAbove ? r.height * 0.12f : -r.height * 0.12f);
            if (!_handPlaced) { _handAt = tip + new Vector2(0f, -120f * Scale); _handPlaced = true; }
            _handAt = Vector2.SmoothDamp(_handAt, tip, ref _handVelocity, 0.22f, Mathf.Infinity, dt);

            _tapClock += dt;
            float phase = Mathf.Repeat(_tapClock, TapPeriod) / TapPeriod;
            float press = FeelSettings.ReducedMotion ? 0f : phase < 0.18f ? phase / 0.18f : phase < 0.36f ? 1f - (phase - 0.18f) / 0.18f : 0f;
            float bob = FeelSettings.ReducedMotion ? 0f : Mathf.Sin(_tapClock * 3.1f) * 5f;

            float tilt = fromLeft ? -22f : 22f;
            float angle = fromAbove ? 180f - tilt : tilt;
            Vector2 pointing = new Vector2(-Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad));
            float hover = (18f + bob) * (1f - press); // the fingertip hovers just off the spot and touches it on each tap
            _hand.anchoredPosition = ToCanvas(_handAt) - pointing * hover;
            _hand.localEulerAngles = new Vector3(0f, 0f, angle);
            _hand.localScale = new Vector3(fromLeft ? -1f : 1f, 1f, 1f) * (1f - 0.1f * press);

            // a ripple each time the finger comes down
            float since = Mathf.Repeat(_tapClock - TapPeriod * 0.18f, TapPeriod);
            float grow = Mathf.Clamp01(since / 0.6f);
            _ripple.anchoredPosition = ToCanvas(tip);
            _ripple.sizeDelta = Vector2.one * Mathf.Lerp(30f, 150f, Ease.OutCubic(grow));
            _rippleImage.color = new Color(1f, 1f, 1f, FeelSettings.ReducedMotion ? 0f : (1f - grow) * 0.9f * _handGroup.alpha);
        }

        // a round light: the spot sprite is dark with a soft clear disc in its middle, sized so the disc just takes in
        // the target; the four plain dims cover the screen around the spot's square
        private void LayDim()
        {
            float w = Screen.width, h = Screen.height;
            float radius = SpotRadius(_hole);
            float half = radius / SpotHole;
            Rect hole = new Rect(_hole.center.x - half, _hole.center.y - half, half * 2f, half * 2f);
            SetPixels(_dim[0], Rect.MinMaxRect(0f, 0f, w, hole.yMin));
            SetPixels(_dim[1], Rect.MinMaxRect(0f, hole.yMax, w, h));
            SetPixels(_dim[2], Rect.MinMaxRect(0f, hole.yMin, hole.xMin, hole.yMax));
            SetPixels(_dim[3], Rect.MinMaxRect(hole.xMax, hole.yMin, w, hole.yMax));
            SetPixels(_spot, hole);
            var colour = new Color(Ink.r * 0.4f, Ink.g * 0.4f, Ink.b * 0.4f, DimAlpha * _dim01);
            foreach (Image d in _dim) d.color = colour;
            _spot.color = colour;
        }

        /// <summary>The light's radius, in pixels, for a target rectangle: it takes in the whole target.</summary>
        public static float SpotRadius(Rect target)
        {
            return Mathf.Max(target.width, target.height) * 0.5f * 1.18f + 6f;
        }

        // the clear disc's radius as a share of half the spot sprite
        private const float SpotHole = 0.62f;
        private static Sprite _spotSprite;

        /// <summary>Opaque white with a soft round hole in the middle (radius <see cref="SpotHole"/> of the half-size).</summary>
        public static Sprite SpotSprite
        {
            get
            {
                if (_spotSprite != null) return _spotSprite;
                const int size = 256;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "CF_Spotlight", wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                float half = size * 0.5f, inner = half * SpotHole, soft = half * 0.14f;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half));
                    float a = Mathf.SmoothStep(0f, 1f, (d - inner) / soft);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                _spotSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                _spotSprite.name = "CF_Spotlight";
                return _spotSprite;
            }
        }

        private void SetPixels(Image image, Rect pixels)
        {
            RectTransform rect = image.rectTransform;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = ToCanvas(pixels.min);
            rect.sizeDelta = ToCanvasSize(new Vector2(Mathf.Max(0f, pixels.width), Mathf.Max(0f, pixels.height)));
        }

        // ---------- helpers ----------

        // tweens only while playing, and not under reduced motion
        private static bool Moves => Application.isPlaying && !FeelSettings.ReducedMotion;

        private float Scale => _canvas != null && _canvas.scaleFactor > 0f ? _canvas.scaleFactor : 1f;

        private Vector2 ToCanvas(Vector2 pixels) { return pixels / Scale; }

        private Vector2 ToCanvasSize(Vector2 pixels) { return pixels / Scale; }

        private static Rect FreeArea() { return PlanHud.FreeArea(Screen.width, Screen.height, Screen.safeArea); }

        private static Rect Pad(Rect r, float by) { return Rect.MinMaxRect(r.xMin - by, r.yMin - by, r.xMax + by, r.yMax + by); }

        private static Rect Grow(Rect r, float factor)
        {
            Vector2 size = r.size * factor;
            return new Rect(r.center - size * 0.5f, size);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Corner(RectTransform rect)
        {
            rect.anchorMin = rect.anchorMax = Vector2.zero;
        }

        private static void Place(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static Text Label(RectTransform parent, string name, string content, int size, bool heavy, Color colour,
            Vector2 min, Vector2 max)
        {
            RectTransform rect = CozySkin.NewRect(name, parent);
            Place(rect, min, max);
            var text = rect.gameObject.AddComponent<Text>();
            CozySkin.StyleText(text, heavy);
            text.fontSize = size;
            text.color = colour;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }

        // best fit only ever shrinks text that wraps and truncates
        private static void Fit(Text text, int min, int max)
        {
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = min;
            text.resizeTextMaxSize = max;
        }

        private Button SmallButton(RectTransform parent, string name, string word, Color face, Color ink)
        {
            RectTransform rect = CozySkin.NewRect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Text label = Label(rect, "Label", word, 40, true, ink, Vector2.zero, Vector2.one);
            Fit(label, 22, 40);
            CozySkin.StyleButton(image, label);
            image.color = face;
            label.color = ink;
            rect.gameObject.AddComponent<PressDepth>();
            return button;
        }
    }
}
