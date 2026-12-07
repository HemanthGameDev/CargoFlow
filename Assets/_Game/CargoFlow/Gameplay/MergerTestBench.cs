using System.Collections.Generic;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>The arrangements of the technical merger board.</summary>
    public enum MergerBenchCase
    {
        WestOnly = 0,
        EastOnly = 1,
        WestFirst = 2,
        EastFirst = 3,
        Simultaneous = 4,
        WaitsForOutput = 5,
        OutputDeadEnd = 6,
        EastDisconnected = 7,
        NoOutput = 8,
        /// <summary>One source, the manifest A, B, A to DEPOT_A, DEPOT_B, DEPOT_A, and the bench's single receiver (DEPOT_A). The
        /// B parcel is released like the others and then refused by the receiver: until a diverter can sort by package, a
        /// second depot cannot be reached.</summary>
        QueueABA = 9,
        /// <summary>The same queue, A, B, A, with all three bound for the one receiver (capacity 3), so that a run can be won.</summary>
        QueueABASingleDepot = 10
    }

    /// <summary>
    /// The developer test board for the merger, on the scene root of Scenes/Dev/CargoFlowMergerTest. It is NOT a level:
    /// it is not in LevelId, has no progression and is not meant for players. Pick the case in the Inspector and press
    /// Play.
    ///
    /// 5x5. The merger goes on (2,2) with its output South; West input from (1,2), East input from (3,2). Behind it a
    /// fixed straight on (2,1) and corner on (2,0) lead into one receiver on (3,0), which here takes two parcels. A West
    /// source feeds from the left with PARCEL_001 and an East source from the right with PARCEL_002; a case lengthens one
    /// side's belt to make that parcel arrive later. Build the straight on (1,2) and the merger.
    ///
    /// The two source rigs (machine, emergence anchor and parcel) belong to the test scene; Arrange moves them to where
    /// the case wants them and switches off a side it does not use. The production source machine is not changed.
    /// </summary>
    public sealed class MergerTestBench : MonoBehaviour
    {
        /// <summary>The scene objects of one test source.</summary>
        [System.Serializable]
        public struct Rig
        {
            public Transform Machine;
            public Transform Source;  // the marker SourceEmergence measures from
            public Transform Parcel;  // "Level/Parcel_<id>"
            public Transform Anchor;  // where the waiting parcel is drawn
        }

        [SerializeField] private MergerBenchCase testCase = MergerBenchCase.Simultaneous;
        [SerializeField] private Rig west;
        [SerializeField] private Rig east;
        [Tooltip("How far ahead of its source's centre a waiting parcel is drawn.")]
        [SerializeField] private float emergence = 0.63f;

        [Header("Package types (empty: untyped, as before)")]
        [SerializeField] private string westType = "";
        [SerializeField] private string eastType = "";
        [Tooltip("The types the receiver is limited to. Empty: it takes any.")]
        [SerializeField] private string[] receiverAccepts = new string[0];

        public const string WestParcel = "PARCEL_001", EastParcel = "PARCEL_002";
        public const string DestinationId = "DEPOT_A";
        public const int ReceiverCapacity = 2;

        public static readonly GridPos MergerCell = new GridPos(2, 2);
        public static readonly GridPos WestFeedCell = new GridPos(1, 2);
        public static readonly GridPos EastFeedCell = new GridPos(3, 2);
        public static readonly GridPos OutCell = new GridPos(2, 1);
        public static readonly GridPos TurnCell = new GridPos(2, 0);
        public static readonly GridPos DockCell = new GridPos(3, 0);

        public MergerBenchCase Case
        {
            get => testCase;
            set => testCase = value;
        }

        public Rig West => west;
        public Rig East => east;

        public void Wire(Rig westRig, Rig eastRig)
        {
            west = westRig;
            east = eastRig;
        }

        /// <summary>Gives the two parcels package types and limits the receiver, for trying acceptance out.</summary>
        public void SetPackages(string west, string east, params string[] accepts)
        {
            westType = west;
            eastType = east;
            receiverAccepts = accepts ?? new string[0];
        }

        public LevelDefinition Definition() { return Definition(testCase, westType, eastType, receiverAccepts); }

        public static LevelDefinition Definition(MergerBenchCase which, string westType = null, string eastType = null,
            string[] receiverAccepts = null)
        {
            var ids = new List<string>();
            if (IsQueue(which)) foreach (var entry in QueueManifest(which)) ids.Add(entry.ParcelId);
            else
            {
                if (HasWest(which)) ids.Add(WestParcel);
                if (HasEast(which)) ids.Add(EastParcel);
            }
            return new LevelDefinition("Dev_MergerBench_" + which, "MERGER TEST BENCH", "Developer test: " + which + ".",
                ids[0], DestinationId, () => CreateSetup(which, receiverAccepts),
                layout => CreateStartState(which, layout, westType, eastType), true, ids.ToArray());
        }

        public static bool HasWest(MergerBenchCase which) { return which != MergerBenchCase.EastOnly; }
        public static bool HasEast(MergerBenchCase which) { return which != MergerBenchCase.WestOnly && !IsQueue(which); }
        public static bool IsQueue(MergerBenchCase which) { return which == MergerBenchCase.QueueABA || which == MergerBenchCase.QueueABASingleDepot; }

        /// <summary>The manifest of a queue case. The sequence is what orders the release: the IDs deliberately do not (PARCEL_004 is
        /// released before PARCEL_003).</summary>
        public static ManifestEntry[] QueueManifest(MergerBenchCase which)
        {
            string second = which == MergerBenchCase.QueueABA ? "DEPOT_B" : DestinationId;
            return new[]
            {
                new ManifestEntry(1, WestParcel, "A", DestinationId),
                new ManifestEntry(2, "PARCEL_004", "B", second),
                new ManifestEntry(3, "PARCEL_003", "A", DestinationId)
            };
        }

        private static int Capacity(MergerBenchCase which) { return which == MergerBenchCase.QueueABASingleDepot ? 3 : ReceiverCapacity; }

        // Extra cells of belt between a source and the merger: each one makes that parcel arrive a tick later.
        private static int WestExtra(MergerBenchCase which) { return which == MergerBenchCase.EastFirst ? 2 : 0; }

        private static int EastExtra(MergerBenchCase which)
        {
            if (which == MergerBenchCase.WestFirst) return 2;
            return which == MergerBenchCase.WaitsForOutput ? 1 : 0;
        }

        public static SourceConfig WestSource(MergerBenchCase which)
        {
            int extra = WestExtra(which);
            return extra == 0 ? new SourceConfig(new GridPos(0, 2), Side.East)
                : new SourceConfig(new GridPos(0, 2 + extra), Side.South);
        }

        public static SourceConfig EastSource(MergerBenchCase which)
        {
            // the disconnected East side takes a long way round, so that the West parcel is delivered before it is lost
            if (which == MergerBenchCase.EastDisconnected) return new SourceConfig(new GridPos(1, 4), Side.East);
            int extra = EastExtra(which);
            return extra == 0 ? new SourceConfig(new GridPos(4, 2), Side.West)
                : new SourceConfig(new GridPos(4, 2 + extra), Side.South);
        }

        public static PlanSetup CreateSetup(MergerBenchCase which, string[] receiverAccepts = null)
        {
            var sources = new List<SourceConfig>();
            var belts = new List<BeltCell>();
            var buildable = new List<GridPos> { MergerCell, WestFeedCell };
            if (HasWest(which))
            {
                sources.Add(WestSource(which));
                AddRun(belts, WestExtra(which), 0, Side.East);
            }
            if (HasEast(which))
            {
                sources.Add(EastSource(which));
                if (which == MergerBenchCase.EastDisconnected)
                {
                    belts.Add(new BeltCell(new GridPos(2, 4), PieceKind.Straight, Side.West, Side.East));
                    belts.Add(new BeltCell(new GridPos(3, 4), PieceKind.Straight, Side.West, Side.East));
                    belts.Add(new BeltCell(new GridPos(4, 4), PieceKind.Corner, Side.West, Side.South));
                    belts.Add(new BeltCell(new GridPos(4, 3), PieceKind.Straight, Side.North, Side.South));
                    belts.Add(new BeltCell(new GridPos(4, 2), PieceKind.Corner, Side.North, Side.West));
                }
                else
                {
                    AddRun(belts, EastExtra(which), 4, Side.West);
                    belts.Add(new BeltCell(EastFeedCell, PieceKind.Straight, Side.East, Side.West));
                }
            }
            // where the case leaves the East input unconnected, its cell is free
            if (!belts.Exists(belt => belt.Position == EastFeedCell)) buildable.Add(EastFeedCell);
            if (which == MergerBenchCase.NoOutput) buildable.Add(OutCell);
            else
            {
                belts.Add(new BeltCell(OutCell, PieceKind.Straight, Side.North, Side.South));
                if (which != MergerBenchCase.OutputDeadEnd)
                    belts.Add(new BeltCell(TurnCell, PieceKind.Corner, Side.North, Side.East));
            }
            // spare cells, for trying the other pieces out
            foreach (var spare in new[] { new GridPos(1, 1), new GridPos(3, 1), new GridPos(1, 3), new GridPos(3, 3) })
                buildable.Add(spare);
            return new PlanSetup(5, 5, sources,
                new[] { new DockConfig(DockCell, DestinationId, Side.West, Capacity(which), receiverAccepts) },
                belts, null, buildable, 2, 2, false, 1, 1, 1, 1);
        }

        // The belts a longer side has between its source above and its feed cell: straights down, then a corner in.
        private static void AddRun(List<BeltCell> belts, int extra, int x, Side inward)
        {
            if (extra == 0) return;
            for (int y = 2 + extra - 1; y > 2; y--)
                belts.Add(new BeltCell(new GridPos(x, y), PieceKind.Straight, Side.North, Side.South));
            belts.Add(new BeltCell(new GridPos(x, 2), PieceKind.Corner, Side.North, inward));
        }

        public static BoardState CreateStartState(MergerBenchCase which, BoardLayout layout, string westType = null,
            string eastType = null)
        {
            if (IsQueue(which)) return Manifest.CreateStart(layout, QueueManifest(which));
            var parcels = new List<ParcelState>();
            if (HasWest(which))
                parcels.Add(new ParcelState(WestParcel, DestinationId, WestSource(which).Position, packageTypeId: Given(westType)));
            if (HasEast(which))
                parcels.Add(new ParcelState(EastParcel, DestinationId, EastSource(which).Position, packageTypeId: Given(eastType)));
            return new BoardState(layout, parcels);
        }

        private static string Given(string type) { return string.IsNullOrWhiteSpace(type) ? null : type.Trim(); }

        /// <summary>Puts the scene's source rigs where the case has its sources.</summary>
        public void Arrange()
        {
            Place(west, HasWest(testCase), WestSource(testCase));
            Place(east, HasEast(testCase), EastSource(testCase));
        }

        private void Place(Rig rig, bool used, SourceConfig source)
        {
            if (rig.Machine == null || rig.Parcel == null) return;
            rig.Machine.gameObject.SetActive(used);
            rig.Parcel.gameObject.SetActive(used);
            if (!used) return;
            var cell = new Vector3(source.Position.X, 0f, source.Position.Y);
            Vector2 way = ParcelPath.Direction(source.Output);
            Quaternion turn = Quaternion.Euler(0f, ((int)source.Output - (int)Side.East) * 90f, 0f); // authored facing East
            rig.Machine.SetPositionAndRotation(cell, turn);
            rig.Source.position = cell;
            rig.Parcel.SetPositionAndRotation(new Vector3(cell.x, rig.Parcel.position.y, cell.z), turn);
            rig.Anchor.position = new Vector3(cell.x + way.x * emergence, rig.Anchor.position.y, cell.z + way.y * emergence);
        }
    }
}
