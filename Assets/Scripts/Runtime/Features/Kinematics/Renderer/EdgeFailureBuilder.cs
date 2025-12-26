using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics.Analysis.EdgeFailure;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Unity;
using UnityEngine;
using UnityEngine.UIElements;

namespace Basanos.Runtime.Features.Kinematics.Renderer {
    /// <summary>
    /// Manages Edge Failure Analysis visualization including residual velocity arrows.
    /// </summary>
    public class EdgeFailureBuilder : MonoBehaviour {
        private VelocityArrowsBuilder _residualArrowsBuilder = null;
        private VelocityArrowsBuilder _rigidArrowsBuilder = null;
        private VelocityArrowsBuilder _edgeNormalArrowsBuilder = null;
        private VelocityArrowsBuilder _edgeTangentArrowsBuilder = null;
        private CircleBuilder _edgeNormalCirclesBuilder = null;
        private CircleBuilder _edgeTangentCirclesBuilder = null;
        
        /// <summary>
        /// Renders edge failure visualization based on analysis results.
        /// </summary>
        public void Render(
            EdgeFailureAnalysisResult result,
            bool showResiduals,
            bool showRigid,
            bool showEdgeNormal,
            bool showEdgeTangent,
            bool fixedLength,
            double timeScale,
            Feature feature,
            int resolution,
            float sphereRadius,
            SphereProjectionType projection) {
            
            if (result == null || !result.Success) {
                Clear();
                return;
            }
            
            // Handle visibility - active if any is shown
            bool shouldBeVisible = showResiduals || showRigid || showEdgeNormal || showEdgeTangent;
            if (gameObject.activeSelf != shouldBeVisible) {
                gameObject.SetActive(shouldBeVisible);
            }
            
            if (!shouldBeVisible) {
                Clear();
                return;
            }
            
            RenderVelocityArrows(result, showResiduals, showRigid, fixedLength, timeScale, feature, resolution, sphereRadius, projection);
            RenderEdgeVelocityArrows(result, showEdgeNormal, showEdgeTangent, fixedLength, timeScale, feature, resolution, sphereRadius, projection);
        }
        
        /// <summary>
        /// Renders velocity arrows (residual and rigid) from rigid fit.
        /// </summary>
        void RenderVelocityArrows(
            EdgeFailureAnalysisResult result,
            bool showResiduals,
            bool showRigid,
            bool fixedLength,
            double timeScale,
            Feature feature,
            int resolution,
            float sphereRadius,
            SphereProjectionType projection) {
            
            // Create or Find builders
            if (!_residualArrowsBuilder) {
                var t = transform.Find("ResidualVelocityArrows");
                if (t) _residualArrowsBuilder = t.GetComponent<VelocityArrowsBuilder>();
                else {
                    var residualObj = new GameObject("ResidualVelocityArrows");
                    residualObj.transform.SetParent(transform, false);
                    _residualArrowsBuilder = residualObj.AddComponent<VelocityArrowsBuilder>();
                }
            }
            
            if (!_rigidArrowsBuilder) {
                var t = transform.Find("RigidVelocityArrows");
                if (t) _rigidArrowsBuilder = t.GetComponent<VelocityArrowsBuilder>();
                else {
                    var rigidObj = new GameObject("RigidVelocityArrows");
                    rigidObj.transform.SetParent(transform, false);
                    _rigidArrowsBuilder = rigidObj.AddComponent<VelocityArrowsBuilder>();
                }
            }
            
            var planetProjection = new PlanetProjectionDefinition {
                Projection = projection,
                Radius = sphereRadius
            };
            
            var cellCollection = feature.BuildCellCollection(resolution);
            var dual = cellCollection.Dual;
            
            // 1. Build Residual Arrow Definitions (RED)
            if (showResiduals) {
                var residualDefinitions = new List<ArcArrowDefinition>();
                foreach (var kvp in result.RigidFit.CellResiduals) {
                    if (TryBuildArrowDefinition(kvp.Key, kvp.Value, dual, sphereRadius, timeScale, resolution, fixedLength, 0.0f, out var def))
                        residualDefinitions.Add(def);
                }
                Color redHalf = Color.red;
                redHalf.a = 0.5f;
                _residualArrowsBuilder.Build(planetProjection, residualDefinitions, redHalf);
                _residualArrowsBuilder.gameObject.SetActive(true);
            } else {
                _residualArrowsBuilder.gameObject.SetActive(false);
            }
            
            // 2. Build Rigid Arrow Definitions (BLACK)
            if (showRigid) {
                var rigidDefinitions = new List<ArcArrowDefinition>();
                foreach (var kvp in result.RigidFit.CellRigidVelocities) {
                    if (TryBuildArrowDefinition(kvp.Key, kvp.Value, dual, sphereRadius, timeScale, resolution, fixedLength, 0.0f, out var def))
                        rigidDefinitions.Add(def);
                }
                Color blackHalf = Color.black;
                blackHalf.a = 0.5f;
                _rigidArrowsBuilder.Build(planetProjection, rigidDefinitions, blackHalf);
                _rigidArrowsBuilder.gameObject.SetActive(true);
            } else {
                _rigidArrowsBuilder.gameObject.SetActive(false);
            }
        }

