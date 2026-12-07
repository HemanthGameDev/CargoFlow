using System.Collections.Generic;
using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Optional perspective gameplay camera, placed on the camera itself. The angle and field of view are fixed; only the
    /// distance and sideways position follow the screen shape, so that everything listed in Must See stays inside the
    /// space the responsive HUD leaves free. Recomputed when the screen or safe area changes. Visual only.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class BoardCameraFraming : MonoBehaviour
    {
        [Header("View")]
        [Tooltip("Degrees looking down from horizontal.")]
        [SerializeField, Range(30f, 70f)] private float pitch = 45f;
        [Tooltip("Degrees turned about the vertical. Negative looks from the right of centre.")]
        [SerializeField, Range(-15f, 15f)] private float yaw = 0f;
        [SerializeField, Range(25f, 55f)] private float verticalFieldOfView = 38f;

        [Header("Framing")]
        [Tooltip("Everything under these must stay on screen: the board frame and the machines.")]
        [SerializeField] private Transform[] mustSee = new Transform[0];
        [Tooltip("Free border around the content, as a fraction of the screen.")]
        [SerializeField, Range(0f, 0.1f)] private float margin = 0.02f;
        [Tooltip("Where the content sits when there is spare height: 0 at the top, 1 at the bottom (more room shows behind).")]
        [SerializeField, Range(0f, 1f)] private float drop = 1f;
        [Tooltip("On screens wider than tall, the fraction of the height kept above the board for the back wall.")]
        [SerializeField, Range(0f, 0.45f)] private float wideScreenHeadroom = 0.32f;

        private Vector2Int _size;
        private Rect _safeArea;

        public float Pitch => pitch;
        public float Yaw => yaw;
        public float VerticalFieldOfView => verticalFieldOfView;
        public IReadOnlyList<Transform> MustSee => mustSee;

        /// <summary>The viewport area the content is fitted into for a screen of this size.</summary>
        public Rect PlayArea(int width, int height, Rect safeArea)
        {
            return BoardFraming.PlayArea(width, height, safeArea, margin,
                PlanHud.IsWide(width, height) ? wideScreenHeadroom : 0f);
        }

        /// <summary>Sets the camera up for a screen of this size in pixels.</summary>
        public void Frame(int width, int height, Rect safeArea)
        {
            if (width <= 0 || height <= 0) return;
            List<Vector3> points = BoardFraming.Corners(mustSee);
            if (points.Count == 0)
            {
                Debug.LogWarning("[Cargo Flow] BoardCameraFraming has nothing to frame; the camera is left as saved.");
                return;
            }

            var target = GetComponent<Camera>();
            target.orthographic = false;
            target.fieldOfView = verticalFieldOfView;
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 position = BoardFraming.FitPosition(points, rotation, verticalFieldOfView, (float)width / height,
                PlayArea(width, height, safeArea), drop);
            transform.SetPositionAndRotation(position, rotation);
        }

        private void LateUpdate()
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            if (size == _size && Screen.safeArea == _safeArea) return;
            _size = size;
            _safeArea = Screen.safeArea;
            Frame(size.x, size.y, _safeArea);
        }

        [ContextMenu("Frame For 9:16 Portrait")]
        private void FramePortrait()
        {
            Frame(1080, 1920, new Rect(0f, 0f, 1080f, 1920f));
        }
    }
}
