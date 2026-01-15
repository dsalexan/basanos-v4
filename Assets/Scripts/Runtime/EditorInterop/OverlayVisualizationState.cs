using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Projection;
using UnityEngine;

namespace Basanos.Runtime.Planet
{
    /// <summary>
    /// Shared state for overlay visualization editor tools and scene view overlays.
    /// </summary>
    public static class OverlayVisualizationState
    {
        private const string PREFS_PREFIX = "Basanos.Overlay.";

        #region Toggles
        private static bool _equatorEnabled = false;
        public static bool EquatorEnabled { 
            get => _equatorEnabled; 
            set { _equatorEnabled = value; Save(); } 
        }

        private static bool _antimeridianEnabled = true;
        public static bool AntimeridianEnabled { 
            get => _antimeridianEnabled; 
            set { _antimeridianEnabled = value; Save(); } 
        }

        private static bool _meridians45Enabled = false;
        public static bool Meridians45Enabled { 
            get => _meridians45Enabled; 
            set { _meridians45Enabled = value; Save(); } 
        }

        private static bool _meridians90Enabled = false;
        public static bool Meridians90Enabled { 
            get => _meridians90Enabled; 
            set { _meridians90Enabled = value; Save(); } 
        }

        private static bool _meridians135Enabled = false;
        public static bool Meridians135Enabled { 
            get => _meridians135Enabled; 
            set { _meridians135Enabled = value; Save(); } 
        }

        private static bool _primeMeridianEnabled = false;
        public static bool PrimeMeridianEnabled { 
            get => _primeMeridianEnabled; 
            set { _primeMeridianEnabled = value; Save(); } 
        }
        #endregion

        #region Projection
        private static SphereProjectionType _projectionType = SphereProjectionType.Orthographic3D;
        public static SphereProjectionType ProjectionType { 
            get => _projectionType; 
            set { _projectionType = value; Save(); } 
        }
        #endregion

        public static bool IsAnyOverlayEnabled => EquatorEnabled || AntimeridianEnabled || Meridians45Enabled || Meridians90Enabled || Meridians135Enabled || PrimeMeridianEnabled;

        static OverlayVisualizationState() {
            Load();
        }

        private static void Save() {
#if UNITY_EDITOR
            UnityEditor.EditorPrefs.SetBool(PREFS_PREFIX + "Equator", _equatorEnabled);
            UnityEditor.EditorPrefs.SetBool(PREFS_PREFIX + "Antimeridian", _antimeridianEnabled);
            UnityEditor.EditorPrefs.SetBool(PREFS_PREFIX + "Meridians45", _meridians45Enabled);
            UnityEditor.EditorPrefs.SetBool(PREFS_PREFIX + "Meridians90", _meridians90Enabled);
            UnityEditor.EditorPrefs.SetBool(PREFS_PREFIX + "Meridians135", _meridians135Enabled);
            UnityEditor.EditorPrefs.SetBool(PREFS_PREFIX + "PrimeMeridian", _primeMeridianEnabled);
            UnityEditor.EditorPrefs.SetInt(PREFS_PREFIX + "Projection", (int)_projectionType);
#endif
        }

        private static void Load() {
#if UNITY_EDITOR
            _equatorEnabled = UnityEditor.EditorPrefs.GetBool(PREFS_PREFIX + "Equator", false);
            _antimeridianEnabled = UnityEditor.EditorPrefs.GetBool(PREFS_PREFIX + "Antimeridian", true);
            _meridians45Enabled = UnityEditor.EditorPrefs.GetBool(PREFS_PREFIX + "Meridians45", false);
            _meridians90Enabled = UnityEditor.EditorPrefs.GetBool(PREFS_PREFIX + "Meridians90", false);
            _meridians135Enabled = UnityEditor.EditorPrefs.GetBool(PREFS_PREFIX + "Meridians135", false);
            _primeMeridianEnabled = UnityEditor.EditorPrefs.GetBool(PREFS_PREFIX + "PrimeMeridian", false);
            _projectionType = (SphereProjectionType)UnityEditor.EditorPrefs.GetInt(PREFS_PREFIX + "Projection", (int)SphereProjectionType.Orthographic3D);
#endif
        }
    }
}

