using System.IO;
using Basanos.Runtime.Planet;
using Basanos.Runtime.Visualization;
using Basanos.Topology.Runtime.SubdividedIcosahedron;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Serialization;

namespace Basanos.Topology.Editor.TopologyDebug {
    /// <summary>
    /// ScriptableObject holding persistent debug inputs and toggles.
    /// </summary>
    public class DebugSettings : ScriptableObject {
        const string DEFAULT_ASSET_PATH = "Assets/Scripts/Topology/Editor/TopologyDebug/DebugSettings.asset";
        const int MIN_FACE_ID = 0;

        // Sources
        public bool Enabled = true;
        public bool UsePlanetSettings = true;
        public bool AutoSyncFromInteraction = false;
        
        // Planet settings (used when UsePlanetSettings is false)
        [SerializeField] int _resolution = 5;
        [SerializeField] float _radius = 1f;
        [FormerlySerializedAs("_gridMode")]
        [SerializeField] PlanetMeshSettings.TopologyMode _topology = PlanetMeshSettings.TopologyMode.Triangular;
        
        // Random settings
        public int Seed = -1;
        
        // Interaction settings
        public int FaceID;
        public int I;
        public int J;
        [SerializeField] int _growthRadius = 0;
        [SerializeField] float _growthRandomness = 0f;
        
        // Debug settings - Cells
        public bool DrawVertex = true;
        public bool DrawFace = true;
        public bool DrawDualCell = true;
        public bool DrawCellVertices = true;
        public bool DrawNeighbourhood = false;
        public bool DrawRegionBoundary = false;
        public bool DrawRegionCellsContour = false;
        public bool DrawGrowthLabels = false;
        public bool DrawGrowthNeighbours = false;
        
        // Debug settings - Features
        public bool DrawFeatureVertices = false;
        public bool DrawFeatureCells = false;
        public bool DrawFeatureHighlight = true;
        
        // Debug settings - Polygon Capture
        public bool DrawCapturePolygons = true;
        public bool DrawCapturedPoint = true;

        #region Transformed Properties
        
        /// <summary>
        /// Resolution - conditionally reads from PlanetSettings, clamps to min 0.
        /// </summary>
        public int Resolution {
            get => UsePlanetSettings ? PlanetSettings.GetInstance().GetResolution() : Mathf.Max(0, _resolution);
            set => _resolution = Mathf.Max(0, value);
        }

        /// <summary>
        /// Mesh topology - conditionally reads from PlanetSettings or the local debug override.
        /// </summary>
        public PlanetMeshSettings.TopologyMode Topology {
            get => UsePlanetSettings
                ? PlanetSettings.GetInstance().GetTopologyMode()
                : PlanetMeshSettings.NormalizeTopologyMode(_topology);
            set => _topology = PlanetMeshSettings.NormalizeTopologyMode(value);
        }

        /// <summary>
        /// Radius - conditionally reads from PlanetSettings, clamps to min 0.0001.
        /// </summary>
        public float Radius {
            get => UsePlanetSettings ? PlanetSettings.GetInstance().GetRadius() : Mathf.Max(0.0001f, _radius);
            set => _radius = Mathf.Max(0.0001f, value);
        }

        /// <summary>
        /// GrowthRadius - clamps to min 0.
        /// </summary>
        public int GrowthRadius {
            get => _growthRadius;
            set => _growthRadius = Mathf.Max(0, value);
        }

        /// <summary>
        /// GrowthRandomness - clamps to 0-1 range.
        /// </summary>
        public float GrowthRandomness {
            get => Mathf.Clamp01(_growthRandomness);
            set => _growthRandomness = Mathf.Clamp01(value);
        }

        /// <summary>
        /// Frequency - computed from Resolution.
        /// </summary>
        public int Frequency => 1 << Mathf.Max(0, Resolution);
        
        #endregion

        private void OnValidate() {
            _topology = PlanetMeshSettings.NormalizeTopologyMode(_topology);
        }

        #region API
        
        public static DebugSettings LoadOrCreate() {
            string[] guids = AssetDatabase.FindAssets("t:DebugSettings");
            if (guids != null && guids.Length > 0) {
                string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                var found = AssetDatabase.LoadAssetAtPath<DebugSettings>(path);
                if (found != null) return found;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(DEFAULT_ASSET_PATH));

            var instance = CreateInstance<DebugSettings>();
            AssetDatabase.CreateAsset(instance, DEFAULT_ASSET_PATH);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            return instance;
        }

        public bool TryGetVertex(out Vertex vertex, out string error) {
            vertex = default;
            error = null;

            int resolution = Resolution;
            if (!IsFaceValid(out error)) return false;
            if (!AreCoordinatesValid(resolution, out error)) return false;

            Builder.GetOrBuild(resolution);
            vertex = new Vertex(resolution, FaceID, new int2(I, J));
            vertex = vertex.GetSafe();

            return true;
        }

        public string GetStatus() => Enabled ? "Debug drawing enabled" : "Debug drawing disabled";
        
        #endregion

        #region Validation
        
        bool IsFaceValid(out string error) {
            error = null;

            int maxFaceIndex = Icosahedron.Icosahedron.Faces.Length - 1;
            if (FaceID < MIN_FACE_ID || FaceID > maxFaceIndex) {
                error = $"Face {FaceID} out of range [{MIN_FACE_ID}, {maxFaceIndex}]";
                return false;
            }

            return true;
        }

        bool AreCoordinatesValid(int resolution, out string error) {
            error = null;

            if (I < 0 || J < 0) {
                error = "Vertex coordinates cannot be negative";
                return false;
            }

            int frequency = 1 << Mathf.Max(0, resolution);
            if (I + J > frequency) {
                error = $"i + j must be ≤ frequency ({frequency})";
                return false;
            }

            return true;
        }
        
        #endregion
    }
}