        private bool TryBuildArrowDefinition(int cellIndex, Double3 velocity, Dual dual, float sphereRadius, double timeScale, int resolution, bool fixedLength, float altitudeOffset, out ArcArrowDefinition def) {
            def = default;
            double mag = velocity.magnitude;
            if (mag < 1e-10) return false;
            
            var cellCentre = dual.GetCell(cellIndex).Centre;
            Double3 pole = Double3.Cross(cellCentre, velocity).normalized;
            if (pole.magnitude < 0.001) return false;
            
            double arcLength;
            if (fixedLength) {
                // Fixed length equivalent to a cell radius in current resolution
                int frequency = 1 << resolution;
                double nCells = 10.0 * frequency * frequency + 2.0;
                double cellRadiusRad = Math.Sqrt(4.0 / nCells);
                arcLength = cellRadiusRad * 2.0; // "Diameter"
            } else {
                arcLength = mag * timeScale;
            }
            
            if (Math.Abs(arcLength) < 1e-6) return false;
            
            int numSegments = Math.Max(8, (int)(Math.Abs(arcLength) * 10));
            def = new ArcArrowDefinition {
                Radius = sphereRadius + altitudeOffset,
                Axis = pole,
                Anchor = cellCentre,
                Length = arcLength,
                LineWidth = 0.002f * sphereRadius,
                Segments = numSegments
            };
            return true;
        }
        
