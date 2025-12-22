using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Kinematics.Forces;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Renderer.Forces {
    #region TrenchTractionForceRenderer
    
    /// <summary>
    /// Renders visualization for TrenchTractionForce objects.
    /// Displays trench lines (great circle arcs), endpoint markers, and traction arrows.
    /// Uses unique proximity-based motion arc logic.
    /// </summary>
    public class TrenchTractionForceRenderer : MonoBehaviour {
        #region Configuration
        
        [Header("Force Renderer Settings")]
        public ForceRendererSettings Settings = new ForceRendererSettings();
        
        [Header("Trench Settings")]
        [Tooltip("Arrow head angle for traction arrows")]
        public float TractionArrowHeadAngle = 30f;
        
        [Header("Motion Preview Settings")]
        [Tooltip("Display mode for motion arrows")]
        public MotionArcMode MotionMode = MotionArcMode.Boundary;
        
        [Header("Motion Arc Length Mode")]
        [Tooltip("When true, all motion arcs have fixed length based on cell size")]
        public bool UseFixedArcLength = false;
        
        #endregion
        
        #region Constants
        
        /// <summary>
        /// Line width multiplier for 2D Mollweide projection.
        /// </summary>
        private const float MollweideLineWidthMultiplier = 1.5f;
        
        #endregion
        
        #region Fields
        
        private ForceRenderingStorage _storage = new ForceRenderingStorage();
        private ForceRendererScaledValues _scaledValues;
        private bool _isMollweide;
        private float _sphereRadius;
        
        // Trench lines (unique to this renderer)
        private List<GameObject> _trenchLineObjects = new List<GameObject>();
        
        #endregion
        
        #region Helpers
        
        float GetLineWidth(float baseWidth) {
            return _isMollweide ? baseWidth * MollweideLineWidthMultiplier : baseWidth;
        }
        
        #endregion
        
        #region Unity Lifecycle
        
        void OnDestroy() {
            Clear();
        }
        
        #endregion
        
        #region Public API
        
        /// <summary>
        /// Sets up the visualization for trench traction forces.
        /// </summary>
        public void Setup(List<TrenchTractionForce> trenchForces, float sphereRadius,
                         Double3? featureCentroid = null, List<Double3> featurePolygon = null, 
                         int resolution = 0) {
            Clear();
            
            if (trenchForces == null || trenchForces.Count == 0) return;
            
            _scaledValues = BaseForceRenderer.ComputeScaledValues(sphereRadius, Settings, resolution);
            _isMollweide = BaseForceRenderer.IsMollweideProjection();
            _sphereRadius = sphereRadius;
            
            var builder = new ForceVisualizationBuilder(transform, _scaledValues, Settings, _isMollweide, sphereRadius);
            var core = new ForceRenderingCore(builder, _storage, Settings, _scaledValues, _isMollweide, resolution, featurePolygon);
            
            for (int i = 0; i < trenchForces.Count; i++) {
                var trench = trenchForces[i];
                if (!trench.IsPreviewVisible) continue;
                
                float opacityMultiplier = i == 0 ? 1f : 0.85f;
                
                // Trench line (unique: great circle arc)
                SetupTrenchLine(trench, i, opacityMultiplier);
                
                // Endpoint markers
                Color endpointColor = new Color(trench.Color.r, trench.Color.g, trench.Color.b, 
                                                trench.Color.a * opacityMultiplier);
                builder.CreateCircleMarker(trench.StartPoint, endpointColor, _storage.MarkerObjects, 
                    _storage.MarkerMeshes, null, 0.8f, 12);
                builder.CreateCircleMarker(trench.EndPoint, endpointColor, _storage.MarkerObjects,
                    _storage.MarkerMeshes, null, 0.8f, 12);
                
                // Axis arrow and motion arcs
                if (featureCentroid.HasValue && featurePolygon != null && featurePolygon.Count >= 3 && resolution > 0) {
                    Double3 axisPosition = FindCellClosestToCentroid(featureCentroid.Value, featurePolygon, resolution);
                    Double3 axis = trench.GetRotationAxis(axisPosition);
                    
                    core.RenderAxisAndCircle(axis, i, trench.Color, opacityMultiplier, featureCentroid);
                    
                    // Motion arcs (unique: proximity-based velocity)
                    SetupMotionArcs(builder, trench, featurePolygon, resolution);
                } else if (featureCentroid.HasValue) {
                    // Fallback: axis only
                    Double3 axis = trench.GetRotationAxis(featureCentroid.Value);
                    core.RenderAxisAndCircle(axis, i, trench.Color, opacityMultiplier, featureCentroid);
                }
            }
        }
        
        /// <summary>
        /// Clears all visualization objects.
        /// </summary>
        public void Clear() {
            BaseForceRenderer.DestroyGameObjectsAndClear(_trenchLineObjects);
            _storage.Clear();
        }
        
        #endregion
        
        #region Trench Line (Unique)
        
        void SetupTrenchLine(TrenchTractionForce trench, int index, float opacityMultiplier) {
            var lineObj = BaseForceRenderer.CreateChildObject(transform, $"TrenchLine_{index}");
            _trenchLineObjects.Add(lineObj);
            
            var lineRenderer = lineObj.AddComponent<LineRenderer>();
            lineRenderer.material = BaseForceRenderer.GetMotionArcMaterial();
            lineRenderer.useWorldSpace = false;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
            lineRenderer.alignment = _isMollweide ? LineAlignment.TransformZ : LineAlignment.View;
            
            Double3 start = trench.StartPoint.normalized;
            Double3 end = trench.EndPoint.normalized;
            double arcAngle = trench.ArcLengthRadians;
            
            Double3 arcAxis = Double3.Cross(start, end);
            if (arcAxis.sqrMagnitude < Double3.kEpsilon) {
                arcAxis = Math.Abs(start.x) < 0.9 
                    ? Double3.Cross(start, Double3.right).normalized
                    : Double3.Cross(start, Double3.up).normalized;
            } else {
                arcAxis = arcAxis.normalized;
            }
            
            float arcRadius = _sphereRadius + _scaledValues.ArcHeight;
            int numSegments = Math.Max(8, (int)(arcAngle * Double3.Rad2Deg / 3));
            int numPoints = numSegments + 1;
            lineRenderer.positionCount = numPoints;
            
            for (int i = 0; i < numPoints; i++) {
                float t = (float)i / numSegments;
                double angle = t * arcAngle;
                Double3 point = SphericalRotation.RotatePoint(start, arcAxis, angle);
                Double3 unitPoint = point.normalized;
                
                lineRenderer.SetPosition(i, _isMollweide 
                    ? BaseForceRenderer.ProjectPosition(unitPoint, _sphereRadius)
                    : (unitPoint * arcRadius).ToVector3());
            }
            
            Color lineColor = new Color(trench.Color.r, trench.Color.g, trench.Color.b, trench.Color.a * opacityMultiplier);
            lineRenderer.startColor = lineColor;
            lineRenderer.endColor = lineColor;
            float trenchLineWidth = GetLineWidth(_scaledValues.ArcLineWidth * 1.5f);
            lineRenderer.startWidth = trenchLineWidth;
            lineRenderer.endWidth = trenchLineWidth;
        }
        
        #endregion
        
        #region Motion Arcs (Unique - Proximity-Based)
        
        void SetupMotionArcs(ForceVisualizationBuilder builder, TrenchTractionForce trench,
                            List<Double3> featurePolygon, int resolution) {
            var collection = CellCollection.FromPolygon(resolution, featurePolygon);
            if (collection == null || collection.Set.Count == 0) return;
            
            if (MotionMode == MotionArcMode.Single) {
                SetupMidpointMotionArc(builder, trench, featurePolygon);
                return;
            }
            
            if (MotionMode == MotionArcMode.Components) {
                SetupComponentMotionArcs(trench, collection);
                return;
            }
            
            var dual = collection.Dual;
            HashSet<int> cellsToRender = MotionMode == MotionArcMode.Boundary
                ? new HashSet<int>(collection.TraceBoundary() ?? new List<int>())
                : collection.Set;
            
            if (cellsToRender.Count == 0) return;
            
            foreach (var cellIndex in cellsToRender) {
                var cell = dual.GetCell(cellIndex);
                if (cell == null) continue;
                
                Double3 cellCenter = cell.Centre.normalized;
                Double3 tractionDir = trench.GetTractionDirection(cellCenter);
                if (tractionDir.sqrMagnitude < Double3.kEpsilon) continue;
                
                double rotationAngleRad = CalculateProximityArcAngle(trench, cellCenter);
                if (Math.Abs(rotationAngleRad) < 0.001) continue;
                
                float baseLineWidth = MotionMode == MotionArcMode.Boundary 
                    ? _scaledValues.BoundaryArcLineWidth : _scaledValues.CellArcLineWidth;
                float lineWidth = GetLineWidth(baseLineWidth);
                float arrowHeadLength = MotionMode == MotionArcMode.Boundary 
                    ? _scaledValues.BoundaryArrowHeadLength : _scaledValues.CellArrowHeadLength;
                
                DrawTrenchMotionArc(cellCenter, tractionDir, rotationAngleRad, trench.Color, lineWidth, arrowHeadLength);
            }
        }
        
        /// <summary>
        /// Sets up component motion arcs for trench force - one arrow per cell-to-cell edge
        /// showing the summed traction components from both adjacent cells.
        /// </summary>
        void SetupComponentMotionArcs(TrenchTractionForce trench, CellCollection collection) {
            var dual = collection.Dual;
            var processedEdges = new HashSet<(int, int)>();
            
            // First pass: Draw cell mode arrows (full force per cell) in light gray at half opacity
            // Use component scale for consistency
            Color cellGhostColor = new Color(0.3f, 0.3f, 0.3f, 0.66f);
            float ghostLineWidth = GetLineWidth(_scaledValues.ComponentArcLineWidth);
            float ghostArrowHeadLength = _scaledValues.ComponentArrowHeadLength;
            
            foreach (var cellIndex in collection.Set) {
                var cell = dual.GetCell(cellIndex);
                if (cell == null) continue;
                
                Double3 cellCenter = cell.Centre.normalized;
                Double3 tractionDir = trench.GetTractionDirection(cellCenter);
                if (tractionDir.sqrMagnitude < Double3.kEpsilon) continue;
                
                double rotationAngleRad = CalculateProximityArcAngle(trench, cellCenter);
                if (Math.Abs(rotationAngleRad) < 0.001) continue;
                
                DrawTrenchMotionArc(cellCenter, tractionDir, rotationAngleRad, cellGhostColor, 
                    ghostLineWidth, ghostArrowHeadLength);
            }
            
            // Second pass: Draw component arrows (one per edge)
            foreach (var cellIndex in collection.Set) {
                var cell = dual.GetCell(cellIndex);
                if (cell == null) continue;
                
                var neighbours = dual.Neighbourhood[cellIndex];
                if (neighbours == null) continue;
                
                foreach (int neighborIndex in neighbours) {
                    // Create canonical edge key to avoid duplicates
                    var edgeKey = cellIndex < neighborIndex
                        ? (cellIndex, neighborIndex)
                        : (neighborIndex, cellIndex);
                    
                    if (processedEdges.Contains(edgeKey)) continue;
                    processedEdges.Add(edgeKey);
                    
                    var neighborCell = dual.GetCell(neighborIndex);
                    if (neighborCell == null) continue;
                    
                    bool neighborInFeature = collection.Set.Contains(neighborIndex);
                    
                    DrawTrenchEdgeComponentArrow(trench, cell, neighborCell, neighborInFeature);
                }
            }
        }
        
        /// <summary>
        /// Draws edge component arrows for trench force showing individual cell contributions.
        /// Each cell with positive outward flow (towards its neighbor) gets its own arrow.
        /// </summary>
        void DrawTrenchEdgeComponentArrow(TrenchTractionForce trench, Cell cellA, Cell cellB, bool cellBInFeature) {
            Double3 centerA = cellA.Centre.normalized;
            Double3 centerB = cellB.Centre.normalized;
            
            // Edge midpoint and axis direction (A → B) in tangent plane
            Double3 edgeMidpoint = ((centerA + centerB) * 0.5).normalized;
            Double3 edgeAxis = Cell.ComputeEdgeTangent(centerA, centerB);
            if (edgeAxis.sqrMagnitude < Double3.kEpsilon) return;
            
            float lineWidth = GetLineWidth(_scaledValues.ComponentArcLineWidth);
            float arrowHeadLength = _scaledValues.ComponentArrowHeadLength * 0.6f;
            
            // Get traction direction at cell A and project onto edge axis (positive = towards B)
            Double3 tractionA = trench.GetTractionDirection(centerA);
            if (tractionA.sqrMagnitude > Double3.kEpsilon) {
                double proximityA = CalculateProximityFactor(trench, centerA);
                double componentA = Double3.Dot(tractionA, edgeAxis) * proximityA * trench.Velocity;
                
                // If cell A has positive outward flow (towards B), draw arrow pointing A→B
                if (componentA > 0.001) {
                    double arcAngleRadA = UseFixedArcLength
                        ? _scaledValues.FixedArcAngleRad * 0.5
                        : componentA * Settings.MotionPreviewTimeMy * Double3.Deg2Rad * 0.5;
                    
                    if (arcAngleRadA >= 0.00095)
                        DrawTrenchComponentArrow(edgeMidpoint, edgeAxis, arcAngleRadA, trench.Color, lineWidth, arrowHeadLength);
                }
            }
            
            // Get traction direction at cell B and check for outward flow towards A (only if B is in feature)
            if (cellBInFeature) {
                Double3 tractionB = trench.GetTractionDirection(centerB);
                if (tractionB.sqrMagnitude > Double3.kEpsilon) {
                    double proximityB = CalculateProximityFactor(trench, centerB);
                    double componentB = Double3.Dot(tractionB, edgeAxis) * proximityB * trench.Velocity;
                    // componentB < 0 means B is pushing towards A (opposite to edgeAxis direction)
                    double componentB_outward = -componentB;
                    
                    // If cell B has positive outward flow (towards A), draw arrow pointing B→A
                    if (componentB_outward > 0.001) {
                        double arcAngleRadB = UseFixedArcLength
                            ? _scaledValues.FixedArcAngleRad * 0.5
                            : componentB_outward * Settings.MotionPreviewTimeMy * Double3.Deg2Rad * 0.5;
                        
                        if (arcAngleRadB >= 0.00095)
                            DrawTrenchComponentArrow(edgeMidpoint, -edgeAxis, arcAngleRadB, trench.Color, lineWidth, arrowHeadLength);
                    }
                }
            }
        }
        
        /// <summary>
        /// Calculates proximity factor for trench force (0.2 to 1.0 based on distance).
        /// </summary>
        double CalculateProximityFactor(TrenchTractionForce trench, Double3 cellCenter) {
            if (UseFixedArcLength) return 1.0;
            
            double distanceToTrench = trench.GetDistanceToTrench(cellCenter);
            double maxDistance = Math.PI * 0.5;
            return Math.Max(0.2, 1.0 - (distanceToTrench / maxDistance));
        }
        
        /// <summary>
        /// Draws a component arrow for trench edge visualization.
        /// </summary>
        void DrawTrenchComponentArrow(Double3 position, Double3 direction, double arcAngleRad,
                                     Color color, float lineWidth, float arrowHeadLength) {
            Double3 normalizedPosition = position.normalized;
            float arcRadius = _sphereRadius + _scaledValues.ArcHeight * 1.5f;
            
            // Rotation axis for moving along the direction on the sphere surface
            Double3 rotationAxis = Double3.Cross(normalizedPosition, direction).normalized;
            if (rotationAxis.sqrMagnitude < Double3.kEpsilon) return;
            
            // Offset start position backward by half the arc to center on edge midpoint
            Double3 startPosition = SphericalRotation.RotatePoint(normalizedPosition, rotationAxis, -arcAngleRad * 0.5);
            
            var arcObj = BaseForceRenderer.CreateChildObject(transform, "TrenchComponentArc");
            _storage.MotionArcObjects.Add(arcObj);
            
            var lineRenderer = arcObj.AddComponent<LineRenderer>();
            lineRenderer.material = BaseForceRenderer.GetMotionArcMaterial();
            lineRenderer.useWorldSpace = false;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
            lineRenderer.alignment = _isMollweide ? LineAlignment.TransformZ : LineAlignment.View;
            
            int numSegments = 4;
            int numPoints = numSegments + 1;
            lineRenderer.positionCount = numPoints;
            
            Double3 lastPoint = Double3.zero;
            Double3 lastUnitPoint = Double3.zero;
            
            for (int i = 0; i < numPoints; i++) {
                float t = (float)i / numSegments;
                Double3 rotated = SphericalRotation.RotatePoint(startPosition, rotationAxis, t * arcAngleRad);
                Double3 unitPoint = rotated.normalized;
                Double3 surfacePoint = unitPoint * arcRadius;
                
                lineRenderer.SetPosition(i, _isMollweide
                    ? BaseForceRenderer.ProjectPosition(unitPoint, _sphereRadius)
                    : surfacePoint.ToVector3());
                
                if (i == numPoints - 1) {
                    lastPoint = surfacePoint;
                    lastUnitPoint = unitPoint;
                }
            }
            
            lineRenderer.startColor = color;
            lineRenderer.endColor = color;
            lineRenderer.startWidth = lineWidth;
            lineRenderer.endWidth = lineWidth;
            
            // Draw arrow head
            DrawTrenchComponentArrowHead(lastPoint, lastUnitPoint, direction, color, lineWidth, arrowHeadLength);
        }
        
        /// <summary>
        /// Draws an arrow head for trench component visualization.
        /// </summary>
        void DrawTrenchComponentArrowHead(Double3 tipPoint, Double3 tipUnitPoint, Double3 direction,
                                         Color color, float lineWidth, float arrowHeadLength) {
            var headObj = BaseForceRenderer.CreateChildObject(transform, "TrenchComponentHead");
            _storage.MotionArcObjects.Add(headObj);
            
            var headRenderer = headObj.AddComponent<LineRenderer>();
            headRenderer.material = BaseForceRenderer.GetMotionArcMaterial();
            headRenderer.useWorldSpace = false;
            headRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            headRenderer.receiveShadows = false;
            headRenderer.alignment = _isMollweide ? LineAlignment.TransformZ : LineAlignment.View;
            headRenderer.positionCount = 3;
            
            if (_isMollweide) {
                Vector3 tipPos2D = BaseForceRenderer.ProjectPosition(tipUnitPoint, _sphereRadius);
                Double3 prevPoint = (tipUnitPoint - direction * 0.01).normalized;
                Vector3 prevPos2D = BaseForceRenderer.ProjectPosition(prevPoint, _sphereRadius);
                
                Vector3 dir2D = BaseForceRenderer.SafeDirection2D(prevPos2D, tipPos2D, Vector3.up);
                Vector3 perp2D = new Vector3(-dir2D.y, dir2D.x, 0);
                
                float headLen2D = arrowHeadLength * 0.5f;
                Vector3 leftEnd2D = tipPos2D - dir2D * headLen2D + perp2D * headLen2D * 0.5f;
                Vector3 rightEnd2D = tipPos2D - dir2D * headLen2D - perp2D * headLen2D * 0.5f;
                
                headRenderer.SetPosition(0, leftEnd2D);
                headRenderer.SetPosition(1, tipPos2D);
                headRenderer.SetPosition(2, rightEnd2D);
            } else {
                Double3 radial = tipUnitPoint;
                Double3 perp = Double3.Cross(radial, direction).normalized;
                
                float headAngleRad = TractionArrowHeadAngle * Mathf.Deg2Rad;
                double cos = Math.Cos(headAngleRad);
                double sin = Math.Sin(headAngleRad);
                
                Double3 leftWing = (-direction * cos + perp * sin).normalized;
                Double3 rightWing = (-direction * cos - perp * sin).normalized;
                
                Double3 leftEnd = tipPoint + leftWing * arrowHeadLength;
                Double3 rightEnd = tipPoint + rightWing * arrowHeadLength;
                
                headRenderer.SetPosition(0, leftEnd.ToVector3());
                headRenderer.SetPosition(1, tipPoint.ToVector3());
                headRenderer.SetPosition(2, rightEnd.ToVector3());
            }
            
            headRenderer.startColor = color;
            headRenderer.endColor = color;
            headRenderer.startWidth = lineWidth;
            headRenderer.endWidth = lineWidth;
        }
        
        /// <summary>
        /// Draws a small point marker at an edge when the component magnitude is negligible.
        /// </summary>
        void DrawTrenchComponentPoint(Double3 position, Color color) {
            var pointObj = BaseForceRenderer.CreateChildObject(transform, "TrenchComponentPoint");
            _storage.MotionArcObjects.Add(pointObj);
            
            var lineRenderer = pointObj.AddComponent<LineRenderer>();
            lineRenderer.material = BaseForceRenderer.GetMotionArcMaterial();
            lineRenderer.useWorldSpace = false;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
            lineRenderer.alignment = _isMollweide ? LineAlignment.TransformZ : LineAlignment.View;
            lineRenderer.loop = true;
            
            // Draw a small circle as a point marker
            float pointRadius = _scaledValues.ComponentArcLineWidth * 1.5f;
            float motionHeight = _scaledValues.ArcHeight * 1.5f;
            int segments = 8;
            lineRenderer.positionCount = segments;
            
            if (_isMollweide) {
                Vector3 center = BaseForceRenderer.ProjectPosition(position, _sphereRadius);
                for (int i = 0; i < segments; i++) {
                    float angle = (float)i / segments * Mathf.PI * 2f;
                    Vector3 offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * pointRadius;
                    lineRenderer.SetPosition(i, center + offset);
                }
            } else {
                Double3 surfacePos = position.normalized * (_sphereRadius + motionHeight);
                BaseForceRenderer.GetPerpendicularVectors(position.normalized.ToVector3(), out Vector3 perp1, out Vector3 perp2);
                
                for (int i = 0; i < segments; i++) {
                    float angle = (float)i / segments * Mathf.PI * 2f;
                    Vector3 offset = (perp1 * Mathf.Cos(angle) + perp2 * Mathf.Sin(angle)) * pointRadius;
                    lineRenderer.SetPosition(i, surfacePos.ToVector3() + offset);
                }
            }
            
            lineRenderer.startColor = color;
            lineRenderer.endColor = color;
            float lineWidth = GetLineWidth(_scaledValues.ComponentArcLineWidth * 0.5f);
            lineRenderer.startWidth = lineWidth;
            lineRenderer.endWidth = lineWidth;
        }
        
        void SetupMidpointMotionArc(ForceVisualizationBuilder builder, TrenchTractionForce trench, List<Double3> featurePolygon) {
            Double3 centroid = Double3.zero;
            foreach (var vertex in featurePolygon) centroid += vertex;
            centroid = (centroid / featurePolygon.Count).normalized;
            
            Double3 tractionDir = trench.GetTractionDirection(centroid);
            if (tractionDir.sqrMagnitude < Double3.kEpsilon) return;
            
            double rotationAngleRad = UseFixedArcLength 
                ? (_scaledValues.FixedArcAngleRad * Math.Sign(trench.Velocity))
                : (trench.Velocity * Settings.MotionPreviewTimeMy * Double3.Deg2Rad);
            
            if (Math.Abs(rotationAngleRad) < 0.001) return;
            
            float motionLineWidth = GetLineWidth(_scaledValues.MotionArcLineWidth);
            DrawTrenchMotionArc(centroid, tractionDir, rotationAngleRad, trench.Color, 
                               motionLineWidth, _scaledValues.MotionArrowHeadLength);
            builder.CreateCentroidMarker(centroid, trench.Color, _storage.MotionArcObjects);
        }
        
        double CalculateProximityArcAngle(TrenchTractionForce trench, Double3 cellCenter) {
            if (UseFixedArcLength) {
                return _scaledValues.FixedArcAngleRad * Math.Sign(trench.Velocity);
            }
            
            double rotationAngleDegrees = trench.Velocity * Settings.MotionPreviewTimeMy;
            double distanceToTrench = trench.GetDistanceToTrench(cellCenter);
            double maxDistance = Math.PI * 0.5;
            double proximityFactor = Math.Max(0.2, 1.0 - (distanceToTrench / maxDistance));
            return rotationAngleDegrees * Double3.Deg2Rad * proximityFactor;
        }
        
        void DrawTrenchMotionArc(Double3 startPosition, Double3 tractionDirection, double arcAngleRad,
                                Color color, float lineWidth, float arrowHeadLength) {
            var arcObj = BaseForceRenderer.CreateChildObject(transform, "TrenchMotionArc");
            _storage.MotionArcObjects.Add(arcObj);
            
            var lineRenderer = arcObj.AddComponent<LineRenderer>();
            lineRenderer.material = BaseForceRenderer.GetMotionArcMaterial();
            lineRenderer.useWorldSpace = false;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
            lineRenderer.alignment = _isMollweide ? LineAlignment.TransformZ : LineAlignment.View;
            
            float arcRadius = _sphereRadius + _scaledValues.ArcHeight * 1.5f;
            
            Double3 rotAxis = Double3.Cross(startPosition, tractionDirection);
            if (rotAxis.sqrMagnitude < Double3.kEpsilon) {
                rotAxis = Math.Abs(startPosition.x) < 0.9 
                    ? Double3.Cross(startPosition, Double3.right).normalized
                    : Double3.Cross(startPosition, Double3.up).normalized;
            } else {
                rotAxis = rotAxis.normalized;
            }
            
            double absAngle = Math.Abs(arcAngleRad);
            int numSegments = Math.Max(5, (int)(absAngle * Double3.Rad2Deg / 5));
            int numPoints = numSegments + 1;
            lineRenderer.positionCount = numPoints;
            
            Double3 lastPoint = startPosition, lastUnitPoint = startPosition.normalized;
            
            for (int i = 0; i < numPoints; i++) {
                float t = (float)i / numSegments;
                Double3 point = SphericalRotation.RotatePoint(startPosition, rotAxis, t * absAngle);
                Double3 unitPoint = point.normalized;
                
                lineRenderer.SetPosition(i, _isMollweide 
                    ? BaseForceRenderer.ProjectPosition(unitPoint, _sphereRadius)
                    : (unitPoint * arcRadius).ToVector3());
                
                if (i == numPoints - 1) { lastPoint = unitPoint * arcRadius; lastUnitPoint = unitPoint; }
            }
            
            lineRenderer.startColor = color;
            lineRenderer.endColor = color;
            lineRenderer.startWidth = lineWidth;
            lineRenderer.endWidth = lineWidth;
            
            DrawTrenchMotionArrowHead(lastPoint, lastUnitPoint, rotAxis, color, lineWidth, arrowHeadLength);
        }
        
        void DrawTrenchMotionArrowHead(Double3 tipPoint, Double3 tipUnitPoint, Double3 rotAxis, 
                                      Color color, float lineWidth, float arrowHeadLength) {
            var headObj = BaseForceRenderer.CreateChildObject(transform, "TrenchMotionHead");
            _storage.MotionArcObjects.Add(headObj);
            
            var headRenderer = headObj.AddComponent<LineRenderer>();
            headRenderer.material = BaseForceRenderer.GetMotionArcMaterial();
            headRenderer.useWorldSpace = false;
            headRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            headRenderer.receiveShadows = false;
            headRenderer.alignment = _isMollweide ? LineAlignment.TransformZ : LineAlignment.View;
            headRenderer.positionCount = 3;
            
            if (_isMollweide) {
                Vector3 tipPos2D = BaseForceRenderer.ProjectPosition(tipUnitPoint, _sphereRadius);
                Double3 prevPoint = SphericalRotation.RotatePoint(tipUnitPoint, rotAxis, -0.01);
                Vector3 prevPos2D = BaseForceRenderer.ProjectPosition(prevPoint.normalized, _sphereRadius);
                
                Vector3 dir2D = BaseForceRenderer.SafeDirection2D(prevPos2D, tipPos2D, Vector3.up);
                Vector3 perp2D = new Vector3(-dir2D.y, dir2D.x, 0);
                float headLen2D = arrowHeadLength * 0.5f;
                
                headRenderer.SetPosition(0, tipPos2D - dir2D * headLen2D + perp2D * headLen2D * 0.5f);
                headRenderer.SetPosition(1, tipPos2D);
                headRenderer.SetPosition(2, tipPos2D - dir2D * headLen2D - perp2D * headLen2D * 0.5f);
            } else {
                Double3 surfaceNormal = tipUnitPoint.normalized;
                Double3 tangent = Double3.Cross(rotAxis, surfaceNormal).normalized;
                float arrowAngleRad = TractionArrowHeadAngle * Mathf.Deg2Rad;
                Double3 arrowBack = -tangent * arrowHeadLength;
                
                headRenderer.SetPosition(0, (tipPoint + SphericalRenderingUtils.RotateAroundAxis(arrowBack, surfaceNormal, arrowAngleRad)).ToVector3());
                headRenderer.SetPosition(1, tipPoint.ToVector3());
                headRenderer.SetPosition(2, (tipPoint + SphericalRenderingUtils.RotateAroundAxis(arrowBack, surfaceNormal, -arrowAngleRad)).ToVector3());
            }
            
            headRenderer.startColor = color;
            headRenderer.endColor = color;
            headRenderer.startWidth = lineWidth;
            headRenderer.endWidth = lineWidth;
        }
        
        #endregion
        
        #region Helper Methods
        
        Double3 FindCellClosestToCentroid(Double3 featureCentroid, List<Double3> featurePolygon, int resolution) {
            var collection = CellCollection.FromPolygon(resolution, featurePolygon);
            if (collection == null || collection.Set.Count == 0) return featureCentroid;
            
            var dual = collection.Dual;
            Double3 centroid = featureCentroid.normalized;
            Double3 closestCellPosition = centroid;
            double closestDistance = double.MaxValue;
            
            foreach (var cellIndex in collection.Set) {
                var cell = dual.GetCell(cellIndex);
                if (cell == null) continue;
                
                Double3 cellCenter = cell.Centre.normalized;
                double distance = 1.0 - Double3.Dot(centroid, cellCenter);
                
                if (distance < closestDistance) {
                    closestDistance = distance;
                    closestCellPosition = cellCenter;
                }
            }
            
            return closestCellPosition;
        }
        
        #endregion
    }
    
    #endregion
}
