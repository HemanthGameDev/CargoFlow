using UnityEngine;

namespace CargoFlow.Gameplay.Feel
{
    /// <summary>
    /// Small, additive camera feedback on top of whatever places the camera (BoardCameraFraming): a trauma-based shake for
    /// a failed run and a gentle field-of-view push-in for a win. Each frame it removes what it added last frame before
    /// adding the new offset; if something else has moved the camera in between, that pose is taken as the new rest.
    /// Reduced motion turns it off. Presentation only.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    [RequireComponent(typeof(Camera))]
    public sealed class CameraJuice : MonoBehaviour
    {
        private const float MaxShake = 0.06f;      // metres at full trauma
        private const float MaxTilt = 0.6f;        // degrees at full trauma
        private const float TraumaDecay = 1.6f;    // per second

        private Camera _camera;
        private float _trauma;
        private float _kick;                       // degrees of field of view to take off, eased back to 0
        private float _kickTime, _kickDuration;
        private Vector3 _appliedPosition;
        private Vector3 _writtenPosition;
        private Quaternion _appliedRotation = Quaternion.identity;
        private Quaternion _writtenRotation;
        private float _appliedFov;
        private float _writtenFov;
        private bool _hasWritten;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        /// <summary>Adds shake, 0..1. Repeated hits add up to 1.</summary>
        public void Shake(float amount)
        {
            if (FeelSettings.ReducedMotion) return;
            _trauma = Mathf.Clamp01(_trauma + amount);
        }

        /// <summary>Narrows the view by some degrees, then eases back over the duration: a soft push-in.</summary>
        public void PushIn(float degrees, float duration)
        {
            if (FeelSettings.ReducedMotion) return;
            _kick = degrees;
            _kickDuration = Mathf.Max(0.01f, duration);
            _kickTime = 0f;
        }

        private void LateUpdate()
        {
            // Take back last frame's offset, unless something else has placed the camera since.
            Vector3 restPosition = transform.position;
            Quaternion restRotation = transform.rotation;
            float restFov = _camera.fieldOfView;
            if (_hasWritten)
            {
                if (transform.position == _writtenPosition) restPosition = _writtenPosition - _appliedPosition;
                if (transform.rotation == _writtenRotation) restRotation = _writtenRotation * Quaternion.Inverse(_appliedRotation);
                if (Mathf.Approximately(_camera.fieldOfView, _writtenFov)) restFov = _writtenFov - _appliedFov;
            }

            float dt = Time.unscaledDeltaTime;
            _trauma = Mathf.Max(0f, _trauma - TraumaDecay * dt);
            float shake = _trauma * _trauma;
            float time = Time.unscaledTime * 22f;
            _appliedPosition = shake * MaxShake * new Vector3(
                Mathf.PerlinNoise(time, 0.3f) * 2f - 1f,
                Mathf.PerlinNoise(time, 4.1f) * 2f - 1f,
                0f);
            _appliedPosition = restRotation * _appliedPosition; // sideways and up as the camera sees them
            _appliedRotation = Quaternion.Euler(0f, 0f, shake * MaxTilt * (Mathf.PerlinNoise(time, 8.7f) * 2f - 1f));

            _appliedFov = 0f;
            if (_kick > 0f)
            {
                _kickTime += dt;
                float t = Mathf.Clamp01(_kickTime / _kickDuration);
                // in quickly, out slowly
                float shape = t < 0.25f ? Ease.OutCubic(t / 0.25f) : 1f - Ease.InOutSine((t - 0.25f) / 0.75f);
                _appliedFov = -_kick * shape;
                if (t >= 1f) _kick = 0f;
            }

            transform.SetPositionAndRotation(restPosition + _appliedPosition, restRotation * _appliedRotation);
            _camera.fieldOfView = restFov + _appliedFov;
            _writtenPosition = transform.position;
            _writtenRotation = transform.rotation;
            _writtenFov = _camera.fieldOfView;
            _hasWritten = true;
        }
    }
}
