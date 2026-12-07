using System.Collections.Generic;
using CargoFlow.Visuals;
using Unity.Cinemachine;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

namespace CargoFlow.Gameplay.UI
{
    /// <summary>
    /// The live factory behind the menus: the Level 01 room with its belts running and parcels riding from the source,
    /// through the scanner, into the receiver, over and over, following a spline laid along the belts. Two Cinemachine
    /// cameras hold the poses — one for the title screen (the factory on the right, the menu on the left), one for level
    /// select (the factory centred, like a chapter diorama) — and the brain glides between them, with a gentle handheld
    /// drift from Perlin noise (still under reduced motion). Presentation only; nothing here touches the simulation.
    /// </summary>
    public sealed class MenuDiorama : MonoBehaviour
    {
        public const string RootName = "MenuDiorama", TemplateName = "ParcelTemplate";
        public const float CellsPerSecond = 1f / 0.65f, Interval = 1.7f;
        private const int ParcelCount = 3;
        private const float StartX = 0f, EndX = 4f, LaneZ = 2f;
        private const float Emerge = 0.35f, Sink = 0.4f, BlendSeconds = 1.15f;
        public const string TitleCameraName = "CM_Title", LevelsCameraName = "CM_Levels", PathName = "ParcelPath";

        /// <summary>The board point the camera keeps in view.</summary>
        private static readonly Vector3 Focus = new Vector3(2.1f, 0.35f, 2.2f);

        private struct Pose
        {
            public float Yaw, Pitch, Distance, ScreenX, ScreenY;

            public static Pose Lerp(Pose a, Pose b, float t)
            {
                return new Pose
                {
                    Yaw = Mathf.LerpAngle(a.Yaw, b.Yaw, t), Pitch = Mathf.Lerp(a.Pitch, b.Pitch, t),
                    Distance = Mathf.Lerp(a.Distance, b.Distance, t),
                    ScreenX = Mathf.Lerp(a.ScreenX, b.ScreenX, t), ScreenY = Mathf.Lerp(a.ScreenY, b.ScreenY, t)
                };
            }
        }

        // where on screen the factory sits: x, y as fractions of the screen
        private Pose _title = new Pose { Yaw = -32f, Pitch = 34f, Distance = 10.2f, ScreenX = 0.7f, ScreenY = 0.46f };
        private Pose _levels = new Pose { Yaw = -12f, Pitch = 44f, Distance = 11.8f, ScreenX = 0.5f, ScreenY = 0.6f };

        private Camera _camera;
        private CinemachineBrain _brain;
        private CinemachineCamera _titleCam, _levelsCam;
        private CinemachineBasicMultiChannelPerlin[] _drift;
        private SplineContainer _path;
        private bool _onLevels;
        private CF_BeltScrollDriver _belts;
        private readonly List<Transform> _parcels = new List<Transform>();
        private Vector3 _parcelScale = Vector3.one;
        private float _parcelY;
        private float _clock;

        public Camera Camera => _camera;
        /// <summary>The route the menu parcels ride.</summary>
        public SplineContainer Path => _path;
        /// <summary>True while the level-select camera is (or is becoming) the live one.</summary>
        public bool OnLevels => _onLevels;

        /// <summary>Hands the view to the level-select camera or back to the title one; the brain blends unless told not to.</summary>
        public void ShowLevels(bool levels, bool animated = true)
        {
            _onLevels = levels;
            if (_brain == null) return;
            _brain.DefaultBlend = animated && Application.isPlaying
                ? new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, BlendSeconds)
                : new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
            _titleCam.Priority = levels ? 5 : 20;
            _levelsCam.Priority = levels ? 20 : 5;
        }

        /// <summary>The diorama in the loaded scene, set up on first use; null in a scene without one.</summary>
        public static MenuDiorama Find()
        {
            GameObject root = GameObject.Find(RootName);
            if (root == null) return null;
            var diorama = root.GetComponent<MenuDiorama>();
            if (diorama == null)
            {
                diorama = root.AddComponent<MenuDiorama>();
                diorama.Init();
            }
            return diorama;
        }

        private void Init()
        {
            _camera = GetComponentInChildren<Camera>();
            if (_camera == null) _camera = Camera.main;
            BuildCameras();
            BuildPath();
            _belts = GetComponentInChildren<CF_BeltScrollDriver>();
            if (_belts != null)
            {
                _belts.SetSpeed(CellsPerSecond);
                _belts.Run();
            }
            Transform template = transform.Find(TemplateName);
            if (template == null) return;
            _parcelScale = template.localScale;
            _parcelY = template.position.y;
            for (int i = 0; i < ParcelCount; i++)
            {
                Transform parcel = Instantiate(template.gameObject, transform).transform;
                parcel.name = "MenuParcel" + i;
                parcel.gameObject.SetActive(true);
                _parcels.Add(parcel);
            }
            Place();
        }

        private void Update()
        {
            _clock += Time.unscaledDeltaTime;
            MoveParcels();
            Place();
        }

        private void BuildCameras()
        {
            if (_camera == null) return;
            _brain = _camera.GetComponent<CinemachineBrain>();
            if (_brain == null) _brain = _camera.gameObject.AddComponent<CinemachineBrain>();
            _brain.IgnoreTimeScale = true;
            _brain.UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;
            NoiseSettings drift = GentleDrift();
            _titleCam = VirtualCamera(TitleCameraName, drift);
            _levelsCam = VirtualCamera(LevelsCameraName, drift);
            _drift = new[] { _titleCam.GetComponent<CinemachineBasicMultiChannelPerlin>(), _levelsCam.GetComponent<CinemachineBasicMultiChannelPerlin>() };
            ShowLevels(false, false);
        }

