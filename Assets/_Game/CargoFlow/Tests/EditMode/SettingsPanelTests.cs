using System.Linq;
using CargoFlow.Gameplay;
using CargoFlow.Gameplay.Feel;
using CargoFlow.Gameplay.Tutorial;
using CargoFlow.Gameplay.UI;
using CargoFlow.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CargoFlow.Tests
{
    /// <summary>The settings card, which in a level is also the pause card. Every preference it touches is put back after.</summary>
    public class SettingsPanelTests
    {
        private float _volume, _music;
        private bool _calm, _basics, _sorting;
        private bool[] _pieces;

        [SetUp]
        public void SetUp()
        {
            _volume = FeelSettings.Volume;
            _music = FeelSettings.MusicVolume;
            _calm = FeelSettings.ReducedMotion;
            _basics = TutorialProgress.BasicsDone;
            _sorting = TutorialProgress.SortingSeen;
            _pieces = TutorialProgress.Introduced.Select(TutorialProgress.PieceSeen).ToArray();
        }

        [TearDown]
        public void TearDown()
        {
            if (SettingsPanel.Current != null) Object.DestroyImmediate(SettingsPanel.Current.gameObject);
            GameObject tweens = GameObject.Find("FeelTweens");
            if (tweens != null) Object.DestroyImmediate(tweens);
            FeelSettings.Volume = _volume;
            FeelSettings.MusicVolume = _music;
            FeelSettings.ReducedMotion = _calm;
            TutorialProgress.ResetAll();
            TutorialProgress.BasicsDone = _basics;
            TutorialProgress.SortingSeen = _sorting;
            for (int i = 0; i < _pieces.Length; i++)
                if (_pieces[i]) TutorialProgress.MarkPieceSeen(TutorialProgress.Introduced[i]);
        }

        [Test]
        public void FromTheMenu_ItIsSettingsOnly_AndDoneClosesIt()
        {
            SettingsPanel panel = SettingsPanel.Open(false);
            Assert.IsTrue(SettingsPanel.IsOpen);
            Assert.AreSame(panel, SettingsPanel.Open(false), "one card at a time");
            Assert.IsFalse(panel.InLevel);
            Assert.AreEqual("SETTINGS", Find(panel, "Card/Title/Text").GetComponent<Text>().text);
            Assert.IsNull(Find(panel, "Card/ResumeButton"), "nothing to resume from the menu");
            Assert.IsNull(Find(panel, "Card/RestartButton"));

            bool closed = false;
            Object.DestroyImmediate(panel.gameObject);
            panel = SettingsPanel.Open(false, () => closed = true);
            Find(panel, "Card/DoneButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(closed);
            Assert.IsFalse(SettingsPanel.IsOpen);
        }

        [Test]
        public void InALevel_ItIsThePauseCard_WithResumeRestartAndTheMap()
        {
            SettingsPanel panel = SettingsPanel.Open(true);
            Assert.IsTrue(panel.InLevel);
            Assert.AreEqual("PAUSED", Find(panel, "Card/Title/Text").GetComponent<Text>().text);
            foreach (string name in new[] { "ResumeButton", "RestartButton", "LevelsButton" })
                Assert.IsNotNull(Find(panel, "Card/" + name), name);
            Assert.IsNotNull(Find(panel, "Card/ResumeButton").GetComponent<GlowPulse>(), "RESUME is the one to press");
            Find(panel, "Card/ResumeButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(SettingsPanel.IsOpen);
        }

        [Test]
        public void Sliders_SetMusicAndSoundVolume_AndCalmMotionToggles()
        {
            FeelSettings.ReducedMotion = false;
            SettingsPanel panel = SettingsPanel.Open(false);
            panel.Music.value = 0.25f;
            panel.Sounds.value = 0.4f;
            Assert.AreEqual(0.25f, FeelSettings.MusicVolume, 0.001f);
            Assert.AreEqual(0.4f, FeelSettings.Volume, 0.001f);

            Button calm = Find(panel, "Card/CalmButton").GetComponent<Button>();
            Text state = calm.transform.Find("Label/State").GetComponent<Text>();
            Assert.AreEqual("OFF", state.text);
            calm.onClick.Invoke();
            Assert.IsTrue(FeelSettings.ReducedMotion);
            Assert.AreEqual("ON", state.text);
            calm.onClick.Invoke();
            Assert.IsFalse(FeelSettings.ReducedMotion);
        }

        [Test]
        public void Sliders_OpenOnTheSavedValues()
        {
            FeelSettings.MusicVolume = 0.3f;
            FeelSettings.Volume = 0.6f;
            SettingsPanel panel = SettingsPanel.Open(false);
            Assert.AreEqual(0.3f, panel.Music.value, 0.001f);
            Assert.AreEqual(0.6f, panel.Sounds.value, 0.001f);
        }

        [Test]
        public void HowToPlay_BringsTheTipsBack()
        {
            TutorialProgress.BasicsDone = true;
            TutorialProgress.MarkPieceSeen(PieceKind.Diverter);
            SettingsPanel panel = SettingsPanel.Open(false);
            Find(panel, "Card/TipsButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(TutorialProgress.BasicsDone);
            Assert.IsFalse(TutorialProgress.PieceSeen(PieceKind.Diverter));
            Assert.IsTrue(SettingsPanel.IsOpen, "out of the first level the card stays open");
        }

        // The card fits a phone and a tablet, nothing on it overlaps, and every control is thumb-sized.
        [TestCase(1920, 1080, true)]
        [TestCase(2400, 1080, true)]
        [TestCase(2048, 1536, true)]
        [TestCase(1920, 1080, false)]
        public void Card_FitsTheScreen_AndItsControlsAreThumbSized(int width, int height, bool inLevel)
        {
            SettingsPanel panel = SettingsPanel.Open(inLevel);
            panel.GetComponent<CanvasScaler>().enabled = false;
            panel.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var root = (RectTransform)panel.transform;
            root.position = Vector3.zero;
            root.localScale = Vector3.one;
            root.sizeDelta = new Vector2(1080f * width / height, 1080f);
            Rect screen = Bounds(root);
            Rect card = Bounds((RectTransform)Find(panel, "Card"));
            Assert.IsTrue(screen.Contains(card.min) && screen.Contains(card.max), "the card is on screen: " + card);

            string[] parts = inLevel
                ? new[] { "MusicRow", "SoundRow", "CalmButton", "TipsButton", "RestartButton", "LevelsButton", "ResumeButton" }
                : new[] { "MusicRow", "SoundRow", "CalmButton", "TipsButton", "DoneButton" };
            Rect[] rects = parts.Select(p => Bounds((RectTransform)Find(panel, "Card/" + p))).ToArray();
            for (int i = 0; i < parts.Length; i++)
            {
                Assert.IsTrue(card.Contains(rects[i].min) && card.Contains(rects[i].max), parts[i] + " is on the card");
                Assert.GreaterOrEqual(Mathf.Min(rects[i].width, rects[i].height), 96f, parts[i] + " is big enough to tap");
                for (int j = i + 1; j < parts.Length; j++)
                    Assert.IsFalse(rects[i].Overlaps(rects[j]), parts[i] + " overlaps " + parts[j]);
            }
        }

        private static Transform Find(SettingsPanel panel, string path) { return panel.transform.Find(path); }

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
    }
}
