using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using Unity.Mathematics;

namespace Basanos.ICS.Editor {
    /// <summary>
    /// Encapsulates probe state for mesh generation modes (Triangular, Hexagonal, Mollweide).
    /// </summary>
    public class ICSProbeData {
        public enum MeshModeEnum { Vertex, Triangular, Hexagonal, Mollweide }
        public enum ProbeModeEnum { LatLon, PackedIndex, Address }

        public int Resolution { get; set; }
        public float Radius { get; set; }
        public double CentralMeridianOffset { get; set; }
        public MeshModeEnum MeshMode { get; set; }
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
            MeshMode = MeshModeEnum.Hexagonal;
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
        /// Checks if the probe data is valid for the current mesh mode.
        /// </summary>
        public bool IsValid() {
            if (MeshMode == MeshModeEnum.Triangular) return ProbedTriangle.HasValue;
            if (MeshMode == MeshModeEnum.Hexagonal) return ProbedVertex.HasValue;
            if (MeshMode == MeshModeEnum.Mollweide) return ProbedVertex.HasValue;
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

