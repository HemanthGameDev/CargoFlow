using System;
using System.Collections.Generic;

namespace CargoFlow.Simulation.Run
{
    /// <summary>What became of one parcel by the end of a run (or so far, for a run still going).</summary>
    public enum LedgerResult
    {
        /// <summary>Taken by a dock that accepts it.</summary>
        Delivered = 0,
        /// <summary>Reached a dock assigned to another destination.</summary>
        WrongDestination = 1,
        /// <summary>Reached its dock, but the dock does not take its package type.</summary>
        WrongType = 2,
        /// <summary>Came to a dock from a side the dock does not open to.</summary>
        WrongSide = 3,
        /// <summary>Reached its dock when the dock had no room left.</summary>
        DockFull = 4,
        /// <summary>Left the route: its belt led nowhere it could go.</summary>
        Lost = 5,
        /// <summary>Was the first parcel stuck when nothing on the board could move any more.</summary>
        Jammed = 6,
        /// <summary>Was the first parcel on the board when the run started repeating itself.</summary>
        Looping = 7,
        /// <summary>On the board, not delivered, and not the cause of the run ending.</summary>
        NotDelivered = 8,
        /// <summary>Still waiting in its source's queue.</summary>
        NotReleased = 9
    }

    /// <summary>One line of the ledger: a parcel, where it was meant to go, where it went and what happened.</summary>
    public readonly struct LedgerEntry
    {
        /// <summary>Its place in the manifest, from 1; 0 for a parcel without a manifest.</summary>
        public readonly int Sequence;
        public readonly string ParcelId;
        /// <summary>Its package type, or null for a parcel that has none.</summary>
        public readonly string PackageTypeId;
        /// <summary>The destination it was assigned to.</summary>
        public readonly string AssignedDock;
        /// <summary>The destination of the dock it reached; null if it reached none.</summary>
        public readonly string ActualDock;
        /// <summary>The tick it was delivered or caused the run to end; 0 for a parcel that is neither.</summary>
        public readonly int Tick;
        public readonly LedgerResult Result;

        public LedgerEntry(int sequence, string parcelId, string packageTypeId, string assignedDock, string actualDock, int tick,
            LedgerResult result)
        {
            Sequence = sequence;
            ParcelId = parcelId;
            PackageTypeId = packageTypeId;
            AssignedDock = assignedDock;
            ActualDock = actualDock;
            Tick = tick;
            Result = result;
        }

        public bool Succeeded => Result == LedgerResult.Delivered;

        /// <summary>True for the parcel whose failure ended the run.</summary>
        public bool CausedFailure => Result >= LedgerResult.WrongDestination && Result <= LedgerResult.Looping;
    }

    /// <summary>
    /// The record of every parcel of a run, in manifest order (parcels without a manifest by their ID). Derived only from a
    /// run's board state and last tick result, so it is as deterministic as the run and never changes the simulation.
    /// A run is won exactly when every entry is Delivered.
    /// </summary>
    public sealed class DeliveryLedger
    {
        private readonly LedgerEntry[] _entries;

        private DeliveryLedger(LedgerEntry[] entries)
        {
            _entries = entries;
            foreach (LedgerEntry e in entries)
                if (e.Succeeded) DeliveredCount++;
        }

        public IReadOnlyList<LedgerEntry> Entries => _entries;
        public int Total => _entries.Length;
        public int DeliveredCount { get; }
        public bool AllDelivered => DeliveredCount == _entries.Length;

        /// <summary>The entry of a parcel, or null if the run has no such parcel.</summary>
        public LedgerEntry? Find(string parcelId)
        {
            foreach (LedgerEntry e in _entries)
                if (e.ParcelId == parcelId) return e;
            return null;
        }

        /// <summary>The ledger of a run that is in <paramref name="state"/>; <paramref name="last"/> is the run's most recent
        /// tick result (null before the first tick). A failed result names the parcel that caused it.</summary>
        public static DeliveryLedger Of(BoardState state, TickResult last)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            IReadOnlyList<ParcelState> parcels = state.Parcels;
            var ordered = new ParcelState[parcels.Count];
            for (int i = 0; i < ordered.Length; i++) ordered[i] = parcels[i];
            Array.Sort(ordered, CompareManifestOrder);

            bool failed = last != null && last.Outcome != OutcomeKind.Running && last.Outcome != OutcomeKind.Won;
            var entries = new LedgerEntry[ordered.Length];
            for (int i = 0; i < ordered.Length; i++)
            {
                ParcelState p = ordered[i];
                if (p.Delivered)
                {
                    DockConfig dock = state.Layout.GetDock(p.Position);
                    entries[i] = new LedgerEntry(p.Sequence, p.Id, p.PackageTypeId, p.DestinationId,
                        dock != null ? dock.DestinationId : p.DestinationId, p.ArrivedTick, LedgerResult.Delivered);
                }
                else if (failed && p.Id == last.ParcelId)
                {
                    string reached = null;
                    if (last.Target.HasValue)
                    {
                        DockConfig dock = state.Layout.GetDock(last.Target.Value);
                        if (dock != null) reached = dock.DestinationId;
                    }
                    entries[i] = new LedgerEntry(p.Sequence, p.Id, p.PackageTypeId, p.DestinationId, reached, state.Tick + 1,
                        FailureOf(last));
                }
                else
                {
                    entries[i] = new LedgerEntry(p.Sequence, p.Id, p.PackageTypeId, p.DestinationId, null, 0,
                        p.Queued ? LedgerResult.NotReleased : LedgerResult.NotDelivered);
                }
            }
            return new DeliveryLedger(entries);
        }

        private static LedgerResult FailureOf(TickResult failure)
        {
            switch (failure.Outcome)
            {
                case OutcomeKind.WrongDock:
                    return failure.Rejection == DockRejection.WrongPackageType ? LedgerResult.WrongType : LedgerResult.WrongDestination;
                case OutcomeKind.DockFull: return LedgerResult.DockFull;
                case OutcomeKind.Deadlock: return LedgerResult.Jammed;
                case OutcomeKind.Cycle: return LedgerResult.Looping;
                default: // RouteError
                    return failure.Rejection == DockRejection.WrongEntrySide ? LedgerResult.WrongSide : LedgerResult.Lost;
            }
        }

        // Manifest order first; parcels without a manifest after them, by ID.
        private static int CompareManifestOrder(ParcelState a, ParcelState b)
        {
            int sa = a.Sequence > 0 ? a.Sequence : int.MaxValue;
            int sb = b.Sequence > 0 ? b.Sequence : int.MaxValue;
            if (sa != sb) return sa.CompareTo(sb);
            return string.CompareOrdinal(a.Id, b.Id);
        }
    }
}
