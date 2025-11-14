using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.ICS.Editor;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.DualSubdividedIcosahedron;
using Basanos.ICS.Runtime.Sphere;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using Basanos.Runtime;
using Basanos.Runtime.Features;
using Basanos.Runtime.Topology;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Static utility class for feature manipulation operations.
    /// Handles feature creation, growth algorithms, and boundary tracing.
    /// </summary>
    public static class FeatureOperations {
        /// <summary>
        /// Creates a new feature with default values.
        /// Creates the feature polygon from the currently probed cell, or from the cell at prime meridian/equator if no probe is set.
        /// </summary>
        public static Feature CreateNewFeature(FeatureType featureType, double timelineValue) {
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return null;

            var newFeature = new Feature {
                Type = featureType,
                StartTimestamp = timelineValue,
                EndTimestamp = timelineValue + 100.0,
                VisualColor = GetDefaultColorForType(featureType)
            };

            // Get cell boundary from probe or default location
            var cell = GetCellFromProbeOrDefault();
            if (cell == null || cell.Boundary == null || cell.Boundary.Count < 3) {
                EditorUtility.DisplayDialog("Error", "Failed to get valid cell boundary for feature creation.", "OK");
                return null;
            }

            // Get resolution from PlanetMeshSettings
            var meshSettings = AssetDatabase.LoadAssetAtPath<PlanetMeshSettings>("Assets/Settings/PlanetMeshSettings.asset");
            if (meshSettings == null) {
                EditorUtility.DisplayDialog("Error", "PlanetMeshSettings not found at Assets/Settings/PlanetMeshSettings.asset", "OK");
                return null;
            }

            int resolution = meshSettings.Subdivisions;

            // Create BarycentricPolygon from cell, then convert to BasePolygon
            var barycentricPolygon = BarycentricPolygon.FromCell(cell, resolution);
            if (barycentricPolygon == null) {
                EditorUtility.DisplayDialog("Error", "Failed to create barycentric polygon from cell.", "OK");
                return null;
            }

            newFeature.BasePolygon = barycentricPolygon.ToCartesian();

            featuresManager.AddFeature(newFeature);

            Undo.RecordObject(featuresManager, "Create Feature");
            EditorUtility.SetDirty(featuresManager);

            // Debug.Log($"Created new {featureType} feature with ID: {newFeature.ID} using cell with {cell.Boundary.Count} boundary vertices");
            
            return newFeature;
        }

        /// <summary>
        /// Gets a cell from the current probe position, or from prime meridian/equator intersection if no probe is set.
        /// </summary>
        static Basanos.ICS.Runtime.DualSubdividedIcosahedron.Cell GetCellFromProbeOrDefault() {
            // Get resolution from PlanetMeshSettings
            var meshSettings = AssetDatabase.LoadAssetAtPath<PlanetMeshSettings>("Assets/Settings/PlanetMeshSettings.asset");
            if (meshSettings == null) {
                Debug.LogError("PlanetMeshSettings not found at Assets/Settings/PlanetMeshSettings.asset");
                return null;
            }

            int resolution = meshSettings.Subdivisions;

            try {
                // Build the dual mesh
                var dualMesh = Basanos.ICS.Runtime.DualSubdividedIcosahedron.DualSubdividedIcosahedronBuilder.GetOrBuild(resolution);
                
                // Try to get cell from current probe position
                var probe = ICSEditorPreferences.Address;
                if (probe.HasValue) {
                    Debug.Log($"R{probe.Value.Resolution}:F{probe.Value.Face}:({probe.Value.i},{probe.Value.j},{probe.Value.k}) => V{dualMesh.GetCellByVertex(probe.Value).Index}");
                    
                    var cell = dualMesh.GetCellByVertex(probe.Value);
                    if (cell != null) return cell;
                }

                // Fall back to prime meridian/equator intersection (lat=0, lon=0)
                var vertex = Vertex.NullIsland(dualMesh.Resolution);
                Debug.Log($"R{vertex.Resolution}:F{vertex.Face}:({vertex.i},{vertex.j},{vertex.k}) => V{dualMesh.GetCellByVertex(vertex).Index}");
                return dualMesh.GetCellByVertex(vertex);

            } catch (Exception e) {
                Debug.LogError($"Failed to get cell: {e.Message}");
                return null;
            }
        }

        /// <summary>
        /// Grows a feature from the specified probe location.
        /// Uses hexagonal cell expansion with configurable radius and randomness.
        /// </summary>
        public static bool GrowFeatureFromProbe(Feature feature, int growthRadius, float growthRandomness, int probeFace, int probeI, int probeJ) {
            if (feature == null) {
                EditorUtility.DisplayDialog("Error", "No feature provided.", "OK");
                return false;
            }

            // Get resolution from PlanetMeshSettings
            var meshSettings = AssetDatabase.LoadAssetAtPath<PlanetMeshSettings>("Assets/Settings/PlanetMeshSettings.asset");
            if (meshSettings == null) {
                EditorUtility.DisplayDialog("Error", "PlanetMeshSettings not found at Assets/Settings/PlanetMeshSettings.asset", "OK");
                return false;
            }

            int resolution = meshSettings.Subdivisions;

            try {
                // Create BarycentricPolygon from current feature
                var barycentricPolygon = BarycentricPolygon.FromCartesian(feature.BasePolygon, resolution);
                
                if (barycentricPolygon == null) {
                    EditorUtility.DisplayDialog("Error", "Failed to create barycentric polygon from feature.", "OK");
                    return false;
                }

                // Get base polygon from barycentric approach
                var dual = DualSubdividedIcosahedronBuilder.GetOrBuild(resolution);
                barycentricPolygon.Grow(growthRadius, new (growthRandomness));
                feature.BasePolygon = barycentricPolygon.ToCartesian();

                if (feature.BasePolygon.Count < 3) {
                    EditorUtility.DisplayDialog("Error", "Failed to generate valid boundary (less than 3 vertices).", "OK");
                    return false;
                }

                // Update visualization
                var featuresManager = FeaturesManager.Instance;
                if (featuresManager != null) {
                    featuresManager.UpdateFeatureVisualization(feature.ID);
                    EditorUtility.SetDirty(featuresManager);
                }

                // Debug.Log($"Feature grown from probe with {barycentricPolygon.CellIndices.Count} cells and {barycentricPolygon.VertexCount} boundary vertices");
                return true;

            } catch (System.Exception e) {
                EditorUtility.DisplayDialog("Error", $"Failed to grow feature: {e.Message}", "OK");
                Debug.LogError($"Error growing feature: {e}");
                return false;
            }
        }


        /// <summary>
        /// Gets the default color for a feature type.
        /// </summary>
        public static Color GetDefaultColorForType(FeatureType type) {
            return type switch {
                FeatureType.Craton => new Color(0.8f, 0.6f, 0.4f),
                FeatureType.ContinentalCrust => new Color(0.4f, 0.7f, 0.4f),
                FeatureType.OceanicCrust => new Color(0.3f, 0.5f, 0.8f),
                _ => Color.gray
            };
        }
    }
}

