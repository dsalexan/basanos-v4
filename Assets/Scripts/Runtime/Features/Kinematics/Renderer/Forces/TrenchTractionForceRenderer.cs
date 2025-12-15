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
        
        #region Fields
        
        private ForceRendererScaledValues _scaledValues;
        
        // Trench lines
        private List<GameObject> _trenchLineObjects = new List<GameObject>();
        
        // Endpoint markers
        private List<GameObject> _endpointMarkerObjects = new List<GameObject>();
        private List<Mesh> _endpointMarkerMeshes = new List<Mesh>();
        private List<Material> _endpointMaterials = new List<Material>();
        
        // Axis arrows (rendered using cell closest to centroid)
        private List<GameObject> _axisArrowObjects = new List<GameObject>();
        private List<Mesh> _axisArrowMeshes = new List<Mesh>();
        private List<Material> _axisMaterials = new List<Material>();
        
        // Traction arrows / motion arcs
        private List<GameObject> _tractionArrowObjects = new List<GameObject>();
        private List<GameObject> _motionArcObjects = new List<GameObject>();
        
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
        /// <param name="trenchForces">List of trench forces to visualize.</param>
        /// <param name="sphereRadius">The radius of the planet sphere.</param>
        /// <param name="featureCentroid">Centroid of the feature.</param>
        /// <param name="featurePolygon">Polygon vertices for boundary cell calculation.</param>
        /// <param name="resolution">Mesh resolution for cell-based calculations.</param>
        public void Setup(List<TrenchTractionForce> trenchForces, float sphereRadius,
                         Double3? featureCentroid = null, List<Double3> featurePolygon = null, 
                         int resolution = 0) {
            Clear();
            
            if (trenchForces == null || trenchForces.Count == 0) return;
            
            _scaledValues = BaseForceRenderer.ComputeScaledValues(sphereRadius, Settings, resolution);
            
            for (int i = 0; i < trenchForces.Count; i++) {
                var trench = trenchForces[i];
                if (!trench.IsPreviewVisible) continue;
                
                float opacityMultiplier = i == 0 ? 1f : 0.85f;
                
                SetupTrenchLine(trench, sphereRadius, i, opacityMultiplier);
                SetupEndpointMarker(trench.StartPoint, sphereRadius, trench.Color, opacityMultiplier);
                SetupEndpointMarker(trench.EndPoint, sphereRadius, trench.Color, opacityMultiplier);
                
                // Setup axis arrow using the cell closest to the feature centroid
                if (featureCentroid.HasValue && featurePolygon != null && featurePolygon.Count >= 3 && resolution > 0) {
                    Double3 axisPosition = FindCellClosestToCentroid(featureCentroid.Value, featurePolygon, resolution);
                    Double3 axis = trench.GetRotationAxis(axisPosition);
                    SetupAxisArrow(axis, sphereRadius, i, trench.Color, opacityMultiplier);
                    SetupMotionArcs(trench, sphereRadius, featurePolygon, resolution);
                } else if (featureCentroid.HasValue) {
                    // Fallback: use centroid directly if no cells available
                    Double3 axis = trench.GetRotationAxis(featureCentroid.Value);
                    SetupAxisArrow(axis, sphereRadius, i, trench.Color, opacityMultiplier);
                }
            }
        }
        
        /// <summary>
        /// Clears all visualization objects.
        /// </summary>
        public void Clear() {
            ClearTrenchLines();
            ClearEndpointMarkers();
            ClearAxisArrows();
            ClearTractionArrows();
            ClearMotionArcs();
        }
        
        #endregion
        
        #region Trench Line
        
        void SetupTrenchLine(TrenchTractionForce trench, float sphereRadius, int index, float opacityMultiplier) {
            var lineObj = BaseForceRenderer.CreateChildObject(transform, $"TrenchLine_{index}");
            _trenchLineObjects.Add(lineObj);
            
            var lineRenderer = lineObj.AddComponent<LineRenderer>();
            lineRenderer.material = BaseForceRenderer.GetMotionArcMaterial();
            lineRenderer.useWorldSpace = false;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
            
            // Calculate great circle arc between start and end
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
            
            float arcRadius = sphereRadius + _scaledValues.ArcHeight;
            
            double arcAngleDegrees = arcAngle * Double3.Rad2Deg;
            int numSegments = Math.Max(8, (int)(arcAngleDegrees / 3));
            int numPoints = numSegments + 1;
            lineRenderer.positionCount = numPoints;
            
            for (int i = 0; i < numPoints; i++) {
                float t = (float)i / numSegments;
                double angle = t * arcAngle;
                
                Double3 point = SphericalRotation.RotatePoint(start, arcAxis, angle);
                point = point.normalized * arcRadius;
                
                lineRenderer.SetPosition(i, point.ToVector3());
            }
            
            Color lineColor = new Color(trench.Color.r, trench.Color.g, trench.Color.b, 
                                        trench.Color.a * opacityMultiplier);
            lineRenderer.startColor = lineColor;
            lineRenderer.endColor = lineColor;
            lineRenderer.startWidth = _scaledValues.ArcLineWidth * 1.5f;
            lineRenderer.endWidth = _scaledValues.ArcLineWidth * 1.5f;
        }
        
        void ClearTrenchLines() {
            BaseForceRenderer.DestroyGameObjectsAndClear(_trenchLineObjects);
        }
        
        #endregion
        
        #region Endpoint Markers
        
        void SetupEndpointMarker(Double3 point, float sphereRadius, Color color, float opacityMultiplier) {
            var markerObj = BaseForceRenderer.CreateChildObject(transform, "TrenchEndpoint");
            _endpointMarkerObjects.Add(markerObj);
            
            var meshFilter = markerObj.AddComponent<MeshFilter>();
            var meshRenderer = markerObj.AddComponent<MeshRenderer>();
            
            var mesh = new Mesh();
            _endpointMarkerMeshes.Add(mesh);
            meshFilter.mesh = mesh;
            
            float markerSize = _scaledValues.ConeRadius * 0.8f;
            Vector3 pos = (point.normalized * (sphereRadius + _scaledValues.ArcHeight)).ToVector3();
            
            BaseForceRenderer.BuildMarkerMesh(mesh, pos, point.normalized.ToVector3(), markerSize);
            
            var material = BaseForceRenderer.CreateAxisMaterial(
                new Color(color.r, color.g, color.b, color.a * opacityMultiplier));
            _endpointMaterials.Add(material);
            meshRenderer.material = material;
        }
        
        void ClearEndpointMarkers() {
            BaseForceRenderer.DestroyGameObjectsAndClear(_endpointMarkerObjects);
            BaseForceRenderer.DestroyAndClear(_endpointMarkerMeshes);
            BaseForceRenderer.DestroyAndClear(_endpointMaterials);
        }
        
        #endregion
        
        #region Axis Arrow
        
        /// <summary>
        /// Finds the cell whose center is closest to the feature centroid.
        /// Used to determine which cell's axis to display for trench forces.
        /// </summary>
        /// <param name="featureCentroid">The centroid of the feature (normalized).</param>
        /// <param name="featurePolygon">The feature polygon vertices.</param>
        /// <param name="resolution">The mesh resolution.</param>
        /// <returns>The position of the cell closest to the centroid.</returns>
        Double3 FindCellClosestToCentroid(Double3 featureCentroid, List<Double3> featurePolygon, int resolution) {
            var collection = CellCollection.FromPolygon(resolution, featurePolygon);
            if (collection == null || collection.Set.Count == 0) {
                return featureCentroid;
            }
            
            var dual = collection.Dual;
            Double3 centroid = featureCentroid.normalized;
            Double3 closestCellPosition = centroid;
            double closestDistance = double.MaxValue;
            
            foreach (var cellIndex in collection.Set) {
                var cell = dual.GetCell(cellIndex);
                if (cell == null) continue;
                
                Double3 cellCenter = cell.Centre.normalized;
                double distance = 1.0 - Double3.Dot(centroid, cellCenter); // 0 = same point, 2 = antipodal
                
                if (distance < closestDistance) {
                    closestDistance = distance;
                    closestCellPosition = cellCenter;
                }
            }
            
            return closestCellPosition;
        }
        
        /// <summary>
        /// Sets up a 3D axis arrow pointing in the direction of the rotation axis.
        /// </summary>
        void SetupAxisArrow(Double3 axis, float sphereRadius, int index, Color color, float opacityMultiplier) {
            Double3 normalizedAxis = axis.normalized;
            
            float extension = sphereRadius * 1.15f;
            Vector3 northPole = (normalizedAxis * extension).ToVector3();
            Vector3 southPole = (-normalizedAxis * extension).ToVector3();
            
            var axisArrowObject = BaseForceRenderer.CreateChildObject(transform, $"TrenchAxisArrow_{index}");
            var meshFilter = axisArrowObject.AddComponent<MeshFilter>();
            var meshRenderer = axisArrowObject.AddComponent<MeshRenderer>();
            
            var material = BaseForceRenderer.CreateAxisMaterial(
                new Color(color.r, color.g, color.b, color.a * opacityMultiplier));
            _axisMaterials.Add(material);
            meshRenderer.material = material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            
            var mesh = new Mesh { name = $"TrenchAxisArrowMesh_{index}" };
            _axisArrowMeshes.Add(mesh);
            meshFilter.mesh = mesh;
            _axisArrowObjects.Add(axisArrowObject);
            
            BaseForceRenderer.BuildArrowMesh(mesh, southPole, northPole, 
                _scaledValues.ShaftRadius, _scaledValues.ConeRadius, _scaledValues.ConeLength, 
                Settings.ArrowSegments);
        }
        
        void ClearAxisArrows() {
            BaseForceRenderer.DestroyGameObjectsAndClear(_axisArrowObjects);
            BaseForceRenderer.DestroyAndClear(_axisArrowMeshes);
            BaseForceRenderer.DestroyAndClear(_axisMaterials);
        }
        
        #endregion
        
        #region Motion Arcs
        
        void SetupMotionArcs(TrenchTractionForce trench, float sphereRadius,
                            List<Double3> featurePolygon, int resolution) {
            var collection = CellCollection.FromPolygon(resolution, featurePolygon);
            if (collection == null || collection.Set.Count == 0) return;
            
            var dual = collection.Dual;
            HashSet<int> cellsToRender;
            
            switch (MotionMode) {
                case MotionArcMode.Single:
                    // Just show midpoint motion arc
                    SetupMidpointMotionArc(trench, sphereRadius, featurePolygon);
                    return;
                    
                case MotionArcMode.Boundary:
                    var boundaryCells = collection.TraceBoundary();
                    if (boundaryCells == null || boundaryCells.Count == 0) return;
                    cellsToRender = new HashSet<int>(boundaryCells);
                    break;
                    
                case MotionArcMode.Cell:
                default:
                    cellsToRender = collection.Set;
                    break;
            }
            
            foreach (var cellIndex in cellsToRender) {
                var cell = dual.GetCell(cellIndex);
                if (cell == null) continue;
                
                Double3 cellCenter = cell.Centre.normalized;
                
                Double3 tractionDir = trench.GetTractionDirection(cellCenter);
                if (tractionDir.sqrMagnitude < Double3.kEpsilon) continue;
                
                // Calculate motion arc length based on velocity and time
                double rotationAngleDegrees = trench.Velocity * Settings.MotionPreviewTimeMy;
                double rotationAngleRad;
                
                if (UseFixedArcLength) {
                    rotationAngleRad = _scaledValues.FixedArcAngleRad * Math.Sign(trench.Velocity);
                } else {
                    // Scale by distance to trench for proximity effect
                    double distanceToTrench = trench.GetDistanceToTrench(cellCenter);
                    double maxDistance = Math.PI * 0.5;
                    double proximityFactor = Math.Max(0.2, 1.0 - (distanceToTrench / maxDistance));
                    rotationAngleRad = rotationAngleDegrees * Double3.Deg2Rad * proximityFactor;
                }
                
                if (Math.Abs(rotationAngleRad) < 0.001) continue;
                
                // Line width based on mode
                float lineWidth = MotionMode == MotionArcMode.Boundary 
                    ? _scaledValues.BoundaryArcLineWidth 
                    : _scaledValues.CellArcLineWidth;
                float arrowHeadLength = MotionMode == MotionArcMode.Boundary 
                    ? _scaledValues.BoundaryArrowHeadLength 
                    : _scaledValues.CellArrowHeadLength;
                
                DrawMotionArc(cellCenter, tractionDir, rotationAngleRad, sphereRadius, 
                             trench.Color, lineWidth, arrowHeadLength);
            }
        }
        
        void SetupMidpointMotionArc(TrenchTractionForce trench, float sphereRadius, List<Double3> featurePolygon) {
            // Calculate feature centroid
            Double3 centroid = Double3.zero;
            foreach (var vertex in featurePolygon) {
                centroid += vertex;
            }
            centroid = (centroid / featurePolygon.Count).normalized;
            
            Double3 tractionDir = trench.GetTractionDirection(centroid);
            if (tractionDir.sqrMagnitude < Double3.kEpsilon) return;
            
            double rotationAngleDegrees = trench.Velocity * Settings.MotionPreviewTimeMy;
            double rotationAngleRad = UseFixedArcLength 
                ? (_scaledValues.FixedArcAngleRad * Math.Sign(trench.Velocity))
                : (rotationAngleDegrees * Double3.Deg2Rad);
            
            if (Math.Abs(rotationAngleRad) < 0.001) return;
            
            DrawMotionArc(centroid, tractionDir, rotationAngleRad, sphereRadius, 
                         trench.Color, _scaledValues.MotionArcLineWidth, _scaledValues.MotionArrowHeadLength);
            
            // Draw centroid marker
            DrawCentroidMarker(centroid, sphereRadius, trench.Color);
        }
        
        void DrawMotionArc(Double3 startPosition, Double3 tractionDirection, double arcAngleRad,
                          float sphereRadius, Color color, float lineWidth, float arrowHeadLength) {
            var arcObj = BaseForceRenderer.CreateChildObject(transform, "TrenchMotionArc");
            _motionArcObjects.Add(arcObj);
            
            var lineRenderer = arcObj.AddComponent<LineRenderer>();
            lineRenderer.material = BaseForceRenderer.GetMotionArcMaterial();
            lineRenderer.useWorldSpace = false;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
            
            float arcHeight = _scaledValues.ArcHeight * 1.5f;
            float arcRadius = sphereRadius + arcHeight;
            
            // Rotation axis is perpendicular to both the surface normal and traction direction
            // Cross(startPosition, tractionDirection) gives axis for moving in tractionDirection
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
            
            Double3 lastPoint = startPosition;
            for (int i = 0; i < numPoints; i++) {
                float t = (float)i / numSegments;
                double angle = t * absAngle;
                
                Double3 point = SphericalRotation.RotatePoint(startPosition, rotAxis, angle);
                point = point.normalized * arcRadius;
                
                lineRenderer.SetPosition(i, point.ToVector3());
                if (i == numPoints - 1) lastPoint = point;
            }
            
            lineRenderer.startColor = color;
            lineRenderer.endColor = color;
            lineRenderer.startWidth = lineWidth;
            lineRenderer.endWidth = lineWidth;
            
            // Draw arrow head
            DrawMotionArrowHead(lastPoint, rotAxis, color, lineWidth, arrowHeadLength);
        }
        
        void DrawMotionArrowHead(Double3 tipPoint, Double3 rotAxis, Color color, 
                                float lineWidth, float arrowHeadLength) {
            var headObj = BaseForceRenderer.CreateChildObject(transform, "TrenchMotionHead");
            _motionArcObjects.Add(headObj);
            
            var headRenderer = headObj.AddComponent<LineRenderer>();
            headRenderer.material = BaseForceRenderer.GetMotionArcMaterial();
            headRenderer.useWorldSpace = false;
            headRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            headRenderer.receiveShadows = false;
            
            Double3 surfaceNormal = tipPoint.normalized;
            // Tangent direction: Cross(rotAxis, surfaceNormal) gives the forward direction of motion
            Double3 tangent = Double3.Cross(rotAxis, surfaceNormal).normalized;
            
            float arrowAngleRad = TractionArrowHeadAngle * Mathf.Deg2Rad;
            Double3 arrowBack = -tangent * arrowHeadLength;
            
            Double3 arrowSide1 = RotateAroundAxis(arrowBack, surfaceNormal, arrowAngleRad);
            Double3 arrowSide2 = RotateAroundAxis(arrowBack, surfaceNormal, -arrowAngleRad);
            
            Vector3 tipV3 = tipPoint.ToVector3();
            Vector3 side1 = (tipPoint + arrowSide1).ToVector3();
            Vector3 side2 = (tipPoint + arrowSide2).ToVector3();
            
            headRenderer.positionCount = 3;
            headRenderer.SetPosition(0, side1);
            headRenderer.SetPosition(1, tipV3);
            headRenderer.SetPosition(2, side2);
            
            headRenderer.startColor = color;
            headRenderer.endColor = color;
            headRenderer.startWidth = lineWidth;
            headRenderer.endWidth = lineWidth;
        }
        
        void DrawCentroidMarker(Double3 centroid, float sphereRadius, Color color) {
            Double3 normalizedCentroid = centroid.normalized;
            float markerRadius = _scaledValues.CentroidMarkerRadius;
            float markerHeight = sphereRadius + _scaledValues.ArcHeight * 1.5f;
            
            Vector3 markerCenter = (normalizedCentroid * markerHeight).ToVector3();
            
            var markerObj = BaseForceRenderer.CreateChildObject(transform, "TrenchCentroidMarker");
            _motionArcObjects.Add(markerObj);
            
            var lineRenderer = markerObj.AddComponent<LineRenderer>();
            lineRenderer.material = BaseForceRenderer.GetMotionArcMaterial();
            lineRenderer.useWorldSpace = false;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
            lineRenderer.loop = true;
            
            BaseForceRenderer.GetPerpendicularVectors(normalizedCentroid.ToVector3(), 
                out Vector3 perp1, out Vector3 perp2);
            
            int numPoints = Settings.CentroidMarkerSegments + 1;
            lineRenderer.positionCount = numPoints;
            
            for (int i = 0; i < numPoints; i++) {
                float t = (float)i / Settings.CentroidMarkerSegments;
                float angle = t * Mathf.PI * 2f;
                Vector3 offset = (perp1 * Mathf.Cos(angle) + perp2 * Mathf.Sin(angle)) * markerRadius;
                lineRenderer.SetPosition(i, markerCenter + offset);
            }
            
            lineRenderer.startColor = color;
            lineRenderer.endColor = color;
            lineRenderer.startWidth = _scaledValues.MotionArcLineWidth * 0.5f;
            lineRenderer.endWidth = _scaledValues.MotionArcLineWidth * 0.5f;
        }
        
        void ClearTractionArrows() {
            BaseForceRenderer.DestroyGameObjectsAndClear(_tractionArrowObjects);
        }
        
        void ClearMotionArcs() {
            BaseForceRenderer.DestroyGameObjectsAndClear(_motionArcObjects);
        }
        
        #endregion
        
        #region Utility Methods
        
        Double3 RotateAroundAxis(Double3 vector, Double3 axis, double angleRad) {
            double cos = Math.Cos(angleRad);
            double sin = Math.Sin(angleRad);
            
            return vector * cos + 
                   Double3.Cross(axis, vector) * sin + 
                   axis * Double3.Dot(axis, vector) * (1 - cos);
        }
        
        #endregion
    }
    
    #endregion
}
