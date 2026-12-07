using System.Collections.Generic;
using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// The small tag on top of a typed parcel: a plate in the type's colour with its letter and its shape in cream. It
    /// lies flat on the lid between the two straps, over the tape and beside the shipping label. It rides with the parcel
    /// but is kept upright for the camera: its yaw is not the parcel's, so the letter reads the right way up whichever
    /// way the parcel is heading. One low-polygon mesh per type, made once and shared; it is drawn with the parcel's own label
    /// material, coloured through property blocks, so no material is made or changed. A parcel without a type gets no tag
    /// and looks as it always has. Visual only: the type comes from the simulation's ParcelState.
    /// </summary>
    public sealed class PackageTag : MonoBehaviour
    {
        public const string ObjectName = "PackageTag";
        public const string LabelRendererName = "CF_Parcel_Label_Top";

        /// <summary>Material slots of the tag mesh.</summary>
        public const int PlateSlot = 0, MarkSlot = 1;

        // in the space of the parcel art, whose pivot is the centre of the parcel's bottom; the lid is at 0.460, the tape
        // and the label reach 0.464, and the straps (0.470) lie further than 0.135 either side of the middle. The shipping
        // label starts at x 0.015, so the plate ends just short of it. The Source Machine's mouth hides about the rear
        // 0.05 of a parcel waiting at its source, so the plate is trimmed to the letter and shape plus a thin margin and
        // sits 0.018 further forward than it did: the letter (0.082 wide) and the shape (0.084) stay as large as they were.
        public static readonly Vector3 Centre = new Vector3(-0.092f, 0.466f, 0f);
        public const float Width = 0.212f, Depth = 0.19f;
        private const float MarkLift = 0.0015f;

        public static readonly Color MarkColour = new Color32(0xFF, 0xF8, 0xEA, 0xFF);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");
        private static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>(); // by letter and shape

        private Camera _camera;

        /// <summary>
        /// The tag's orientation for a lid whose up is <paramref name="lidUp"/>: flat on the lid, with the reading
        /// direction along the camera's screen-right as seen from above. Only the yaw about the lid's own up changes, so
        /// a parcel that tilts or tumbles carries the tag with it. Returns <paramref name="fallback"/> if the camera looks
        /// straight along the lid's up, where "right" is undefined.
        /// </summary>
        public static Quaternion UprightRotation(Vector3 lidUp, Vector3 screenRight, Quaternion fallback)
        {
            Vector3 right = Vector3.ProjectOnPlane(screenRight, lidUp);
            if (right.sqrMagnitude < 1e-6f) return fallback;
            return Quaternion.LookRotation(Vector3.Cross(right.normalized, lidUp), lidUp);
        }

        /// <summary>Turns the tag upright for the camera. LateUpdate calls this once per frame, after the parcel has moved.</summary>
        public void Refresh(Vector3 screenRight)
        {
            Transform art = transform.parent;
            if (art != null) transform.rotation = UprightRotation(art.up, screenRight, art.rotation);
        }

        private void LateUpdate()
        {
            if (_camera == null) _camera = Camera.main;
            Refresh(_camera != null ? _camera.transform.right : Vector3.right);
        }

        public string TypeId { get; private set; }
        public char Letter { get; private set; }
        public PackageGlyph Glyph { get; private set; }

        /// <summary>
        /// Gives the parcel under <paramref name="parcel"/> the tag of its type, replacing any it had. Returns null, and
        /// leaves the art as it is, for a parcel without a type, an unknown type, or an object without the parcel art.
        /// </summary>
        public static PackageTag Bind(Transform parcel, string typeId, PackageCatalogue catalogue)
        {
            PackageTag old = parcel.GetComponentInChildren<PackageTag>(true);
            if (old != null) Discard(old.gameObject);
            if (typeId == null) return null;
            PackageType type = catalogue.Find(typeId);
            if (type == null)
            {
                Debug.LogWarning("[Cargo Flow] '" + parcel.name + "' has package type '" + typeId + "', which is not in the catalogue; it gets no tag.");
                return null;
            }
            Renderer label = Find(parcel, LabelRendererName);
            if (label == null)
            {
                Debug.LogWarning("[Cargo Flow] '" + parcel.name + "' has no " + LabelRendererName + "; it gets no package tag.");
                return null;
            }

            // the art is the parcel root's child that holds the label: it is what moves when a source stages the parcel
            Transform art = label.transform;
            while (art.parent != null && art.parent != parcel) art = art.parent;

            var go = new GameObject(ObjectName, typeof(MeshFilter), typeof(MeshRenderer));
            go.layer = art.gameObject.layer;
            go.transform.SetParent(art, false);
            go.transform.localPosition = Centre;
            go.GetComponent<MeshFilter>().sharedMesh = MeshFor(type.Letter, type.Glyph);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { label.sharedMaterial, label.sharedMaterial };
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Paint(renderer, PlateSlot, type.Colour);
            Paint(renderer, MarkSlot, MarkColour);

            var tag = go.AddComponent<PackageTag>();
            tag.TypeId = type.Id;
            tag.Letter = type.Letter;
            tag.Glyph = type.Glyph;
            return tag;
        }

        /// <summary>
        /// A free-standing tag of this type, such as the marks over a sorting diverter's ways out: the parcel tag's mesh,
        /// drawn with <paramref name="material"/> (coloured through property blocks, never changed) and kept upright for
        /// the camera about its parent's up, like a parcel's tag.
        /// </summary>
        public static PackageTag CreateMark(Transform parent, PackageType type, Material material)
        {
            var go = new GameObject(ObjectName + "_" + type.Id, typeof(MeshFilter), typeof(MeshRenderer));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = MeshFor(type.Letter, type.Glyph);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { material, material };
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Paint(renderer, PlateSlot, type.Colour);
            Paint(renderer, MarkSlot, MarkColour);

            var tag = go.AddComponent<PackageTag>();
            tag.TypeId = type.Id;
            tag.Letter = type.Letter;
            tag.Glyph = type.Glyph;
            return tag;
        }

        private static void Paint(Renderer renderer, int slot, Color colour)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, colour);
            block.SetTexture(BaseMapId, Texture2D.whiteTexture); // the label's artwork stays off the tag
            block.SetVector(BaseMapStId, new Vector4(1f, 1f, 0f, 0f));
            renderer.SetPropertyBlock(block, slot);
        }

        private static Renderer Find(Transform root, string name)
        {
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                if (renderer.name == name) return renderer;
            return null;
        }

        private static void Discard(GameObject go)
        {
            go.transform.SetParent(null, false); // gone from the parcel at once, also while Destroy is only pending
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        // ---------- The mesh: flat in XZ, facing up, the letter on the left and the shape on the right ----------

        private static Mesh MeshFor(char letter, PackageGlyph glyph)
        {
            string key = letter + "/" + glyph;
            Mesh mesh;
            if (Meshes.TryGetValue(key, out mesh) && mesh != null) return mesh;

            var vertices = new List<Vector3>();
            var plate = new List<int>();
            var marks = new List<int>();
            float x = Width * 0.5f, z = Depth * 0.5f;
            Fan(vertices, plate, 0f, new Vector2(-x, -z), new Vector2(-x, z), new Vector2(x, z), new Vector2(x, -z));

            // the letter, in a box 0.082 wide and 0.14 tall
            var letterAt = new Vector2(-0.05f, 0f);
            foreach (Vector2[] line in Strokes(letter))
                for (int i = 1; i < line.Length; i++)
                    Stroke(vertices, marks, letterAt + Scale(line[i - 1]), letterAt + Scale(line[i]), 0.023f);

            var at = new Vector2(0.056f, 0f);
            if (glyph == PackageGlyph.Circle)
            {
                var ring = new Vector2[16];
                for (int i = 0; i < ring.Length; i++)
                {
                    float a = -i * Mathf.PI * 2f / ring.Length;
                    ring[i] = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.042f;
                }
                Fan(vertices, marks, MarkLift, ring);
            }
            else if (glyph == PackageGlyph.Triangle)
                Fan(vertices, marks, MarkLift, at + new Vector2(0f, 0.05f), at + new Vector2(0.047f, -0.036f), at + new Vector2(-0.047f, -0.036f));
            else
                Fan(vertices, marks, MarkLift, at + new Vector2(-0.037f, -0.037f), at + new Vector2(-0.037f, 0.037f),
                    at + new Vector2(0.037f, 0.037f), at + new Vector2(0.037f, -0.037f));

            mesh = new Mesh { name = "CF_PackageTag_" + letter + "_" + glyph, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(vertices);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(plate, PlateSlot);
            mesh.SetTriangles(marks, MarkSlot);
            var normals = new Vector3[vertices.Count];
            var uv = new Vector2[vertices.Count];
            var tangents = new Vector4[vertices.Count];
            for (int i = 0; i < normals.Length; i++)
            {
                normals[i] = Vector3.up;
                tangents[i] = new Vector4(1f, 0f, 0f, -1f);
            }
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.tangents = tangents;
            mesh.RecalculateBounds();
            Meshes[key] = mesh;
            return mesh;
        }

        private static Vector2 Scale(Vector2 unit) { return new Vector2((unit.x - 0.5f) * 0.062f, (unit.y - 0.5f) * 0.118f); }

        // Each letter as lines through a unit box.
        private static Vector2[][] Strokes(char letter)
        {
            switch (letter)
            {
                case 'A':
                    return new[]
                    {
                        new[] { V(0f, 0f), V(0.5f, 1f), V(1f, 0f) },
                        new[] { V(0.19f, 0.34f), V(0.81f, 0.34f) }
                    };
                case 'B':
                    return new[]
                    {
                        new[] { V(0.05f, 0f), V(0.05f, 1f), V(0.68f, 1f), V(0.9f, 0.87f), V(0.9f, 0.64f), V(0.68f, 0.52f), V(0.05f, 0.52f) },
                        new[] { V(0.68f, 0.52f), V(0.98f, 0.38f), V(0.98f, 0.13f), V(0.72f, 0f), V(0.05f, 0f) }
                    };
                case 'C':
                    return new[]
                    {
                        new[] { V(1f, 0.82f), V(0.72f, 1f), V(0.3f, 1f), V(0.02f, 0.74f), V(0.02f, 0.26f), V(0.3f, 0f), V(0.72f, 0f), V(1f, 0.18f) }
                    };
                default:
                    Debug.LogWarning("[Cargo Flow] PackageTag cannot draw the letter '" + letter + "'; the tag has its shape only.");
                    return new Vector2[0][];
            }
        }

        private static Vector2 V(float x, float y) { return new Vector2(x, y); }

        // A line as a flat bar, run on by half its width at each end so that joints are closed.
        private static void Stroke(List<Vector3> vertices, List<int> triangles, Vector2 from, Vector2 to, float width)
        {
            Vector2 along = (to - from).normalized * (width * 0.5f);
            var side = new Vector2(-along.y, along.x);
            from -= along * 0.7f;
            to += along * 0.7f;
            Fan(vertices, triangles, MarkLift, from + side, to + side, to - side, from - side);
        }

        // A convex outline given clockwise seen from above, which is the side Unity draws.
        private static void Fan(List<Vector3> vertices, List<int> triangles, float height, params Vector2[] outline)
        {
            int first = vertices.Count;
            foreach (Vector2 p in outline) vertices.Add(new Vector3(p.x, height, p.y));
            for (int i = 2; i < outline.Length; i++)
            {
                triangles.Add(first);
                triangles.Add(first + i - 1);
                triangles.Add(first + i);
            }
        }
    }
}
