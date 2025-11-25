using Basanos.ICS.Runtime.SubdividedIcosahedron;
using Basanos.Runtime.Selection;
using Unity.Mathematics;
using UnityEditor;

namespace Basanos.ICS.Editor {
    /// <summary>
    /// Centralized management of ICS editor preferences using EditorPrefs.
    /// Stores only editor-specific UI state (probe inputs, brush settings, overlay toggle).
    /// For shared settings (Resolution, Radius, etc.), use SelectionState directly.
    /// </summary>
    public static class ICSEditorPreferences {
        private const string PREF_OVERLAY = "ICS.EnableOverlay";
        private const string PREF_PROBE_MODE = "ICS.ProbeMode";
        private const string PREF_LAT = "ICS.ProbeLat";
        private const string PREF_LON = "ICS.ProbeLon";
        private const string PREF_PACKED_INDEX = "ICS.PackedIndex";
        private const string PREF_ADDRESS_FACE = "ICS.AddressFace";
        private const string PREF_ADDRESS_I = "ICS.AddressI";
        private const string PREF_ADDRESS_J = "ICS.AddressJ";
        private const string PREF_ADDRESS_SUB_INDEX = "ICS.AddressSubIndex";
        private const string PREF_SHOW_BRUSH = "ICS.ShowBrush";
        private const string PREF_BRUSH_RADIUS = "ICS.BrushRadius";

        /// <summary>
        /// Gets or sets whether the overlay is enabled.
        /// </summary>
        public static bool EnableOverlay {
            get => EditorPrefs.GetBool(PREF_OVERLAY, false);
            set => EditorPrefs.SetBool(PREF_OVERLAY, value);
        }

        /// <summary>
        /// Gets or sets the probe mode (0 = LatLon, 1 = PackedIndex, 2 = Address).
        /// </summary>
        public static int ProbeMode {
            get => EditorPrefs.GetInt(PREF_PROBE_MODE, 0);
            set => EditorPrefs.SetInt(PREF_PROBE_MODE, value);
        }

        /// <summary>
        /// Gets or sets the probe latitude.
        /// </summary>
        public static double ProbeLat {
            get => EditorPrefs.GetFloat(PREF_LAT, 37.775f);
            set => EditorPrefs.SetFloat(PREF_LAT, (float)value);
        }

        /// <summary>
        /// Gets or sets the probe longitude.
        /// </summary>
        public static double ProbeLon {
            get => EditorPrefs.GetFloat(PREF_LON, -122.418f);
            set => EditorPrefs.SetFloat(PREF_LON, (float)value);
        }

        /// <summary>
        /// Gets or sets the packed index input string.
        /// </summary>
        public static string PackedIndexInput {
            get => EditorPrefs.GetString(PREF_PACKED_INDEX, "");
            set => EditorPrefs.SetString(PREF_PACKED_INDEX, value);
        }

        /// <summary>
        /// Gets the current address as a Vertex, or null if no valid probe is set.
        /// </summary>
        public static Vertex? Address {
            get {
                int face = AddressFace;
                int i = AddressI;
                int j = AddressJ;
                
                // Check if coordinates are valid (negative values indicate no probe)
                if (face < 0 || i < 0 || j < 0) return null;
                
                return new Vertex(SelectionState.Resolution, face, new int2(i, j));
            }
        }

        /// <summary>
        /// Gets or sets the address face index.
        /// </summary>
        public static int AddressFace {
            get => EditorPrefs.GetInt(PREF_ADDRESS_FACE, -1);
            set => EditorPrefs.SetInt(PREF_ADDRESS_FACE, value);
        }

        /// <summary>
        /// Gets or sets the address I coordinate.
        /// </summary>
        public static int AddressI {
            get => EditorPrefs.GetInt(PREF_ADDRESS_I, -1);
            set => EditorPrefs.SetInt(PREF_ADDRESS_I, value);
        }

        /// <summary>
        /// Gets or sets the address J coordinate.
        /// </summary>
        public static int AddressJ {
            get => EditorPrefs.GetInt(PREF_ADDRESS_J, -1);
            set => EditorPrefs.SetInt(PREF_ADDRESS_J, value);
        }

        /// <summary>
        /// Gets or sets the address sub-index.
        /// </summary>
        public static byte AddressSubIndex {
            get => (byte)EditorPrefs.GetInt(PREF_ADDRESS_SUB_INDEX, 0);
            set => EditorPrefs.SetInt(PREF_ADDRESS_SUB_INDEX, value);
        }

        /// <summary>
        /// Gets or sets whether the brush preview is shown.
        /// </summary>
        public static bool ShowBrush {
            get => EditorPrefs.GetBool(PREF_SHOW_BRUSH, false);
            set => EditorPrefs.SetBool(PREF_SHOW_BRUSH, value);
        }

        /// <summary>
        /// Gets or sets the brush radius (cell count).
        /// </summary>
        public static int BrushRadius {
            get => EditorPrefs.GetInt(PREF_BRUSH_RADIUS, 5);
            set => EditorPrefs.SetInt(PREF_BRUSH_RADIUS, value);
        }
    }
}
