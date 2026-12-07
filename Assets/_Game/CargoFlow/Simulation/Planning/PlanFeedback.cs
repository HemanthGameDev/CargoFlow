namespace CargoFlow.Simulation.Planning
{
    /// <summary>Short player-facing sentences for planning results. Plain text only; no colour dependence.</summary>
    public static class PlanFeedback
    {
        public const string Intro = "Select the Straight belt, then tap a highlighted cell.";

        /// <summary>The opening line on a level that offers both belt shapes.</summary>
        public const string CornerIntro = "Select Straight or Corner, then tap a highlighted cell.";

        /// <summary>The opening line on a level that also offers a splitter.</summary>
        public const string JunctionIntro = "Select a piece, then tap a highlighted cell.";

        /// <summary>The piece's player-facing name.</summary>
        public static string Name(PieceKind kind)
        {
            if (kind == PieceKind.CrossJunction) return "Cross-junction";
            if (kind == PieceKind.Diverter) return "Diverter";
            return kind == PieceKind.TJunction ? "T-junction" : kind.ToString();
        }

        /// <summary>The piece as it is spoken of: a belt, or a junction.</summary>
        public static string Piece(PieceKind kind)
        {
            return BeltCell.IsJunctionKind(kind) || kind == PieceKind.Merger ? Name(kind) : Name(kind) + " belt";
        }

        /// <summary>Which sides the piece takes parcels in and sends them out by.</summary>
        public static string Ports(PieceKind kind, Side entry, Side exit)
        {
            if (kind == PieceKind.CrossJunction) return "in " + entry + ", out any other side";
            if (kind == PieceKind.Merger)
                return "in " + BeltCell.FirstInput(exit) + " or " + BeltCell.SecondInput(exit) + ", out " + exit;
            if (kind != PieceKind.TJunction && kind != PieceKind.Diverter) return "in " + entry + ", out " + exit;
            var a = (Side)(((int)entry + 1) & 3);
            return "in " + entry + ", out " + a + " or " + a.Opposite();
        }

        /// <summary>Shown when the editing of a placed piece ends.</summary>
        public const string Deselected = "Piece deselected.";

        /// <summary>The line shown when a sorting diverter is selected.</summary>
        public const string SorterSelected = "Diverter selected. Tap a package type to send it LEFT or RIGHT. ROTATE turns it, UNDO removes it.";

        /// <summary>LEFT or RIGHT.</summary>
        public static string Name(SortTurn turn) { return turn == SortTurn.Left ? "LEFT" : "RIGHT"; }

        /// <summary>A line such as "Diverter: type A goes RIGHT."</summary>
        public static string Sorted(string packageTypeId, SortTurn turn)
        {
            return "Diverter: type " + packageTypeId + " goes " + Name(turn) + ".";
        }

        /// <summary>As <see cref="Describe(PlanResult)"/>, naming the kind of belt that ran out.</summary>
        public static string Describe(PlanResult result, PieceKind kind)
        {
            if (result == PlanResult.NoInventory && kind == PieceKind.Corner)
                return "No Corner belts left. Undo or Reset to get one back.";
            if (result == PlanResult.NoInventory && kind == PieceKind.TJunction)
                return "No T-junctions left. Undo or Reset to get one back.";
            if (result == PlanResult.NoInventory && kind == PieceKind.CrossJunction)
                return "No Cross-junctions left. Undo or Reset to get one back.";
            if (result == PlanResult.NoInventory && kind == PieceKind.Diverter)
                return "No Diverters left. Undo or Reset to get one back.";
            if (result == PlanResult.NoInventory && kind == PieceKind.Merger)
                return "No Mergers left. Undo or Reset to get one back.";
            return Describe(result);
        }

        public static string Describe(PlanResult result)
        {
            switch (result)
            {
                case PlanResult.Ok: return "Done.";
                case PlanResult.OutOfBounds: return "That is outside the board.";
                case PlanResult.Blocked: return "Something fixed is already there.";
                case PlanResult.NotBuildable: return "You can only build on highlighted cells.";
                case PlanResult.Occupied: return "A belt is already on that cell.";
                case PlanResult.NoInventory: return "No Straight belts left. Undo or Reset to get one back.";
                case PlanResult.InvalidOrientation: return "That piece cannot face that way.";
                case PlanResult.NoPiece: return "There is no belt on that cell.";
                case PlanResult.NothingToUndo: return "Nothing to undo.";
                case PlanResult.BadConnection: return "That belt would not connect there. Rotate it or pick another cell.";
                case PlanResult.NotSortable: return "Only a Diverter sorts packages. Tap a Diverter first.";
                case PlanResult.NoUndosLeft: return "No undos left. RUN it, or try again after the run.";
                default: return "That did not work.";
            }
        }
    }
}