        /// <summary>
        /// Renders edge-based velocity arrows (normal and tangent) from edge analysis.
        /// Edges with near-zero velocity show circles instead of arrows.
        /// </summary>
        void RenderEdgeVelocityArrows(
            EdgeFailureAnalysisResult result,
            bool showEdgeNormal,
            bool showEdgeTangent,
            bool fixedLength,
            double timeScale,
            Feature feature,
            int resolution,
            float sphereRadius,
            SphereProjectionType projection) {
            
            // Create or Find arrow builders
            if (!_edgeNormalArrowsBuilder) {
                var t = transform.Find("EdgeNormalVelocityArrows");
                if (t) _edgeNormalArrowsBuilder = t.GetComponent<VelocityArrowsBuilder>();
                else {
                    var normalObj = new GameObject("EdgeNormalVelocityArrows");
                    normalObj.transform.SetParent(transform, false);
                    _edgeNormalArrowsBuilder = normalObj.AddComponent<VelocityArrowsBuilder>();
                }
            }
            
            if (!_edgeTangentArrowsBuilder) {
                var t = transform.Find("EdgeTangentVelocityArrows");
                if (t) _edgeTangentArrowsBuilder = t.GetComponent<VelocityArrowsBuilder>();
                else {
                    var tangentObj = new GameObject("EdgeTangentVelocityArrows");
                    tangentObj.transform.SetParent(transform, false);
                    _edgeTangentArrowsBuilder = tangentObj.AddComponent<VelocityArrowsBuilder>();
                }
            }
            
            // Create or Find circle builders for zero-velocity markers
            if (!_edgeNormalCirclesBuilder) {
                var t = transform.Find("EdgeNormalVelocityCircles");
                if (t) _edgeNormalCirclesBuilder = t.GetComponent<CircleBuilder>();
                else {
                    var normalCirclesObj = new GameObject("EdgeNormalVelocityCircles");
                    normalCirclesObj.transform.SetParent(transform, false);
                    _edgeNormalCirclesBuilder = normalCirclesObj.AddComponent<CircleBuilder>();
                }
            }
            
            if (!_edgeTangentCirclesBuilder) {
                var t = transform.Find("EdgeTangentVelocityCircles");
                if (t) _edgeTangentCirclesBuilder = t.GetComponent<CircleBuilder>();
                else {
                    var tangentCirclesObj = new GameObject("EdgeTangentVelocityCircles");
                    tangentCirclesObj.transform.SetParent(transform, false);
                    _edgeTangentCirclesBuilder = tangentCirclesObj.AddComponent<CircleBuilder>();
                }
            }
            
            var planetProjection = new PlanetProjectionDefinition {
                Projection = projection,
                Radius = sphereRadius
            };
            
            Color blueHalf = Color.blue;
            blueHalf.a = 0.5f;
            
            // Calculate circle marker radius (similar to arrow head width)
            // Arrow line width is 0.002f * sphereRadius, arrow head width factor is ~2.625f (3.5 * 0.75)
            // So arrow head diameter is about 0.005 * sphereRadius
            float circleMarkerRadius = 0.002f * sphereRadius;
            
            // 1. Build Edge Normal visualizations
            var topology = Topology.DualSubdividedIcosahedron.Builder.GetOrBuild(resolution);
            if (showEdgeNormal) {
                var normalArrowDefinitions = new List<ArcArrowDefinition>();
                var normalCircleCenters = new List<Double3>();
                
                foreach (var record in result.EdgeAnalysisRecords) {
                    Double3 velocity = record.Normal * record.ΔResidualVelocityNormal;
                    // var axis = topology.Cells[record.Edge.BCell].Centre - topology.Cells[record.Edge.ACell].Centre;
                    // velocity = axis.normalized * record.ΔResidualVelocityNormal;
                    if (TryBuildEdgeArrowDefinition(record.Midpoint, velocity, sphereRadius, timeScale, resolution, fixedLength, 0f, out var def)) {
                        normalArrowDefinitions.Add(def);
                    } else {
                        // Zero velocity - show a circle instead
                        normalCircleCenters.Add(record.Midpoint);
                    }
                }
                
                _edgeNormalArrowsBuilder.Build(planetProjection, normalArrowDefinitions, blueHalf);
                _edgeNormalArrowsBuilder.gameObject.SetActive(true);
                
                if (normalCircleCenters.Count > 0) {
                    _edgeNormalCirclesBuilder.Build(planetProjection, normalCircleCenters, circleMarkerRadius, blueHalf);
                    _edgeNormalCirclesBuilder.gameObject.SetActive(true);
                } else {
                    _edgeNormalCirclesBuilder.gameObject.SetActive(false);
                }
            } else {
                _edgeNormalArrowsBuilder.gameObject.SetActive(false);
                _edgeNormalCirclesBuilder.gameObject.SetActive(false);
            }
           
            // 2. Build Edge Tangent visualizations
            if (showEdgeTangent) {
                var tangentArrowDefinitions = new List<ArcArrowDefinition>();
                var tangentCircleCenters = new List<Double3>();
                
                foreach (var record in result.EdgeAnalysisRecords) {
                    Double3 velocity = record.Tangent * record.ΔResidualVelocityTangent;
                    
                    var axis = topology.Cells[record.Edge.BCell].Centre - topology.Cells[record.Edge.ACell].Centre;
                    var tangent = Double3.Cross(record.Midpoint, axis.normalized);
                    velocity = tangent.normalized * record.ΔResidualVelocityTangent;
                    
                    if (TryBuildEdgeArrowDefinition(record.Midpoint, velocity, sphereRadius, timeScale, resolution, fixedLength, 0f, out var def)) {
                        tangentArrowDefinitions.Add(def);
                    } else {
                        // Zero velocity - show a circle instead
                        tangentCircleCenters.Add(record.Midpoint);
                    }
                }
                
                _edgeTangentArrowsBuilder.Build(planetProjection, tangentArrowDefinitions, blueHalf);
                _edgeTangentArrowsBuilder.gameObject.SetActive(true);
                
                if (tangentCircleCenters.Count > 0) {
                    _edgeTangentCirclesBuilder.Build(planetProjection, tangentCircleCenters, circleMarkerRadius, blueHalf);
                    _edgeTangentCirclesBuilder.gameObject.SetActive(true);
                } else {
                    _edgeTangentCirclesBuilder.gameObject.SetActive(false);
                }
            } else {
                _edgeTangentArrowsBuilder.gameObject.SetActive(false);
                _edgeTangentCirclesBuilder.gameObject.SetActive(false);
            }
        }
        
