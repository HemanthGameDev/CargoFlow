using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Splines;

namespace CargoFlow.Gameplay.Feel
{
    /// <summary>
    /// A short establishing shot when a level opens: a Cinemachine camera rides a spline from beside the depot, over the
    /// board, and the brain blends it into the framed play view. Then everything is handed back exactly as it was — the
    /// framing and camera-juice components take the camera again and the board accepts taps. A tap skips it; reduced
    /// motion leaves it out. Presentation only.
    /// </summary>
    public sealed class LevelIntroCamera : MonoBehaviour
    {
        public const float HoldSeconds = 0.4f, RideSeconds = 1.7f, BlendSeconds = 0.75f;

        private Camera _camera;
        private Vector3 _depot, _centre;
        private readonly List<Behaviour> _paused = new List<Behaviour>();
        private CinemachineBrain _brain;
        private CinemachineCamera _ride, _play;
        private CinemachineSplineDolly _dolly;
        private Pose _final;
        private bool _done;

        /// <summary>True until the shot has finished (or been skipped) and the camera is back in the game's hands.</summary>
        public bool Playing => !_done;
        public SplineContainer Path { get; private set; }

        /// <summary>
        /// Starts the shot on this camera. Components passed in pause while it plays (the board's input, the framing,
        /// the camera juice) and resume after. Returns null when reduced motion is on.
        /// </summary>
        public static LevelIntroCamera Play(Camera camera, Vector3 depot, Vector3 boardCentre, params Behaviour[] pause)
        {
            if (camera == null || FeelSettings.ReducedMotion) return null;
            var intro = new GameObject("LevelIntro").AddComponent<LevelIntroCamera>();
            intro._camera = camera;
            intro._depot = depot;
            intro._centre = boardCentre;
            foreach (Behaviour b in pause)
            {
                if (b == null || !b.enabled) continue;
                intro._paused.Add(b);
            }
            intro.StartCoroutine(intro.Run());
            return intro;
        }

        /// <summary>The spline the shot rides: from beside the depot, up and over, to the play view.</summary>
        public static Spline RouteTo(Vector3 depot, Vector3 centre, Vector3 final)
        {
            Vector3 away = depot - centre;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.right;
            Vector3 side = Vector3.Cross(Vector3.up, away);
            Vector3 start = depot + away * 2.2f + Vector3.up * 1.3f + side * 0.6f;
            Vector3 middle = Vector3.Lerp(start, final, 0.5f) + Vector3.up * 1.4f - side * 1.2f;
            return SplineFactory.CreateCatmullRom(new List<float3> { start, middle, final });
        }

        private IEnumerator Run()
        {
            // let the framing place the camera for this screen first: that pose is where the shot ends
            yield return null;
            yield return new WaitForEndOfFrame();
            if (_camera == null) { Finish(); yield break; }
            _final = new Pose(_camera.transform.position, _camera.transform.rotation);
            foreach (Behaviour b in _paused) b.enabled = false;
            Build();
            // the shot holds on the depot while the loading shutter rolls up, then rides
            float waited = 0f;
            while (UI.SceneFlow.Busy && waited < 3f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            float t = 0f;
            bool handedOver = false;
            while (t < HoldSeconds + RideSeconds + BlendSeconds + 0.1f)
            {
                if (Skipped()) break;
                t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f); // a loading hitch must not skip the shot
                float ride = Mathf.Clamp01((t - HoldSeconds) / RideSeconds);
                _dolly.CameraPosition = Ease.InOutSine(ride);
                if (!handedOver && t >= HoldSeconds + RideSeconds * 0.7f)
                {
                    _play.Priority = 30; // the brain blends the ride into the play view
                    handedOver = true;
                }
                yield return null;
            }
            Finish();
        }

        private static bool Skipped()
        {
            Pointer pointer = Pointer.current;
            return pointer != null && pointer.press.wasPressedThisFrame;
        }

        private void Build()
        {
            Path = new GameObject("IntroPath").AddComponent<SplineContainer>();
            Path.transform.SetParent(transform, false);
            Path.Spline = RouteTo(_depot, _centre, _final.position);

            var focus = new GameObject("IntroFocus").transform;
            focus.SetParent(transform, false);
            focus.position = _centre;

            _ride = VirtualCamera("CM_IntroRide", 20);
            _dolly = _ride.gameObject.AddComponent<CinemachineSplineDolly>();
            _dolly.Spline = Path;
            _dolly.PositionUnits = PathIndexUnit.Normalized;
            _dolly.CameraPosition = 0f;
            _dolly.CameraRotation = CinemachineSplineDolly.RotationMode.Default;
            var aim = _ride.gameObject.AddComponent<CinemachineRotationComposer>();
            aim.Damping = Vector2.zero;
            _ride.Target.TrackingTarget = focus;

            _play = VirtualCamera("CM_IntroPlay", 10);
            _play.transform.SetPositionAndRotation(_final.position, _final.rotation);

            _brain = _camera.GetComponent<CinemachineBrain>();
            if (_brain == null) _brain = _camera.gameObject.AddComponent<CinemachineBrain>();
            _brain.enabled = true;
            _brain.IgnoreTimeScale = true;
            _brain.UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;
            _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, BlendSeconds);
        }

        private CinemachineCamera VirtualCamera(string name, int priority)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var cam = go.AddComponent<CinemachineCamera>();
            LensSettings lens = cam.Lens;
            lens.FieldOfView = _camera.fieldOfView;
            lens.NearClipPlane = _camera.nearClipPlane;
            lens.FarClipPlane = _camera.farClipPlane;
            cam.Lens = lens;
            cam.Priority = priority;
            return cam;
        }

        private void Finish()
        {
            if (_done) return;
            _done = true;
            if (_brain != null) { _brain.enabled = false; Destroy(_brain); } // the game's own camera code takes over again
            if (_camera != null && _final.rotation != default(Quaternion))
                _camera.transform.SetPositionAndRotation(_final.position, _final.rotation);
            foreach (Behaviour b in _paused) if (b != null) b.enabled = true;
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (!_done) foreach (Behaviour b in _paused) if (b != null) b.enabled = true;
        }
    }
}
