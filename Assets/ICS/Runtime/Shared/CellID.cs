using System;

namespace Basanos.ICS.Runtime {
    /// <summary>
    /// Represents a unique cell identifier in the Icosphere Cell System.
    /// Packed 64-bit format: Res(6) | Face(5) | I(26) | J(26) | IsPent(1)
    /// </summary>
    public readonly struct CellID : IEquatable<CellID> {
        private readonly ulong _bits;

        // Bit layout constants
        private const int RES_SHIFT = 58;
        private const int FACE_SHIFT = 53;
        private const int I_SHIFT = 27;
        private const int J_SHIFT = 1;
        private const int FLAG_SHIFT = 0;

        private const ulong RES_MASK = 0x3Ful << RES_SHIFT;
        private const ulong FACE_MASK = 0x1Ful << FACE_SHIFT;
        private const ulong I_MASK = 0x3FFFFFFul << I_SHIFT;
        private const ulong J_MASK = 0x3FFFFFFul << J_SHIFT;
        private const ulong FLAG_MASK = 0x1ul;

        /// <summary>
        /// Resolution level (0-63).
        /// </summary>
        public int Resolution => (int)((_bits & RES_MASK) >> RES_SHIFT);

        /// <summary>
        /// Face index (0-19) on the icosahedron.
        /// </summary>
        public int Face => (int)((_bits & FACE_MASK) >> FACE_SHIFT);

        /// <summary>
        /// Integer barycentric coordinate I.
        /// </summary>
        public int I => (int)((_bits & I_MASK) >> I_SHIFT);

        /// <summary>
        /// Integer barycentric coordinate J.
        /// </summary>
        public int J => (int)((_bits & J_MASK) >> J_SHIFT);

        /// <summary>
        /// True if this cell is a pentagon (valence 5).
        /// </summary>
        public bool IsPentagon => (_bits & FLAG_MASK) != 0;

        /// <summary>
        /// Packs cell coordinates into a CellID.
        /// </summary>
        public static CellID Pack(int res, int face, int i, int j, bool isPentagon = false) {
            ulong bits = 0;
            bits |= ((ulong)res & 0x3Ful) << RES_SHIFT;
            bits |= ((ulong)face & 0x1Ful) << FACE_SHIFT;
            bits |= ((ulong)i & 0x3FFFFFFul) << I_SHIFT;
            bits |= ((ulong)j & 0x3FFFFFFul) << J_SHIFT;
            if (isPentagon) bits |= 1ul << FLAG_SHIFT;
            return new CellID(bits);
        }
        
        /// <summary>
        /// Parses a packed CellID from a hexadecimal string.
        /// </summary>
        /// <param name="input"></param>
        /// <param name="cellID"></param>
        /// <returns></returns>
        public static bool TryUnpack(string input, out CellID cellID) {
            cellID = default;
            if (string.IsNullOrWhiteSpace(input)) return false;
            
            // Remove 0x prefix if present
            input = input.Trim();
            if (input.StartsWith("0x") || input.StartsWith("0X")) input = input.Substring(2);
            
            // Try to parse as hex
            if (ulong.TryParse(input, System.Globalization.NumberStyles.HexNumber, null, out ulong bits)) {
                // Unpack the bits into components
                int res = (int)((bits >> RES_SHIFT) & 0x3F);
                int face = (int)((bits >> FACE_SHIFT) & 0x1F);
                int i = (int)((bits >> I_SHIFT) & 0x3FFFFFF);
                int j = (int)((bits >> J_SHIFT) & 0x3FFFFFF);
                bool isPent = (bits & 0x1) != 0;
                
                cellID = Pack(res, face, i, j, isPent);
                return true;
            }
            
            return false;
        }

        private CellID(ulong bits) {
            _bits = bits;
        }

        public bool Equals(CellID other) => _bits == other._bits;
        public override bool Equals(object obj) => obj is CellID other && Equals(other);
        public override int GetHashCode() => _bits.GetHashCode();
        public static bool operator ==(CellID a, CellID b) => a._bits == b._bits;
        public static bool operator !=(CellID a, CellID b) => a._bits != b._bits;

        public override string ToString() => $"CellID(Res={Resolution}, Face={Face}, I={I}, J={J}, Pent={IsPentagon})";
        public string ToHexString() => $"0x{_bits:X16}";
    }
}

