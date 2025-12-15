using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Kinematics.Forces;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Renderer.Forces {
    #region RotationalAxisForceRenderer
    
    /// <summary>
    /// Renders visualization for RotationalAxisForce objects.
    /// Displays rotation axis arrows, rotation circles, and motion arcs.
    /// Unlike PointTractionForce, the axis is fixed (Euler pole) and does not depend on feature centroid.
    /// </summary>
    public class RotationalAxisForceRenderer : MonoBehaviour {
        #region Configuration
        
        [Header("Force Renderer Settings")]
        public ForceRendererSettings Settings = new ForceRendererSettings();
        
        [Header("Motion Preview Settings")]
        [Tooltip("Display mode for motion arrows")]
        public MotionArcMode MotionMode = MotionArcMode.Single;
        
        [Header("Motion Arc Length Mode")]
        [Tooltip("When true, all motion arcs have fixed length based on cell size")]
        public bool UseFixedArcLength = false;
        
        #endregion
        
        #region Fields
        
        private ForceRendererScaledValues _scaledValues;
        private int _currentResolution;
        private List<Double3> _currentFeaturePolygon;
        
        // Axis arrows
        private List<GameObject> _axisArrowObjects = new List<GameObject>();
        private List<Mesh> _axisArrowMeshes = new List<Mesh>();
        private List<Material> _axisMaterials = new List<Material>();
        
        // Euler pole markers
        private List<GameObject> _poleMarkerObjects = new List<GameObject>();
        private List<Mesh> _poleMarkerMeshes = new List<Mesh>();
        
        // Rotation circles
        private List<GameObject> _rotationCircleObjects = new List<GameObject>();
        private List<Material> _lineMaterials = new List<Material>();
        
        // Motion arcs
        private List<GameObject> _motionArcObjects = new List<GameObject>();
        private List<Material> _motionArcMaterials = new List<Material>();
        
        #endregion
        
        #region Unity Lifecycle
        
        void OnDestroy() {
            Clear();
        }
        
        #endregion
        
        #region Public API
        
        /// <summary>
        /// Sets up the visualization for rotational axis forces.
        /// </summary>
        /// <param name="forces">List of rotational forces to visualize.</param>
        /// <param name="sphereRadius">The radius of the planet sphere.</param>
        /// <param name="featureCentroid">Centroid of the feature for motion arc display.</param>
        /// <param name="resolution">Mesh resolution for cell-based calculations.</param>
        /// <param name="featurePolygon">Optional polygon for boundary/cell mode motion arcs.</param>
        public void Setup(List<RotationalAxisForce> forces, float sphereRadius,
                         Double3? featureCentroid = null, int resolution = 0,
                         List<Double3> featurePolygon = null) {
            Clear();
            
            if (forces == null || forces.Count == 0) return;
            
            _scaledValues = BaseForceRenderer.ComputeScaledValues(sphereRadius, Settings, resolution);
            _currentResolution = resolution;
            _currentFeaturePolygon = featurePolygon;
            
            for (int i = 0; i < forces.Count; i++) {
                var force = forces[i];
                if (!force.IsPreviewVisible) continue;
                
                float opacityMultiplier = i == 0 ? 1f : 0.85f;
                
                // For rotational axis force, the axis is fixed (Euler pole)
                Double3 axis = force.Axis;
                // Velocity is uniform for rotational forces, position parameter is ignored
                double angularVelocity = force.GetAngularVelocity(featureCentroid ?? axis);
                
                SetupAxisArrow(axis, sphereRadius, i, force.Color, opacityMultiplier);
                SetupPoleMarker(axis, sphereRadius, force.Color, opacityMultiplier);
                SetupPoleMarker(-axis, sphereRadius, force.Color, opacityMultiplier * 0.5f); // Anti-pole
                SetupRotationCircle(axis, sphereRadius, featureCentroid, i, force.Color, opacityMultiplier);
                
                if (featureCentroid.HasValue && Math.Abs(angularVelocity) > 0.001) {
                    SetupMotionArcsForMode(axis, angularVelocity, sphereRadius, featureCentroid.Value, i, force.Color);
                }
            }
        }
        
        void SetupMotionArcsForMode(Double3 axis, double angularVelocity, float sphereRadius,
                                   Double3 featureCentroid, int index, Color color) {
            bool hasPolygon = _currentFeaturePolygon != null && _currentFeaturePolygon.Count >= 3 && _currentResolution > 0;
            
            switch (MotionMode) {
                case MotionArcMode.Single:
                    SetupMotionArc(axis, angularVelocity, sphereRadius, featureCentroid, index, color);
                    break;
                    
                case MotionArcMode.Boundary:
                    if (hasPolygon) {
                        SetupBoundaryCellMotionArcs(axis, angularVelocity, sphereRadius, color);
                    } else {
                        SetupMotionArc(axis, angularVelocity, sphereRadius, featureCentroid, index, color);
                    }
                    break;
                    
                case MotionArcMode.Cell:
                    if (hasPolygon) {
                        SetupAllCellMotionArcs(axis, angularVelocity, sphereRadius, color);
                    } else {
                        SetupMotionArc(axis, angularVelocity, sphereRadius, featureCentroid, index, color);
                    }
                    break;
            }
        }
        
        void SetupBoundaryCellMotionArcs(Double3 axis, double angularVelocity, float sphereRadius, Color color) {
            var collection = CellCollection.FromPolygon(_currentResolution, _currentFeaturePolygon);
            if (collection == null || collection.Set.Count == 0) return;
            
            var boundaryCells = collection.TraceBoundary();
            if (boundaryCells == null || boundaryCells.Count == 0) return;
            
            var dual = collection.Dual;
            
            foreach (var cellIndex in boundaryCells) {
                var cell = dual.GetCell(cellIndex);
                if (cell == null) continue;
                
                Double3 cellCenter = cell.Centre.normalized;
                SetupCellMotionArc(axis, angularVelocity, sphereRadius, cellCenter, color, 
                                  _scaledValues.BoundaryArcLineWidth, _scaledValues.BoundaryArrowHeadLength);
            }
        }
        
        void SetupAllCellMotionArcs(Double3 axis, double angularVelocity, float sphereRadius, Color color) {
            var collection = CellCollection.FromPolygon(_currentResolution, _currentFeaturePolygon);
            if (collection == null || collection.Set.Count == 0) return;
            
            var dual = collection.Dual;
            
            foreach (var cellIndex in collection.Set) {
                var cell = dual.GetCell(cellIndex);
                if (cell == null) continue;
                
                Double3 cellCenter = cell.Centre.normalized;
                SetupCellMotionArc(axis, angularVelocity, sphereRadius, cellCenter, color,
                                  _scaledValues.CellArcLineWidth, _scaledValues.CellArrowHeadLength);
            }
        }
        
        void SetupCellMotionArc(Double3 axis, double angularVelocity, float sphereRadius,
                               Double3 cellPosition, Color color, float lineWidth, float arrowHeadLength) {
            Double3 normalizedAxis = axis.normalized;
            Double3 normalizedPosition = cellPosition.normalized;
            
            double rotationAngleDegrees = angularVelocity * Settings.MotionPreviewTimeMy;
            double rotationAngleRad = UseFixedArcLength 
                ? (_scaledValues.FixedArcAngleRad * Math.Sign(angularVelocity))
                : (rotationAngleDegrees * Double3.Deg2Rad);
            
            if (Math.Abs(rotationAngleRad) < 0.001) return;
            
            // Calculate small circle parameters
            double dot = Double3.Dot(normalizedPosition, normalizedAxis);
            double colatitude = Math.Acos(Math.Clamp(dot, -1.0, 1.0));
            
            // Skip cells too close to the poles
            if (colatitude < 5.0 * Double3.Deg2Rad || colatitude > 175.0 * Double3.Deg2Rad) return;
            
            double sinColat = Math.Sin(colatitude);
            double cosColat = Math.Cos(colatitude);
            
            float motionHeight = _scaledValues.ArcHeight * 1.5f;
            float arcSurfaceRadius = (float)(sphereRadius * sinColat * (1.0 + motionHeight / sphereRadius));
            float arcSurfaceHeight = (float)(sphereRadius * cosColat * (1.0 + motionHeight / sphereRadius));
            
            Double3 startDirection = ProjectOntoSmallCircle(normalizedPosition, normalizedAxis);
            Double3 bitangent = Double3.Cross(normalizedAxis, startDirection).normalized;
            
            var arcObject = BaseForceRenderer.CreateChildObject(transform, "CellMotionArc");
            _motionArcObjects.Add(arcObject);
            
            var lineRenderer = arcObject.AddComponent<LineRenderer>();
            lineRenderer.material = BaseForceRenderer.GetMotionArcMaterial();
            lineRenderer.useWorldSpace = false;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
            
            int numSegments = Math.Max(5, (int)(Math.Abs(rotationAngleDegrees) / 5));
            int numPoints = numSegments + 1;
            lineRenderer.positionCount = numPoints;
            
            Double3 lastPoint = Double3.zero;
            for (int i = 0; i < numPoints; i++) {
                float t = (float)i / numSegments;
                double angle = t * rotationAngleRad;
                
                Double3 pointOnCircle = startDirection * Math.Cos(angle) + bitangent * Math.Sin(angle);
                Double3 point = pointOnCircle * arcSurfaceRadius + normalizedAxis * arcSurfaceHeight;
                
                lineRenderer.SetPosition(i, point.ToVector3());
                if (i == numPoints - 1) lastPoint = point;
            }
            
            lineRenderer.startColor = color;
            lineRenderer.endColor = color;
            lineRenderer.startWidth = lineWidth;
            lineRenderer.endWidth = lineWidth;
            
            // Add arrow head
            SetupCellMotionArrowHead(lastPoint, rotationAngleRad, normalizedAxis, arcSurfaceRadius,
                                    arcSurfaceHeight, startDirection, bitangent, color, lineWidth, arrowHeadLength);
        }
        
        void SetupCellMotionArrowHead(Double3 tipPoint, double rotationAngleRad, Double3 axis,
                                     float arcSurfaceRadius, float arcSurfaceHeight,
                                     Double3 startDirection, Double3 bitangent, Color color,
                                     float lineWidth, float arrowHeadLength) {
            Double3 tangent = (-startDirection * Math.Sin(rotationAngleRad) +
                              bitangent * Math.Cos(rotationAngleRad)).normalized;
            if (rotationAngleRad < 0) tangent = -tangent;
            
            Double3 radial = (tipPoint - axis * arcSurfaceHeight).normalized;
            Double3 arrowPerp = Double3.Cross(radial, tangent).normalized;
            
            float headAngleRad = Settings.MotionArrowHeadAngle * Mathf.Deg2Rad;
            Double3 leftWing = (-tangent * Math.Cos(headAngleRad) + arrowPerp * Math.Sin(headAngleRad)).normalized;
            Double3 rightWing = (-tangent * Math.Cos(headAngleRad) - arrowPerp * Math.Sin(headAngleRad)).normalized;
            
            Double3 leftEnd = tipPoint + leftWing * arrowHeadLength;
            Double3 rightEnd = tipPoint + rightWing * arrowHeadLength;
            
            var arrowObj = BaseForceRenderer.CreateChildObject(transform, "CellMotionArrowHead");
            _motionArcObjects.Add(arrowObj);
            
            var arrowRenderer = arrowObj.AddComponent<LineRenderer>();
            arrowRenderer.material = BaseForceRenderer.GetMotionArcMaterial();
            arrowRenderer.useWorldSpace = false;
            arrowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            arrowRenderer.receiveShadows = false;
            arrowRenderer.positionCount = 3;
            arrowRenderer.SetPosition(0, leftEnd.ToVector3());
            arrowRenderer.SetPosition(1, tipPoint.ToVector3());
            arrowRenderer.SetPosition(2, rightEnd.ToVector3());
            arrowRenderer.startColor = color;
            arrowRenderer.endColor = color;
            arrowRenderer.startWidth = lineWidth;
            arrowRenderer.endWidth = lineWidth;
        }
        
        /// <summary>
        /// Clears all visualization objects.
        /// </summary>
        public void Clear() {
            ClearAxisArrows();
            ClearPoleMarkers();
            ClearRotationCircles();
            ClearMotionArcs();
        }
        
        #endregion
        
        #region Axis Arrow
        
        void SetupAxisArrow(Double3 axis, float sphereRadius, int index, Color color, float opacityMultiplier) {
            Double3 normalizedAxis = axis.normalized;
            
            float extension = sphereRadius * 1.15f;
            Vector3 northPole = (normalizedAxis * extension).ToVector3();
            Vector3 southPole = (-normalizedAxis * extension).ToVector3();
            
            var axisArrowObject = BaseForceRenderer.CreateChildObject(transform, $"AxisArrow_{index}");
            _axisArrowObjects.Add(axisArrowObject);
            
            var meshFilter = axisArrowObject.AddComponent<MeshFilter>();
            var meshRenderer = axisArrowObject.AddComponent<MeshRenderer>();
            
            var material = BaseForceRenderer.CreateAxisMaterial(
                new Color(color.r, color.g, color.b, color.a * opacityMultiplier));
            _axisMaterials.Add(material);
            meshRenderer.material = material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            
            var mesh = new Mesh { name = $"AxisArrowMesh_{index}" };
            _axisArrowMeshes.Add(mesh);
            meshFilter.mesh = mesh;
            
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
        
        #region Pole Marker
        
        void SetupPoleMarker(Double3 polePoint, float sphereRadius, Color color, float opacityMultiplier) {
            var markerObj = BaseForceRenderer.CreateChildObject(transform, "PoleMarker");
            _poleMarkerObjects.Add(markerObj);
            
            var meshFilter = markerObj.AddComponent<MeshFilter>();
            var meshRenderer = markerObj.AddComponent<MeshRenderer>();
            
            var mesh = new Mesh();
            _poleMarkerMeshes.Add(mesh);
            meshFilter.mesh = mesh;
            
            float markerSize = _scaledValues.ConeRadius * 1.2f;
            Vector3 pos = (polePoint.normalized * (sphereRadius + _scaledValues.ArcHeight)).ToVector3();
            
            BaseForceRenderer.BuildMarkerMesh(mesh, pos, polePoint.normalized.ToVector3(), markerSize);
            
            var material = BaseForceRenderer.CreateAxisMaterial(
                new Color(color.r, color.g, color.b, color.a * opacityMultiplier));
            meshRenderer.material = material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
        }
        
        void ClearPoleMarkers() {
            BaseForceRenderer.DestroyGameObjectsAndClear(_poleMarkerObjects);
            BaseForceRenderer.DestroyAndClear(_poleMarkerMeshes);
        }
        
        #endregion
        
        #region Rotation Circle
        
        void SetupRotationCircle(Double3 axis, float sphereRadius, Double3? featureCentroid,
                                int index, Color color, float opacityMultiplier) {
            Double3 normalizedAxis = axis.normalized;
            
            double colatitude;
            if (featureCentroid.HasValue && featureCentroid.Value.sqrMagnitude > Double3.kEpsilon) {
                double dot = Double3.Dot(featureCentroid.Value.normalized, normalizedAxis);
                colatitude = Math.Acos(Math.Clamp(dot, -1.0, 1.0));
            } else {
                colatitude = 45.0 * Double3.Deg2Rad;
            }
            colatitude = Math.Clamp(colatitude, 10.0 * Double3.Deg2Rad, 170.0 * Double3.Deg2Rad);
            
            double sinColat = Math.Sin(colatitude);
            double cosColat = Math.Cos(colatitude);
            float circleSurfaceRadius = (float)(sphereRadius * sinColat * (1.0 + _scaledValues.ArcHeight / sphereRadius));
            float circleSurfaceHeight = (float)(sphereRadius * cosColat * (1.0 + _scaledValues.ArcHeight / sphereRadius));
            
            Double3 reference = Math.Abs(normalizedAxis.y) < 0.9 ? Double3.up : Double3.forward;
            Double3 tangent = Double3.Cross(reference, normalizedAxis).normalized;
            Double3 bitangent = Double3.Cross(normalizedAxis, tangent).normalized;
            
            var circleObject = BaseForceRenderer.CreateChildObject(transform, $"RotationCircle_{index}");
            _rotationCircleObjects.Add(circleObject);
            
            var material = new Material(BaseForceRenderer.GetLineMaterial());
            _lineMaterials.Add(material);
            
            var lineRenderer = circleObject.AddComponent<LineRenderer>();
            lineRenderer.material = material;
            lineRenderer.useWorldSpace = false;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
            lineRenderer.loop = true;
            
            int numPoints = Settings.ArcSegments + 1;
            lineRenderer.positionCount = numPoints;
            
            for (int i = 0; i < numPoints; i++) {
                float t = (float)i / Settings.ArcSegments;
                float angle = t * Mathf.PI * 2f;
                
                Double3 pointOnCircle = tangent * Math.Cos(angle) + bitangent * Math.Sin(angle);
                Double3 point = pointOnCircle * circleSurfaceRadius + normalizedAxis * circleSurfaceHeight;
                
                lineRenderer.SetPosition(i, point.ToVector3());
            }
            
            Color transparentColor = new Color(color.r, color.g, color.b, Settings.ArcAlpha * opacityMultiplier);
            lineRenderer.startColor = transparentColor;
            lineRenderer.endColor = transparentColor;
            lineRenderer.startWidth = _scaledValues.ArcLineWidth;
            lineRenderer.endWidth = _scaledValues.ArcLineWidth;
        }
        
        void ClearRotationCircles() {
            BaseForceRenderer.DestroyGameObjectsAndClear(_rotationCircleObjects);
            BaseForceRenderer.DestroyAndClear(_lineMaterials);
        }
        
        #endregion
        
        #region Motion Arc
        
        void SetupMotionArc(Double3 axis, double angularVelocity, float sphereRadius,
                          Double3 featureCentroid, int index, Color color) {
            Double3 normalizedAxis = axis.normalized;
            Double3 normalizedCentroid = featureCentroid.normalized;
            
            double rotationAngleDegrees = angularVelocity * Settings.MotionPreviewTimeMy;
            double rotationAngleRad = UseFixedArcLength
                ? (_scaledValues.FixedArcAngleRad * Math.Sign(angularVelocity))
                : (rotationAngleDegrees * Double3.Deg2Rad);
            
            if (Math.Abs(rotationAngleRad) < 0.001) return;
            
            var material = new Material(BaseForceRenderer.GetMotionArcMaterial());
            material.color = color;
            _motionArcMaterials.Add(material);
            
            var arcObject = BaseForceRenderer.CreateChildObject(transform, $"MotionArc_{index}");
            _motionArcObjects.Add(arcObject);
            
            var lineRenderer = arcObject.AddComponent<LineRenderer>();
            lineRenderer.material = material;
            lineRenderer.useWorldSpace = false;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
            
            double dot = Double3.Dot(normalizedCentroid, normalizedAxis);
            double colatitude = Math.Acos(Math.Clamp(dot, -1.0, 1.0));
            double sinColat = Math.Sin(colatitude);
            double cosColat = Math.Cos(colatitude);
            
            float motionHeight = _scaledValues.ArcHeight * 1.5f;
            float arcSurfaceRadius = (float)(sphereRadius * sinColat * (1.0 + motionHeight / sphereRadius));
            float arcSurfaceHeight = (float)(sphereRadius * cosColat * (1.0 + motionHeight / sphereRadius));
            
            Double3 startDirection = ProjectOntoSmallCircle(normalizedCentroid, normalizedAxis);
            Double3 bitangent = Double3.Cross(normalizedAxis, startDirection).normalized;
            
            int numSegments = Math.Max(8, (int)(Math.Abs(rotationAngleDegrees) / 3));
            int numPoints = numSegments + 1;
            lineRenderer.positionCount = numPoints;
            
            Double3 lastPoint = Double3.zero;
            for (int i = 0; i < numPoints; i++) {
                float t = (float)i / numSegments;
                double angle = t * rotationAngleRad;
                
                Double3 pointOnCircle = startDirection * Math.Cos(angle) + bitangent * Math.Sin(angle);
                Double3 point = pointOnCircle * arcSurfaceRadius + normalizedAxis * arcSurfaceHeight;
                
                lineRenderer.SetPosition(i, point.ToVector3());
                if (i == numPoints - 1) lastPoint = point;
            }
            
            lineRenderer.startColor = color;
            lineRenderer.endColor = color;
            lineRenderer.startWidth = _scaledValues.MotionArcLineWidth;
            lineRenderer.endWidth = _scaledValues.MotionArcLineWidth;
            
            SetupMotionArrowHead(lastPoint, rotationAngleRad, normalizedAxis, arcSurfaceRadius,
                                arcSurfaceHeight, startDirection, bitangent, color, index);
        }
        
        void SetupMotionArrowHead(Double3 tipPoint, double rotationAngleRad, Double3 axis,
                                 float arcSurfaceRadius, float arcSurfaceHeight,
                                 Double3 startDirection, Double3 bitangent, Color color, int index) {
            Double3 tangent = (-startDirection * Math.Sin(rotationAngleRad) +
                              bitangent * Math.Cos(rotationAngleRad)).normalized;
            if (rotationAngleRad < 0) tangent = -tangent;
            
            Double3 radial = (tipPoint - axis * arcSurfaceHeight).normalized;
            Double3 arrowPerp = Double3.Cross(radial, tangent).normalized;
            
            float headAngleRad = Settings.MotionArrowHeadAngle * Mathf.Deg2Rad;
            Double3 leftWing = (-tangent * Math.Cos(headAngleRad) + arrowPerp * Math.Sin(headAngleRad)).normalized;
            Double3 rightWing = (-tangent * Math.Cos(headAngleRad) - arrowPerp * Math.Sin(headAngleRad)).normalized;
            
            Double3 leftEnd = tipPoint + leftWing * _scaledValues.MotionArrowHeadLength;
            Double3 rightEnd = tipPoint + rightWing * _scaledValues.MotionArrowHeadLength;
            
            var arrowObj = BaseForceRenderer.CreateChildObject(transform, $"MotionArrowHead_{index}");
            _motionArcObjects.Add(arrowObj);
            
            var arrowRenderer = arrowObj.AddComponent<LineRenderer>();
            arrowRenderer.material = BaseForceRenderer.GetMotionArcMaterial();
            arrowRenderer.useWorldSpace = false;
            arrowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            arrowRenderer.receiveShadows = false;
            arrowRenderer.positionCount = 3;
            arrowRenderer.SetPosition(0, leftEnd.ToVector3());
            arrowRenderer.SetPosition(1, tipPoint.ToVector3());
            arrowRenderer.SetPosition(2, rightEnd.ToVector3());
            arrowRenderer.startColor = color;
            arrowRenderer.endColor = color;
            arrowRenderer.startWidth = _scaledValues.MotionArcLineWidth;
            arrowRenderer.endWidth = _scaledValues.MotionArcLineWidth;
        }
        
        void ClearMotionArcs() {
            BaseForceRenderer.DestroyGameObjectsAndClear(_motionArcObjects);
            BaseForceRenderer.DestroyAndClear(_motionArcMaterials);
        }
        
        #endregion
        
        #region Utility Methods
        
        Double3 ProjectOntoSmallCircle(Double3 point, Double3 axis) {
            Double3 projected = point - axis * Double3.Dot(point, axis);
            return projected.sqrMagnitude > Double3.kEpsilon ? projected.normalized : Double3.right;
        }
        
        #endregion
    }
    
    #endregion
}
