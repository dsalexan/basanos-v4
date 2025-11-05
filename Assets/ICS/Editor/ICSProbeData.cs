using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using Unity.Mathematics;

namespace Basanos.ICS.Editor {
    /// <summary>
    /// Encapsulates probe state for both dual (Vertex) and primal (Triangle) cells.
    /// </summary>
    public class ICSProbeData {
        public enum CellTypeEnum { Dual, Primal }
        public enum ProbeModeEnum { LatLon, PackedIndex, Address }

        public int Resolution { get; set; }
        public float Radius { get; set; }
        public CellTypeEnum CellType { get; set; }
        public ProbeModeEnum ProbeMode { get; set; }

        // Probe mode inputs
        public double ProbeLat { get; set; }
        public double ProbeLon { get; set; }
        public string PackedIndexInput { get; set; }
        public int AddressFace { get; set; }
        public int AddressI { get; set; }
        public int AddressJ { get; set; }
        public byte AddressSubIndex { get; set; }

        // Probed results
        public Vertex? ProbedVertex { get; set; }
        public Triangle? ProbedTriangle { get; set; }
        public bool HasValidProbe { get; set; }

        public ICSProbeData() {
            Resolution = 3;
            Radius = 1000f;
            CellType = CellTypeEnum.Dual;
            ProbeMode = ProbeModeEnum.LatLon;
            ProbeLat = 37.775;
            ProbeLon = -122.418;
            PackedIndexInput = "";
            AddressFace = 0;
            AddressI = 0;
            AddressJ = 0;
            AddressSubIndex = 0;
            HasValidProbe = false;
        }

        /// <summary>
        /// Checks if the probe data is valid for the current cell type.
        /// </summary>
        public bool IsValid() {
            if (CellType == CellTypeEnum.Dual) return ProbedVertex.HasValue;
            if (CellType == CellTypeEnum.Primal) return ProbedTriangle.HasValue;
            return false;
        }

        /// <summary>
        /// Clears the probed results.
        /// </summary>
        public void ClearProbe() {
            ProbedVertex = null;
            ProbedTriangle = null;
            HasValidProbe = false;
        }
    }
}

