using System;
using System.Collections.Generic;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Lines the chevrons of connected belt tiles up into one pattern. Visual data only.
    ///
    /// Both belt decks map U to metres along the belt's centre line, and the texture repeats every third of a metre.
    /// A straight is exactly three repeats long; a corner (a quarter circle of radius 0.5) is not a whole number, and
    /// its U does not start at zero. So each tile's U is shifted by where the tile starts along its connected run of
    /// belts. The shift is a property block on that one deck renderer: the shared material, its scroll phase and its
    /// scroll direction stay as they are, so one driver still moves every tile together.
    /// </summary>
    public static class BeltPhase
    {
        /// <summary>Distance between chevrons, in metres (and in U): the texture holds three per unit of U.</summary>
        public const double Period = 1.0 / 3.0;
        public const double StraightLength = 1.0;
        public static readonly double CornerLength = Math.PI * ParcelPath.CornerRadius / 2.0;

        /// <summary>U of the unshifted straight deck at the edge the belt enters by.</summary>
        public const double StraightEntryU = 0.0;
        /// <summary>The same for the corner deck: its U is centred on 0.5 at the middle of the arc. Mirrored or not.</summary>
        public static readonly double CornerEntryU = 0.5 - CornerLength / 2.0;

        private const double Negligible = 0.0001; // a tenth of a millimetre

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");

        public static double Length(PieceKind kind)
        {
            // each branch of a T-junction is a corner, and so is each way across a merger
            return kind == PieceKind.Straight ? StraightLength : CornerLength;
        }

        /// <summary>The way across a belt to one of its outputs: a cross-junction is straight ahead or a quarter turn.</summary>
        public static double Length(BeltCell piece, Side leaving)
        {
            if (piece.Kind != PieceKind.CrossJunction) return Length(piece.Kind);
            return leaving == piece.Entry.Opposite() ? StraightLength : CornerLength;
        }

        /// <summary>
        /// For every belt, the player's or the level's own, the distance from the start of its connected run of belts to the edge it is entered
        /// by. Two pieces are connected when one exits into the side the other is entered by. A run starts at a piece that
        /// nothing feeds; a closed loop has no such piece and starts at its first cell, so it keeps one seam there.
        /// Depends only on what is placed, not on the order it was placed in.
        /// </summary>
        public static Dictionary<GridPos, double> EntryDistances(BuildPlan plan)
        {
            int width = plan.Setup.Width, height = plan.Setup.Height;
            Func<GridPos, BeltCell> beltAt = plan.GetBelt;
            var distances = new Dictionary<GridPos, double>();
            for (int pass = 0; pass < 2; pass++) // runs with a start first, then loops
            {
                for (int x = 0; x < width; x++)
                {
                    for (int y = 0; y < height; y++)
                    {
                        var cell = new GridPos(x, y);
                        BeltCell belt = beltAt(cell);
                        if (belt == null || distances.ContainsKey(cell)) continue;
                        if (pass == 0 && IsFed(beltAt, belt)) continue;
                        Walk(beltAt, cell, distances);
                    }
                }
            }
            return distances;
        }

        /// <summary>What to add to a deck's U so the pattern at its entry edge continues the run. In [0, Period).</summary>
        public static float Shift(double entryDistance, PieceKind kind)
        {
            double shift = entryDistance - (kind == PieceKind.Straight ? StraightEntryU : CornerEntryU);
            shift -= Math.Floor(shift / Period) * Period;
            if (shift < Negligible || shift > Period - Negligible) shift = 0.0;
            return (float)shift;
        }

        /// <summary>
        /// Sets one deck renderer's U: mirrored (u becomes 1 - u) for a belt travelled against its art, then shifted.
        /// A deck that needs neither is left without a property block, which keeps it in the SRP Batcher.
        /// </summary>
        public static void ApplyToDeck(Renderer deck, bool mirrored, float shift)
        {
            if (!mirrored && shift == 0f) return;

            Material material = deck.sharedMaterial;
            Vector2 scale = Vector2.one;
            Vector2 offset = Vector2.zero;
            if (material != null && material.HasProperty(BaseMapId))
            {
                scale = material.GetTextureScale(BaseMapId);
                offset = material.GetTextureOffset(BaseMapId);
            }

            var block = new MaterialPropertyBlock();
            deck.GetPropertyBlock(block);
            block.SetVector(BaseMapStId, mirrored
                ? new Vector4(-scale.x, scale.y, 1f - offset.x + shift, offset.y)
                : new Vector4(scale.x, scale.y, offset.x + shift, offset.y));
            deck.SetPropertyBlock(block);
        }

        private static bool IsFed(Func<GridPos, BeltCell> beltAt, BeltCell belt)
        {
            for (int i = 0; i < 4; i++)
            {
                var side = (Side)i;
                if (!belt.Accepts(side)) continue;
                BeltCell before = beltAt(belt.Position.Step(side));
                if (before != null && before.IsOutput(side.Opposite())) return true;
            }
            return false;
        }

        // Follows a run of belts on from one cell. At a junction it goes on into every branch.
        private static void Walk(Func<GridPos, BeltCell> beltAt, GridPos cell, Dictionary<GridPos, double> distances,
            double distance = 0.0)
        {
            BeltCell piece = beltAt(cell);
            if (piece == null || distances.ContainsKey(cell)) return;
            distances[cell] = distance;
            for (int i = 0; i < 4; i++)
            {
                var leaving = (Side)i;
                if (!piece.IsOutput(leaving)) continue;
                GridPos next = cell.Step(leaving);
                BeltCell after = beltAt(next);
                if (after != null && after.Accepts(leaving.Opposite()))
                    Walk(beltAt, next, distances, distance + Length(piece, leaving));
            }
        }
    }
}
