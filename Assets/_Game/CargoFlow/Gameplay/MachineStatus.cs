using System.Collections.Generic;
using CargoFlow.Simulation;
using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>One parcel as the player currently sees it: simulation facts plus where it is drawn.</summary>
    public struct ShownParcel
    {
        public string Id;
        /// <summary>Cell the simulation holds the parcel on (already the target while a move is being drawn).</summary>
        public GridPos Cell;
        /// <summary>Delivered according to the simulation.</summary>
        public bool Delivered;
        /// <summary>Waiting in a source's queue: not drawn, and its cell is only the source it waits at.</summary>
        public bool Queued;
        /// <summary>Cell it is being drawn moving out of; null when no move of this parcel is being drawn.</summary>
        public GridPos? LeavingCell;
        /// <summary>World bounds of the parcel's visible art; zero size if it has none.</summary>
        public Bounds Bounds;
    }

    /// <summary>What each machine lamp shows. Pure functions of the shown parcels; no timers and no state of their own.</summary>
    public static class MachineStatus
    {
        private const float Touch = 0.001f; // overlaps thinner than this are rounding, not occupancy

        /// <summary>
        /// A parcel is in the source: the simulation holds it there, or it is still being drawn on its way out and part
        /// of it is still inside the source cell.
        /// </summary>
        public static bool SourceHasParcel(IReadOnlyList<ShownParcel> parcels, GridPos source)
        {
            foreach (ShownParcel p in parcels)
            {
                if (!p.Delivered && p.Cell == source) return true;
                if (p.LeavingCell == source && OverlapsCell(p.Bounds, source)) return true;
            }
            return false;
        }

        /// <summary>Some part of some parcel is inside the volume.</summary>
        public static bool ScannerHasParcel(IReadOnlyList<ShownParcel> parcels, Bounds volume)
        {
            foreach (ShownParcel p in parcels)
            {
                Bounds b = p.Bounds;
                if (b.size == Vector3.zero) continue;
                if (b.max.x - volume.min.x > Touch && volume.max.x - b.min.x > Touch &&
                    b.max.y - volume.min.y > Touch && volume.max.y - b.min.y > Touch &&
                    b.max.z - volume.min.z > Touch && volume.max.z - b.min.z > Touch) return true;
            }
            return false;
        }

        /// <summary>The simulation has delivered a parcel to this dock and it has visibly arrived.</summary>
        public static bool ReceiverHasParcel(IReadOnlyList<ShownParcel> parcels, GridPos dock)
        {
            foreach (ShownParcel p in parcels)
                if (p.Delivered && p.Cell == dock && !p.LeavingCell.HasValue) return true;
            return false;
        }

        private static bool OverlapsCell(Bounds b, GridPos cell)
        {
            return b.size != Vector3.zero &&
                   b.max.x - (cell.X - 0.5f) > Touch && (cell.X + 0.5f) - b.min.x > Touch &&
                   b.max.z - (cell.Y - 0.5f) > Touch && (cell.Y + 0.5f) - b.min.z > Touch;
        }
    }
}
