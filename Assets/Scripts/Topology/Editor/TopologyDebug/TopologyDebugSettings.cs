using System.IO;
using Basanos.Runtime.Planet;
using Basanos.Topology.SubdividedIcosahedron;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
namespace Basanos.Topology.Editor.TopologyDebug {
    /// <summary>
    /// ScriptableObject holding persistent topology debug inputs and toggles.
    /// </summary>
    public class TopologyDebugSettings : ScriptableObject {
        private const string DEFAULT_ASSET_PATH = "Assets/Scripts/Topology/Editor/Debug/TopologyDebugSettings.asset";
        const int MIN_FACE_ID = 0;

        [SerializeField] bool _enabled = true;
        //
        [SerializeField] bool _usePlanetSettings = true;
        [SerializeField] bool _autoSyncFromInteraction = false;
        // 
        // PLANET SETTINGS
        [SerializeField] int _resolution = 5;
        [SerializeField] float _radius = 1f;
        [SerializeField] PlanetMeshSettings.GridMode _gridMode = PlanetMeshSettings.GridMode.Triangular;
        // RANDOM SETTINGS
        [SerializeField] int _seed = -1;
        // INTERACTION SETTINGS
        [SerializeField] int _faceID;
        [SerializeField] int _i;
        [SerializeField] int _j;
        [SerializeField] int _growthRadius = 0;
        [SerializeField] float _growthRandomness = 0f;
        // DEBUG SETTINGS
        [SerializeField] bool _drawVertex = true;
        [SerializeField] bool _drawFace = true;
        [SerializeField] bool _drawDualCell = true;
        [SerializeField] public bool _drawCellVertices = true;
        [SerializeField] bool _drawNeighbourhood = false;
        [SerializeField] bool _drawRegionBoundary = false;
        [SerializeField] public bool _drawRegionCellsContour = false;
        [SerializeField] public bool _drawGrowthLabels = false;
        [SerializeField] bool _drawGrowthNeighbours = false;
        [SerializeField] bool _drawFeatureVertices = false;
        [SerializeField] public bool _drawFeatureCells = false;

        #region Properties
        /// <summary>
        /// Gets or sets whether debug drawing is enabled.
        /// </summary>
        public bool Enabled {
            get => _enabled;
            set => _enabled = value;
        }

        /// <summary>
        /// Gets or sets whether to pull resolution and radius from PlanetSettings.
        /// </summary>
        public bool UsePlanetSettings {
            get => _usePlanetSettings;
            set => _usePlanetSettings = value;
        }

        /// <summary>
        /// Gets or sets whether to mirror the current interaction selection.
        /// </summary>
        public bool AutoSyncFromInteraction {
            get => _autoSyncFromInteraction;
            set => _autoSyncFromInteraction = value;
        }

        /// <summary>
        /// Gets or sets the random seed for growth visuals (-1 = random).
        /// </summary>
        public int Seed {
            get => _seed;
            set => _seed = value;
        }

        /// <summary>
        /// Gets or sets the target resolution exponent (frequency = 2^resolution).
        /// </summary>
        public int Resolution {
            get => _usePlanetSettings ? PlanetSettings.GetInstance().GetResolution() : Mathf.Max(0, _resolution);
            set => _resolution = Mathf.Max(0, value);
        }

        /// <summary>
        /// Gets or sets the grid/projection mode used for debug drawing.
        /// </summary>
        public PlanetMeshSettings.GridMode GridMode {
            get => _usePlanetSettings ? PlanetSettings.GetInstance().GetGridMode() : _gridMode;
            set => _gridMode = value;
        }

        /// <summary>
        /// Gets or sets the face ID.
        /// </summary>
        public int FaceID {
            get => _faceID;
            set => _faceID = value;
        }

        /// <summary>
        /// Gets or sets the barycentric i coordinate.
        /// </summary>
        public int I {
            get => _i;
            set => _i = value;
        }

        /// <summary>
        /// Gets or sets the barycentric j coordinate.
        /// </summary>
        public int J {
            get => _j;
            set => _j = value;
        }

        /// <summary>
        /// Gets or sets the sphere radius used for handle drawing.
        /// </summary>
        public float Radius {
            get => _usePlanetSettings ? PlanetSettings.GetInstance().GetRadius() : Mathf.Max(0.0001f, _radius);
            set => _radius = Mathf.Max(0.0001f, value);
        }

        /// <summary>
        /// Gets or sets whether to draw the vertex marker and label.
        /// </summary>
        public bool DrawVertex {
            get => _drawVertex;
            set => _drawVertex = value;
        }

