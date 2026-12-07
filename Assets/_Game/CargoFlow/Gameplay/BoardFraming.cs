using System.Collections.Generic;
using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>Places a perspective camera of a fixed angle and field of view so that a set of points fits an area of its view.</summary>
    public static class BoardFraming
    {
        /// <summary>
        /// The position closest to the content at which every point projects inside <paramref name="area"/> (viewport
        /// coordinates, 0..1). Only the position is solved; the angle never changes with the screen shape.
        /// Where there is spare height, <paramref name="drop"/> says where the content sits in it: 0 top, 1 bottom.
        /// </summary>
        public static Vector3 FitPosition(IReadOnlyList<Vector3> points, Quaternion rotation, float verticalFov,
            float aspect, Rect area, float drop)
        {
            float tanY = Mathf.Tan(verticalFov * 0.5f * Mathf.Deg2Rad);
            float tanX = tanY * aspect;
            // the area's edges as slopes (offset per unit of depth) in camera space
            float left = (2f * area.xMin - 1f) * tanX, right = (2f * area.xMax - 1f) * tanX;
            float bottom = (2f * area.yMin - 1f) * tanY, top = (2f * area.yMax - 1f) * tanY;

            // With the camera at c (in its own axes), a point q fits when  left*(q.z-c.z) <= q.x-c.x <= right*(q.z-c.z),
            // so c.x must lie in [lowX + right*c.z, highX + left*c.z]; likewise for y.
            float lowX = float.NegativeInfinity, highX = float.PositiveInfinity;
            float lowY = float.NegativeInfinity, highY = float.PositiveInfinity;
            Quaternion inverse = Quaternion.Inverse(rotation);
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 q = inverse * points[i];
                lowX = Mathf.Max(lowX, q.x - right * q.z);
                highX = Mathf.Min(highX, q.x - left * q.z);
                lowY = Mathf.Max(lowY, q.y - top * q.z);
                highY = Mathf.Min(highY, q.y - bottom * q.z);
            }

            // the furthest forward the camera can be while both intervals are still not empty
            float z = Mathf.Min((highX - lowX) / (right - left), (highY - lowY) / (top - bottom));
            float x = 0.5f * ((lowX + right * z) + (highX + left * z));
            float y = Mathf.Lerp(lowY + top * z, highY + bottom * z, drop);
            return rotation * new Vector3(x, y, z);
        }

        /// <summary>
        /// The part of the screen left for the board, in viewport coordinates: what the responsive HUD leaves free, less a
        /// margin on every side and, above the board, headroom for the room behind it (all fractions of the screen).
        /// </summary>
        public static Rect PlayArea(int width, int height, Rect safeArea, float margin, float headroom)
        {
            Rect free = PlanHud.FreeArea(width, height, safeArea);
            return Rect.MinMaxRect(free.xMin / width + margin, free.yMin / height + margin,
                free.xMax / width - margin, free.yMax / height - margin - headroom);
        }

        /// <summary>
        /// The corners of the bounds of every active mesh under the given roots. A root that is itself switched off (the
        /// hidden greybox rim of the factory scenes) still marks space to keep in view: its own mesh is measured directly,
        /// because a renderer's bounds are not guaranteed while its object is inactive.
        /// </summary>
        public static List<Vector3> Corners(IEnumerable<Transform> roots)
        {
            var points = new List<Vector3>();
            foreach (Transform root in roots)
            {
                if (root == null) continue;
                if (!root.gameObject.activeInHierarchy)
                {
                    var filter = root.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null) continue;
                    Bounds local = filter.sharedMesh.bounds;
                    Matrix4x4 toWorld = root.localToWorldMatrix;
                    for (int i = 0; i < 8; i++)
                        points.Add(toWorld.MultiplyPoint3x4(new Vector3(
                            (i & 1) == 0 ? local.min.x : local.max.x,
                            (i & 2) == 0 ? local.min.y : local.max.y,
                            (i & 4) == 0 ? local.min.z : local.max.z)));
                    continue;
                }
                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
                {
                    if (!renderer.enabled) continue;
                    Bounds b = renderer.bounds;
                    for (int i = 0; i < 8; i++)
                        points.Add(new Vector3(
                            (i & 1) == 0 ? b.min.x : b.max.x,
                            (i & 2) == 0 ? b.min.y : b.max.y,
                            (i & 4) == 0 ? b.min.z : b.max.z));
                }
            }
            return points;
        }
    }
}
