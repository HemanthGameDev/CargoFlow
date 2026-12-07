using System.Collections.Generic;
using System.Linq;
using CargoFlow.Gameplay;
using CargoFlow.Gameplay.Feel;
using CargoFlow.Gameplay.UI;
using CargoFlow.Simulation.Planning;
using CargoFlow.Visuals;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CargoFlow.Tests
{
    /// <summary>The cozy presentation: the UI kit, the level journey and its map, and how a level's HUD and air are dressed.</summary>
    public class CozyUiTests
    {
        private readonly List<GameObject> _made = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _made)
                if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
            GameObject tweens = GameObject.Find("FeelTweens");
            if (tweens != null) Object.DestroyImmediate(tweens);
            if (SettingsPanel.Current != null) Object.DestroyImmediate(SettingsPanel.Current.gameObject);
        }

        // ---------- the kit ----------

        [Test]
        public void Fonts_AreNunito_ExtraBoldAndBlack()
        {
            StringAssert.Contains("Nunito", CozySkin.Font.name);
            StringAssert.Contains("Black", CozySkin.HeavyFont.name);
            Assert.AreNotSame(CozySkin.Font, CozySkin.HeavyFont);
        }

        [Test]
        public void Sprites_AreSlicedSoTheyStretchWithoutBlurringTheirCorners()
        {
            Assert.Greater(CozySkin.Button.border.y, CozySkin.Button.border.w, "the lip is in the bottom border");
            Assert.AreEqual(CozySkin.Button.rect.size, CozySkin.ButtonPressed.rect.size, "up and down swap in place");
            Assert.Greater(CozySkin.Panel.border.x, 0f);
            Assert.Greater(CozySkin.Stitch.border.x, 0f);
            Assert.Greater(CozySkin.Ribbon.border.x, 0f);
            foreach (Sprite icon in new[] { CozySkin.Play, CozySkin.Home, CozySkin.Lock, CozySkin.Box, CozySkin.RoundButton, CozySkin.Glow })
                Assert.IsNotNull(icon);
        }

        [Test]
        public void PressedButton_DropsOntoItsLip_AndComesBackUp()
        {
            Image face;
            Text label;
            Button button = MakeButton(out face, out label);
            CozySkin.StyleButton(face, label);
            var press = button.GetComponent<PressDepth>();

            Assert.AreSame(CozySkin.Button, face.sprite);
            Assert.AreEqual(CozySkin.Lip, label.rectTransform.offsetMin.y, 0.01f, "the label sits on the face, above the lip");
            Assert.AreSame(CozySkin.HeavyFont, label.font);

            press.OnPointerDown(null);
            Assert.IsTrue(press.Pressed);
            Assert.AreSame(CozySkin.ButtonPressed, face.sprite);
            Assert.AreEqual(-(CozySkin.Lip - CozySkin.PressedLip), label.rectTransform.offsetMax.y, 0.01f, "the label goes down with the face");

            press.OnPointerUp(null);
            Assert.IsFalse(press.Pressed);
            Assert.AreSame(CozySkin.Button, face.sprite);
            Assert.AreEqual(0f, label.rectTransform.offsetMax.y, 0.01f);
        }

        [Test]
        public void DisabledButton_DoesNotPushDown()
        {
            Image face;
            Text label;
            Button button = MakeButton(out face, out label);
            CozySkin.StyleButton(face, label);
            button.interactable = false;
            button.GetComponent<PressDepth>().OnPointerDown(null);
            Assert.AreSame(CozySkin.Button, face.sprite);
        }

        [Test]
        public void GlowPulse_RingFollowsWhetherItIsOn()
        {
            Image face;
            Text label;
            Button button = MakeButton(out face, out label);
            var glow = button.gameObject.AddComponent<GlowPulse>();
            glow.Init(Color.white);
            Assert.IsTrue(glow.Ring.enabled);
            glow.On = false;
            Assert.IsFalse(glow.Ring.enabled);
            glow.On = true;
            Assert.IsTrue(glow.Ring.enabled);
        }

        // ---------- the journey ----------

        [Test]
        public void Journey_RunsLevelOneToEight_EachInItsOwnScene()
        {
            Assert.AreEqual(17, LevelCatalogue.Count, "three chapters: 8 + 5 + 4");
            LevelId[] order =
            {
                LevelId.Level01, LevelId.Level02FirstTurn, LevelId.Level03ChooseYourRoute, LevelId.Level04TheCrossroad,
                LevelId.Level05TwoDoors, LevelId.Level06SideRoad, LevelId.Level07SortItOut, LevelId.Level08RushHour
            };
            for (int i = 0; i < order.Length; i++)
            {
                LevelCatalogue.Entry entry = LevelCatalogue.Levels[i];
                Assert.AreEqual(order[i], entry.Level);
                Assert.AreEqual(i + 1, entry.Number);
                Assert.AreEqual(LevelDefinition.Of(entry.Level).Id, entry.Id, "stars are saved under the level's own ID");
                Assert.AreEqual(i, LevelCatalogue.IndexOf(entry.Id));
            }
            Assert.AreEqual(LevelCatalogue.Levels[1].Id, LevelCatalogue.Next(LevelCatalogue.Levels[0].Id).Id);
            Assert.AreEqual(LevelId.Level09LongHaul, LevelCatalogue.Next(LevelCatalogue.Levels[7].Id).Level, "chapter 1 leads into chapter 2");
            Assert.IsNull(LevelCatalogue.Next(LevelCatalogue.Levels[LevelCatalogue.Count - 1].Id), "nothing after the last level");
            Assert.IsNull(LevelCatalogue.Next("DiverterTestBench"), "a test bench is not in the journey");
        }

        [Test]
        public void Journey_OpensEachLevelOnceTheOneBeforeIsDelivered()
        {
            var stars = new Dictionary<string, int>();
            System.Func<string, int> lookup = id => stars.TryGetValue(id, out int s) ? s : 0;

            Assert.IsTrue(LevelCatalogue.IsUnlocked(0, lookup), "the first level is always open");
            Assert.IsFalse(LevelCatalogue.IsUnlocked(1, lookup));
            Assert.AreEqual(0, LevelCatalogue.Current(lookup));

            stars[LevelCatalogue.Levels[0].Id] = 1;
            Assert.IsTrue(LevelCatalogue.IsUnlocked(1, lookup), "one star is enough to go on");
            Assert.IsFalse(LevelCatalogue.IsUnlocked(2, lookup));
            Assert.AreEqual(1, LevelCatalogue.Current(lookup));

            foreach (LevelCatalogue.Entry entry in LevelCatalogue.Levels) stars[entry.Id] = 9; // out of range: clamped
            Assert.AreEqual(LevelCatalogue.Count - 1, LevelCatalogue.Current(lookup), "all delivered: the last one");
            Assert.AreEqual(LevelCatalogue.Count * LevelCatalogue.MaxStars, LevelCatalogue.TotalStars(lookup));
        }

        [Test]
        public void Build_StartsOnTheMap_AndHasEveryLevelScene_DressedForItsLevel()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            Assert.AreEqual(LevelCatalogue.HomeScene, System.IO.Path.GetFileNameWithoutExtension(scenes[0].path), "the build opens on the map");
            Assert.IsTrue(scenes[0].enabled);
            foreach (LevelCatalogue.Entry entry in LevelCatalogue.Levels)
            {
                EditorBuildSettingsScene inBuild = scenes.FirstOrDefault(s => System.IO.Path.GetFileNameWithoutExtension(s.path) == entry.Scene);
                Assert.IsNotNull(inBuild, entry.Scene + " is in the build");
                Assert.IsTrue(inBuild.enabled, entry.Scene);

                Scene scene = EditorSceneManager.OpenPreviewScene(inBuild.path);
                try
                {
                    GameObject root = scene.GetRootGameObjects().Single(r => r.activeSelf && r.name == "CargoFlowPrototype");
                    var selection = root.GetComponent<LevelSelection>();
                    Assert.AreEqual(entry.Level, selection != null ? selection.Level : LevelId.Level01, entry.Scene + " plays its level");
                    Assert.IsNull(root.GetComponent<DiverterTestBench>(), entry.Scene + " is not a test bench");
                    Assert.IsNull(root.GetComponent<MergerTestBench>(), entry.Scene + " is not a test bench");
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
        }

        [Test]
        public void HomeScene_HasTheMenuRoot_AndTheFactoryDioramaBehindIt()
        {
            string path = EditorBuildSettings.scenes[0].path;
            Scene scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                Assert.IsTrue(roots.Any(r => r.name == HomeMenu.SceneRootName));
                GameObject diorama = roots.Single(r => r.name == MenuDiorama.RootName);
                Assert.IsTrue(diorama.GetComponentsInChildren<Camera>(true).Any(c => c.CompareTag("MainCamera")), "the diorama has the camera");
                Transform template = diorama.transform.Find(MenuDiorama.TemplateName);
                Assert.IsNotNull(template, "a parcel to clone");
                Assert.IsFalse(template.gameObject.activeSelf, "the template itself stays hidden");
                Assert.AreEqual(3, diorama.transform.Find("Belts").childCount, "three belts from the source to the receiver");
                Assert.IsNotNull(diorama.GetComponentInChildren<CF_BeltScrollDriver>(true), "the belts can scroll");
                Assert.IsFalse(roots.Any(r => r.name == "CargoFlowPrototype"), "no playable level in the menu");
                Assert.IsEmpty(diorama.GetComponentsInChildren<LevelSelection>(true));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        // ---------- the map ----------

        [Test]
        public void Map_ShowsEveryLevel_LocksTheOnesNotYetOpen_AndChoosesTheNextToPlay()
        {
            var stars = new Dictionary<string, int> { { LevelCatalogue.Levels[0].Id, 3 }, { LevelCatalogue.Levels[1].Id, 1 } };
            HomeMenu menu = HomeMenu.Create(id => stars.TryGetValue(id, out int s) ? s : 0);
            _made.Add(menu.gameObject);

            Assert.AreEqual(LevelCatalogue.Count, menu.NodeCount);
            Assert.IsFalse(menu.IsLocked(0));
            Assert.IsFalse(menu.IsLocked(1));
            Assert.IsFalse(menu.IsLocked(2), "level 2 was delivered, so level 3 is open");
            Assert.IsTrue(menu.IsLocked(3));
            Assert.AreEqual(2, menu.Selected, "the first open level not yet delivered");
            Assert.AreEqual(LevelCatalogue.Levels[2].Scene, menu.SelectedScene);
            StringAssert.Contains("LEVEL 3", menu.Caption);
            Assert.AreEqual("4 / " + LevelCatalogue.Count * LevelCatalogue.MaxStars, menu.StarCount);

            Assert.IsFalse(menu.Select(3), "a locked level cannot be chosen");
            Assert.AreEqual(2, menu.Selected);
            Assert.IsTrue(menu.Select(0));
            Assert.AreEqual(LevelCatalogue.Levels[0].Scene, menu.SelectedScene);

            Transform level4 = menu.Node(3);
            Assert.IsNotNull(level4.Find("Face/Lock"), "a padlock instead of a number");
            Assert.IsNull(level4.Find("Face/Number"));
            Assert.AreEqual(3, level4.parent.Find("Level1/Stars").GetComponentsInChildren<Image>().Count(i => i.color == CozySkin.Gold));
            foreach (Text text in menu.GetComponentsInChildren<Text>(true))
                StringAssert.Contains("Nunito", text.font.name, text.name);
        }

        [Test]
        public void Menu_OpensOnTheTitle_PlayGoesToLevelSelect_AndBackReturns()
        {
            HomeMenu menu = HomeMenu.Create(id => 0);
            _made.Add(menu.gameObject);
            Transform safe = menu.transform.Find("SafeArea");
            var title = safe.Find("TitlePanel").GetComponent<CanvasGroup>();
            var top = safe.Find("LevelsTop").GetComponent<CanvasGroup>();
            var bottom = safe.Find("LevelsBottom").GetComponent<CanvasGroup>();

            Assert.IsFalse(menu.OnLevels);
            Assert.IsTrue(title.interactable && title.blocksRaycasts);
            Assert.IsFalse(top.blocksRaycasts || bottom.blocksRaycasts, "level select takes no taps while hidden");
            Assert.AreEqual(0f, bottom.alpha);

            safe.Find("TitlePanel/PlayButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(menu.OnLevels);
            Assert.IsFalse(title.blocksRaycasts, "the title takes no taps once it slides away");
            Assert.IsTrue(top.interactable && bottom.interactable);
            Assert.AreEqual(1f, bottom.alpha);

            safe.Find("LevelsTop/BackButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(menu.OnLevels);
            Assert.IsTrue(title.interactable);
        }

        [Test]
        public void Credits_OpenOverTheTitle_AndClose()
        {
            HomeMenu menu = HomeMenu.Create(id => 0);
            _made.Add(menu.gameObject);
            Transform safe = menu.transform.Find("SafeArea");
            GameObject credits = safe.Find("Credits").gameObject;
            Assert.IsFalse(credits.activeSelf);
            safe.Find("TitlePanel/CreditsButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(credits.activeSelf);
            StringAssert.Contains("Nunito", credits.transform.Find("Card/Body").GetComponent<Text>().text, "the font is credited");
            credits.transform.Find("Card/CloseButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(credits.activeSelf);
        }

        // Phones and tablets, landscape: nothing runs off the screen, nothing overlaps, every control is thumb-sized.
        [TestCase(1920, 1080)]
        [TestCase(2400, 1080)]
        [TestCase(2340, 1080)]
        [TestCase(2048, 1536)]
        public void Menu_FitsLandscapeScreens_WithoutOverlap(int width, int height)
        {
            HomeMenu menu = HomeMenu.Create(id => 0);
            _made.Add(menu.gameObject);
            var canvas = menu.GetComponent<Canvas>();
            menu.GetComponent<CanvasScaler>().enabled = false;
            canvas.renderMode = RenderMode.WorldSpace; // so the test sets the size the scaler would give this screen
            var root = (RectTransform)menu.transform;
            root.position = Vector3.zero;
            root.localScale = Vector3.one;
            root.sizeDelta = new Vector2(1080f * width / height, 1080f);
            Rect screen = Bounds(root);

            string[] title = { "TitlePanel/Logo", "TitlePanel/PlayButton", "TitlePanel/SoundButton", "TitlePanel/SettingsButton", "TitlePanel/CreditsButton",
                "TitlePanel/ShopButton", "StarCount", "CoinCount" };
            AssertLaidOut(menu, screen, title, new[] { "TitlePanel/PlayButton", "TitlePanel/SoundButton", "TitlePanel/SettingsButton", "TitlePanel/CreditsButton",
                "TitlePanel/ShopButton", "CoinCount" });

            menu.ShowLevels(false);
            for (int chapter = 1; chapter <= menu.ChapterCount; chapter++)
            {
                menu.ShowChapter(chapter, false);
                var levels = new List<string> { "LevelsTop/BackButton", "LevelsTop/ChapterPrev", "LevelsTop/Chapter", "LevelsTop/ChapterNext",
                    "StarCount", "CoinCount", "LevelsBottom/Caption", "LevelsBottom/PlayLevelButton" };
                foreach (LevelCatalogue.Entry entry in LevelCatalogue.Levels.Where(e => e.Chapter == chapter))
                    levels.Add("LevelsBottom/Track/Chapter" + chapter + "/Level" + entry.Number);
                AssertLaidOut(menu, screen, levels.ToArray(), levels.Where(p => p.Contains("Button") || p.Contains("/Level") || p.Contains("ChapterP") || p.Contains("ChapterN")).ToArray());
            }
        }

        [Test]
        public void Map_PagesByChapter_AndTheArrowsStepThroughThem()
        {
            var stars = LevelCatalogue.Levels.Where(e => e.Chapter == 1).ToDictionary(e => e.Id, e => 2);
            HomeMenu menu = HomeMenu.Create(id => stars.TryGetValue(id, out int s) ? s : 0);
            _made.Add(menu.gameObject);
            Assert.AreEqual(3, menu.ChapterCount);
            Assert.AreEqual(2, menu.Chapter, "the next level to play is the first of chapter 2");
            StringAssert.Contains("ON THE JOB", menu.ChapterTitle);
            Transform track = menu.transform.Find("SafeArea/LevelsBottom/Track");
            Assert.IsFalse(track.Find("Chapter1").gameObject.activeSelf);
            Assert.IsTrue(track.Find("Chapter2").gameObject.activeSelf);

            Transform top = menu.transform.Find("SafeArea/LevelsTop");
            top.Find("ChapterPrev").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, menu.Chapter);
            Assert.IsFalse(top.Find("ChapterPrev").GetComponent<Button>().interactable, "no chapter before the first");
            Assert.AreEqual(1, LevelCatalogue.Levels[menu.Selected].Chapter, "a level of the page shown is chosen");

            top.Find("ChapterNext").GetComponent<Button>().onClick.Invoke();
            top.Find("ChapterNext").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(3, menu.Chapter, "a locked chapter can still be looked at");
            Assert.IsTrue(menu.IsLocked(LevelCatalogue.Levels.Count - 1));
            Assert.AreEqual(2, LevelCatalogue.Levels[menu.Selected].Chapter, "but nothing locked is chosen");
            Assert.IsFalse(top.Find("ChapterNext").GetComponent<Button>().interactable);
        }

        private static void AssertLaidOut(HomeMenu menu, Rect screen, string[] paths, string[] controls)
        {
            Transform safe = menu.transform.Find("SafeArea");
            var rects = paths.Select(p => Bounds((RectTransform)safe.Find(p))).ToArray();
            for (int i = 0; i < paths.Length; i++)
            {
                Assert.IsTrue(screen.Contains(rects[i].min) && screen.Contains(rects[i].max), paths[i] + " is on screen: " + rects[i]);
                for (int j = i + 1; j < paths.Length; j++)
                    Assert.IsFalse(rects[i].Overlaps(rects[j]), paths[i] + " overlaps " + paths[j]);
            }
            foreach (string control in controls)
            {
                Rect r = Bounds((RectTransform)safe.Find(control));
                Assert.GreaterOrEqual(Mathf.Min(r.width, r.height), 96f, control + " is big enough to tap"); // ~9 mm on a phone
            }
        }

        private static Rect Bounds(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector2 min = corners[0], max = corners[0];
            foreach (Vector3 c in corners)
            {
                min = Vector2.Min(min, c);
                max = Vector2.Max(max, c);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        // ---------- a level, dressed ----------

        [Test]
        public void LevelHud_IsCozy_AndTheWinCardLeadsOn()
        {
            Scene scene = EditorSceneManager.OpenPreviewScene("Assets/_Game/CargoFlow/Scenes/Dev/CargoFlowCornerLevel.unity");
            try
            {
                Transform board = scene.GetRootGameObjects().Single(r => r.activeSelf && r.name == "CargoFlowPrototype").transform;
                LevelDefinition level = LevelDefinition.Of(board.GetComponent<LevelSelection>().Level);
                var session = new PlanSession(level.CreatePlan());
                var view = board.gameObject.AddComponent<PlanBoardView>();
                view.Init(session, board, null, null, null, board.GetComponent<ConveyorVisualSet>(), board.GetComponent<BoardPresentationStyle>());
                var input = board.gameObject.AddComponent<PlanInputController>();
                var driver = new GameObject("TestBeltDriver");
                SceneManager.MoveGameObjectToScene(driver, scene);
                var run = board.gameObject.AddComponent<RunController>();
                run.Init(session, view, input, board, null, new[] { level.ParcelId }, driver.AddComponent<CF_BeltScrollDriver>(), level);

                PlanHud hud = PlanHud.Create(session, run, level.Title, level.Subtitle, true);
                _made.Add(hud.gameObject);
                var cameraObject = new GameObject("TestCamera");
                _made.Add(cameraObject);
                Camera camera = cameraObject.AddComponent<Camera>();
                GameFeelDirector director = GameFeelDirector.Attach(session, run, view, hud, camera);
                _made.Add(director.gameObject);

                Transform safe = hud.transform.Find("SafeArea");
                foreach (Button button in safe.Find("Tray").GetComponentsInChildren<Button>(true))
                {
                    var image = (Image)button.targetGraphic;
                    Assert.IsNotNull(button.GetComponent<PressDepth>(), button.name);
                    Assert.IsTrue(image.sprite == CozySkin.Button || image.sprite == CozySkin.ButtonPressed, button.name);
                    Text label = button.GetComponentInChildren<Text>(true);
                    Assert.AreSame(CozySkin.HeavyFont, label.font, button.name);
                }
                Assert.IsNotNull(safe.Find("Header/Card/Stitch"), "the header is a stitched card");
                Assert.IsNotNull(safe.Find("Tray/Card"), "the tray is a card");
                Assert.IsNotNull(safe.Find("Tray/StatusBubble"), "the status line sits on a bubble");
                Assert.IsNotNull(safe.Find("Tray/PlanRow/RunButton").GetComponent<GlowPulse>());
                Assert.IsFalse(safe.Find("Tray/PlanRow/RunButton").GetComponent<GlowPulse>().On, "nothing built yet: RUN waits quietly");

                Assert.IsNotNull(safe.Find("WinCard/NextButton"), "a win leads on to the next level");
                Assert.IsNotNull(safe.Find("WinCard/LevelsButton"));
                Assert.IsNotNull(safe.Find("WinCard/Ribbon/Title"));
                Assert.IsNotNull(safe.Find("MenuButton"), "the map is one tap away");
                Transform gear = safe.Find("SettingsButton");
                Assert.IsNotNull(gear, "settings and pause are one tap away");
                Assert.Greater(((RectTransform)gear).anchoredPosition.x, ((RectTransform)safe.Find("MenuButton")).anchoredPosition.x, "the gear sits after the house");
                gear.GetComponent<Button>().onClick.Invoke();
                Assert.IsTrue(SettingsPanel.IsOpen);
                Assert.IsTrue(SettingsPanel.Current.InLevel, "in a level the card is also the pause card");
                SettingsPanel.Current.Close();
                Assert.IsFalse(SettingsPanel.IsOpen);

                CozyAtmosphere air = director.GetComponentInChildren<CozyAtmosphere>();
                Assert.IsNotNull(air);
                Assert.IsTrue(air.Volume.isGlobal);
                Assert.IsTrue(air.Volume.sharedProfile.Has<Vignette>());
                Assert.IsTrue(air.Volume.sharedProfile.Has<ColorAdjustments>());
                Assert.IsTrue(camera.GetUniversalAdditionalCameraData().renderPostProcessing, "the grade is drawn");
                Assert.IsNotNull(air.Motes, "dust motes drift over the board");
                Assert.IsTrue(director.GetComponentInChildren<FeelParticles>().Textured, "soft dust and star sparks");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private Button MakeButton(out Image face, out Text label)
        {
            var go = new GameObject("TestButton", typeof(RectTransform));
            _made.Add(go);
            ((RectTransform)go.transform).sizeDelta = new Vector2(300f, 150f);
            face = go.AddComponent<Image>();
            var button = go.AddComponent<Button>();
            button.targetGraphic = face;
            var labelObject = new GameObject("Label", typeof(RectTransform));
            labelObject.transform.SetParent(go.transform, false);
            var rect = (RectTransform)labelObject.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            label = labelObject.AddComponent<Text>();
            return button;
        }
    }
}
