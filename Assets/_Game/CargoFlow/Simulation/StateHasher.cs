using System.Text;

namespace CargoFlow.Simulation
{
    /// <summary>
    /// Stable 64-bit FNV-1a hash of parcel state; never string.GetHashCode. Fields are fed in explicit order:
    /// parcel count, then per parcel (ordinal ID order): ID, destination ID, X, Y, delivered. The tick counter is
    /// excluded so a repeated state can be recognised later. The layout is static and not hashed.
    /// </summary>
    public static class StateHasher
    {
        private const ulong OffsetBasis = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;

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