        /// <summary>
        /// Gets or sets whether to draw the owning face outline.
        /// </summary>
        public bool DrawFace {
            get => _drawFace;
            set => _drawFace = value;
        }

        /// <summary>
        /// Gets or sets whether to draw the dual cell hexagon.
        /// </summary>
        public bool DrawDualCell {
            get => _drawDualCell;
            set => _drawDualCell = value;
        }

        /// <summary>
        /// Gets or sets whether to draw neighbouring cells around the target vertex.
        /// </summary>
        public bool DrawNeighbourhood {
            get => _drawNeighbourhood;
            set => _drawNeighbourhood = value;
        }

        /// <summary>
        /// Gets or sets whether to draw a growth region around the target vertex.
        /// </summary>
        public bool DrawRegionBoundary {
            get => _drawRegionBoundary;
            set => _drawRegionBoundary = value;
        }

        /// <summary>
        /// Gets or sets whether to draw neighbourhoods of the growth cells.
        /// </summary>
        public bool DrawGrowthNeighbours {
            get => _drawGrowthNeighbours;
            set => _drawGrowthNeighbours = value;
        }

        /// <summary>
        /// Gets or sets the growth radius used for debug growth visualization.
        /// </summary>
        public int GrowthRadius {
            get => _growthRadius;
            set => _growthRadius = Mathf.Max(0, value);
        }

        /// <summary>
        /// Gets or sets the growth randomness used for debug growth visualization.
        /// </summary>
        public float GrowthRandomness {
            get => Mathf.Clamp01(_growthRandomness);
            set => _growthRandomness = Mathf.Clamp01(value);
        }

        /// <summary>
        /// Gets or sets whether to draw vertices of the currently selected feature.
        /// </summary>
        public bool DrawFeatureVertices {
            get => _drawFeatureVertices;
            set => _drawFeatureVertices = value;
        }

        /// <summary>
        /// Gets the frequency for the configured resolution.
        /// </summary>
        public int Frequency {
            get {
                int resolution = Resolution;
                return 1 << Mathf.Max(0, resolution);
            }
        }
        #endregion

        #region API
        /// <summary>
        /// Loads an existing settings asset or creates one at the default path.
        /// </summary>
        public static TopologyDebugSettings LoadOrCreate() {
            string[] guids = AssetDatabase.FindAssets("t:TopologyDebugSettings");
            if (guids != null && guids.Length > 0) {
                string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                var found = AssetDatabase.LoadAssetAtPath<TopologyDebugSettings>(path);
                if (found != null) return found;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(DEFAULT_ASSET_PATH));

            var instance = CreateInstance<TopologyDebugSettings>();
            AssetDatabase.CreateAsset(instance, DEFAULT_ASSET_PATH);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            return instance;
        }

        /// <summary>
        /// Validates input coordinates and builds a safe vertex.
        /// </summary>
        public bool TryGetVertex(out Vertex vertex, out string error) {
            vertex = default;
            error = null;

            int resolution = Resolution;
            if (!IsFaceValid(out error)) return false;
            if (!AreCoordinatesValid(resolution, out error)) return false;

            SubdividedIcosahedron.Builder.GetOrBuild(resolution);
            vertex = new Vertex(resolution, _faceID, new int2(_i, _j));
            vertex = vertex.GetSafe();

            return true;
        }

        /// <summary>
        /// Returns a short status string for UI display.
        /// </summary>
        public string GetStatus() => _enabled ? "Debug drawing enabled" : "Debug drawing disabled";
        
        #endregion

        #region Validation
        /// <summary>
        /// Checks if the configured face index is within the valid range.
        /// </summary>
        bool IsFaceValid(out string error) {
            error = null;

            int maxFaceIndex = Icosahedron.Icosahedron.Faces.Length - 1;
            if (_faceID < MIN_FACE_ID || _faceID > maxFaceIndex) {
                error = $"Face {_faceID} out of range [{MIN_FACE_ID}, {maxFaceIndex}]";
                return false;
            }

            return true;
        }

        /// <summary>
        /// Checks barycentric coordinates against the current resolution.
        /// </summary>
        bool AreCoordinatesValid(int resolution, out string error) {
            error = null;

            if (_i < 0 || _j < 0) {
                error = "Vertex coordinates cannot be negative";
                return false;
            }

            int frequency = 1 << Mathf.Max(0, resolution);
            if (_i + _j > frequency) {
                error = $"i + j must be ≤ frequency ({frequency})";
                return false;
            }

            return true;
        }
        #endregion
    }
}