        private bool TryBuildEdgeArrowDefinition(Double3 anchor, Double3 velocity, float sphereRadius, double timeScale, int resolution, bool fixedLength, float altitudeOffset, out ArcArrowDefinition def) {
            def = default;
            double mag = velocity.magnitude;
            
            if (mag < 1e-10) return false;
            
            // Compute rotation pole - velocity = Cross(pole, anchor), so pole = Cross(velocity, anchor)
            Double3 pole = Double3.Cross(velocity, anchor).normalized;
            if (pole.magnitude < 0.001) return false;
            
            double arcLength;
            if (fixedLength) {
                // Fixed length equivalent to a cell radius in current resolution
                int frequency = 1 << resolution;
                double nCells = 10.0 * frequency * frequency + 2.0;
                double cellRadiusRad = Math.Sqrt(4.0 / nCells);
                arcLength = cellRadiusRad; // Cell radius (not diameter like cell arrows)
            } else {
                arcLength = mag * timeScale;
            }
            
            if (Math.Abs(arcLength) < 1e-6) return false;
            
            int numSegments = Math.Max(8, (int)(Math.Abs(arcLength) * 10));
            def = new ArcArrowDefinition {
                Radius = sphereRadius + altitudeOffset,
                Axis = pole,
                Anchor = anchor,
                Length = arcLength,
                LineWidth = 0.002f * sphereRadius,
                Segments = numSegments,
                Alignment = Align.Center
            };
            return true;
        }
        
        /// <summary>
        /// Clears all visualization components.
        /// </summary>
        public void Clear() {
            if (_residualArrowsBuilder) {
                _residualArrowsBuilder.Clear();
                var go = _residualArrowsBuilder.gameObject;
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
                _residualArrowsBuilder = null;
            }
            if (_rigidArrowsBuilder) {
                _rigidArrowsBuilder.Clear();
                var go = _rigidArrowsBuilder.gameObject;
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
                _rigidArrowsBuilder = null;
            }
            if (_edgeNormalArrowsBuilder) {
                _edgeNormalArrowsBuilder.Clear();
                var go = _edgeNormalArrowsBuilder.gameObject;
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
                _edgeNormalArrowsBuilder = null;
            }
            if (_edgeTangentArrowsBuilder) {
                _edgeTangentArrowsBuilder.Clear();
                var go = _edgeTangentArrowsBuilder.gameObject;
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
                _edgeTangentArrowsBuilder = null;
            }
            if (_edgeNormalCirclesBuilder) {
                _edgeNormalCirclesBuilder.Clear();
                var go = _edgeNormalCirclesBuilder.gameObject;
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
                _edgeNormalCirclesBuilder = null;
            }
            if (_edgeTangentCirclesBuilder) {
                _edgeTangentCirclesBuilder.Clear();
                var go = _edgeTangentCirclesBuilder.gameObject;
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
                _edgeTangentCirclesBuilder = null;
            }
        }
    }
}
