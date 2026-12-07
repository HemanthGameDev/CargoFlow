using System;
using CargoFlow.Simulation;
using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>Which way one arm of a cross-junction's belt is travelled.</summary>
    public enum ArmFlow
    {
        /// <summary>Not part of the route: plain belt, no chevrons.</summary>
        Idle = 0,
        /// <summary>Chevrons towards the centre.</summary>
        In = 1,
        /// <summary>Chevrons away from the centre.</summary>
        Out = 2
    }

    /// <summary>
    /// Draws the route over a cross-junction's deck. The art gives each arm and the hub their own material slot, and
    /// every arm's U runs outwards from the hub, a metre per unit. So an arm travelled outwards uses the shared belt
    /// material as authored, one travelled inwards has U mirrored on that slot, and one that is not travelled is given
    /// the hub's plain belt. Shared materials and property blocks only: nothing is created. Visual data only.
    /// </summary>
    public static class CrossroadVisual
    {
        public const string DeckName = "CF_CJ_BeltDeck";
        /// <summary>U of every arm where it reaches the edge of the tile, as authored.</summary>
        public const float EdgeU = 0.33f;

        private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");

        /// <summary>
        /// The material slot of the arm on each world side (indexed by Side) and of the hub, found from where each part
        /// of the deck lies, so it holds however the tile is turned. False if the deck is not made that way.
        /// </summary>
        public static bool TryGetSlots(Renderer deck, int[] arms, out int hub)
        {
            hub = -1;
            var filter = deck.GetComponent<MeshFilter>();
            Mesh mesh = filter != null ? filter.sharedMesh : null;
            if (mesh == null || mesh.subMeshCount != 5 || deck.sharedMaterials.Length != 5) return false;
            for (int i = 0; i < 4; i++) arms[i] = -1;
            Vector3 centre = deck.bounds.center;
            for (int i = 0; i < 5; i++)
            {
                Vector3 off = deck.transform.TransformPoint(mesh.GetSubMesh(i).bounds.center) - centre;
                if (Mathf.Abs(off.x) < 0.1f && Mathf.Abs(off.z) < 0.1f) hub = i;
                else if (Mathf.Abs(off.x) > Mathf.Abs(off.z)) arms[(int)(off.x > 0f ? Side.East : Side.West)] = i;
                else arms[(int)(off.z > 0f ? Side.North : Side.South)] = i;
            }
            return hub >= 0 && Array.TrueForAll(arms, slot => slot >= 0);
        }

        /// <summary>U shift of an arm, so its chevrons continue the run the junction is part of. In [0, Period).</summary>
        public static float Shift(double entryDistance, Side entry, Side side)
        {
            // at the tile's edge the pattern reads what the run reads there: the distance in, or that plus the way across.
            // The way in is mirrored, so there U reads 1 - EdgeU before the shift.
            double read = side == entry ? entryDistance
                : entryDistance + (side == entry.Opposite() ? BeltPhase.StraightLength : BeltPhase.CornerLength);
            double shift = read - (side == entry ? 1.0 - EdgeU : EdgeU);
            shift -= Math.Floor(shift / BeltPhase.Period) * BeltPhase.Period;
            return (float)shift;
        }

        /// <summary>
        /// Sets all four arms; <paramref name="flow"/> is asked about every side but the entry, which is always In. The
        /// scrolling material is read from the entry arm's slot and the plain one from the hub's.
        /// </summary>
        public static void Apply(Renderer deck, Side entry, Func<Side, ArmFlow> flow, double entryDistance)
        {
            var arms = new int[4];
            int hub;
            if (!TryGetSlots(deck, arms, out hub)) return;
            Material[] materials = deck.sharedMaterials;
            Material scroll = materials[arms[(int)entry]], plain = materials[hub];
            var blocks = new MaterialPropertyBlock[5];
            for (int i = 0; i < 4; i++)
            {
                var side = (Side)i;
                ArmFlow way = side == entry ? ArmFlow.In : flow(side);
                int slot = arms[i];
                materials[slot] = way == ArmFlow.Idle ? plain : scroll;
                if (way == ArmFlow.Idle) continue;
                float shift = Shift(entryDistance, entry, side);
                blocks[slot] = new MaterialPropertyBlock();
                blocks[slot].SetVector(BaseMapStId, way == ArmFlow.In
                    ? new Vector4(-1f, 1f, 1f + shift, 0f)
                    : new Vector4(1f, 1f, shift, 0f));
            }
            deck.sharedMaterials = materials;
            for (int slot = 0; slot < 5; slot++) deck.SetPropertyBlock(blocks[slot], slot); // null clears
        }
    }
}
