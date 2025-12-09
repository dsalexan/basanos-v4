namespace Basanos.Topology.Icosahedron {
    /// <summary>
    /// Minimal edge mapping information. For actual coordinate transformations,
    /// use IcosahedronTopology.GetEdgeMap() which provides pure-integer permutations.
    /// </summary>
    public readonly struct EdgeMapping {
        public readonly int TargetFace;
        public readonly int Index; // Edge index (0=AB, 1=BC, 2=CA)
        public readonly byte P0, P1, P2;            // Corner permutation: neighborIndex = p[ourIndex] for indices {0:i, 1:j, 2:k}
        
        public EdgeMapping(int targetFace, int index, byte p0, byte p1, byte p2) {
            TargetFace = targetFace;
            Index = index;
            this.P0 = p0;
            this.P1 = p1;
            this.P2 = p2;
        }

        /// <summary>
        /// Returns corner permutation for given index.
        /// neighbourIndex = p[ourIndex] for indices {0:i, 1:j, 2:k}
        /// </summary>
        public byte this[int idx] => idx == 0 ? P0 : (idx == 1 ? P1 : P2);

        public int[] Permute(int i, int j, int k) {
            int[] srcPos = { i, j, k };
            int[] dstPos = { 0, 0, 0 };
            dstPos[this[0]] = srcPos[0];
            dstPos[this[1]] = srcPos[1];
            dstPos[this[2]] = srcPos[2];

            return dstPos;
        }
    }
}
