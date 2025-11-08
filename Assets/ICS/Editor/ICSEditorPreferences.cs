using UnityEditor;

namespace Basanos.ICS.Editor {
    /// <summary>
    /// Centralized management of ICS editor preferences using EditorPrefs.
    /// Provides type-safe access to all persisted settings.
    /// </summary>
    public static class ICSEditorPreferences {
        private const string PREF_RESOLUTION = "ICS.Resolution";
        private const string PREF_RADIUS = "ICS.Radius";
        private const string PREF_OVERLAY = "ICS.EnableOverlay";
        private const string PREF_CELL_TYPE = "ICS.CellType";
        private const string PREF_PROBE_MODE = "ICS.ProbeMode";
        private const string PREF_LAT = "ICS.ProbeLat";
        private const string PREF_LON = "ICS.ProbeLon";
        private const string PREF_PACKED_INDEX = "ICS.PackedIndex";
        private const string PREF_ADDRESS_FACE = "ICS.AddressFace";
        private const string PREF_ADDRESS_I = "ICS.AddressI";
        private const string PREF_ADDRESS_J = "ICS.AddressJ";
        private const string PREF_ADDRESS_SUB_INDEX = "ICS.AddressSubIndex";

        /// <summary>
        /// Gets or sets the grid resolution (0-8).
        /// </summary>
        public static int Resolution {
            get => EditorPrefs.GetInt(PREF_RESOLUTION, 3);
            set => EditorPrefs.SetInt(PREF_RESOLUTION, value);
        }

        /// <summary>
        /// Gets or sets the sphere radius.
        /// </summary>
        public static float Radius {
            get => EditorPrefs.GetFloat(PREF_RADIUS, 1000f);
            set => EditorPrefs.SetFloat(PREF_RADIUS, value);
        }

        /// <summary>
        /// Gets or sets whether the overlay is enabled.
        /// </summary>
        public static bool EnableOverlay {
            get => EditorPrefs.GetBool(PREF_OVERLAY, false);
            set => EditorPrefs.SetBool(PREF_OVERLAY, value);
        }

        /// <summary>
        /// Gets or sets the mesh mode (0 = Triangular, 1 = Hexagonal, 2 = Mollweide).
        /// </summary>
        public static int MeshMode {
            get => EditorPrefs.GetInt(PREF_CELL_TYPE, 1);
            set => EditorPrefs.SetInt(PREF_CELL_TYPE, value);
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
        /// Gets or sets the address face index.
        /// </summary>
        public static int AddressFace {
            get => EditorPrefs.GetInt(PREF_ADDRESS_FACE, 0);
            set => EditorPrefs.SetInt(PREF_ADDRESS_FACE, value);
        }

        /// <summary>
        /// Gets or sets the address I coordinate.
        /// </summary>
        public static int AddressI {
            get => EditorPrefs.GetInt(PREF_ADDRESS_I, 0);
            set => EditorPrefs.SetInt(PREF_ADDRESS_I, value);
        }

        /// <summary>
        /// Gets or sets the address J coordinate.
        /// </summary>
        public static int AddressJ {
            get => EditorPrefs.GetInt(PREF_ADDRESS_J, 0);
            set => EditorPrefs.SetInt(PREF_ADDRESS_J, value);
        }

        /// <summary>
        /// Gets or sets the address sub-index.
        /// </summary>
        public static byte AddressSubIndex {
            get => (byte)EditorPrefs.GetInt(PREF_ADDRESS_SUB_INDEX, 0);
            set => EditorPrefs.SetInt(PREF_ADDRESS_SUB_INDEX, value);
        }
    }
}

