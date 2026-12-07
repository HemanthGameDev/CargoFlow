using System;
using System.Collections.Generic;
using UnityEngine;

namespace CargoFlow.Gameplay.Feel
{
    /// <summary>Easing curves for presentation tweens. t runs 0..1.</summary>
    public static class Ease
    {
        public static float OutCubic(float t) { t = 1f - t; return 1f - t * t * t; }
        public static float InOutSine(float t) { return 0.5f - 0.5f * Mathf.Cos(Mathf.PI * t); }

        /// <summary>Overshoots past 1 and settles: the "pop" of something landing.</summary>
        public static float OutBack(float t, float overshoot = 1.70158f)
        {
            t -= 1f;
            return 1f + t * t * ((overshoot + 1f) * t + overshoot);
        }

        /// <summary>A damped spring that starts at 1 and wobbles back to 0: a punch.</summary>
        public static float Punch(float t, float wobbles = 2.5f)
        {
            if (t >= 1f) return 0f;
            return Mathf.Sin(t * Mathf.PI * 2f * wobbles) * (1f - t) * (1f - t);
        }
    }

    /// <summary>
    /// A small tween runner for presentation feedback: scale punches and timed callbacks. One per scene, created on
    /// demand. Runs on unscaled time so UI juice keeps working when a run is paused. It never touches simulation state,
    /// and a tween whose target has been destroyed simply ends.
    /// </summary>
    public sealed class FeelTweens : MonoBehaviour
    {
        private sealed class Tween
        {
            public UnityEngine.Object Owner;   // the tween ends if this is destroyed
            public float Delay;
            public float Duration;
            public float Time;
            public Action<float> Step;         // receives 0..1
            public Action Done;
        }

        private static FeelTweens _instance;
        private readonly List<Tween> _tweens = new List<Tween>();
        private readonly Dictionary<Transform, Vector3> _restScale = new Dictionary<Transform, Vector3>();

