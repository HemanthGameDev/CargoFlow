using System;
using System.Collections.Generic;
using System.Linq;
using CargoFlow.Gameplay.Feel;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CargoFlow.Gameplay.UI
{
    /// <summary>
    /// The front of the game, over the live factory (MenuDiorama). Title screen: a steel panel on the left with the game's
    /// name on a wooden sign and the menu signs bolted to a post (PLAY, SOUND, RECORDS, SHOP, CREDITS); the factory runs on the right.
    /// PLAY slides the panel away and the camera glides in to level select: a chapter sign on top, the factory in the
    /// middle like a diorama, and below it the level track (numbered stops with their stars, padlocks on the ones not
    /// yet open) with a big PLAY for the chosen level. Back (button or the Android back key) returns to the title.
    /// Built in code when a scene root named CargoFlowHome loads. Landscape, safe-area aware, large touch targets.
    /// </summary>
    public sealed class HomeMenu : MonoBehaviour
    {
        public const string SceneRootName = "CargoFlowHome";
        public const float SlideSeconds = 0.55f;

        private static readonly Color LockedSteel = new Color32(0x8E, 0x9A, 0x9B, 0xFF);
        private static readonly Color EmptyStar = new Color(0.15f, 0.12f, 0.1f, 0.3f);

        private static bool _openOnLevels;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            StartIfHome();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { StartIfHome(); }

        private static void StartIfHome()
        {
            if (GameObject.Find(SceneRootName) == null || FindFirstObjectByType<HomeMenu>() != null) return;
            CargoFlowPlanBootstrap.EnsureEventSystem();
            // stars earned before coins existed are paid for once
            var ids = new System.Collections.Generic.List<string>();
            foreach (LevelCatalogue.Entry entry in LevelCatalogue.Levels) ids.Add(entry.Id);
            Economy.CoinRewards.SettleEarlierStars(ids, RatingStore.Best);
            HomeMenu menu = Create(RatingStore.Best);
            if (_openOnLevels) menu.ShowLevels(false);
            _openOnLevels = false;
        }

        /// <summary>Back to the menu from a level, opening straight on level select.</summary>
        public static void ReturnToLevels()
        {
            _openOnLevels = true;
            SceneFlow.Load(LevelCatalogue.HomeScene);
        }

        private Func<string, int> _stars;
        private FeelAudio _audio;
        private MenuDiorama _diorama;
        private RectTransform _safe, _titlePanel, _levelsTop, _levelsBottom, _credits;
        private CanvasGroup _titleGroup, _levelsGroup, _bottomGroup;
        private Text _caption, _starCount, _soundLabel, _chapterText, _coinCount;
        private RectTransform[] _chapters; // a track page per chapter, index = chapter number - 1
        private int _chapter = 1;
        private Image _soundIcon;
        private RectTransform[] _nodes;
        private GlowPulse[] _glows;
        private bool[] _locked;
        private int _selected = -1;
        private float _blend, _target;

        public static HomeMenu Create(Func<string, int> stars)
        {
            var go = new GameObject("HomeCanvas");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f; // landscape: everything scales with the height
            go.AddComponent<GraphicRaycaster>();
            var menu = go.AddComponent<HomeMenu>();
            menu._stars = stars ?? (id => 0);
            menu.Build();
            menu.Select(LevelCatalogue.Current(menu._stars), false);
            menu.Apply(0f);
            if (Application.isPlaying) menu.Intro();
            return menu;
        }

        public int NodeCount => _nodes.Length;
        public int Selected => _selected;
        public bool IsLocked(int index) { return _locked[index]; }
        public RectTransform Node(int index) { return _nodes[index]; }
        public string SelectedScene => _selected >= 0 ? LevelCatalogue.Levels[_selected].Scene : null;
        public string Caption => _caption.text;
        public string StarCount => _starCount.text;
        /// <summary>The chapter whose stops the track shows (1-based).</summary>
        public int Chapter => _chapter;
        public int ChapterCount => _chapters.Length;
        public string ChapterTitle => _chapterText.text;
        /// <summary>True on level select (or on the way there), false on the title screen.</summary>
        public bool OnLevels => _target > 0.5f;

        // ---------- Building ----------

        private void Build()
        {
            if (Application.isPlaying)
            {
                _audio = FeelAudio.Create(transform);
                _diorama = MenuDiorama.Find();
                if (_diorama != null && _diorama.Camera != null)
                    CozyAtmosphere.Create(transform, _diorama.Camera, MenuDiorama.BoardBounds());
            }
            _safe = CozySkin.NewRect("SafeArea", transform);
            CozySkin.Inset(_safe, 0f);
            _safe.gameObject.AddComponent<SafeAreaFitter>();

            BuildTitle();
            BuildLevels();
            BuildStarCount();
            BuildCoinCount();
            BuildCredits();
        }

        private void BuildTitle()
        {
            _titlePanel = CozySkin.NewRect("TitlePanel", _safe);
            _titlePanel.anchorMin = new Vector2(0f, 0f);
            _titlePanel.anchorMax = new Vector2(0f, 1f);
            _titlePanel.pivot = new Vector2(0f, 0.5f);
            _titlePanel.sizeDelta = new Vector2(780f, 0f);
            _titleGroup = _titlePanel.gameObject.AddComponent<CanvasGroup>();

            // a riveted steel plate running off the left edge, trimmed with hazard stripes
            Image plate = CozySkin.AddImage(_titlePanel, "Plate", CozySkin.Plate, CozySkin.Steel, Vector2.zero, Vector2.one);
            plate.type = Image.Type.Sliced;
            plate.preserveAspect = false;
            plate.raycastTarget = true; // the board behind does not take taps through the menu
            plate.rectTransform.offsetMin = new Vector2(-60f, -40f);
            plate.rectTransform.offsetMax = new Vector2(0f, 40f);
            var plateShadow = plate.gameObject.AddComponent<Shadow>();
            plateShadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
            plateShadow.effectDistance = new Vector2(14f, -6f);
            Image hazard = CozySkin.AddImage(_titlePanel, "Hazard", CozySkin.Hazard, Color.white, new Vector2(1f, 0f), new Vector2(1f, 1f));
            hazard.type = Image.Type.Tiled;
            hazard.preserveAspect = false;
            hazard.rectTransform.offsetMin = new Vector2(-34f, 0f);
            hazard.rectTransform.offsetMax = new Vector2(-12f, 0f);

            // the post the signs are bolted to
            Image post = CozySkin.AddImage(_titlePanel, "Post", null, CozySkin.WoodDark, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.6f));
            post.preserveAspect = false;
            post.rectTransform.offsetMin = new Vector2(-18f, 0f);
            post.rectTransform.offsetMax = new Vector2(18f, 0f);

            // the name on a big wooden sign, a little crooked
            RectTransform sign = Sign(_titlePanel, "Logo", CozySkin.Wood, new Vector2(0.07f, 0.68f), new Vector2(0.93f, 0.94f), -2.5f);
            Text name = Label(sign, "Name", "CARGO FLOW", 92, true, CozySkin.Paper); // one line, sized to the sign
            name.rectTransform.offsetMin = new Vector2(30f, CozySkin.Lip + 4f);
            name.rectTransform.offsetMax = new Vector2(-30f, -6f);
            var outline = name.gameObject.AddComponent<Outline>();
            outline.effectColor = CozySkin.WoodDark;
            outline.effectDistance = new Vector2(4f, -4f);
            var drop = name.gameObject.AddComponent<Shadow>();
            drop.effectColor = new Color(0f, 0f, 0f, 0.35f);
            drop.effectDistance = new Vector2(0f, -9f);

            Image tape = CozySkin.AddImage(_titlePanel, "Tagline", CozySkin.Ribbon, CozySkin.KraftLight, new Vector2(0.14f, 0.585f), new Vector2(0.86f, 0.655f));
            tape.type = Image.Type.Sliced;
            tape.preserveAspect = false;
            tape.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 1.5f);
            Text tagline = Label(tape.rectTransform, "Text", "Plan the belts.  Watch them flow.", 34, true, CozySkin.Marker);
            tagline.rectTransform.offsetMin = new Vector2(40f, 4f);
            tagline.rectTransform.offsetMax = new Vector2(-40f, 0f);
            Fit(tagline, 20, 34);

            Button play = SignButton(_titlePanel, "PlayButton", "PLAY", CozySkin.Safety, CozySkin.Marker, CozySkin.Play,
                new Vector2(0.12f, 0.36f), new Vector2(0.88f, 0.53f), 1.2f, 76);
            play.onClick.AddListener(() =>
            {
                Tap();
                ShowLevels(true);
            });
            play.gameObject.AddComponent<GlowPulse>().Init(CozySkin.Paper);

            Button sound = SignButton(_titlePanel, "SoundButton", "SOUND ON", CozySkin.Wood, CozySkin.Paper, CozySkin.SoundOn,
                new Vector2(0.18f, 0.215f), new Vector2(0.63f, 0.325f), -1.4f, 44);
            _soundLabel = sound.GetComponentInChildren<Text>();
            _soundIcon = _soundLabel.transform.Find("Icon").GetComponent<Image>();
            sound.onClick.AddListener(() =>
            {
                FeelSettings.Muted = !FeelSettings.Muted;
                RefreshSound();
                Tap();
            });
            RefreshSound();

            // the gear beside it: music and sound volume, calm motion, the how-to-play tips again
            Button gear = SignButton(_titlePanel, "SettingsButton", string.Empty, CozySkin.Wood, CozySkin.Paper, null,
                new Vector2(0.67f, 0.215f), new Vector2(0.82f, 0.325f), 1.8f, 44);
            Image cog = CozySkin.AddImage((RectTransform)gear.transform.Find("Label"), "Icon", CozySkin.Gear, CozySkin.Paper, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            cog.preserveAspect = true;
            cog.raycastTarget = false;
            cog.rectTransform.sizeDelta = new Vector2(70f, 70f);
            gear.onClick.AddListener(() =>
            {
                Tap();
                SettingsPanel.Open(false, RefreshSound);
            });

            Button shop = SignButton(_titlePanel, "ShopButton", "SHOP", CozySkin.Terracotta, CozySkin.Paper, CozySkin.Coin,
                new Vector2(0.69f, 0.075f), new Vector2(0.96f, 0.185f), -1f, 40);
            shop.onClick.AddListener(OpenShop);

            Button records = SignButton(_titlePanel, "RecordsButton", "RECORDS", CozySkin.Teal, CozySkin.Paper, FeelSprites.Star,
                new Vector2(0.365f, 0.075f), new Vector2(0.635f, 0.185f), 0f, 38);
            records.onClick.AddListener(OpenRecords);

            Button credits = SignButton(_titlePanel, "CreditsButton", "CREDITS", CozySkin.Wood, CozySkin.Paper, null,
                new Vector2(0.04f, 0.075f), new Vector2(0.31f, 0.185f), 1f, 40);
            credits.onClick.AddListener(() =>
            {
                Tap();
                _credits.gameObject.SetActive(true);
                if (Application.isPlaying) FeelTweens.PopIn(_credits.Find("Card"), 0.7f, 0.3f);
            });
        }

        private void BuildLevels()
        {
            // top: back, and the chapter's sign
            _levelsTop = CozySkin.NewRect("LevelsTop", _safe);
            _levelsTop.anchorMin = new Vector2(0f, 1f);
            _levelsTop.anchorMax = Vector2.one;
            _levelsTop.pivot = new Vector2(0.5f, 1f);
            _levelsTop.sizeDelta = new Vector2(0f, 190f);
            _levelsGroup = _levelsTop.gameObject.AddComponent<CanvasGroup>();

            RectTransform back = RoundButton(_levelsTop, "BackButton", CozySkin.Wood, CozySkin.Back, new Vector2(36f, -36f), 112f);
            back.GetComponent<Button>().onClick.AddListener(() =>
            {
                Tap();
                ShowTitle();
            });

            RectTransform chapter = Sign(_levelsTop, "Chapter", CozySkin.Wood, new Vector2(0.3f, 0.2f), new Vector2(0.7f, 0.88f), 0f);
            _chapterText = Label(chapter, "Text", string.Empty, 50, true, CozySkin.Paper);
            _chapterText.rectTransform.offsetMin = new Vector2(40f, CozySkin.Lip);
            _chapterText.rectTransform.offsetMax = new Vector2(-40f, 0f);
            Fit(_chapterText, 24, 50);
            _chapterText.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.3f);

            // either side of the sign: the chapter before and after
            RectTransform prev = RoundButton(_levelsTop, "ChapterPrev", CozySkin.Wood, CozySkin.Back, Vector2.zero, 104f);
            prev.anchorMin = prev.anchorMax = new Vector2(0.255f, 0.54f);
            prev.pivot = new Vector2(0.5f, 0.5f);
            prev.anchoredPosition = Vector2.zero;
            prev.GetComponent<Button>().onClick.AddListener(() => StepChapter(-1));
            RectTransform next = RoundButton(_levelsTop, "ChapterNext", CozySkin.Wood, CozySkin.Play, Vector2.zero, 104f);
            next.anchorMin = next.anchorMax = new Vector2(0.745f, 0.54f);
            next.pivot = new Vector2(0.5f, 0.5f);
            next.anchoredPosition = Vector2.zero;
            next.GetComponent<Button>().onClick.AddListener(() => StepChapter(1));

            // bottom: the level track on a steel plate, the chosen level's name, and PLAY
            _levelsBottom = CozySkin.NewRect("LevelsBottom", _safe);
            _levelsBottom.anchorMin = Vector2.zero;
            _levelsBottom.anchorMax = new Vector2(1f, 0f);
            _levelsBottom.pivot = new Vector2(0.5f, 0f);
            _levelsBottom.sizeDelta = new Vector2(0f, 470f);
            _bottomGroup = _levelsBottom.gameObject.AddComponent<CanvasGroup>();

            // the track is as wide as the longest chapter needs, so every stop keeps its size and room between them
            int chapters = 1, longest = 0;
            foreach (LevelCatalogue.Entry e in LevelCatalogue.Levels) chapters = Mathf.Max(chapters, e.Chapter);
            for (int c = 1; c <= chapters; c++) longest = Mathf.Max(longest, LevelCatalogue.Levels.Count(e => e.Chapter == c));
            float side = longest > 5 ? 0.05f : 0.14f;
            Image track = CozySkin.AddImage(_levelsBottom, "Track", CozySkin.Plate, CozySkin.Steel, new Vector2(side, 0.36f), new Vector2(1f - side, 0.74f));
            track.type = Image.Type.Sliced;
            track.preserveAspect = false;
            var trackShadow = track.gameObject.AddComponent<Shadow>();
            trackShadow.effectColor = new Color(0f, 0f, 0f, 0.3f);
            trackShadow.effectDistance = new Vector2(0f, -10f);
            Image stripe = CozySkin.AddImage(track.rectTransform, "Hazard", CozySkin.Hazard, Color.white, new Vector2(0f, 1f), Vector2.one);
            stripe.type = Image.Type.Tiled;
            stripe.preserveAspect = false;
            stripe.rectTransform.offsetMin = new Vector2(18f, -26f);
            stripe.rectTransform.offsetMax = new Vector2(-18f, -12f);

            // one page of stops per chapter on the same plate; only the chosen chapter's page shows
            int count = LevelCatalogue.Count;
            _nodes = new RectTransform[count];
            _glows = new GlowPulse[count];
            _locked = new bool[count];
            _chapters = new RectTransform[chapters];
            for (int c = 1; c <= chapters; c++)
            {
                RectTransform page = CozySkin.NewRect("Chapter" + c, track.rectTransform);
                CozySkin.Inset(page, 0f);
                _chapters[c - 1] = page;
                int[] members = Enumerable.Range(0, count).Where(i => LevelCatalogue.Levels[i].Chapter == c).ToArray();
                int n = members.Length;
                for (int j = 0; j + 1 < n; j++)
                    Chevrons(page, (j + 0.5f) / n, (j + 1.5f) / n, LevelCatalogue.Stars(members[j], _stars) > 0, n > 5 ? 1 : 3);
                for (int j = 0; j < n; j++) _nodes[members[j]] = BuildNode(page, members[j], (j + 0.5f) / n);
            }
            ShowChapter(1, false);

            Image label = CozySkin.AddImage(_levelsBottom, "Caption", CozySkin.Ribbon, CozySkin.KraftLight, new Vector2(0.3f, 0.78f), new Vector2(0.7f, 0.91f));
            label.type = Image.Type.Sliced;
            label.preserveAspect = false;
            _caption = Label(label.rectTransform, "Text", string.Empty, 40, true, CozySkin.Marker);
            _caption.rectTransform.offsetMin = new Vector2(44f, 4f);
            _caption.rectTransform.offsetMax = new Vector2(-44f, 0f);
            Fit(_caption, 20, 40);

            Button go = SignButton(_levelsBottom, "PlayLevelButton", "PLAY", CozySkin.Go, CozySkin.Paper, CozySkin.Play,
                new Vector2(0.37f, 0.04f), new Vector2(0.63f, 0.3f), 0f, 72);
            go.onClick.AddListener(Play);
            go.gameObject.AddComponent<GlowPulse>().Init(CozySkin.Paper);
        }

        private RectTransform BuildNode(RectTransform track, int i, float x)
        {
            LevelCatalogue.Entry entry = LevelCatalogue.Levels[i];
            bool locked = _locked[i] = !LevelCatalogue.IsUnlocked(i, _stars);
            int stars = LevelCatalogue.Stars(i, _stars);

            RectTransform node = CozySkin.NewRect("Level" + entry.Number, track);
            node.anchorMin = node.anchorMax = new Vector2(x, 0.58f);
            node.sizeDelta = new Vector2(124f, 134f);
            var face = node.gameObject.AddComponent<Image>();
            face.color = locked ? LockedSteel : stars > 0 ? CozySkin.Go : CozySkin.Wood;
            var button = node.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            int index = i;
            button.onClick.AddListener(() => OnNode(index));
            RectTransform content = CozySkin.NewRect("Face", node);
            CozySkin.Inset(content, 0f);
            CozySkin.StyleRoundButton(face, content);
            if (locked)
            {
                CozySkin.AddImage(content, "Lock", CozySkin.Lock, new Color(1f, 1f, 1f, 0.9f), new Vector2(0.27f, 0.25f), new Vector2(0.73f, 0.75f));
            }
            else
            {
                Text number = Label(content, "Number", entry.Number.ToString(), 64, true, CozySkin.Paper);
                var shadow = number.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.25f);
                shadow.effectDistance = new Vector2(0f, -4f);
            }
            _glows[i] = node.gameObject.AddComponent<GlowPulse>();
            _glows[i].Init(CozySkin.Safety);
            _glows[i].On = false;

            RectTransform tab = CozySkin.NewRect("Stars", node);
            tab.anchorMin = tab.anchorMax = new Vector2(0.5f, 0f);
            tab.sizeDelta = new Vector2(146f, 46f);
            tab.anchoredPosition = new Vector2(0f, -28f);
            var tabImage = tab.gameObject.AddComponent<Image>();
            tabImage.sprite = CozySkin.Panel;
            tabImage.type = Image.Type.Sliced;
            tabImage.color = locked ? new Color(CozySkin.Kraft.r, CozySkin.Kraft.g, CozySkin.Kraft.b, 0.6f) : CozySkin.KraftLight;
            tabImage.raycastTarget = false;
            for (int s = 0; s < LevelCatalogue.MaxStars; s++)
            {
                Image star = CozySkin.AddImage(tab, "Star" + s, FeelSprites.Star, s < stars ? CozySkin.Gold : EmptyStar,
                    new Vector2(0.1f + s * 0.28f, 0.1f), new Vector2(0.34f + s * 0.28f, 0.9f));
                if (s < stars) star.gameObject.AddComponent<Shadow>().effectColor = new Color(0.45f, 0.27f, 0.05f, 0.6f);
            }
            return node;
        }

        // a short run of arrows between two stops: the belt between them, gold once travelled
        private static void Chevrons(RectTransform track, float from, float to, bool travelled, int count)
        {
            const float clear = 0.065f; // half a stop plus a gap, as a fraction of the track
            for (int c = 0; c < count; c++)
            {
                // one arrow sits in the middle of the gap; three spread along it
                float x = count == 1 ? (from + to) * 0.5f : Mathf.Lerp(from + clear, to - clear, (c + 0.5f) / count);
                Image arrow = CozySkin.AddImage(track, "Chevron", CozySkin.Play,
                    travelled ? CozySkin.Gold : new Color(1f, 1f, 1f, 0.28f), new Vector2(x, 0.58f), new Vector2(x, 0.58f));
                arrow.rectTransform.sizeDelta = new Vector2(26f, 26f);
            }
        }

        /// <summary>Opens the shop card; the purse on the map is brought up to date when it closes.</summary>
        public void OpenShop()
        {
            Tap();
            ShopPanel.Open(RefreshCoins);
        }

        /// <summary>Opens this device's campaign records. The global board remains gated on privacy/account decisions.</summary>
        public void OpenRecords()
        {
            Tap();
            RecordsPanel.Open();
        }

        public string CoinCount => _coinCount.text;

        private void RefreshCoins()
        {
            if (_coinCount != null) _coinCount.text = Economy.Wallet.Balance.ToString("N0");
        }

        // the coins, a pill under the stars; a tap opens the shop
        private void BuildCoinCount()
        {
            RectTransform pill = CozySkin.NewRect("CoinCount", _safe);
            pill.anchorMin = pill.anchorMax = pill.pivot = new Vector2(1f, 1f);
            pill.sizeDelta = new Vector2(250f, 96f);
            pill.anchoredPosition = new Vector2(-36f, -36f - 96f - 16f); // under the stars
            var image = pill.gameObject.AddComponent<Image>();
            image.sprite = CozySkin.Panel;
            image.type = Image.Type.Sliced;
            image.color = CozySkin.KraftLight;
            var button = pill.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(OpenShop);
            var shadow = pill.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.3f);
            shadow.effectDistance = new Vector2(0f, -6f);
            Image coin = CozySkin.AddImage(pill, "Coin", CozySkin.Coin, CozySkin.Gold, new Vector2(0.06f, 0.14f), new Vector2(0.36f, 0.86f));
            coin.preserveAspect = true;
            coin.raycastTarget = false;
            _coinCount = Label(pill, "Count", string.Empty, 40, true, CozySkin.Marker);
            _coinCount.rectTransform.anchorMin = new Vector2(0.36f, 0f);
            RefreshCoins();
        }

        private void BuildStarCount()
        {
            RectTransform pill = CozySkin.NewRect("StarCount", _safe);
            pill.anchorMin = pill.anchorMax = pill.pivot = new Vector2(1f, 1f);
            pill.sizeDelta = new Vector2(250f, 96f);
            pill.anchoredPosition = new Vector2(-36f, -36f);
            var image = pill.gameObject.AddComponent<Image>();
            image.sprite = CozySkin.Panel;
            image.type = Image.Type.Sliced;
            image.color = CozySkin.KraftLight;
            image.raycastTarget = false;
            var shadow = pill.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.3f);
            shadow.effectDistance = new Vector2(0f, -6f);
            Image star = CozySkin.AddImage(pill, "Star", FeelSprites.Star, CozySkin.Gold, new Vector2(0.06f, 0.14f), new Vector2(0.36f, 0.86f));
            star.gameObject.AddComponent<Shadow>().effectColor = new Color(0.45f, 0.27f, 0.05f, 0.6f);
            _starCount = Label(pill, "Count", LevelCatalogue.TotalStars(_stars) + " / " + LevelCatalogue.Count * LevelCatalogue.MaxStars,
                40, true, CozySkin.Marker);
            _starCount.rectTransform.anchorMin = new Vector2(0.36f, 0f);
        }

        private void BuildCredits()
        {
            _credits = CozySkin.NewRect("Credits", _safe);
            CozySkin.Inset(_credits, 0f);
            var dim = _credits.gameObject.AddComponent<Image>();
            dim.color = new Color(0.1f, 0.08f, 0.06f, 0.55f); // blocks taps behind the card
            var dimButton = _credits.gameObject.AddComponent<Button>();
            dimButton.transition = Selectable.Transition.None;
            dimButton.onClick.AddListener(() => _credits.gameObject.SetActive(false));

            RectTransform card = CozySkin.NewRect("Card", _credits);
            card.anchorMin = new Vector2(0.27f, 0.2f);
            card.anchorMax = new Vector2(0.73f, 0.8f);
            card.offsetMin = card.offsetMax = Vector2.zero;
            var paper = card.gameObject.AddComponent<Image>();
            paper.sprite = CozySkin.Panel;
            paper.type = Image.Type.Sliced;
            paper.color = CozySkin.KraftLight;
            CozySkin.AddStitch(card, new Color(CozySkin.WoodDark.r, CozySkin.WoodDark.g, CozySkin.WoodDark.b, 0.4f), 14f);
            Text title = Label(card, "Title", "CREDITS", 56, true, CozySkin.Marker);
            title.rectTransform.anchorMin = new Vector2(0f, 0.8f);
            Text body = Label(card, "Body",
                "Type: Nunito, by Vernon Adams and contributors\n(SIL Open Font License 1.1)\n\n" +
                "Particle shapes: Kenney Particle Pack (CC0)\n\nSounds: made in code", 30, false, CozySkin.Marker);
            body.rectTransform.anchorMin = new Vector2(0.06f, 0.22f);
            body.rectTransform.anchorMax = new Vector2(0.94f, 0.8f);
            Fit(body, 18, 30);
            Button close = SignButton(card, "CloseButton", "CLOSE", CozySkin.Wood, CozySkin.Paper, null,
                new Vector2(0.32f, 0.05f), new Vector2(0.68f, 0.19f), 0f, 40);
            close.onClick.AddListener(() =>
            {
                Tap();
                _credits.gameObject.SetActive(false);
            });
            _credits.gameObject.SetActive(false);
        }

        // ---------- Pieces ----------

        // A wooden plank sign (the lip-button shape without a button), optionally crooked.
        private static RectTransform Sign(RectTransform parent, string name, Color wood, Vector2 min, Vector2 max, float tilt)
        {
            Image plank = CozySkin.AddImage(parent, name, CozySkin.Button, wood, min, max);
            plank.type = Image.Type.Sliced;
            plank.preserveAspect = false;
            plank.rectTransform.localRotation = Quaternion.Euler(0f, 0f, tilt);
            var shadow = plank.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.3f);
            shadow.effectDistance = new Vector2(0f, -8f);
            return plank.rectTransform;
        }

        // A sign that is a button: plank face, word, optional icon to its left, pushes down when pressed.
        private static Button SignButton(RectTransform parent, string name, string word, Color wood, Color ink, Sprite icon,
            Vector2 min, Vector2 max, float tilt, int size)
        {
            RectTransform rect = CozySkin.NewRect(name, parent);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.localRotation = Quaternion.Euler(0f, 0f, tilt);
            var face = rect.gameObject.AddComponent<Image>();
            face.color = wood;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            var shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.3f);
            shadow.effectDistance = new Vector2(0f, -8f);
            Text label = Label(rect, "Label", word, size, true, ink);
            CozySkin.StyleButton(face, label);
            Fit(label, 20, size);
            if (icon != null)
            {
                label.rectTransform.offsetMin = new Vector2(size * 1.2f, label.rectTransform.offsetMin.y);
                Image mark = CozySkin.AddImage(label.rectTransform, "Icon", icon, ink, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
                mark.rectTransform.sizeDelta = new Vector2(size * 0.85f, size * 0.85f);
                mark.rectTransform.anchoredPosition = new Vector2(-size * 0.2f, 0f);
            }
            if (Application.isPlaying)
                button.onClick.AddListener(() => FeelTweens.PunchScale(rect, 0.06f, 0.22f));
            return button;
        }

        private static RectTransform RoundButton(RectTransform parent, string name, Color wood, Sprite icon, Vector2 at, float size)
        {
            RectTransform rect = CozySkin.NewRect(name, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = at;
            var face = rect.gameObject.AddComponent<Image>();
            face.color = wood;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            RectTransform content = CozySkin.NewRect("Face", rect);
            CozySkin.Inset(content, 0f);
            CozySkin.StyleRoundButton(face, content);
            CozySkin.AddImage(content, "Icon", icon, CozySkin.Paper, new Vector2(0.24f, 0.24f), new Vector2(0.76f, 0.76f));
            return rect;
        }

        private void RefreshSound()
        {
            bool muted = FeelSettings.Muted;
            _soundLabel.text = muted ? "SOUND OFF" : "SOUND ON";
            _soundIcon.sprite = muted ? CozySkin.SoundOff : CozySkin.SoundOn;
        }

        private void Tap()
        {
            if (_audio != null) _audio.Play(Sfx.UiTap, 0.7f);
        }

        // ---------- Screens ----------

        /// <summary>Slides to level select (at once when not animated).</summary>
        public void ShowLevels(bool animated = true)
        {
            _target = 1f;
            if (_diorama != null) _diorama.ShowLevels(true, animated); // the cameras blend on their own
            if (!animated || !Application.isPlaying) Apply(1f);
            else if (_audio != null) _audio.Play(Sfx.RunStart, 0.5f, 1.1f);
        }

        /// <summary>Slides back to the title screen.</summary>
        public void ShowTitle(bool animated = true)
        {
            _target = 0f;
            if (_diorama != null) _diorama.ShowLevels(false, animated); // the cameras blend on their own
            if (!animated || !Application.isPlaying) Apply(0f);
        }

        // Places everything for a blend between the title (0) and level select (1).
        private void Apply(float blend)
        {
            _blend = blend;
            float t = Mathf.SmoothStep(0f, 1f, blend);
            _titlePanel.anchoredPosition = new Vector2(-860f * t, 0f);
            _titleGroup.alpha = 1f - t;
            _titleGroup.interactable = _titleGroup.blocksRaycasts = blend < 0.01f;
            _levelsTop.anchoredPosition = new Vector2(0f, 240f * (1f - t));
            _levelsBottom.anchoredPosition = new Vector2(0f, -520f * (1f - t));
            _levelsGroup.alpha = _bottomGroup.alpha = t;
            _levelsGroup.interactable = _levelsGroup.blocksRaycasts = blend > 0.99f;
            _bottomGroup.interactable = _bottomGroup.blocksRaycasts = blend > 0.99f;
        }

        /// <summary>Chooses a level on the track; false for a locked one.</summary>
        public bool Select(int index, bool feedback = true)
        {
            if (index < 0 || index >= _nodes.Length) return false;
            if (_locked[index])
            {
                if (feedback && Application.isPlaying)
                {
                    _audio.Play(Sfx.Refused, 0.7f);
                    RectTransform node = _nodes[index];
                    FeelTweens.Run(node, 0.35f, t => node.anchoredPosition = new Vector2(Ease.Punch(t, 3f) * 14f, 0f));
                }
                return false;
            }
            _selected = index;
            for (int i = 0; i < _glows.Length; i++) _glows[i].On = i == index;
            LevelCatalogue.Entry entry = LevelCatalogue.Levels[index];
            ShowChapter(entry.Chapter, false);
            _caption.text = "LEVEL " + entry.Number + "  ·  " + entry.Name.ToUpperInvariant();
            for (int i = 0; i < _nodes.Length; i++)
            {
                if (_locked[i]) continue;
                bool done = LevelCatalogue.Stars(i, _stars) > 0;
                _nodes[i].GetComponent<Image>().color = i == index ? CozySkin.Safety : done ? CozySkin.Go : CozySkin.Wood;
                Transform number = _nodes[i].Find("Face/Number");
                if (number != null) number.GetComponent<Text>().color = i == index ? CozySkin.Marker : CozySkin.Paper;
            }
            if (feedback && Application.isPlaying)
            {
                _audio.Play(Sfx.Select, 0.8f);
                FeelTweens.PunchScale(_nodes[index], 0.12f, 0.3f);
                FeelTweens.PunchScale(_caption.transform.parent, 0.05f, 0.3f);
            }
            return true;
        }

        /// <summary>Shows a chapter's page of the track and its name on the sign.</summary>
        public void ShowChapter(int chapter, bool feedback = true)
        {
            chapter = Mathf.Clamp(chapter, 1, _chapters.Length);
            bool changed = chapter != _chapter;
            _chapter = chapter;
            for (int c = 0; c < _chapters.Length; c++) _chapters[c].gameObject.SetActive(c == chapter - 1);
            _chapterText.text = "CHAPTER " + chapter + "  ·  " + LevelCatalogue.ChapterName(chapter).ToUpperInvariant();
            Transform top = _levelsTop;
            SetArrow(top.Find("ChapterPrev"), chapter > 1);
            SetArrow(top.Find("ChapterNext"), chapter < _chapters.Length);
            if (!changed || !feedback || !Application.isPlaying) return;
            if (_audio != null) _audio.Play(Sfx.Select, 0.6f, 1.1f);
            FeelTweens.PunchScale(_chapterText.transform.parent, 0.05f, 0.3f);
            int k = 0;
            for (int i = 0; i < _nodes.Length; i++)
                if (LevelCatalogue.Levels[i].Chapter == chapter) FeelTweens.PopIn(_nodes[i], 0.3f, 0.3f, 0.04f * k++);
        }

        private static void SetArrow(Transform arrow, bool on)
        {
            if (arrow == null) return;
            arrow.GetComponent<Button>().interactable = on;
            var group = arrow.GetComponent<CanvasGroup>();
            if (group == null) group = arrow.gameObject.AddComponent<CanvasGroup>();
            group.alpha = on ? 1f : 0.35f;
        }

        // the arrows: the next chapter's first open level is chosen if there is one, else the page is only shown
        private void StepChapter(int step)
        {
            int target = Mathf.Clamp(_chapter + step, 1, _chapters.Length);
            if (target == _chapter) return;
            Tap();
            int pick = -1;
            for (int i = 0; i < _nodes.Length; i++)
            {
                if (LevelCatalogue.Levels[i].Chapter != target || _locked[i]) continue;
                pick = i;
                if (LevelCatalogue.Stars(i, _stars) == 0) break; // the first not yet delivered
            }
            ShowChapter(target); // first, so the new page pops in
            if (pick >= 0) Select(pick, false);
        }

        private void OnNode(int index)
        {
            if (index == _selected) Play();
            else Select(index);
        }

        /// <summary>Goes to the chosen level.</summary>
        public void Play()
        {
            string scene = SelectedScene;
            if (scene == null || SceneFlow.Busy) return;
            if (_audio != null) _audio.Play(Sfx.RunStart, 0.7f);
            SceneFlow.Load(scene);
        }

        private void Intro()
        {
            FeelTweens.PopIn(_titlePanel.Find("Logo"), 0.6f, 0.45f, 0.1f);
            FeelTweens.PopIn(_titlePanel.Find("PlayButton"), 0.5f, 0.4f, 0.3f);
            FeelTweens.PopIn(_titlePanel.Find("SoundButton"), 0.5f, 0.4f, 0.4f);
            FeelTweens.PopIn(_titlePanel.Find("SettingsButton"), 0.5f, 0.4f, 0.45f);
            FeelTweens.PopIn(_titlePanel.Find("RecordsButton"), 0.5f, 0.4f, 0.48f);
            FeelTweens.PopIn(_titlePanel.Find("CreditsButton"), 0.5f, 0.4f, 0.5f);
            int k = 0;
            for (int i = 0; i < _nodes.Length; i++)
                if (LevelCatalogue.Levels[i].Chapter == _chapter) FeelTweens.PopIn(_nodes[i], 0.3f, 0.4f, 0.1f + 0.08f * k++);
        }

        // ---------- Life ----------

        private void Update()
        {
            if (Mathf.Abs(_blend - _target) > 0.0001f)
                Apply(Mathf.MoveTowards(_blend, _target, Time.unscaledDeltaTime / SlideSeconds));

            Keyboard keyboard = Keyboard.current; // the Android back button arrives as Escape
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                if (_credits.gameObject.activeSelf) _credits.gameObject.SetActive(false);
                else if (OnLevels) ShowTitle();
            }
        }

        // shrink to fit the box (uGUI only shrinks text that wraps and truncates)
        private static void Fit(Text text, int min, int max)
        {
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = min;
            text.resizeTextMaxSize = max;
        }

        private static Text Label(RectTransform parent, string name, string content, int size, bool heavy, Color colour)
        {
            RectTransform rect = CozySkin.NewRect(name, parent);
            CozySkin.Inset(rect, 0f);
            var text = rect.gameObject.AddComponent<Text>();
            CozySkin.StyleText(text, heavy);
            text.fontSize = size;
            text.color = colour;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }
    }

    /// <summary>
    /// A local campaign leaderboard. It ranks the player's own best level scores and never invents remote players or
    /// submits data; the disabled global tab stays visible until the online leaderboard milestone is approved.
    /// </summary>
    public sealed class RecordsPanel : MonoBehaviour
    {
        public const string RootName = "RecordsPanel";
        public const int SortingOrder = 42;
        private const float CardWidth = 1360f, CardHeight = 900f, RowHeight = 78f;

        private static RecordsPanel _open;
        private RectTransform _content;
        private Text _summary, _empty;
        private int _rowCount;

        private sealed class RecordRow
        {
            public LevelCatalogue.Entry Level;
            public int Score;
            public int Stars;
        }

        public static RecordsPanel Current => _open;
        public static bool IsOpen => _open != null;
        public int RowCount => _rowCount;
        public string Summary => _summary != null ? _summary.text : string.Empty;
        public int TotalScore { get; private set; }

        public static RecordsPanel Open()
        {
            if (_open != null) return _open;
            if (Application.isPlaying) CargoFlowPlanBootstrap.EnsureEventSystem();
            var go = new GameObject(RootName, typeof(RectTransform));
            _open = go.AddComponent<RecordsPanel>();
            _open.Build();
            return _open;
        }

        public void Close()
        {
            if (_open == this) _open = null;
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
        }

        private void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();

            Image dim = CozySkin.AddImage((RectTransform)transform, "Dim", null,
                new Color(CozySkin.Ink.r, CozySkin.Ink.g, CozySkin.Ink.b, 0.68f), Vector2.zero, Vector2.one);
            dim.raycastTarget = true;

            RectTransform card = CozySkin.NewRect("Card", transform);
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(CardWidth, CardHeight);
            card.gameObject.AddComponent<Image>().raycastTarget = true;
            CozySkin.Card(card, CozySkin.Paper, 0f, CozySkin.Kraft, 14f);

            Image ribbon = CozySkin.AddImage(card, "Title", CozySkin.Ribbon, CozySkin.Teal,
                new Vector2(0.30f, 1f), new Vector2(0.70f, 1f));
            ribbon.type = Image.Type.Sliced;
            ribbon.rectTransform.sizeDelta = new Vector2(0f, 90f);
            ribbon.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            Label(ribbon.rectTransform, "Text", "DEPOT RECORDS", 46, CozySkin.Paper);

            Button local = Tab(card, "LocalTab", "LOCAL BESTS", CozySkin.Go, new Vector2(-190f, -112f));
            local.interactable = false;
            Button global = Tab(card, "GlobalTab", "GLOBAL · LATER", CozySkin.Steel, new Vector2(190f, -112f));
            global.interactable = false;

            _summary = Label(card, "Summary", string.Empty, 28, CozySkin.Marker);
            _summary.rectTransform.anchorMin = new Vector2(0.06f, 1f);
            _summary.rectTransform.anchorMax = new Vector2(0.94f, 1f);
            _summary.rectTransform.pivot = new Vector2(0.5f, 1f);
            _summary.rectTransform.sizeDelta = new Vector2(0f, 58f);
            _summary.rectTransform.anchoredPosition = new Vector2(0f, -190f);

            RectTransform tableHeader = CozySkin.NewRect("TableHeader", card);
            tableHeader.anchorMin = new Vector2(0.055f, 1f);
            tableHeader.anchorMax = new Vector2(0.945f, 1f);
            tableHeader.pivot = new Vector2(0.5f, 1f);
            tableHeader.sizeDelta = new Vector2(0f, 48f);
            tableHeader.anchoredPosition = new Vector2(0f, -244f);
            Image tableFace = tableHeader.gameObject.AddComponent<Image>();
            tableFace.sprite = CozySkin.Panel;
            tableFace.type = Image.Type.Sliced;
            tableFace.color = CozySkin.KraftLight;
            Column(tableHeader, "RANK", 0.01f, 0.13f, TextAnchor.MiddleCenter);
            Column(tableHeader, "LEVEL", 0.15f, 0.58f, TextAnchor.MiddleLeft);
            Column(tableHeader, "STARS", 0.62f, 0.78f, TextAnchor.MiddleCenter);
            Column(tableHeader, "BEST SCORE", 0.79f, 0.99f, TextAnchor.MiddleRight);

            RectTransform viewport = CozySkin.NewRect("Viewport", card);
            viewport.anchorMin = new Vector2(0.055f, 0.14f);
            viewport.anchorMax = new Vector2(0.945f, 0.665f);
            viewport.offsetMin = viewport.offsetMax = Vector2.zero;
            var maskImage = viewport.gameObject.AddComponent<Image>();
            maskImage.color = new Color(1f, 1f, 1f, 0.01f);
            var mask = viewport.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            _content = CozySkin.NewRect("Content", viewport);
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.anchoredPosition = Vector2.zero;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = _content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 80f;

            _empty = Label(viewport, "Empty", "NO DELIVERIES RECORDED YET\nYour winning level scores will appear here.", 30, CozySkin.Teal);
            CozySkin.Inset(_empty.rectTransform, 30f);

            Button done = FooterButton(card);
            done.onClick.AddListener(Close);
            Refresh();
            if (Application.isPlaying && !FeelSettings.ReducedMotion) FeelTweens.PopIn(card, 0.8f, 0.25f);
        }

        public void Refresh()
        {
            if (_content == null) return;
            for (int i = _content.childCount - 1; i >= 0; i--)
            {
                Transform child = _content.GetChild(i);
                if (child.name.StartsWith("Record_", StringComparison.Ordinal))
                {
                    if (Application.isPlaying) Destroy(child.gameObject);
                    else DestroyImmediate(child.gameObject);
                }
            }

            var rows = new List<RecordRow>(LevelCatalogue.Count);
            long total = 0;
            int starsTotal = 0;
            foreach (LevelCatalogue.Entry entry in LevelCatalogue.Levels)
            {
                int score = ScoreStore.BestScore(entry.Id);
                int stars = RatingStore.Best(entry.Id);
                total += Math.Max(0, score);
                starsTotal += Mathf.Clamp(stars, 0, LevelCatalogue.MaxStars);
                if (score > 0 || stars > 0) rows.Add(new RecordRow { Level = entry, Score = score, Stars = stars });
            }
            rows.Sort((a, b) =>
            {
                int scoreOrder = b.Score.CompareTo(a.Score);
                if (scoreOrder != 0) return scoreOrder;
                int starOrder = b.Stars.CompareTo(a.Stars);
                return starOrder != 0 ? starOrder : a.Level.Number.CompareTo(b.Level.Number);
            });

            TotalScore = total > int.MaxValue ? int.MaxValue : (int)total;
            _summary.text = "BEST CAMPAIGN SCORE  " + TotalScore.ToString("N0") +
                            "     ·     STARS  " + starsTotal + " / " + (LevelCatalogue.Count * LevelCatalogue.MaxStars) +
                            "     ·     THIS DEVICE ONLY";
            _rowCount = rows.Count;
            _empty.gameObject.SetActive(rows.Count == 0);
            _content.sizeDelta = new Vector2(0f, rows.Count * RowHeight);
            for (int i = 0; i < rows.Count; i++) BuildRow(rows[i], i);
        }

        private void BuildRow(RecordRow record, int index)
        {
            RectTransform row = CozySkin.NewRect("Record_" + index, _content);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.sizeDelta = new Vector2(0f, RowHeight - 6f);
            row.anchoredPosition = new Vector2(0f, -index * RowHeight);
            Image face = row.gameObject.AddComponent<Image>();
            face.sprite = CozySkin.Panel;
            face.type = Image.Type.Sliced;
            face.color = index == 0 ? CozySkin.Safety : (index % 2 == 0 ? CozySkin.Paper : CozySkin.KraftLight);
            face.raycastTarget = false;

            Column(row, (index + 1).ToString("00"), 0.01f, 0.13f, TextAnchor.MiddleCenter, 34, CozySkin.Terracotta);
            Column(row, "LEVEL " + record.Level.Number.ToString("00") + "  ·  " + record.Level.Name.ToUpperInvariant(),
                0.15f, 0.58f, TextAnchor.MiddleLeft, 28, CozySkin.Marker);
            Column(row, record.Stars + " / 3", 0.62f, 0.78f, TextAnchor.MiddleCenter, 28, CozySkin.Teal);
            Column(row, record.Score.ToString("N0"), 0.79f, 0.99f, TextAnchor.MiddleRight, 30, CozySkin.DeepTeal);
        }

        private static Button Tab(RectTransform parent, string name, string text, Color faceColour, Vector2 position)
        {
            RectTransform rect = CozySkin.NewRect(name, parent);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(320f, 68f);
            rect.anchoredPosition = position;
            Image face = rect.gameObject.AddComponent<Image>();
            face.color = faceColour;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            Text label = Label(rect, "Label", text, 28, CozySkin.Paper);
            CozySkin.StyleButton(face, label);
            return button;
        }

        private static Button FooterButton(RectTransform parent)
        {
            RectTransform rect = CozySkin.NewRect("DoneButton", parent);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(300f, 82f);
            rect.anchoredPosition = new Vector2(0f, 18f);
            Image face = rect.gameObject.AddComponent<Image>();
            face.color = CozySkin.Terracotta;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            Text label = Label(rect, "Label", "DONE", 32, CozySkin.Paper);
            CozySkin.StyleButton(face, label);
            return button;
        }

        private static Text Column(RectTransform parent, string text, float left, float right, TextAnchor alignment,
            int size = 27, Color? colour = null)
        {
            RectTransform rect = CozySkin.NewRect("Column_" + text.GetHashCode(), parent);
            rect.anchorMin = new Vector2(left, 0f);
            rect.anchorMax = new Vector2(right, 1f);
            rect.offsetMin = new Vector2(8f, 0f);
            rect.offsetMax = new Vector2(-8f, 0f);
            Text label = Label(rect, "Text", text, size, colour ?? CozySkin.Marker);
            label.alignment = alignment;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 18;
            return label;
        }

        private static Text Label(RectTransform parent, string name, string text, int size, Color colour)
        {
            RectTransform rect = CozySkin.NewRect(name, parent);
            CozySkin.Inset(rect, 0f);
            var label = rect.gameObject.AddComponent<Text>();
            CozySkin.StyleText(label, true);
            label.text = text;
            label.fontSize = size;
            label.color = colour;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 18;
            label.resizeTextMaxSize = size;
            return label;
        }
    }
}
