using System;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Makes a tall machine tappable where it is drawn: a tap on it selects the cell the machine stands on, not the cell
    /// whose floor lies behind it on screen. The target is one tight convex shell per separate solid in its meshes, baked from them in
    /// the Editor, so the machine's openings and the floor around it stay with their own cells. No colliders, physics or
    /// readable meshes are needed at run time, and the machine is not changed. The cell comes from the object's position
    /// through GridMapper.
    /// </summary>
    public sealed class CellHitTarget : MonoBehaviour
    {
        // a shell is the space between two planes on each of these directions: box faces, bevelled edges and corners
        private static readonly Vector3[] Axes =
        {
            new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, 0, 1),
            new Vector3(1, 1, 0), new Vector3(1, -1, 0), new Vector3(1, 0, 1), new Vector3(1, 0, -1),
            new Vector3(0, 1, 1), new Vector3(0, 1, -1),
            new Vector3(1, 1, 1), new Vector3(1, 1, -1), new Vector3(1, -1, 1), new Vector3(1, -1, -1)
        };

        [Serializable]
        private struct Shell
        {
            public Renderer part;
            public float[] min; // along each axis, in this object's space
            public float[] max;
        }

        [SerializeField] private Shell[] shells = new Shell[0];

        public int ShellCount => shells.Length;

        public bool TryGetCell(int width, int height, out GridPos cell)
        {
            Vector3 p = transform.position;
            return GridMapper.TryWorldToCell(p.x, p.z, width, height, out cell);
        }

        /// <summary>Distance along the ray to the nearest visible part of this machine, if the ray meets one.</summary>
        public bool Raycast(Ray ray, out float distance)
        {
            Vector3 origin = transform.InverseTransformPoint(ray.origin);
            Vector3 direction = transform.InverseTransformVector(ray.direction); // keeps distances in world units
            distance = float.PositiveInfinity;
            foreach (Shell shell in shells)
            {
                if (shell.part == null || !shell.part.enabled || !shell.part.gameObject.activeInHierarchy) continue;
                float near = 0f, far = float.PositiveInfinity;
                for (int i = 0; i < Axes.Length && near <= far; i++)
                {
                    float at = Vector3.Dot(origin, Axes[i]), rate = Vector3.Dot(direction, Axes[i]);
                    if (Mathf.Abs(rate) < 1e-8f)
                    {
                        if (at < shell.min[i] || at > shell.max[i]) far = -1f;
                        continue;
                    }
                    float a = (shell.min[i] - at) / rate, b = (shell.max[i] - at) / rate;
                    near = Mathf.Max(near, Mathf.Min(a, b));
                    far = Mathf.Min(far, Mathf.Max(a, b));
                }
                if (near <= far && near < distance) distance = near;
            }
            return !float.IsPositiveInfinity(distance);
        }

#if UNITY_EDITOR
        /// <summary>Rebuilds the shells from the meshes under this object. Run again if the machine's model changes.</summary>
        [ContextMenu("Bake Hit Shells From Meshes")]
        public void Bake()
        {
            MeshFilter[] filters = GetComponentsInChildren<MeshFilter>(true);
            var baked = new System.Collections.Generic.List<Shell>();
            foreach (MeshFilter filter in filters)
            {
                var part = filter.GetComponent<Renderer>();
                if (part == null || filter.sharedMesh == null) continue;
                foreach (System.Collections.Generic.List<Vector3> piece in Pieces(filter.sharedMesh))
                {
                    var shell = new Shell { part = part, min = new float[Axes.Length], max = new float[Axes.Length] };
                    for (int i = 0; i < Axes.Length; i++)
                    {
                        shell.min[i] = float.PositiveInfinity;
                        shell.max[i] = float.NegativeInfinity;
                    }
                    foreach (Vector3 vertex in piece)
                    {
                        Vector3 p = transform.InverseTransformPoint(filter.transform.TransformPoint(vertex));
                        for (int i = 0; i < Axes.Length; i++)
                        {
                            float d = Vector3.Dot(p, Axes[i]);
                            shell.min[i] = Mathf.Min(shell.min[i], d);
                            shell.max[i] = Mathf.Max(shell.max[i], d);
                        }
                    }
                    baked.Add(shell);
                }
            }
            shells = baked.ToArray();
            UnityEditor.EditorUtility.SetDirty(this);
        }

        // The separate solids a mesh is made of: vertices joined by triangles, or lying on the same spot (hard edges and
        // UV seams split vertices). One shell around two of them would also cover the empty space between them.
        private static System.Collections.Generic.IEnumerable<System.Collections.Generic.List<Vector3>> Pieces(Mesh mesh)
        {
            Vector3[] vertices = mesh.vertices;
            var root = new int[vertices.Length];
            var spots = new System.Collections.Generic.Dictionary<Vector3Int, int>();
            for (int i = 0; i < root.Length; i++) root[i] = i;
            System.Func<int, int> find = i =>
            {
                while (root[i] != i) i = root[i] = root[root[i]];
                return i;
            };
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3Int spot = Vector3Int.RoundToInt(vertices[i] * 100000f);
                int first;
                if (spots.TryGetValue(spot, out first)) root[find(i)] = find(first);
                else spots[spot] = i;
            }
            int[] triangles = mesh.triangles;
            for (int t = 0; t < triangles.Length; t += 3)
            {
                root[find(triangles[t + 1])] = find(triangles[t]);
                root[find(triangles[t + 2])] = find(triangles[t]);
            }
            var pieces = new System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<Vector3>>();
            foreach (int index in triangles)
            {
                System.Collections.Generic.List<Vector3> list;
                if (!pieces.TryGetValue(find(index), out list)) pieces[find(index)] = list = new System.Collections.Generic.List<Vector3>();
                list.Add(vertices[index]);
            }
            return pieces.Values;
        }
#endif
    }
}
