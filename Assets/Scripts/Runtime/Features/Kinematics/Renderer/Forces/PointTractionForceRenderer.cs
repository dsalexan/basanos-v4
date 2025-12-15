using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Kinematics.Forces;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Renderer.Forces {
    #region Motion Arc Mode
    
    /// <summary>
    /// Mode for displaying motion arc arrows.
    /// </summary>
    public enum MotionArcMode {
        /// <summary>Single arc from feature centroid.</summary>
        Single,
        /// <summary>Multiple arcs from boundary cells facing the movement direction.</summary>
        Boundary,
        /// <summary>Arcs from ALL cells in feature (most discreet).</summary>
        Cell
    }
    
    #endregion
    
    #region PointTractionForceRenderer
    
    /// <summary>
    /// Renders visualization for PointTractionForce objects.
    /// Displays anchor markers, rotation axis arrows, rotation circles, and motion arcs.
    /// </summary>
    public class PointTractionForceRenderer : MonoBehaviour {
        #region Configuration
        
        [Header("Force Renderer Settings")]
        public ForceRendererSettings Settings = new ForceRendererSettings();
        
        [Header("Motion Preview Settings")]
        [Tooltip("Display mode for motion arrows")]
        public MotionArcMode MotionMode = MotionArcMode.Single;
        
        [Header("Motion Arc Length Mode")]
        [Tooltip("When true, all motion arcs have fixed length based on cell size")]
        public bool UseFixedArcLength = false;
        
        [Header("Composite Rotation")]
        [Tooltip("When true, shows a single composite rotation combining all forces")]
        public bool ShowCompositeRotation = false;
        public Color CompositeRotationColor = Color.white;
        
        #endregion
        
        #region Fields
        
        private ForceRendererScaledValues _scaledValues;
        private int _currentResolution;
        private List<Double3> _currentFeaturePolygon;
        
        // Axis arrows
        private List<GameObject> _axisArrowObjects = new List<GameObject>();
        private List<Mesh> _axisArrowMeshes = new List<Mesh>();
        private List<Material> _axisMaterials = new List<Material>();
        
        // Rotation circles
        private List<GameObject> _rotationCircleObjects = new List<GameObject>();
        private List<Material> _lineMaterials = new List<Material>();
        
        // Anchor markers
        private List<GameObject> _anchorMarkerObjects = new List<GameObject>();
        private List<Mesh> _anchorMarkerMeshes = new List<Mesh>();
        
        // Motion arcs
        private List<GameObject> _motionArcObjects = new List<GameObject>();
        private List<Material> _motionArcMaterials = new List<Material>();
        
        // Centroid markers
        private List<GameObject> _centroidMarkerObjects = new List<GameObject>();
        
        #endregion
        
        #region Unity Lifecycle
        
        void OnDestroy() {
            Clear();
        }
        
        #endregion
        
        #region Public API
        
        /// <summary>
        /// Sets up the visualization for point traction forces.
        /// </summary>
        /// <param name="forces">List of forces to visualize.</param>
        /// <param name="sphereRadius">The radius of the planet sphere.</param>
        /// <param name="featureCentroid">Centroid of the feature for axis calculation.</param>
        /// <param name="resolution">Mesh resolution for cell-based calculations.</param>
        /// <param name="featurePolygon">Optional polygon for boundary/cell mode motion arcs.</param>
        public void Setup(List<PointTractionForce> forces, float sphereRadius, 
                         Double3? featureCentroid = null, int resolution = 0,
                         List<Double3> featurePolygon = null) {
            Clear();
            
            if (forces == null || forces.Count == 0) return;
            
            _scaledValues = BaseForceRenderer.ComputeScaledValues(sphereRadius, Settings, resolution);
            _currentResolution = resolution;
            _currentFeaturePolygon = featurePolygon;
            Double3 centroid = featureCentroid ?? Double3.up;
            
            if (ShowCompositeRotation) {
                SetupCompositeRotation(forces, sphereRadius, centroid, featureCentroid);
            } else {
                SetupIndividualForces(forces, sphereRadius, centroid, featureCentroid);
            }
        }
        
        /// <summary>
        /// Clears all visualization objects.
        /// </summary>
        public void Clear() {
            ClearAxisArrows();
            ClearRotationCircles();
            ClearAnchorMarkers();
            ClearMotionArcs();
            ClearCentroidMarkers();
        }
        
        #endregion
        
        #region Setup Methods
        
        void SetupIndividualForces(List<PointTractionForce> forces, float sphereRadius, 
                                   Double3 centroid, Double3? featureCentroid) {
            for (int i = 0; i < forces.Count; i++) {
                var force = forces[i];
                if (!force.IsPreviewVisible) continue;
                
                float opacityMultiplier = i == 0 ? 1f : 0.85f;
                
                Double3 axis = force.GetRotationAxis(centroid);
                double angularVelocity = force.GetAngularVelocity(centroid);
                
                SetupAnchorMarker(force.AnchorPoint, sphereRadius, force.Color, opacityMultiplier);
                SetupAxisArrow(axis, sphereRadius, i, force.Color, opacityMultiplier);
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
                    SetupCentroidMarker(featureCentroid, sphereRadius, color);
                    break;
                    
                case MotionArcMode.Boundary:
                    if (hasPolygon) {
                        SetupBoundaryCellMotionArcs(axis, angularVelocity, sphereRadius, color);
                    } else {
                        // Fallback to single mode if no polygon
                        SetupMotionArc(axis, angularVelocity, sphereRadius, featureCentroid, index, color);
                    }
                    break;
                    
                case MotionArcMode.Cell:
                    if (hasPolygon) {
                        SetupAllCellMotionArcs(axis, angularVelocity, sphereRadius, color);
                    } else {
                        // Fallback to single mode if no polygon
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
        
        void SetupCompositeRotation(List<PointTractionForce> forces, float sphereRadius, 
                                    Double3 centroid, Double3? featureCentroid) {
            var (compositeAxis, compositeVelocity) = CalculateCompositeRotation(forces, centroid);
            
            if (Math.Abs(compositeVelocity) > 0.001) {
                SetupAxisArrow(compositeAxis, sphereRadius, 0, CompositeRotationColor, 1f);
                SetupRotationCircle(compositeAxis, sphereRadius, featureCentroid, 0, CompositeRotationColor, 1f);
                
                if (featureCentroid.HasValue) {
                    SetupMotionArc(compositeAxis, compositeVelocity, sphereRadius, featureCentroid.Value, 0, CompositeRotationColor);
                }
            }
        }
        
        #endregion
        
        #region Anchor Markers
        
        void SetupAnchorMarker(Double3 anchorPoint, float sphereRadius, Color color, float opacityMultiplier) {
            var markerObj = BaseForceRenderer.CreateChildObject(transform, "AnchorMarker");
            var meshFilter = markerObj.AddComponent<MeshFilter>();
            var meshRenderer = markerObj.AddComponent<MeshRenderer>();
            
            _anchorMarkerObjects.Add(markerObj);
            
            var mesh = new Mesh();
            _anchorMarkerMeshes.Add(mesh);
            meshFilter.mesh = mesh;
            
            // Build diamond marker
            float markerSize = _scaledValues.ConeRadius * 1.5f;
            Vector3 anchorPos = (anchorPoint.normalized * (sphereRadius + _scaledValues.ArcHeight)).ToVector3();
            Vector3 innerPos = (anchorPoint.normalized * (sphereRadius - markerSize * 0.5f)).ToVector3();
            Vector3 outerPos = (anchorPoint.normalized * (sphereRadius + _scaledValues.ArcHeight + markerSize)).ToVector3();
            
            Double3 up = anchorPoint.normalized;
            Double3 perp1 = Math.Abs(up.y) < 0.9 
                ? Double3.Cross(up, Double3.up).normalized 
                : Double3.Cross(up, Double3.right).normalized;
            Double3 perp2 = Double3.Cross(up, perp1).normalized;
            
            float baseRadius = markerSize * 0.4f;
            Vector3 base1 = anchorPos + (perp1 * baseRadius).ToVector3();
            Vector3 base2 = anchorPos + (perp2 * baseRadius).ToVector3();
            Vector3 base3 = anchorPos - (perp1 * baseRadius).ToVector3();
            Vector3 base4 = anchorPos - (perp2 * baseRadius).ToVector3();
            
            mesh.vertices = new Vector3[] { innerPos, base1, base2, base3, base4, outerPos };
            mesh.triangles = new int[] {
                0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 1,
                5, 2, 1, 5, 3, 2, 5, 4, 3, 5, 1, 4
            };
            mesh.RecalculateNormals();
            
            var material = BaseForceRenderer.CreateAxisMaterial(
                new Color(color.r, color.g, color.b, color.a * opacityMultiplier));
            meshRenderer.material = material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
        }
        
        void ClearAnchorMarkers() {
            BaseForceRenderer.DestroyGameObjectsAndClear(_anchorMarkerObjects);
            BaseForceRenderer.DestroyAndClear(_anchorMarkerMeshes);
        }
        
        #endregion
        
        #region Axis Arrow
        
        void SetupAxisArrow(Double3 axis, float sphereRadius, int index, Color color, float opacityMultiplier) {
            Double3 normalizedAxis = axis.normalized;
            
            float extension = sphereRadius * 1.15f;
            Vector3 northPole = (normalizedAxis * extension).ToVector3();
            Vector3 southPole = (-normalizedAxis * extension).ToVector3();
            
            var axisArrowObject = BaseForceRenderer.CreateChildObject(transform, $"AxisArrow_{index}");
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
        
        #region Rotation Circle
        
        void SetupRotationCircle(Double3 axis, float sphereRadius, Double3? featureCentroid, 
                                int index, Color color, float opacityMultiplier) {
            Double3 normalizedAxis = axis.normalized;
            
            // Calculate colatitude based on feature centroid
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
            
            // Calculate small circle parameters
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
            
            // Add arrow head
            SetupMotionArrowHead(lastPoint, rotationAngleRad, normalizedAxis, arcSurfaceRadius, 
                                arcSurfaceHeight, startDirection, bitangent, color, index);
        }
        
        void SetupMotionArrowHead(Double3 tipPoint, double rotationAngleRad, Double3 axis, 
                                 float arcSurfaceRadius, float arcSurfaceHeight,
                                 Double3 startDirection, Double3 bitangent, Color color, int index) {
            // Calculate tangent at the tip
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
        
        #region Centroid Marker
        
        void SetupCentroidMarker(Double3 centroid, float sphereRadius, Color color) {
            Double3 normalizedCentroid = centroid.normalized;
            float markerRadius = _scaledValues.CentroidMarkerRadius;
            float markerHeight = sphereRadius + _scaledValues.ArcHeight * 1.5f;
            
            Vector3 markerCenter = (normalizedCentroid * markerHeight).ToVector3();
            
            var markerObj = BaseForceRenderer.CreateChildObject(transform, "CentroidMarker");
            _centroidMarkerObjects.Add(markerObj);
            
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
        
        void ClearCentroidMarkers() {
            BaseForceRenderer.DestroyGameObjectsAndClear(_centroidMarkerObjects);
        }
        
        #endregion
        
        #region Composite Rotation
        
        (Double3 axis, double angularVelocity) CalculateCompositeRotation(List<PointTractionForce> forces, Double3 featureCentroid) {
            if (forces == null || forces.Count == 0)
                return (Double3.up, 0.0);
            
            Double3 compositeAngularVelocityVector = Double3.zero;
            
            foreach (var force in forces) {
                if (!force.IsPreviewVisible) continue;
                
                Double3 axis = force.GetRotationAxis(featureCentroid);
                double velocity = force.GetAngularVelocity(featureCentroid);
                
                compositeAngularVelocityVector += axis * velocity;
            }
            
            double magnitude = compositeAngularVelocityVector.magnitude;
            if (magnitude < Double3.kEpsilon)
                return (Double3.up, 0.0);
            
            return (compositeAngularVelocityVector.normalized, magnitude);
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
