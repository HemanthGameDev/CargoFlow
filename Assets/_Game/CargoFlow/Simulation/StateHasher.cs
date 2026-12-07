using System.Text;

namespace CargoFlow.Simulation
{
    /// <summary>
    /// Stable 64-bit FNV-1a hash of parcel state; never string.GetHashCode. Fields are fed in explicit order:
    /// parcel count, then per parcel (ordinal ID order): ID, destination ID, X, Y, delivered. The tick counter is
    /// excluded so a repeated state can be recognised later. The layout is static and not hashed. On a board with mergers
    /// the side a parcel came onto a merger by and each merger's last admitted input follow, so that a board without
    /// them hashes as before. A parcel with a package type adds a marker and the type; one without adds nothing.
    /// A parcel with a manifest sequence adds a marker, the sequence and whether it is queued, which is the whole state of a source queue
    /// (the release order is the sequence); a parcel without one adds nothing, so a level with no manifest hashes as before.
    /// </summary>
    public static class StateHasher
    {
        private const ulong OffsetBasis = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;
        private const byte TypeMarker = 0xF7; // sets a typed parcel's extra bytes apart
        private const byte SequenceMarker = 0xF8; // likewise for a manifest parcel's sequence and whether it is still queued

        public static ulong Hash(BoardState state)
        {
            ulong h = OffsetBasis;
            h = AddInt(h, state.Parcels.Count);
            foreach (var p in state.Parcels)
            {
                h = AddString(h, p.Id);
                h = AddString(h, p.DestinationId);
                h = AddInt(h, p.Position.X);
                h = AddInt(h, p.Position.Y);
                h = AddByte(h, p.Delivered ? (byte)1 : (byte)0);
                if (p.PackageTypeId != null) h = AddString(AddByte(h, TypeMarker), p.PackageTypeId);
                if (p.Sequence > 0) h = AddByte(AddInt(AddByte(h, SequenceMarker), p.Sequence), p.Queued ? (byte)1 : (byte)0);
                var belt = state.Layout.GetBelt(p.Position);
                if (belt != null && belt.Kind == PieceKind.Merger && p.EnteredBy.HasValue) h = AddByte(h, (byte)p.EnteredBy.Value);
            }
            if (state.LastAdmitted.Count > 0)
                for (int x = 0; x < state.Layout.Width; x++)
                    for (int y = 0; y < state.Layout.Height; y++)
                        if (state.LastAdmitted.TryGetValue(new GridPos(x, y), out Side last))
                            h = AddByte(AddInt(AddInt(h, x), y), (byte)last);
            return h;
        }

        /// <summary>
        /// The key a run uses to recognise a repeated board: <see cref="Hash"/> plus the way every junction on the board
        /// is currently set, because a junction's setting decides where its next parcel goes.
        /// </summary>
        public static ulong CycleKey(BoardState state)
        {
            ulong h = Hash(state);
            BoardLayout layout = state.Layout;
            for (int x = 0; x < layout.Width; x++)
                for (int y = 0; y < layout.Height; y++)
                {
                    BeltCell belt = layout.GetBelt(new GridPos(x, y));
                    if (belt == null || !belt.IsJunction) continue;
                    h = AddByte(AddInt(AddInt(h, x), y), belt.HasExit ? (byte)belt.Exit : (byte)0xFF);
                }
            return h;
        }

        private static ulong AddByte(ulong h, byte b)
        {
            return unchecked((h ^ b) * Prime);
        }

        private static ulong AddInt(ulong h, int v)
        {
            uint u = unchecked((uint)v);
            for (int i = 0; i < 4; i++) h = AddByte(h, (byte)(u >> (8 * i)));
            return h;
        }

        private static ulong AddString(ulong h, string s)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(s);
            h = AddInt(h, bytes.Length);
            foreach (byte b in bytes) h = AddByte(h, b);
            return h;
        }
    }
}
