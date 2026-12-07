using UnityEngine;
using UnityEngine.UI;

namespace CargoFlow.Gameplay.UI
{
    /// <summary>
    /// A soft ring that breathes around a button while it is the thing to press next (RUN once something is built, NEXT
    /// after a win). Set On to invite a tap or to stop. Runs on unscaled time.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GlowPulse : MonoBehaviour
    {
        public const float Period = 1.6f;

        private Outline _ring;
        private Color _colour = Color.white;

        public Outline Ring => _ring;

        /// <summary>Whether the ring shows and breathes. Works the same in edit mode, where OnEnable is not called.</summary>
        public bool On
        {
            get => enabled;
            set
            {
                enabled = value;
                if (_ring != null) _ring.enabled = value;
            }
        }

        public void Init(Color colour)
        {
            _colour = colour;
            if (_ring == null)
            {
                _ring = gameObject.AddComponent<Outline>();
                _ring.useGraphicAlpha = false;
            }
            Apply(0f);
            _ring.enabled = enabled;
        }

        private void OnEnable() { if (_ring != null) _ring.enabled = true; }

        private void OnDisable() { if (_ring != null) _ring.enabled = false; }

        private void Update()
        {
            float t = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * 2f * Mathf.PI / Period);
            Apply(t);
        }

        private void Apply(float t)
        {
            if (_ring == null) return;
            _ring.effectColor = new Color(_colour.r, _colour.g, _colour.b, 0.2f + 0.6f * t);
            float d = 3f + 5f * t;
            _ring.effectDistance = new Vector2(d, d);
        }
    }
}
