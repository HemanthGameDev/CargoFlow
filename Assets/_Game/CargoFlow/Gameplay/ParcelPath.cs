using CargoFlow.Simulation;
using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>Where a parcel is drawn: board-plane position (world x, z) and unit direction of travel.</summary>
    public readonly struct PathPose
    {
        public readonly Vector2 Position;
        public readonly Vector2 Heading;

        public PathPose(Vector2 position, Vector2 heading)
        {
            Position = position;
            Heading = heading;
        }
    }

    /// <summary>
    /// The drawn route of ONE move the simulation has accepted: from the resting point of the From cell, across the shared
    /// edge, to the resting point of the To cell. It is built from the fixed layout of those two cells only, so it never
    /// looks further ahead than the accepted move. Visual geometry; nothing here changes simulation state.
    ///
    /// A cell's route runs from the middle of its entry edge to the middle of its exit edge: a line on a straight belt, a
    /// quarter circle about the shared corner on a corner belt. CornerRadius is the only circle tangent to both
    /// neighbouring straights at the edge middles, and it is the centre line of the corner art (rails at 0.099 and 0.901
    /// from that corner). A parcel rests half way along a belt's route: the cell centre on a straight, the middle of the
    /// arc on a corner. Sources rest at their centre, docks at their delivery point. A diverter with no branch chosen is
    /// the exception: a parcel on it is drawn waiting at its entry edge, clear of the blade.
    /// </summary>
    public sealed class ParcelPath
    {
        public const float HalfCell = 0.5f;
        public const float CornerRadius = HalfCell;

        // One line or one arc. Angles are in radians, counter-clockwise from +x in the (x, z) plane.
        private struct Leg
        {
            public bool Arc;
            public Vector2 Start, End, Centre;
            public float Angle, Sweep;
            public Vector2 Direction; // lines only
            public bool Turns;        // a line the parcel starts out facing another way on
            public Vector2 Facing;
            public float Length;

            public PathPose At(float distance)
            {
                float t = Length > 0f ? Mathf.Clamp01(distance / Length) : 1f;
                if (!Arc)
                {
                    Vector2 heading = Direction;
                    if (Turns)
                    {
                        float turned = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(distance / TurnDistance));
                        float angle = Vector2.SignedAngle(Facing, Direction) * turned * Mathf.Deg2Rad;
                        heading = new Vector2(Facing.x * Mathf.Cos(angle) - Facing.y * Mathf.Sin(angle),
                            Facing.x * Mathf.Sin(angle) + Facing.y * Mathf.Cos(angle));
                    }
                    return new PathPose(Vector2.LerpUnclamped(Start, End, t), heading);
                }
                float a = Angle + Sweep * t;
                var radial = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var tangent = new Vector2(-radial.y, radial.x) * Mathf.Sign(Sweep);
                return new PathPose(Centre + radial * CornerRadius, tangent);
            }
        }

        private readonly Leg _leaving;
        private readonly Leg _entering;

        public float Length => _leaving.Length + _entering.Length;

        private ParcelPath(Leg leaving, Leg entering)
        {
            _leaving = leaving;
            _entering = entering;
        }

        /// <summary>The route of an accepted move between two neighbouring cells.</summary>
        /// <param name="fromEnteredBy">The side the parcel came onto the From cell by; only a merger needs it.</param>
        public static ParcelPath ForMove(BoardLayout layout, GridPos from, GridPos to, bool delivered, Vector2? deliveryPoint,
            Side? fromEnteredBy = null)
        {
            Vector2 travel = (Centre(to) - Centre(from)).normalized;

            Leg leaving = Leaving(layout, from, travel, fromEnteredBy);

            Leg entering;
            BeltCell belt = layout.GetBelt(to);
            if (belt != null && IsClosedDiverter(belt)) entering = AtEntry(belt); // it stops short of the blade
            else if (belt != null) entering = BeltHalf(Through(belt, SideFacing(to, from)), true);
            else entering = Line(Centre(to) - travel * HalfCell, RestPoint(to, delivered, deliveryPoint), travel); // dock

            return new ParcelPath(leaving, entering);
        }

        /// <summary>The first part of a move onto a diverter: as far as the edge it is entered by, short of the blade.</summary>
        public static ParcelPath ToDiverter(BoardLayout layout, GridPos from, GridPos to)
        {
            return new ParcelPath(Leaving(layout, from, (Centre(to) - Centre(from)).normalized), new Leg());
        }

        /// <summary>The rest of a move onto a diverter whose branch is chosen: from its entry edge to where it rests.</summary>
        public static ParcelPath IntoDiverter(BoardLayout layout, GridPos cell)
        {
            return new ParcelPath(BeltHalf(layout.GetBelt(cell), true), new Leg());
        }

        /// <summary>From a diverter's entry edge straight in towards a blade that has not moved.</summary>
        public static ParcelPath TowardsBlade(BoardLayout layout, GridPos cell)
        {
            Vector2 entry = Direction(layout.GetBelt(cell).Entry);
            return new ParcelPath(Line(Centre(cell) + entry * HalfCell, Centre(cell), -entry), new Leg());
        }

        /// <summary>
        /// The route of the move that takes a parcel off a junction it waited on: out from the cell centre along the
        /// chosen branch, turning to face that way as it sets off, then on into the next cell.
        /// </summary>
        public static ParcelPath FromHeld(BoardLayout layout, GridPos from, GridPos to, bool delivered, Vector2? deliveryPoint)
        {
            BeltCell junction = layout.GetBelt(from);
            if (junction.Kind == PieceKind.Diverter) // it waited at the entry edge: the whole of the chosen route is ahead
            {
                Leg whole = BeltHalf(junction, true);
                whole.Sweep *= 2f;
                whole.Length *= 2f;
                return new ParcelPath(whole, ForMove(layout, from, to, delivered, deliveryPoint)._entering);
            }
            Vector2 way = (Centre(to) - Centre(from)).normalized;
            Leg leaving = Line(Centre(from), Centre(from) + way * HalfCell, way);
            leaving.Turns = true;
            leaving.Facing = -Direction(junction.Entry); // the way it came in
            return new ParcelPath(leaving, ForMove(layout, from, to, delivered, deliveryPoint)._entering);
        }

        /// <summary>Cells of travel over which a parcel leaving a junction it waited on turns to its new heading.</summary>
        public const float TurnDistance = 0.45f;

        /// <summary>
        /// The rest of a cell's own route: from where a parcel rests on it to the middle of the edge it leaves by. On a
        /// source, from the cell centre to the edge it outputs to. Null for a cell with no way out.
        /// </summary>
        public static ParcelPath ToEdge(BoardLayout layout, GridPos cell, Side? enteredBy = null)
        {
            var none = new Leg();
            BeltCell belt = layout.GetBelt(cell);
            if (belt != null) return new ParcelPath(BeltHalf(Through(belt, enteredBy), false), none);
            SourceConfig source = layout.GetSource(cell);
            if (source == null) return null;
            Vector2 way = Direction(source.Output);
            return new ParcelPath(Line(Centre(cell), Centre(cell) + way * HalfCell, way), none);
        }

        /// <summary>Pose of a parcel standing on a cell. The fallback heading is used where the cell has no direction.</summary>
        public static PathPose Rest(BoardLayout layout, GridPos cell, bool delivered, Vector2? deliveryPoint, Vector2 fallback,
            Side? enteredBy = null)
        {
            BeltCell belt = layout.GetBelt(cell);
            if (belt != null && IsClosedDiverter(belt))
            {
                Leg edge = AtEntry(belt);
                return edge.At(0f);
            }
            if (belt != null)
            {
                Leg half = BeltHalf(Through(belt, enteredBy), true);
                return half.At(half.Length);
            }
            SourceConfig source = layout.GetSource(cell);
            if (source != null) return new PathPose(Centre(cell), Direction(source.Output));
            DockConfig dock = layout.GetDock(cell);
            if (dock != null) return new PathPose(RestPoint(cell, delivered, deliveryPoint), -Direction(dock.Entry));
            return new PathPose(Centre(cell), fallback);
        }

        /// <summary>Pose after travelling this far along the route; clamped to its ends.</summary>
        public PathPose At(float distance)
        {
            if (distance < _leaving.Length || _entering.Length <= 0f) return _leaving.At(distance);
            return _entering.At(distance - _leaving.Length);
        }

        public static Vector2 Direction(Side side)
        {
            switch (side)
            {
                case Side.North: return new Vector2(0f, 1f);
                case Side.East: return new Vector2(1f, 0f);
                case Side.South: return new Vector2(0f, -1f);
                default: return new Vector2(-1f, 0f);
            }
        }

        private static Vector2 Centre(GridPos cell) { return new Vector2(cell.X, cell.Y); }

        private static Vector2 RestPoint(GridPos cell, bool delivered, Vector2? deliveryPoint)
        {
            return delivered && deliveryPoint.HasValue ? deliveryPoint.Value : Centre(cell);
        }

        private static Leg Line(Vector2 start, Vector2 end, Vector2 direction)
        {
            return new Leg { Start = start, End = end, Direction = direction, Length = Vector2.Distance(start, end) };
        }

        // A parcel does not go onto a diverter before its blade has somewhere to send it.
        private static bool IsClosedDiverter(BeltCell belt)
        {
            return belt.Kind == PieceKind.Diverter && !belt.HasExit;
        }

        private static Leg AtEntry(BeltCell belt)
        {
            Vector2 entry = Direction(belt.Entry);
            Vector2 edge = Centre(belt.Position) + entry * HalfCell;
            return Line(edge, edge, -entry);
        }

        // The way a parcel takes across a merger is the quarter turn from the input it came by to the output; a parcel
        // that was never moved onto it is taken to have come by the first input.
        private static BeltCell Through(BeltCell belt, Side? enteredBy)
        {
            if (belt.Kind != PieceKind.Merger) return belt;
            Side input = enteredBy.HasValue && belt.Accepts(enteredBy.Value) ? enteredBy.Value : BeltCell.FirstInput(belt.Exit);
            return new BeltCell(belt.Position, PieceKind.Corner, input, belt.Exit);
        }

        // The side of `cell` that the neighbouring `other` is on.
        private static Side SideFacing(GridPos cell, GridPos other)
        {
            if (other.X > cell.X) return Side.East;
            if (other.X < cell.X) return Side.West;
            return other.Y > cell.Y ? Side.North : Side.South;
        }

        // From where a parcel rests on a cell to the edge it moves out across.
        private static Leg Leaving(BoardLayout layout, GridPos from, Vector2 travel, Side? enteredBy = null)
        {
            BeltCell belt = layout.GetBelt(from);
            if (belt != null) return BeltHalf(Through(belt, enteredBy), false);
            return Line(Centre(from), Centre(from) + travel * HalfCell, travel); // source
        }

        // The first (entering) or second (leaving) half of a belt cell's route.
        private static Leg BeltHalf(BeltCell belt, bool first)
        {
            Vector2 centre = Centre(belt.Position);
            Vector2 entry = Direction(belt.Entry);
            Vector2 exit = Direction(belt.Exit);

            if (belt.Exit == belt.Entry.Opposite()) // a straight, or a junction with no branch chosen
            {
                return first ? Line(centre + entry * HalfCell, centre, -entry)
                             : Line(centre, centre + exit * HalfCell, exit);
            }

            Vector2 pivot = centre + (entry + exit) * HalfCell;
            float start = Mathf.Atan2(-exit.y, -exit.x);  // pivot to entry-edge middle
            float end = Mathf.Atan2(-entry.y, -entry.x);  // pivot to exit-edge middle
            float sweep = Mathf.DeltaAngle(start * Mathf.Rad2Deg, end * Mathf.Rad2Deg) * Mathf.Deg2Rad * 0.5f;
            return new Leg
            {
                Arc = true,
                Centre = pivot,
                Angle = first ? start : start + sweep,
                Sweep = sweep,
                Length = CornerRadius * Mathf.Abs(sweep)
            };
        }
    }
}