        private static FeelTweens Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("FeelTweens");
                    _instance = go.AddComponent<FeelTweens>();
                }
                return _instance;
            }
        }

        /// <summary>Calls step with 0..1 over the duration, after an optional delay; then done.</summary>
        public static void Run(UnityEngine.Object owner, float duration, Action<float> step, float delay = 0f, Action done = null)
        {
            if (step == null) return;
            Instance._tweens.Add(new Tween { Owner = owner, Duration = Mathf.Max(0.0001f, duration), Delay = delay, Step = step, Done = done });
        }

        /// <summary>
        /// Wobbles the scale by the given fraction and returns it to rest. Punching a transform that is already punching
        /// restarts from its true rest scale, so repeated taps never make it grow.
        /// </summary>
        public static void PunchScale(Transform target, float amount, float duration = 0.35f, float delay = 0f)
        {
            if (target == null) return;
            FeelTweens runner = Instance;
            if (!runner._restScale.TryGetValue(target, out Vector3 rest))
            {
                rest = target.localScale;
                runner._restScale[target] = rest;
            }
            Run(target, duration, t =>
            {
                if (target == null) return;
                float k = 1f + amount * Ease.Punch(t);
                target.localScale = rest * k;
            }, delay, () =>
            {
                if (target == null) return;
                target.localScale = rest;
                runner.ForgetRestIfIdle(target);
            });
        }

        /// <summary>Grows from a fraction of its rest scale to rest with an overshoot: something appearing.</summary>
        public static void PopIn(Transform target, float from = 0.6f, float duration = 0.28f, float delay = 0f)
        {
            if (target == null) return;
            FeelTweens runner = Instance;
            if (!runner._restScale.TryGetValue(target, out Vector3 rest))
            {
                rest = target.localScale;
                runner._restScale[target] = rest;
            }
            target.localScale = rest * from;
            Run(target, duration, t =>
            {
                if (target == null) return;
                target.localScale = rest * Mathf.LerpUnclamped(from, 1f, Ease.OutBack(t, 2.2f));
            }, delay, () =>
            {
                if (target == null) return;
                target.localScale = rest;
                runner.ForgetRestIfIdle(target);
            });
        }

        /// <summary>
        /// Falls straight down from above onto its resting place, stretched a little while falling, then squashes and
        /// settles on landing: a piece being set down on the board. landed runs at touchdown (sound, dust).
        /// </summary>
        public static void DropIn(Transform target, float height = 1.2f, float duration = 0.3f, Action landed = null)
        {
            if (target == null)
            {
                landed?.Invoke();
                return;
            }
            FeelTweens runner = Instance;
            if (!runner._restScale.TryGetValue(target, out Vector3 rest))
            {
                rest = target.localScale;
                runner._restScale[target] = rest;
            }
            Vector3 home = target.localPosition;
            Vector3 lift = target.parent != null ? target.parent.InverseTransformVector(Vector3.up * height) : Vector3.up * height;
            target.localPosition = home + lift;
            target.localScale = new Vector3(rest.x * 0.92f, rest.y * 1.1f, rest.z * 0.92f);
            Run(target, duration, t =>
            {
                if (target == null) return;
                target.localPosition = home + lift * (1f - t * t); // accelerating, like a real drop
            }, 0f, () =>
            {
                if (target == null) return;
                target.localPosition = home;
                landed?.Invoke();
                Run(target, 0.3f, t =>
                {
                    if (target == null) return;
                    float s = 0.18f * Ease.Punch(t, 1.5f);
                    target.localScale = new Vector3(rest.x * (1f + s), rest.y * (1f - s), rest.z * (1f + s));
                }, 0f, () =>
                {
                    if (target == null) return;
                    target.localScale = rest;
                    runner.ForgetRestIfIdle(target);
                });
            });
        }

        /// <summary>
        /// Sets a piece down onto its cell from above, as seen by the camera: it starts up the line between the cell and the
        /// camera (a little larger, nearer the eye, a quarter-turn off), falls along it with gravity while turning square,
        /// then lands with a squash. On a tilted perspective camera a straight world-down fall reads as a slide across the
        /// board; this reads as being lowered onto it. <paramref name="eye"/> is the camera position.
        /// </summary>
        public static void SetDown(Transform target, Vector3 eye, float distance = 1.7f, float duration = 0.34f, Action landed = null)
        {
            if (target == null)
            {
                landed?.Invoke();
                return;
            }
            FeelTweens runner = Instance;
            if (!runner._restScale.TryGetValue(target, out Vector3 rest))
            {
                rest = target.localScale;
                runner._restScale[target] = rest;
            }
            Vector3 home = target.localPosition;
            Quaternion restRotation = target.localRotation;
            Vector3 toEye = eye - target.position;
            Vector3 way = toEye.sqrMagnitude > 1e-4f ? (Vector3.up * 0.45f + toEye.normalized * 0.55f).normalized : Vector3.up;
            Vector3 lift = target.parent != null ? target.parent.InverseTransformVector(way * distance) : way * distance;
            const float Twist = 24f, Grow = 0.22f;
            Apply(target, home, lift, restRotation, rest, 0f, Twist, Grow);
            Run(target, duration, t =>
            {
                if (target == null) return;
                Apply(target, home, lift, restRotation, rest, t, Twist, Grow);
            }, 0f, () =>
            {
                if (target == null) return;
                target.localPosition = home;
                target.localRotation = restRotation;
                landed?.Invoke();
                Run(target, 0.32f, t =>
                {
                    if (target == null) return;
                    float s = 0.2f * Ease.Punch(t, 1.6f);
                    target.localScale = new Vector3(rest.x * (1f + s), rest.y * (1f - s), rest.z * (1f + s));
                }, 0f, () =>
                {
                    if (target == null) return;
                    target.localScale = rest;
                    runner.ForgetRestIfIdle(target);
                });
            });
        }

        private static void Apply(Transform target, Vector3 home, Vector3 lift, Quaternion restRotation, Vector3 rest, float t,
            float twist, float grow)
        {
            float fall = t * t;                       // accelerating, like a real drop
            float square = Ease.OutCubic(Mathf.Clamp01(t * 1.25f)); // turns square a little before it lands
            target.localPosition = home + lift * (1f - fall);
            target.localRotation = Quaternion.AngleAxis(twist * (1f - square), Vector3.up) * restRotation;
            float k = 1f + grow * (1f - fall);
            target.localScale = new Vector3(rest.x * k * 0.94f, rest.y * k * 1.06f, rest.z * k * 0.94f);
        }

        /// <summary>Lifts a copy of a piece being taken away up off the board while it shrinks, then removes the copy.</summary>
        public static void LiftAway(Transform piece, float height = 0.9f, float duration = 0.28f)
        {
            if (piece == null) return;
            Transform ghost = UnityEngine.Object.Instantiate(piece.gameObject, piece.parent != null ? piece.parent.parent : null).transform;
            ghost.name = "LiftedPiece";
            ghost.SetPositionAndRotation(piece.position, piece.rotation);
            ghost.localScale = piece.lossyScale;
            foreach (Collider c in ghost.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            Vector3 from = ghost.position, scale = ghost.localScale;
            Run(ghost, duration, t =>
            {
                if (ghost == null) return;
                float e = Ease.OutCubic(t);
                ghost.position = from + Vector3.up * height * e;
                ghost.localScale = scale * (1f - t * t);
            }, 0f, () =>
            {
                if (ghost != null) UnityEngine.Object.Destroy(ghost.gameObject);
            });
        }

        // Only forget the rest scale once nothing else is still moving this transform, or an overlapping punch would
        // record its mid-wobble scale as the new rest.
        private void ForgetRestIfIdle(Transform target)
        {
            foreach (Tween tween in _tweens)
            {
                if (ReferenceEquals(tween.Owner, target)) return;
            }
            _restScale.Remove(target);
        }

        private readonly List<Transform> _deadKeys = new List<Transform>();

        private void ForgetDestroyedRests()
        {
            _deadKeys.Clear();
            foreach (Transform key in _restScale.Keys)
            {
                if (key == null) _deadKeys.Add(key);
            }
            foreach (Transform key in _deadKeys) _restScale.Remove(key);
        }

        private void Update()
        {
            bool anyDestroyed = false;
            float dt = UnityEngine.Time.unscaledDeltaTime;
            for (int i = _tweens.Count - 1; i >= 0; i--)
            {
                Tween tween = _tweens[i];
                if (tween.Owner == null && !ReferenceEquals(tween.Owner, null))
                {
                    _tweens.RemoveAt(i); // its object is gone
                    anyDestroyed = true;
                    continue;
                }
                if (tween.Delay > 0f)
                {
                    tween.Delay -= dt;
                    if (tween.Delay > 0f) continue;
                    dt = -tween.Delay; // the rest of this frame
                    tween.Delay = 0f;
                }
                tween.Time += dt;
                float t = Mathf.Clamp01(tween.Time / tween.Duration);
                tween.Step(t);
                if (t >= 1f)
                {
                    _tweens.RemoveAt(i);
                    tween.Done?.Invoke();
                }
                dt = UnityEngine.Time.unscaledDeltaTime;
            }
            if (anyDestroyed) ForgetDestroyedRests();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}
