using UnityEngine;
using UnityEngine.SceneManagement;

namespace CargoFlow.Gameplay.Feel
{
    public enum MusicScene { None, Menu, Level }

    /// <summary>
    /// The game's music, kept playing across scene changes. The menu has its own loop; a level plays the Planning and Run
    /// loops together, in sync from the same sample, and cross-fades between them as the belts start and stop, so the
    /// drums and the rolling bells come in over the same chords rather than a new song starting. It ducks under the win
    /// and fail stingers, follows the Music volume and the mute switch, and on a phone falls silent while the app is in
    /// the background. Presentation only: it reads the run's mode and changes nothing.
    /// </summary>
    public sealed class MusicDirector : MonoBehaviour
    {
        public const string MenuClip = "Audio/Music/music_menu", PlanClip = "Audio/Music/music_plan", RunClip = "Audio/Music/music_run";
        private const float Level = 0.8f, FadePerSecond = 0.65f, DuckLevel = 0.3f;

        private static MusicDirector _instance;
        private AudioSource _menu, _plan, _run;
        private RunController _runner;
        private bool _haveMenu, _havePlan;
        private float _duckUntil, _duck = 1f;

        public static MusicDirector Instance => _instance;
        public MusicScene Scene { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (_instance != null) return;
            var go = new GameObject("Music");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<MusicDirector>();
        }

        /// <summary>How loud each loop should be (menu, planning, run), before volume and ducking.</summary>
        public static Vector3 Layers(MusicScene scene, bool running)
        {
            switch (scene)
            {
                case MusicScene.Menu: return new Vector3(1f, 0f, 0f);
                case MusicScene.Level: return running ? new Vector3(0f, 0f, 1f) : new Vector3(0f, 1f, 0f);
                default: return Vector3.zero;
            }
        }

        /// <summary>Lowers the music for a moment (a stinger is playing).</summary>
        public static void Duck(float seconds)
        {
            if (_instance == null) return;
            _instance._duckUntil = Time.unscaledTime + Mathf.Max(0.5f, seconds * 0.85f);
        }

        private void Awake()
        {
            _menu = Source(MenuClip);
            _plan = Source(PlanClip);
            _run = Source(RunClip);
            SceneManager.sceneLoaded += OnSceneLoaded;
            Look();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_instance == this) _instance = null;
        }

        private AudioSource Source(string path)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = Resources.Load<AudioClip>(path);
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.priority = 0; // never stolen by a burst of effects
            return source;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) { Look(); }

        // what is on screen: a level has a run controller (made by the plan bootstrap), the map has the home menu
        private void Look()
        {
            _runner = FindFirstObjectByType<RunController>();
            if (_runner != null) Scene = MusicScene.Level;
            else if (FindFirstObjectByType<UI.HomeMenu>() != null) Scene = MusicScene.Menu;
            else Scene = MusicScene.None;
        }

        private void Update()
        {
            // the plan bootstrap adds the run controller a frame after a level loads
            if (Scene != MusicScene.Level && _runner == null && Time.frameCount % 15 == 0) Look();
            if (Scene == MusicScene.Level && _runner == null) Look();

            bool running = _runner != null && _runner.Mode == PlayMode.Run;
            Vector3 layers = Layers(Scene, running);
            StartIfNeeded(layers);

            _duck = Mathf.MoveTowards(_duck, Time.unscaledTime < _duckUntil ? DuckLevel : 1f, Time.unscaledDeltaTime * 1.5f);
            float master = FeelSettings.Muted ? 0f : FeelSettings.MusicVolume * Level * _duck;
            float step = Time.unscaledDeltaTime * FadePerSecond;
            Fade(_menu, layers.x * master, step);
            Fade(_plan, layers.y * master, step);
            Fade(_run, layers.z * master, step);
        }

        private void StartIfNeeded(Vector3 layers)
        {
            if (layers.x > 0f && !_haveMenu && _menu.clip != null)
            {
                _menu.timeSamples = 0;
                _menu.Play();
                _haveMenu = true;
            }
            if ((layers.y > 0f || layers.z > 0f) && !_havePlan && _plan.clip != null && _run.clip != null)
            {
                // both layers from the same sample, so they stay in step for as long as they play
                double at = AudioSettings.dspTime + 0.12;
                _plan.timeSamples = 0;
                _run.timeSamples = 0;
                _plan.PlayScheduled(at);
                _run.PlayScheduled(at);
                _havePlan = true;
            }
        }

        private void Fade(AudioSource source, float target, float step)
        {
            source.volume = Mathf.MoveTowards(source.volume, target, step);
            if (source.volume > 0f || target > 0f) return;
            // fully faded out and not wanted: stop it, so it starts from the top next time
            if (source == _menu && _haveMenu) { _menu.Stop(); _haveMenu = false; }
            if (source == _run && _havePlan && _plan.volume <= 0f && Layers(Scene, false).y <= 0f)
            {
                _plan.Stop();
                _run.Stop();
                _havePlan = false;
            }
        }

        // on a phone, the music stops while the app is in the background
        private void OnApplicationPause(bool paused)
        {
            if (Application.isMobilePlatform) AudioListener.pause = paused;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (Application.isMobilePlatform) AudioListener.pause = !focused;
        }
    }
}
