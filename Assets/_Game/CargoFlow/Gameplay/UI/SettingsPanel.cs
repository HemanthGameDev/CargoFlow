using System;
using CargoFlow.Gameplay.Feel;
using CargoFlow.Gameplay.Tutorial;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CargoFlow.Gameplay.UI
{
    /// <summary>
    /// The settings card, opened from the gear: music and sound volume on wooden sliders, calm motion on or off, and the
    /// how-to-play tips brought back. In a level it is also the pause card: the run is held while it is open, and it
    /// offers RESUME, RESTART and the level map. Icons lead, a short word under each; every control is at least 96 units.
    /// One at a time, on its own canvas above everything else. Presentation and saved preferences only.
    /// </summary>
    public sealed class SettingsPanel : MonoBehaviour
    {
        public const string RootName = "SettingsPanel";
        public const int SortingOrder = 40;
        private const float CardWidth = 940f, CardHeight = 820f, RowHeight = 104f, RowGap = 52f;

        private static SettingsPanel _open;

        private Action _closed;
        private FeelAudio _audio;
        private RectTransform _card;
        private Text _calmState, _tipsState;
        private Image _calmFace;

        public static bool IsOpen => _open != null;
        public static SettingsPanel Current => _open;
        public bool InLevel { get; private set; }
        public Slider Music { get; private set; }
        public Slider Sounds { get; private set; }

        /// <summary>Opens the card (or returns the one already open). <paramref name="inLevel"/> adds the pause choices.</summary>
        public static SettingsPanel Open(bool inLevel, Action closed = null)
        {
            if (_open != null) return _open;
            if (Application.isPlaying) CargoFlowPlanBootstrap.EnsureEventSystem();
            var go = new GameObject(RootName, typeof(RectTransform));
            _open = go.AddComponent<SettingsPanel>();
            _open.Build(inLevel);
            _open._closed = closed;
            return _open;
        }

        public void Close()
        {
            if (_open == this) _open = null;
            Tap();
            Action closed = _closed;
            _closed = null;
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
            closed?.Invoke();
        }

        private void OnDestroy()
        {
            if (_open == this) _open = null;
        }

        private void Update()
        {
            // Android back / Escape closes the card first
            if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame) Close();
        }

        // ---------- building ----------

        private void Build(bool inLevel)
        {
            InLevel = inLevel;
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();
            _audio = FeelAudio.Create(transform, false);

            // a soft dim that also takes every tap meant for the game behind
            Image dim = CozySkin.AddImage((RectTransform)transform, "Dim", null, new Color(CozySkin.Ink.r, CozySkin.Ink.g, CozySkin.Ink.b, 0.55f), Vector2.zero, Vector2.one);
            dim.raycastTarget = true;

            _card = CozySkin.NewRect("Card", transform);
            _card.anchorMin = _card.anchorMax = new Vector2(0.5f, 0.5f);
            _card.sizeDelta = new Vector2(CardWidth, CardHeight);
            var host = _card.gameObject.AddComponent<Image>();
            host.raycastTarget = true;
            CozySkin.Card(_card, CozySkin.Paper, 0f, CozySkin.Kraft, 14f);

            Image ribbon = CozySkin.AddImage(_card, "Title", CozySkin.Ribbon, CozySkin.Terracotta, new Vector2(0.2f, 1f), new Vector2(0.8f, 1f));
            ribbon.type = Image.Type.Sliced;
            ribbon.rectTransform.sizeDelta = new Vector2(0f, 96f);
            ribbon.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            Label(ribbon.rectTransform, "Text", inLevel ? "PAUSED" : "SETTINGS", 50, CozySkin.Paper, 6f);

            float top = -120f;
            Music = SliderRow("MusicRow", CozySkin.Note, "MUSIC", top, FeelSettings.MusicVolume, v => FeelSettings.MusicVolume = v);
            Sounds = SliderRow("SoundRow", CozySkin.SoundOn, "SOUNDS", top - RowHeight - RowGap, FeelSettings.Volume, v =>
            {
                FeelSettings.Volume = v;
                if (Time.unscaledTime - _lastPreview > 0.25f) { _audio.Play(Sfx.Select, 0.8f); _lastPreview = Time.unscaledTime; }
            });

            // two square toggles side by side: calm motion, how-to-play tips
            float toggles = top - 2f * (RowHeight + RowGap);
            Button calm = SquareButton("CalmButton", CozySkin.Calm, "CALM MOTION", new Vector2(-170f, toggles), out _calmFace, out _calmState);
            calm.onClick.AddListener(() =>
            {
                FeelSettings.ReducedMotion = !FeelSettings.ReducedMotion;
                Tap();
                Refresh();
            });
            Button tips = SquareButton("TipsButton", CozySkin.Hand, "HOW TO PLAY", new Vector2(170f, toggles), out _, out _tipsState);
            tips.onClick.AddListener(() =>
            {
                TutorialProgress.ResetAll();
                Tap();
                _tipsState.text = InLevel && IsFirstLevel() ? "RESTARTING…" : "TIPS ON";
                if (InLevel && IsFirstLevel()) Restart();
            });

            if (inLevel)
            {
                float bottom = 62f;
                Button restart = WideButton("RestartButton", CozySkin.Reset, "RESTART", CozySkin.Wood, new Vector2(-300f, bottom), 270f);
                restart.onClick.AddListener(Restart);
                Button map = WideButton("LevelsButton", CozySkin.Home, "LEVELS", CozySkin.Wood, new Vector2(0f, bottom), 270f);
                map.onClick.AddListener(() =>
                {
                    Tap();
                    Close();
                    HomeMenu.ReturnToLevels();
                });
                Button resume = WideButton("ResumeButton", CozySkin.Play, "RESUME", CozySkin.Go, new Vector2(300f, bottom), 270f);
                resume.onClick.AddListener(Close);
                resume.gameObject.AddComponent<GlowPulse>().Init(CozySkin.Paper);
            }
            else
            {
                Button done = WideButton("DoneButton", CozySkin.Check, "DONE", CozySkin.Go, new Vector2(0f, 62f), 360f);
                done.onClick.AddListener(Close);
            }

            Refresh();
            if (Application.isPlaying && !FeelSettings.ReducedMotion) FeelTweens.PopIn(_card, 0.85f, 0.25f);
        }

        private float _lastPreview;

        private void Refresh()
        {
            bool calm = FeelSettings.ReducedMotion;
            _calmState.text = calm ? "ON" : "OFF";
            _calmFace.color = calm ? CozySkin.Safety : CozySkin.Wood;
            if (_tipsState.text.Length == 0) _tipsState.text = "SHOW AGAIN";
        }

        private void Restart()
        {
            Tap();
            string scene = SceneManager.GetActiveScene().name;
            Close();
            SceneFlow.Load(scene);
        }

        private static bool IsFirstLevel()
        {
            return LevelCatalogue.Count > 0 && SceneManager.GetActiveScene().name == LevelCatalogue.Levels[0].Scene;
        }

        private void Tap() { if (_audio != null) _audio.Play(Sfx.UiTap, 0.7f); }

        // ---------- parts ----------

        private Slider SliderRow(string name, Sprite icon, string word, float y, float value, Action<float> changed)
        {
            RectTransform row = CozySkin.NewRect(name, _card);
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.sizeDelta = new Vector2(CardWidth - 120f, RowHeight);
            row.anchoredPosition = new Vector2(0f, y);

            // the icon in a wooden disc, its word under it
            RectTransform badge = CozySkin.NewRect("Icon", row);
            badge.anchorMin = badge.anchorMax = new Vector2(0f, 0.5f);
            badge.pivot = new Vector2(0f, 0.5f);
            badge.sizeDelta = new Vector2(RowHeight, RowHeight);
            Image disc = badge.gameObject.AddComponent<Image>();
            disc.sprite = CozySkin.RoundButton;
            disc.preserveAspect = true;
            disc.color = CozySkin.Wood;
            disc.raycastTarget = false;
            CozySkin.AddImage(badge, "Glyph", icon, CozySkin.Paper, new Vector2(0.24f, 0.28f), new Vector2(0.76f, 0.8f));
            Text caption = Label(row, "Word", word, 26, CozySkin.Marker, 0f);
            caption.rectTransform.anchorMin = new Vector2(0f, 0f);
            caption.rectTransform.anchorMax = new Vector2(0f, 0f);
            caption.rectTransform.pivot = new Vector2(0.5f, 1f);
            caption.rectTransform.sizeDelta = new Vector2(180f, 34f);
            caption.rectTransform.anchoredPosition = new Vector2(RowHeight * 0.5f, 2f);

            // the track: a dark groove, filled in safety yellow, with a round wooden knob
            RectTransform area = CozySkin.NewRect("Slider", row);
            area.anchorMin = new Vector2(0f, 0.5f);
            area.anchorMax = new Vector2(1f, 0.5f);
            area.offsetMin = new Vector2(RowHeight + 50f, -48f);
            area.offsetMax = new Vector2(-30f, 48f);
            var slider = area.gameObject.AddComponent<Slider>();

            Image groove = CozySkin.AddImage(area, "Groove", CozySkin.Panel, CozySkin.SteelDark, new Vector2(0f, 0.38f), new Vector2(1f, 0.62f));
            groove.type = Image.Type.Sliced;
            groove.raycastTarget = true; // the whole row answers a tap, not only the knob

            RectTransform fillArea = CozySkin.NewRect("Fill Area", area);
            fillArea.anchorMin = new Vector2(0f, 0.38f);
            fillArea.anchorMax = new Vector2(1f, 0.62f);
            fillArea.offsetMin = fillArea.offsetMax = Vector2.zero;
            Image fill = CozySkin.AddImage(fillArea, "Fill", CozySkin.Panel, CozySkin.Safety, Vector2.zero, new Vector2(0f, 1f));
            fill.type = Image.Type.Sliced;

            RectTransform handleArea = CozySkin.NewRect("Handle Slide Area", area);
            handleArea.anchorMin = Vector2.zero;
            handleArea.anchorMax = Vector2.one;
            handleArea.offsetMin = new Vector2(40f, 0f);
            handleArea.offsetMax = new Vector2(-40f, 0f);
            Image knob = CozySkin.AddImage(handleArea, "Handle", CozySkin.RoundButton, CozySkin.Wood, new Vector2(0f, 0f), new Vector2(0f, 1f));
            knob.preserveAspect = true;
            knob.raycastTarget = true;
            knob.rectTransform.sizeDelta = new Vector2(96f, 0f);

            slider.fillRect = fill.rectTransform;
            slider.handleRect = knob.rectTransform;
            slider.targetGraphic = knob;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(v => changed(v));
            return slider;
        }

        private Button SquareButton(string name, Sprite icon, string word, Vector2 at, out Image face, out Text state)
        {
            RectTransform rect = CozySkin.NewRect(name, _card);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(300f, 150f);
            rect.anchoredPosition = at;
            face = rect.gameObject.AddComponent<Image>();
            face.color = CozySkin.Wood;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            Text label = Label(rect, "Label", string.Empty, 24, CozySkin.Paper, 0f);
            CozySkin.StyleButton(face, label);
            CozySkin.AddImage(label.rectTransform, "Icon", icon, CozySkin.Paper, new Vector2(0.06f, 0.36f), new Vector2(0.36f, 0.92f)).preserveAspect = true;
            Text words = Label(label.rectTransform, "Word", word, 26, CozySkin.Paper, 0f);
            words.rectTransform.anchorMin = new Vector2(0.36f, 0.5f);
            words.rectTransform.anchorMax = new Vector2(1f, 0.92f);
            words.rectTransform.offsetMin = words.rectTransform.offsetMax = Vector2.zero;
            state = Label(label.rectTransform, "State", string.Empty, 24, CozySkin.Marker, 0f);
            state.rectTransform.anchorMin = new Vector2(0.36f, 0.16f);
            state.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            state.rectTransform.offsetMin = state.rectTransform.offsetMax = Vector2.zero;
            return button;
        }

        private Button WideButton(string name, Sprite icon, string word, Color colour, Vector2 at, float width)
        {
            RectTransform rect = CozySkin.NewRect(name, _card);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(width, 120f);
            rect.anchoredPosition = at;
            var face = rect.gameObject.AddComponent<Image>();
            face.color = colour;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            // icon and word sit together in the middle of the plank, the word shifted right by half the icon
            const float IconSize = 60f, Space = 12f;
            Text label = Label(rect, "Label", word, 32, CozySkin.Paper, 0f);
            CozySkin.StyleButton(face, label);
            label.rectTransform.offsetMin = new Vector2(label.rectTransform.offsetMin.x + IconSize + Space, label.rectTransform.offsetMin.y);
            float room = width - 2f * CozySkin.LabelPadding - IconSize - Space;
            if (label.preferredWidth > room) label.fontSize = label.resizeTextMaxSize = Mathf.FloorToInt(label.fontSize * room / label.preferredWidth);
            float wordWidth = Mathf.Min(label.preferredWidth, room);
            Image glyph = CozySkin.AddImage(label.rectTransform, "Icon", icon, CozySkin.Paper, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            glyph.preserveAspect = true;
            glyph.rectTransform.sizeDelta = new Vector2(IconSize, IconSize);
            glyph.rectTransform.anchoredPosition = new Vector2(-wordWidth * 0.5f - Space - IconSize * 0.5f, 0f);
            return button;
        }

        private static Text Label(RectTransform parent, string name, string text, int size, Color colour, float lift)
        {
            RectTransform rect = CozySkin.NewRect(name, parent);
            CozySkin.Inset(rect, 0f);
            rect.offsetMin = new Vector2(0f, lift);
            var label = rect.gameObject.AddComponent<Text>();
            label.text = text;
            label.fontSize = size;
            label.color = colour;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            CozySkin.StyleText(label, true);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Min(size, 16);
            label.resizeTextMaxSize = size;
            return label;
        }
    }
}
