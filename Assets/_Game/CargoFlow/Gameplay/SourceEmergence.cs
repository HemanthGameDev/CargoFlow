using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Stages a parcel that is on its source cell in the output mouth of the source machine instead of deep under the
    /// machine's roof. The art stands still at the Anchor for as long as the parcel is on the source: nothing here runs
    /// on a clock. During the parcel's first move the lead shrinks to nothing, so it joins the route at the next cell at
    /// the route's own speed.
    ///
    /// Visual only: it offsets the one existing parcel art object under the parcel root. The root, which RunController
    /// moves, and the simulation are never touched, and no second parcel exists. Where the art is drawn depends only on
    /// where the root is, so Pause holds it and Stop puts it back.
    /// </summary>
    public sealed class SourceEmergence : MonoBehaviour
    {
        private const float AtRest = 0.01f; // cells before the source that still count as being on its output
        // how far off the output axis a parcel stands when it rests on a corner belt next to the source
        private static readonly float TurnedAway = ParcelPath.CornerRadius * (1f - Mathf.Cos(45f * Mathf.Deg2Rad));

        [Tooltip("The parcel art under this object.")]
        [SerializeField] private Transform art;
        [Tooltip("Centre of the source cell.")]
        [SerializeField] private Transform source;
        [Tooltip("Where the waiting parcel is drawn: in the machine's output, less than one cell from the source.")]
        [SerializeField] private Transform anchor;

        private RunController _run;
        private Vector3 _authored; // the art's local position as saved

        /// <summary>How far the art is currently drawn ahead of the parcel root, in world units.</summary>
        public float Lead { get; private set; }

        public void Init(RunController run)
        {
            if (art == null || source == null || anchor == null)
            {
                Debug.LogWarning("[Cargo Flow] SourceEmergence needs art, source and anchor; the parcel is drawn as before.");
                return;
            }
            _authored = art.localPosition;
            _run = run;
            _run.Presented += Apply;
            Apply();
        }

        private void OnDestroy()
        {
            if (_run != null) _run.Presented -= Apply;
        }

        /// <summary>
        /// Distance the art leads the root, for a root that has travelled <paramref name="travelled"/> cells from the
        /// source and a staged lead of <paramref name="staged"/> (0 up to, not including, 1). The drawn distance
        /// (travelled + lead) sets off at once, at half the average speed it needs, only ever speeds up, and reaches the
        /// next cell at the root's speed.
        /// </summary>
        public static float LeadAt(float travelled, float staged)
        {
            if (travelled >= 1f || staged <= 0f) return 0f;
            float s = Mathf.Max(travelled, 0f);
            float remaining = 1f - Mathf.Min(staged, 0.99f);
            float first = remaining * 0.5f;                        // speed as it sets off
            float power = (1f - first) / (remaining - first);      // so that it arrives level with the root
            return staged + first * s + (1f - first) * Mathf.Pow(s, power) / power - s;
        }

        private void Apply()
        {
            if (_run == null) return;
            Vector3 way = anchor.position - source.position;
            way.y = 0f;
            float reach = way.magnitude;
            if (reach < 1e-4f) return;
            way /= reach;

            Vector3 from = transform.position - source.position;
            from.y = 0f;
            float travelled = Vector3.Dot(from, way);
            float aside = (from - way * travelled).magnitude;
            bool onOutput = aside < TurnedAway && travelled > -AtRest && travelled < 1f;

            // The lead also runs out as a corner next to the source turns the parcel away, so that it is gone when the
            // parcel rests there. A parcel that is falling is drawn exactly where the fall puts it.
            Lead = onOutput && !_run.IsLost(transform) ? LeadAt(travelled, reach) * (1f - aside / TurnedAway) : 0f;
            art.position = transform.TransformPoint(_authored) + way * Lead;
        }
    }
}
