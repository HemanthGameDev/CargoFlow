using System.Collections.Generic;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Stacks of crates on a pallet on every obstacle cell of the level (chapter 3), built when the level starts so any
    /// level scene shows its own obstacles without being rebuilt. The boxes are copies of the scene's own parcel model
    /// (the owner's art, only instanced and scaled), so they read as stock that was left in the way.
    /// </summary>
    public static class ObstacleDresser
    {
        public const float PalletHeight = 0.12f, BoxHeight = 0.34f;
        /// <summary>Height of a crate stack above the floor: what a parcel runs into.</summary>
        public const float StackHeight = PalletHeight + 2f * BoxHeight;
        public const string RootName = "Obstacles";

        private static readonly Color Wood = new Color32(0xB0, 0x7A, 0x45, 0xFF);

        /// <summary>Builds the stacks under the board root. Returns the obstacles' parent, or null when there are none.</summary>
        public static Transform Dress(Transform board, PlanSetup setup, float floor)
        {
            var cells = new List<GridPos>(setup.Obstacles);
            if (cells.Count == 0) return null;
            Transform old = board.Find(RootName);
            if (old != null) Discard(old.gameObject);

            var root = new GameObject(RootName).transform;
            root.SetParent(board, false);
            GameObject box = BoxTemplate(board);
            Material wood = Lit(Wood);
            foreach (GridPos cell in cells) Stack(root, cell, floor, box, wood);
            if (box != null) Discard(box);
            return root;
        }

        private static void Stack(Transform root, GridPos cell, float floor, GameObject box, Material wood)
        {
            GridMapper.CellCenter(cell, out float x, out float z);
            var stack = new GameObject("Crates_" + cell.X + "_" + cell.Y).transform;
            stack.SetParent(root, false);
            stack.position = new Vector3(x, floor, z);
            // a turn that differs cell to cell, so a row of stacks does not look stamped
            stack.rotation = Quaternion.Euler(0f, (cell.X * 37 + cell.Y * 71) % 4 * 90f + ((cell.X + cell.Y) % 2 == 0 ? 4f : -5f), 0f);

            GameObject pallet = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pallet.name = "Pallet";
            Object.DestroyImmediate(pallet.GetComponent<Collider>());
            pallet.transform.SetParent(stack, false);
            pallet.transform.localScale = new Vector3(0.88f, PalletHeight, 0.88f);
            pallet.transform.localPosition = new Vector3(0f, PalletHeight * 0.5f, 0f);
            if (wood != null) pallet.GetComponent<Renderer>().sharedMaterial = wood;

            // two boxes side by side on the pallet and one on top, a little askew
            Box(stack, box, new Vector3(-0.19f, PalletHeight, -0.12f), 3f);
            Box(stack, box, new Vector3(0.2f, PalletHeight, 0.13f), -6f);
            Box(stack, box, new Vector3(0.02f, PalletHeight + BoxHeight, 0f), 11f);
        }

        private static void Box(Transform stack, GameObject template, Vector3 at, float turn)
        {
            GameObject copy;
            if (template != null)
            {
                copy = Object.Instantiate(template, stack, false);
                copy.SetActive(true);
            }
            else
            {
                copy = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(copy.GetComponent<Collider>());
                copy.transform.SetParent(stack, false);
                copy.transform.localScale = Vector3.one * BoxHeight;
                Material kraft = Lit(new Color32(0xD9, 0xB9, 0x8C, 0xFF));
                if (kraft != null) copy.GetComponent<Renderer>().sharedMaterial = kraft;
                at += Vector3.up * BoxHeight * 0.5f;
            }
            copy.name = "Box";
            copy.transform.localPosition = at;
            copy.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
        }

        // the scene's parcel model, scaled so it stands BoxHeight tall with its base at its origin; renderers only
        private static GameObject BoxTemplate(Transform board)
        {
            Transform markers = board.Find("Level");
            Transform art = null;
            if (markers != null)
                for (int i = 0; i < markers.childCount && art == null; i++)
                    if (markers.GetChild(i).name.StartsWith("Parcel_")) art = markers.GetChild(i).Find("PF_CF_Parcel");
            if (art == null) return null;

            var holder = new GameObject("BoxTemplate");
            holder.SetActive(false);
            GameObject model = Object.Instantiate(art.gameObject, holder.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = art.lossyScale;
            foreach (Component c in model.GetComponentsInChildren<Component>(true))
                if (!(c is Transform) && !(c is MeshFilter) && !(c is MeshRenderer)) Object.DestroyImmediate(c);

            var bounds = new Bounds();
            bool any = false;
            foreach (MeshFilter f in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null) continue;
                Bounds b = TransformBounds(f.sharedMesh.bounds, holder.transform.worldToLocalMatrix * f.transform.localToWorldMatrix);
                if (!any) { bounds = b; any = true; }
                else bounds.Encapsulate(b);
            }
            if (!any || bounds.size.y <= 1e-4f) { Discard(holder); return null; }
            float k = BoxHeight / bounds.size.y;
            model.transform.localScale *= k;
            model.transform.localPosition = new Vector3(-bounds.center.x * k, -bounds.min.y * k, -bounds.center.z * k);
            return holder;
        }

        private static void Discard(GameObject go)
        {
            if (Application.isPlaying) Object.Destroy(go);
            else Object.DestroyImmediate(go);
        }

        private static Bounds TransformBounds(Bounds b, Matrix4x4 m)
        {
            Vector3 c = m.MultiplyPoint3x4(b.center);
            Vector3 e = b.extents;
            Vector3 ax = m.MultiplyVector(new Vector3(e.x, 0f, 0f)), ay = m.MultiplyVector(new Vector3(0f, e.y, 0f)), az = m.MultiplyVector(new Vector3(0f, 0f, e.z));
            var size = new Vector3(Mathf.Abs(ax.x) + Mathf.Abs(ay.x) + Mathf.Abs(az.x),
                Mathf.Abs(ax.y) + Mathf.Abs(ay.y) + Mathf.Abs(az.y),
                Mathf.Abs(ax.z) + Mathf.Abs(ay.z) + Mathf.Abs(az.z));
            return new Bounds(c, size * 2f);
        }

        private static Material Lit(Color colour)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return null;
            var m = new Material(shader) { name = "CF_Obstacle_" + ColorUtility.ToHtmlStringRGB(colour) };
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Smoothness", 0.15f);
            return m;
        }
    }
}
