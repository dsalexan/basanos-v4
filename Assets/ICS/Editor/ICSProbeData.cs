using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using Unity.Mathematics;

namespace Basanos.ICS.Editor {
    /// <summary>
    /// Encapsulates probe state for mesh generation modes (Triangular, Hexagonal, Mollweide).
    /// Persistent settings are stored via ICSEditorPreferences.
    /// </summary>
    public class ICSProbeData {
        public enum MeshModeEnum { Vertex, Triangular, Hexagonal, Mollweide }
        public enum ProbeModeEnum { LatLon, PackedIndex, Address }

        // Persistent settings - pass-through to ICSEditorPreferences
        public int Resolution {
            get => ICSEditorPreferences.Resolution;
            set => ICSEditorPreferences.Resolution = value;
        }

        public float Radius {
            get => ICSEditorPreferences.Radius;
            set => ICSEditorPreferences.Radius = value;
        }

        public double CentralMeridianOffset {
            get => ICSEditorPreferences.CentralMeridianOffset;
            set => ICSEditorPreferences.CentralMeridianOffset = value;
        }

        public MeshModeEnum MeshMode {
            get => (MeshModeEnum)ICSEditorPreferences.MeshMode;
            set => ICSEditorPreferences.MeshMode = (int)value;
        }

        public ProbeModeEnum ProbeMode {
            get => (ProbeModeEnum)ICSEditorPreferences.ProbeMode;
            set => ICSEditorPreferences.ProbeMode = (int)value;
        }

        public double ProbeLat {
            get => ICSEditorPreferences.ProbeLat;
            set => ICSEditorPreferences.ProbeLat = value;
        }

        public double ProbeLon {
            get => ICSEditorPreferences.ProbeLon;
            set => ICSEditorPreferences.ProbeLon = value;
        }

        public string PackedIndexInput {
            get => ICSEditorPreferences.PackedIndexInput;
            set => ICSEditorPreferences.PackedIndexInput = value;
        }

        public int AddressFace {
            get => ICSEditorPreferences.AddressFace;
            set => ICSEditorPreferences.AddressFace = value;
        }

        public int AddressI {
            get => ICSEditorPreferences.AddressI;
            set => ICSEditorPreferences.AddressI = value;
        }

        public int AddressJ {
            get => ICSEditorPreferences.AddressJ;
            set => ICSEditorPreferences.AddressJ = value;
        }

        public byte AddressSubIndex {
            get => ICSEditorPreferences.AddressSubIndex;
            set => ICSEditorPreferences.AddressSubIndex = value;
        }

        public double GrowthRandomness {
            get => ICSEditorPreferences.GrowthRandomness;
            set => ICSEditorPreferences.GrowthRandomness = value;
        }

        public int GrowthRadius {
            get => ICSEditorPreferences.GrowthRadius;
            set => ICSEditorPreferences.GrowthRadius = value;
        }

        public bool ShowBrush {
            get => ICSEditorPreferences.ShowBrush;
            set => ICSEditorPreferences.ShowBrush = value;
        }

        public int BrushRadius {
            get => ICSEditorPreferences.BrushRadius;
            set => ICSEditorPreferences.BrushRadius = value;
        }

        // Runtime-only state
        public Vertex? ProbedVertex { get; set; }
        public Triangle? ProbedTriangle { get; set; }
        public bool HasValidProbe { get; set; }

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