        private CinemachineCamera VirtualCamera(string name, NoiseSettings drift)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var cam = go.AddComponent<CinemachineCamera>();
            LensSettings lens = cam.Lens;
            lens.FieldOfView = _camera.fieldOfView;
            lens.NearClipPlane = _camera.nearClipPlane;
            lens.FarClipPlane = _camera.farClipPlane;
            cam.Lens = lens;
            var perlin = go.AddComponent<CinemachineBasicMultiChannelPerlin>();
            perlin.NoiseProfile = drift;
            perlin.AmplitudeGain = Feel.FeelSettings.ReducedMotion ? 0f : 1f;
            perlin.FrequencyGain = 1f;
            return cam;
        }

        /// <summary>A slow, small handheld drift: a fraction of a degree, a few seconds per sway.</summary>
        public static NoiseSettings GentleDrift()
        {
            var noise = ScriptableObject.CreateInstance<NoiseSettings>();
            noise.name = "CF_GentleDrift";
            noise.hideFlags = HideFlags.DontSave;
            noise.OrientationNoise = new[]
            {
                new NoiseSettings.TransformNoiseParams
                {
                    X = new NoiseSettings.NoiseParams { Frequency = 0.13f, Amplitude = 0.55f },
                    Y = new NoiseSettings.NoiseParams { Frequency = 0.09f, Amplitude = 1.4f },
                    Z = new NoiseSettings.NoiseParams { Frequency = 0.07f, Amplitude = 0.15f }
                }
            };
            noise.PositionNoise = new[]
            {
                new NoiseSettings.TransformNoiseParams
                {
                    X = new NoiseSettings.NoiseParams { Frequency = 0.08f, Amplitude = 0.05f },
                    Y = new NoiseSettings.NoiseParams { Frequency = 0.11f, Amplitude = 0.035f },
                    Z = new NoiseSettings.NoiseParams { Frequency = 0.06f, Amplitude = 0.04f }
                }
            };
            return noise;
        }

        // the parcels' route: out of the source, along the belts, into the receiver
        private void BuildPath()
        {
            Transform existing = transform.Find(PathName);
            _path = existing != null ? existing.GetComponent<SplineContainer>() : null;
            if (_path != null) return;
            var go = new GameObject(PathName);
            go.transform.SetParent(transform, false);
            _path = go.AddComponent<SplineContainer>();
            Transform template = transform.Find(TemplateName);
            float y = template != null ? template.position.y : 0.5f;
            _path.Spline = SplineFactory.CreateLinear(new List<float3>
            {
                new float3(StartX, y, LaneZ), new float3((StartX + EndX) * 0.5f, y, LaneZ), new float3(EndX, y, LaneZ)
            });
        }

        // Each parcel: rises out of the source, rides the belts at the game's own speed, sinks into the receiver, waits.
        private void MoveParcels()
        {
            float ride = (EndX - StartX) / CellsPerSecond;
            float cycle = Interval * ParcelCount;
            for (int i = 0; i < _parcels.Count; i++)
            {
                Transform parcel = _parcels[i];
                float age = (_clock + (ParcelCount - i) * Interval) % cycle;
                float x, scale = 1f, drop = 0f;
                if (age < Emerge)
                {
                    x = StartX;
                    scale = Feel.Ease.OutBack(age / Emerge, 1.6f);
                }
                else if (age < Emerge + ride)
                {
                    x = Mathf.Lerp(StartX, EndX, (age - Emerge) / ride);
                }
                else if (age < Emerge + ride + Sink)
                {
                    float t = (age - Emerge - ride) / Sink;
                    x = EndX;
                    scale = 1f - t * t;
                    drop = 0.15f * t;
                }
                else
                {
                    parcel.gameObject.SetActive(false);
                    continue;
                }
                parcel.gameObject.SetActive(true);
                Vector3 onPath = _path != null
                    ? (Vector3)_path.EvaluatePosition(Mathf.InverseLerp(StartX, EndX, x))
                    : new Vector3(x, _parcelY, LaneZ);
                parcel.position = onPath + Vector3.down * drop;
                parcel.localScale = _parcelScale * Mathf.Max(0.001f, scale);
            }
        }

        // each camera holds its pose for the current screen shape; the brain moves the real camera
        private void Place()
        {
            if (_camera == null) return;
            if (_titleCam == null)
            {
                Hold(_onLevels ? _levels : _title, _camera.transform);
                return;
            }
            Hold(_title, _titleCam.transform);
            Hold(_levels, _levelsCam.transform);
            float gain = Feel.FeelSettings.ReducedMotion ? 0f : 1f;
            foreach (CinemachineBasicMultiChannelPerlin perlin in _drift) if (perlin != null) perlin.AmplitudeGain = gain;
        }

        private void Hold(Pose pose, Transform into)
        {
            Quaternion rotation = Quaternion.Euler(pose.Pitch, pose.Yaw, 0f);
            Vector3 position = Focus - rotation * Vector3.forward * pose.Distance;

            // slide the camera sideways and up so the focus lands at the pose's point on screen
            float halfHeight = Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * pose.Distance;
            float halfWidth = halfHeight * Mathf.Max(0.1f, _camera.aspect);
            position -= rotation * Vector3.right * ((pose.ScreenX - 0.5f) * 2f * halfWidth);
            position -= rotation * Vector3.up * ((pose.ScreenY - 0.5f) * 2f * halfHeight);
            into.SetPositionAndRotation(position, rotation);
        }

        /// <summary>The board's area, for the dust motes.</summary>
        public static Bounds BoardBounds()
        {
            var bounds = new Bounds();
            bounds.SetMinMax(new Vector3(-0.5f, 0f, -0.5f), new Vector3(4.5f, 0f, 4.5f));
            return bounds;
        }
    }
}
