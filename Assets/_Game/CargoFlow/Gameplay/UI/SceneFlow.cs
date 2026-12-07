using System.Collections;
using System.Linq;
using CargoFlow.Gameplay.Feel;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CargoFlow.Gameplay.UI
{
    /// <summary>
    /// Moves between the menu and the levels behind a depot's roller shutter: corrugated steel rolls down with a hazard-
    /// striped edge and lands with a thump; on it a kraft sign says where you are going, a little conveyor carries a
    /// parcel towards a depot as the next scene loads, and a tip is taped underneath. Then the shutter rolls back up on
    /// the new scene. Shown for a short minimum so the sign can be read. Reduced motion fades instead of rolling.
    /// One instance lives across scenes.
    /// </summary>
    public sealed class SceneFlow : MonoBehaviour
    {
        public const float CoverSeconds = 0.42f, RevealSeconds = 0.5f, MinimumShown = 0.9f;
        private const float BeltLength = 700f, ChevronGap = 56f;
        private const int ChevronCount = 14;

        /// <summary>One short tip per load, in turn.</summary>
        public static readonly string[] Tips =
        {
            "Tap a tool, then tap a glowing cell to lay a belt.",
            "Tap a piece you placed to pick it up again: rotate it or take it away.",
            "Press RUN and watch every parcel ride your belts.",
            "Use no spare parts to earn the third star.",
            "UNDO takes back the last piece you laid.",
            "A diverter can sort parcels by the letter on their label."
        };

        private static SceneFlow _instance;
        private static int _tipIndex;

        private Canvas _canvas;
        private CanvasGroup _group;
        private RectTransform _root, _shutter, _parcel, _depot;
        private readonly RectTransform[] _chevrons = new RectTransform[ChevronCount];
        private Text _kicker, _title, _tip;
        private FeelAudio _audio;
        private bool _busy;

        /// <summary>True while a scene change is under way; further requests are ignored.</summary>
        public static bool Busy => _instance != null && _instance._busy;

        /// <summary>Covers the screen, loads the named scene (it must be in the build) and uncovers it.</summary>
        public static void Load(string scene)
        {
            if (string.IsNullOrEmpty(scene) || !Application.isPlaying) return;
            SceneFlow flow = Instance;
            if (flow._busy) return;
            flow.StartCoroutine(flow.Go(scene));
        }

        /// <summary>What the shutter's sign says for a scene: a small line above, and the name.</summary>
        public static void Describe(string scene, out string kicker, out string title)
        {
            if (scene == LevelCatalogue.HomeScene)
            {
                kicker = "BACK TO";
                title = "THE DEPOT";
                return;
            }
            foreach (LevelCatalogue.Entry entry in LevelCatalogue.Levels)
            {
                if (entry.Scene != scene) continue;
                kicker = "LEVEL " + entry.Number;
                // a chapter's first level names the chapter; a level with house rules warns of them
                if (LevelCatalogue.Levels.Count(e => e.Chapter == entry.Chapter && e.Number < entry.Number) == 0)
                    kicker += "  ·  CHAPTER " + entry.Chapter;
                LevelDefinition level = LevelDefinition.Of(entry.Level);
                if (level.PlanSeconds.HasValue) kicker += "  ·  " + PlanClock.Format(level.PlanSeconds.Value) + " ON THE CLOCK";
                else if (level.UndoLimit.HasValue) kicker += "  ·  " + level.UndoLimit.Value + " UNDOS";
                title = entry.Name.ToUpperInvariant();
                return;
            }
            kicker = "LOADING";
            title = scene.ToUpperInvariant();
        }

        private static SceneFlow Instance
        {
            get
            {
                if (_instance != null) return _instance;
                var go = new GameObject("SceneFlow");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<SceneFlow>();
                _instance.Build();
                return _instance;
            }
        }

        // ---------- Building ----------

        private void Build()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 500;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();
            _group = gameObject.AddComponent<CanvasGroup>();
            _root = (RectTransform)transform;
            _audio = FeelAudio.Create(transform, false);

            // the shutter: as tall as the screen, hanging from above it; it slides down to cover
            _shutter = CozySkin.NewRect("Shutter", transform);
            _shutter.anchorMin = Vector2.zero;
            _shutter.anchorMax = Vector2.one;
            _shutter.offsetMin = _shutter.offsetMax = Vector2.zero;
            var slats = _shutter.gameObject.AddComponent<Image>();
            slats.sprite = CozySkin.Shutter;
            slats.type = Image.Type.Tiled;
            slats.color = Color.Lerp(CozySkin.Steel, CozySkin.Paper, 0.28f); // blocks taps while it is down
            slats.raycastTarget = true;

            // its bottom edge: rubber seal, hazard stripes and a handle; a soft shadow falls on the scene below it
            Image shade = CozySkin.AddImage(_shutter, "EdgeShadow", CozySkin.Glow, new Color(0f, 0f, 0f, 0.35f), new Vector2(0f, 0f), new Vector2(1f, 0f));
            shade.preserveAspect = false;
            shade.rectTransform.offsetMin = new Vector2(-200f, -70f);
            shade.rectTransform.offsetMax = new Vector2(200f, 10f);
            Image seal = CozySkin.AddImage(_shutter, "Seal", null, new Color(0.13f, 0.11f, 0.1f), new Vector2(0f, 0f), new Vector2(1f, 0f));
            seal.preserveAspect = false;
            seal.rectTransform.offsetMax = new Vector2(0f, 18f);
            Image hazard = CozySkin.AddImage(_shutter, "Hazard", CozySkin.Hazard, Color.white, new Vector2(0f, 0f), new Vector2(1f, 0f));
            hazard.type = Image.Type.Tiled;
            hazard.preserveAspect = false;
            hazard.rectTransform.offsetMin = new Vector2(0f, 18f);
            hazard.rectTransform.offsetMax = new Vector2(0f, 50f);
            Image handle = CozySkin.AddImage(_shutter, "Handle", CozySkin.Panel, CozySkin.SteelDark, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            handle.type = Image.Type.Sliced;
            handle.preserveAspect = false;
            handle.rectTransform.sizeDelta = new Vector2(220f, 34f);
            handle.rectTransform.anchoredPosition = new Vector2(0f, 82f);

            BuildSign();
            Show(false);
        }

        private void BuildSign()
        {
            RectTransform sign = CozySkin.NewRect("Sign", _shutter);
            sign.anchorMin = sign.anchorMax = new Vector2(0.5f, 0.56f);
            sign.sizeDelta = new Vector2(1000f, 400f);
            var card = sign.gameObject.AddComponent<Image>();
            card.sprite = CozySkin.Panel;
            card.type = Image.Type.Sliced;
            card.color = CozySkin.KraftLight;
            var drop = sign.gameObject.AddComponent<Shadow>();
            drop.effectColor = new Color(0f, 0f, 0f, 0.35f);
            drop.effectDistance = new Vector2(0f, -12f);
            CozySkin.AddStitch(sign, new Color(CozySkin.WoodDark.r, CozySkin.WoodDark.g, CozySkin.WoodDark.b, 0.45f), 16f);

            _kicker = Label(sign, "Kicker", 36, false, CozySkin.WoodDark, new Vector2(0.06f, 0.73f), new Vector2(0.94f, 0.9f));
            _title = Label(sign, "Title", 78, true, CozySkin.Marker, new Vector2(0.05f, 0.44f), new Vector2(0.95f, 0.76f));
            _title.resizeTextForBestFit = true;
            _title.resizeTextMinSize = 36;
            _title.resizeTextMaxSize = 78;

            // a little conveyor: chevrons scroll along it, a parcel rides it towards the depot as the scene loads
            RectTransform belt = CozySkin.NewRect("Belt", sign);
            belt.anchorMin = belt.anchorMax = new Vector2(0.45f, 0.2f);
            belt.sizeDelta = new Vector2(BeltLength, 64f);
            var rubber = belt.gameObject.AddComponent<Image>();
            rubber.sprite = CozySkin.Panel;
            rubber.type = Image.Type.Sliced;
            rubber.color = new Color(0.17f, 0.15f, 0.14f);
            belt.gameObject.AddComponent<RectMask2D>(); // chevrons scroll out of sight at the ends
            for (int i = 0; i < ChevronCount; i++)
            {
                Image chevron = CozySkin.AddImage(belt, "Chevron" + i, CozySkin.Play, new Color(CozySkin.Safety.r, CozySkin.Safety.g, CozySkin.Safety.b, 0.8f),
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
                chevron.rectTransform.sizeDelta = new Vector2(26f, 30f);
                _chevrons[i] = chevron.rectTransform;
            }
            Image depot = CozySkin.AddImage(sign, "Depot", CozySkin.Depot, CozySkin.Marker, new Vector2(0.45f, 0.2f), new Vector2(0.45f, 0.2f));
            _depot = depot.rectTransform;
            _depot.sizeDelta = new Vector2(104f, 104f);
            _depot.anchoredPosition = new Vector2(BeltLength * 0.5f + 70f, 18f);
            Image parcel = CozySkin.AddImage(sign, "Parcel", CozySkin.Box, Color.white, new Vector2(0.45f, 0.2f), new Vector2(0.45f, 0.2f));
            _parcel = parcel.rectTransform;
            _parcel.sizeDelta = new Vector2(84f, 84f);
            var parcelShadow = parcel.gameObject.AddComponent<Shadow>();
            parcelShadow.effectColor = new Color(0f, 0f, 0f, 0.3f);
            parcelShadow.effectDistance = new Vector2(0f, -5f);

            // the tip, on a strip of tape under the sign
            Image tape = CozySkin.AddImage(_shutter, "Tip", CozySkin.Ribbon, CozySkin.KraftLight, new Vector2(0.5f, 0.235f), new Vector2(0.5f, 0.235f));
            tape.type = Image.Type.Sliced;
            tape.preserveAspect = false;
            tape.rectTransform.sizeDelta = new Vector2(1120f, 84f);
            tape.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
            _tip = Label(tape.rectTransform, "Text", 32, true, CozySkin.Marker, new Vector2(0.06f, 0.08f), new Vector2(0.94f, 1f));
            _tip.resizeTextForBestFit = true;
            _tip.resizeTextMinSize = 20;
            _tip.resizeTextMaxSize = 32;
        }

        private static Text Label(RectTransform parent, string name, int size, bool heavy, Color colour, Vector2 min, Vector2 max)
        {
            RectTransform rect = CozySkin.NewRect(name, parent);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var text = rect.gameObject.AddComponent<Text>();
            CozySkin.StyleText(text, heavy);
            text.fontSize = size;
            text.color = colour;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }

        // ---------- Running ----------

        private float Height => _root.rect.height > 1f ? _root.rect.height : 1080f;

        private void Show(bool shown)
        {
            _canvas.enabled = shown;
            _group.blocksRaycasts = shown;
        }

        // 0 = rolled up out of sight, 1 = down, covering the screen
        private void Lower(float amount)
        {
            if (FeelSettings.ReducedMotion)
            {
                _shutter.anchoredPosition = Vector2.zero;
                _group.alpha = amount;
                return;
            }
            _group.alpha = 1f;
            _shutter.anchoredPosition = new Vector2(0f, Height * 1.08f * (1f - amount)); // the shadow clears the screen too
        }

        private IEnumerator Go(string scene)
        {
            _busy = true;
            Describe(scene, out string kicker, out string title);
            _kicker.text = kicker;
            _title.text = title;
            _tip.text = "TIP:  " + Tips[_tipIndex++ % Tips.Length];
            float progress = 0f, clock = 0f;
            Animate(0f, 0f);
            Lower(0f);
            Show(true);

            _audio.Play(Sfx.Whoosh, 0.5f, 0.7f);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / CoverSeconds)
            {
                Lower(t * t); // falls, faster and faster
                clock += Time.unscaledDeltaTime;
                Animate(clock, 0f);
                yield return null;
            }
            Lower(1f);
            _audio.Play(Sfx.RunStop, 0.9f, 0.85f);
            if (!FeelSettings.ReducedMotion) StartCoroutine(Settle());

            AsyncOperation load = SceneManager.LoadSceneAsync(scene);
            if (load == null) Debug.LogWarning("[Cargo Flow] Scene '" + scene + "' is not in the build; staying here.");
            else load.allowSceneActivation = false;
            float shown = 0f;
            while (load != null)
            {
                float dt = Time.unscaledDeltaTime;
                shown += dt;
                clock += dt;
                float target = Mathf.Min(Mathf.Clamp01(load.progress / 0.9f), Mathf.Clamp01(shown / MinimumShown));
                progress = Mathf.MoveTowards(progress, target, dt * 2.2f);
                Animate(clock, progress);
                if (!load.allowSceneActivation && progress >= 0.999f)
                {
                    _audio.Play(Sfx.Deliver, 0.6f);
                    FeelTweens.PunchScale(_depot, 0.18f, 0.35f);
                    load.allowSceneActivation = true;
                }
                if (load.isDone) break;
                yield return null;
            }
            yield return null; // the new scene's Start runs under the shutter

            _audio.Play(Sfx.Whoosh, 0.45f, 0.9f);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / RevealSeconds)
            {
                Lower(1f - Ease.InOutSine(t)); // rolls back up
                clock += Time.unscaledDeltaTime;
                Animate(clock, 1f);
                yield return null;
            }
            Lower(0f);
            Show(false);
            _busy = false;
        }

        // A little bounce when the shutter hits the floor.
        private IEnumerator Settle()
        {
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.25f)
            {
                _shutter.anchoredPosition = new Vector2(0f, 16f * Mathf.Abs(Ease.Punch(t, 1f)));
                yield return null;
            }
            _shutter.anchoredPosition = Vector2.zero;
        }

        // Chevrons always scroll; the parcel rides from the start of the belt to the depot as loading progresses,
        // with a little hop as it goes.
        private void Animate(float clock, float progress)
        {
            float scroll = Mathf.Repeat(clock * 120f, ChevronGap);
            for (int i = 0; i < ChevronCount; i++)
                _chevrons[i].anchoredPosition = new Vector2(scroll + i * ChevronGap - ChevronGap * 0.5f, 0f);
            float x = Mathf.Lerp(-BeltLength * 0.5f + 50f, BeltLength * 0.5f - 30f, Ease.InOutSine(progress));
            float hop = Mathf.Abs(Mathf.Sin(clock * Mathf.PI * 3f)) * 6f * (1f - progress);
            _parcel.anchoredPosition = new Vector2(x, 58f + hop);
            _parcel.localRotation = Quaternion.Euler(0f, 0f, 3f * Mathf.Sin(clock * 9f) * (1f - progress));
        }
    }
}
