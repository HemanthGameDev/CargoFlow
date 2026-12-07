using CargoFlow.Gameplay.Feel;
using CargoFlow.Gameplay.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// The planning clock as plain logic: it counts down only while it is told to (planning, not paused), runs out once,
    /// and starts again full for every new attempt.
    /// </summary>
    public sealed class PlanClock
    {
        public PlanClock(float seconds)
        {
            Limit = Mathf.Max(1f, seconds);
            Remaining = Limit;
        }

        public float Limit { get; }
        public float Remaining { get; private set; }
        public bool Expired { get; private set; }

        /// <summary>Counts down by <paramref name="dt"/> when <paramref name="counting"/>; true on the call that runs out.</summary>
        public bool Advance(float dt, bool counting)
        {
            if (!counting || Expired || dt <= 0f) return false;
            Remaining = Mathf.Max(0f, Remaining - dt);
            if (Remaining > 0f) return false;
            Expired = true;
            return true;
        }

        public void Reset()
        {
            Remaining = Limit;
            Expired = false;
        }

        /// <summary>"1:05", "0:09".</summary>
        public static string Format(float seconds)
        {
            int s = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            return s / 60 + ":" + (s % 60).ToString("00");
        }
    }

    /// <summary>
    /// The clock on a timed level (chapter 3): a chip on the board's top edge counting down while the player plans. It
    /// stops for the intro camera, the settings card, an ad, a run and an unfocused app; under ten seconds it turns red and
    /// ticks; at zero the shift starts by itself and the belts run whatever was built. Back in planning it is full again.
    /// </summary>
    public sealed class PlanTimer : MonoBehaviour
    {
        private RunController _run;
        private LevelIntroCamera _intro;
        private PlanClock _clock;
        private FeelAudio _audio;
        private RectTransform _chip;
        private Image _face;
        private Text _text;
        private PlayMode _mode = PlayMode.Plan;
        private int _lastWhole = -1;

        public PlanClock Clock => _clock;
        public string Shown => _text != null ? _text.text : null;

        public static PlanTimer Attach(GameObject host, RunController run, PlanHud hud, float seconds, LevelIntroCamera intro)
        {
            var timer = host.AddComponent<PlanTimer>();
            timer._run = run;
            timer._intro = intro;
            timer._clock = new PlanClock(seconds);
            timer._audio = FeelAudio.Create(timer.transform, false);
            timer.Build(hud.transform);
            run.Changed += timer.OnRunChanged;
            timer.Show();
            return timer;
        }

        private void OnDestroy()
        {
            if (_run != null) _run.Changed -= OnRunChanged;
        }

        private void OnRunChanged()
        {
            if (_run.Mode == _mode) return;
            _mode = _run.Mode;
            if (_mode == PlayMode.Plan) _clock.Reset(); // a new attempt
            Show();
        }

        private bool Counting =>
            _mode == PlayMode.Plan && Application.isFocused && !SettingsPanel.IsOpen && !Economy.StoreServices.AdShowing && (_intro == null || !_intro.Playing);

        private void Update()
        {
            if (_clock.Advance(Time.unscaledDeltaTime, Counting))
            {
                _audio.Play(Sfx.RunStart, 0.9f, 0.85f);
                _run.StartRun(); // the shift starts, ready or not
            }
            Show();
        }

        private void Show()
        {
            if (_text == null) return;
            bool planning = _mode == PlayMode.Plan;
            _chip.gameObject.SetActive(planning);
            if (!planning) return;
            _text.text = PlanClock.Format(_clock.Remaining);
            bool hurry = _clock.Remaining <= 10f;
            _face.color = hurry ? CozySkin.Terracotta : CozySkin.KraftLight;
            _text.color = hurry ? CozySkin.Paper : CozySkin.Ink;
            int whole = Mathf.CeilToInt(_clock.Remaining);
            if (whole != _lastWhole)
            {
                if (hurry && whole > 0 && _lastWhole > 0 && Counting)
                {
                    _audio.Play(Sfx.UiTap, whole <= 5 ? 0.8f : 0.5f, whole <= 5 ? 1.3f : 1.1f);
                    if (!FeelSettings.ReducedMotion) FeelTweens.PunchScale(_chip, 0.08f, 0.25f);
                }
                _lastWhole = whole;
            }
        }

        private void Build(Transform hud)
        {
            Transform safe = hud.Find("SafeArea");
            _chip = CozySkin.NewRect("PlanClock", safe != null ? safe : hud);
            _chip.anchorMin = _chip.anchorMax = new Vector2(0.5f, 1f);
            _chip.pivot = new Vector2(0.5f, 1f);
            _chip.sizeDelta = new Vector2(220f, 84f);
            _chip.anchoredPosition = new Vector2(-220f, -18f); // over the board, clear of the right-hand column
            _face = _chip.gameObject.AddComponent<Image>();
            _face.sprite = CozySkin.Panel;
            _face.type = Image.Type.Sliced;
            _face.raycastTarget = false;
            var outline = _chip.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(CozySkin.WoodDark.r, CozySkin.WoodDark.g, CozySkin.WoodDark.b, 0.6f);
            outline.effectDistance = new Vector2(3f, -3f);

            RectTransform icon = CozySkin.NewRect("Icon", _chip);
            icon.anchorMin = new Vector2(0.06f, 0.15f);
            icon.anchorMax = new Vector2(0.34f, 0.85f);
            icon.offsetMin = icon.offsetMax = Vector2.zero;
            Image dial = CozySkin.AddImage(icon, "Dial", CozySkin.Clock, CozySkin.Ink, Vector2.zero, Vector2.one);
            dial.raycastTarget = false;

            var textRect = CozySkin.NewRect("Time", _chip);
            textRect.anchorMin = new Vector2(0.34f, 0f);
            textRect.anchorMax = new Vector2(0.96f, 1f);
            textRect.offsetMin = textRect.offsetMax = Vector2.zero;
            _text = textRect.gameObject.AddComponent<Text>();
            _text.font = CozySkin.Font;
            _text.fontSize = 46;
            _text.fontStyle = FontStyle.Bold;
            _text.alignment = TextAnchor.MiddleCenter;
            _text.raycastTarget = false;
        }
    }
}
