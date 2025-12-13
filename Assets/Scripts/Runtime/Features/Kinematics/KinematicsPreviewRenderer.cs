using System;
using System.Collections.Generic;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics {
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

    /// <summary>
    /// Renders kinematics preview visualization including rotation axis and rotation arc.
    /// Uses 3D mesh for axis arrow and LineRenderer for rotation arc.
    /// </summary>
    public class KinematicsPreviewRenderer : MonoBehaviour {
        #region Configuration

        [Header("3D Axis Arrow Settings (as fraction of planet radius)")]
        public Color AxisColor = new Color(1f, 0.85f, 0f, 1f);  // Gold/yellow
        [Tooltip("Shaft radius as fraction of planet radius")]
        public float ShaftRadiusRatio = 0.015f;
        [Tooltip("Cone radius as fraction of planet radius")]
        public float ConeRadiusRatio = 0.04f;
        [Tooltip("Cone length as fraction of planet radius")]
        public float ConeLengthRatio = 0.12f;
        public int ArrowSegments = 16;  // Smoothness of cylinder/cone

        [Header("Rotation Circle Settings (as fraction of planet radius)")]
        public Color ArcColor = new Color(0f, 0.8f, 1f, 1f);  // Cyan
        [Range(0f, 1f)]
        [Tooltip("Transparency of the rotation circle (0 = invisible, 1 = opaque)")]
        public float ArcAlpha = 0.5f;
        [Tooltip("Arc line width as fraction of planet radius")]
        public float ArcLineWidthRatio = 0.0075f;
        public int ArcSegments = 64;  // More segments for full circle
        [Tooltip("Height above sphere surface as fraction of planet radius")]
        public float ArcHeightRatio = 0.02f;

        [Header("Motion Preview Settings")]
        [Tooltip("Display mode for motion arrows: Single from centroid or Boundary cells facing movement")]
        public MotionArcMode MotionMode = MotionArcMode.Single;
        public Color MotionArcColor = new Color(0f, 1f, 0.5f, 1f);  // Green
        [Tooltip("Standard timespan for motion preview in millions of years")]
        public float MotionPreviewTimeMy = 10f;
        [Tooltip("Motion arc line width as fraction of planet radius")]
        public float MotionArcLineWidthRatio = 0.0075f;
        [Tooltip("Motion arrow head length as fraction of planet radius")]
        public float MotionArrowHeadLengthRatio = 0.05f;
        public float MotionArrowHeadAngle = 30f;
        
        [Header("Boundary Mode Settings (more discreet)")]
        [Tooltip("Line width multiplier for boundary arcs (relative to single arc)")]
        public float BoundaryLineWidthMultiplier = 0.5f;
        [Tooltip("Arrow head length multiplier for boundary arcs (relative to single arc)")]
        public float BoundaryArrowHeadMultiplier = 0.5f;
        
        [Header("Cell Mode Settings (most discreet)")]
        [Tooltip("Line width multiplier for cell arcs (relative to single arc)")]
        public float CellLineWidthMultiplier = 0.3f;
        [Tooltip("Arrow head length multiplier for cell arcs (relative to single arc)")]
        public float CellArrowHeadMultiplier = 0.3f;
        
        [Header("Centroid Marker Settings")]
        [Tooltip("Radius of centroid marker circle as fraction of planet radius")]
        public float CentroidMarkerRadiusRatio = 0.02f;
        public int CentroidMarkerSegments = 24;
        
        [Header("Motion Arc Length Mode")]
        [Tooltip("When true, all motion arcs have fixed length based on cell size instead of angular velocity")]
        public bool UseFixedArcLength = false;
        
        [Header("Composite Rotation")]
        [Tooltip("When true, shows a single composite rotation combining all individual rotations")]
        public bool ShowCompositeRotation = false;
        public Color CompositeRotationColor = new Color(1f, 1f, 1f, 1f); // White

        #endregion

        #region Computed Values (scaled by planet radius)

        private float _shaftRadius;
        private float _coneRadius;
        private float _coneLength;
        private float _arcLineWidth;
        private float _arcHeight;
        private float _motionArcLineWidth;
        private float _motionArrowHeadLength;
        private float _boundaryArcLineWidth;
        private float _boundaryArrowHeadLength;
        private float _cellArcLineWidth;
        private float _cellArrowHeadLength;
        private float _centroidMarkerRadius;
        private double _fixedArcAngleRad;

        /// <summary>
        /// Computes all scaled values based on the planet radius.
        /// </summary>
        void ComputeScaledValues(float sphereRadius, int resolution = 0) {
            _shaftRadius = ShaftRadiusRatio * sphereRadius;
            _coneRadius = ConeRadiusRatio * sphereRadius;
            _coneLength = ConeLengthRatio * sphereRadius;
            _arcLineWidth = ArcLineWidthRatio * sphereRadius;
            _arcHeight = ArcHeightRatio * sphereRadius;
            _motionArcLineWidth = MotionArcLineWidthRatio * sphereRadius;
            _motionArrowHeadLength = MotionArrowHeadLengthRatio * sphereRadius;
            _boundaryArcLineWidth = _motionArcLineWidth * BoundaryLineWidthMultiplier;
            _boundaryArrowHeadLength = _motionArrowHeadLength * BoundaryArrowHeadMultiplier;
            _cellArcLineWidth = _motionArcLineWidth * CellLineWidthMultiplier;
            _cellArrowHeadLength = _motionArrowHeadLength * CellArrowHeadMultiplier;
            _centroidMarkerRadius = CentroidMarkerRadiusRatio * sphereRadius;
            
            // Fixed arc length: approximately one cell diameter
            // Average cell angular diameter ≈ 2π / (resolution * 5) radians for dual subdivided icosahedron
            if (resolution > 0) {
                _fixedArcAngleRad = (2.0 * Math.PI) / (resolution * 5.0);
                _fixedArcAngleRad = 1.051 / Math.Max(1, (1 << resolution));
            } else {
                _fixedArcAngleRad = 0.1; // Default ~5.7 degrees
            }
        }

        #endregion

        #region Fields

        // Multiple axis arrows and rotation circles (one per rotation)
        private List<GameObject> _axisArrowObjects = new List<GameObject>();
        private List<MeshFilter> _axisArrowMeshFilters = new List<MeshFilter>();
        private List<MeshRenderer> _axisArrowMeshRenderers = new List<MeshRenderer>();
        private List<Mesh> _axisArrowMeshes = new List<Mesh>();
        
        private List<GameObject> _rotationArcObjects = new List<GameObject>();
        private List<LineRenderer> _rotationArcRenderers = new List<LineRenderer>();
        
        // Multiple motion arcs (one per rotation)
        private List<GameObject> _motionArcObjects = new List<GameObject>();
        private List<LineRenderer> _motionArcRenderers = new List<LineRenderer>();
        private List<GameObject> _motionArrowHeadObjects = new List<GameObject>();
        private List<LineRenderer> _motionArrowHeadRenderers = new List<LineRenderer>();
        private List<Material> _motionArcMaterials = new List<Material>();
        
        // Boundary motion arcs (for MotionArcMode.Boundary)
        private List<GameObject> _boundaryArcObjects = new List<GameObject>();
        private List<LineRenderer> _boundaryArcRenderers = new List<LineRenderer>();
        private List<GameObject> _boundaryArrowObjects = new List<GameObject>();
        private List<LineRenderer> _boundaryArrowRenderers = new List<LineRenderer>();
        
        // Cell motion arcs (for MotionArcMode.Cell)
        private List<GameObject> _cellArcObjects = new List<GameObject>();
        private List<LineRenderer> _cellArcRenderers = new List<LineRenderer>();
        private List<GameObject> _cellArrowObjects = new List<GameObject>();
        private List<LineRenderer> _cellArrowRenderers = new List<LineRenderer>();
        
        // Centroid markers (for Single mode)
        private List<GameObject> _centroidMarkerObjects = new List<GameObject>();
        private List<LineRenderer> _centroidMarkerRenderers = new List<LineRenderer>();

        private Material _axisMaterial;
        private List<Material> _axisMaterials = new List<Material>();
        private Material _lineMaterial;
        private List<Material> _lineMaterials = new List<Material>();
        private Material _motionArcMaterial;

        #endregion

        #region Unity Lifecycle

        void OnDestroy() {
            Clear();
            if (_lineMaterial != null) {
                DestroyImmediate(_lineMaterial);
            }
            if (_axisMaterial != null) {
                DestroyImmediate(_axisMaterial);
            }
            if (_motionArcMaterial != null) {
                DestroyImmediate(_motionArcMaterial);
            }
        }

        #endregion

        #region Public API

        /// <summary>
        /// Sets up the preview visualization for the given rotation parameters.
        /// </summary>
        /// <param name="axis">The rotation axis (Euler pole).</param>
        /// <param name="angularVelocity">Angular velocity in degrees per million years.</param>
        /// <param name="rotations">List of rotations to visualize.</param>
        /// <param name="sphereRadius">The radius of the planet sphere.</param>
        /// <param name="featureCentroid">Optional centroid of the feature to align the arc with.</param>
        /// <param name="featurePolygon">Optional polygon vertices for boundary mode.</param>
        /// <param name="resolution">Mesh resolution for boundary cell calculation.</param>
        public void SetupPreview(List<FeatureKinematics.FeatureRotation> rotations, float sphereRadius, 
                                 Double3? featureCentroid = null, 
                                 List<Double3> featurePolygon = null, 
                                 int resolution = 0) {
            // Clear previous visualization
            ClearAxesAndCircles();
            ClearBoundaryArcs();
            ClearMotionArcs();
            ClearCellArcs();
            ClearCentroidMarkers();
            
            // Compute all scaled values based on planet radius and resolution
            ComputeScaledValues(sphereRadius, resolution);
            
            EnsureMaterials();
            
            if (rotations == null || rotations.Count == 0) return;
            
            // Composite rotation mode: show single combined rotation, hide individuals
            if (ShowCompositeRotation) {
                var (compositeAxis, compositeVelocity) = CalculateCompositeRotation(rotations);
                
                if (Math.Abs(compositeVelocity) > 0.001) {
                    // Draw composite axis arrow and rotation circle
                    SetupAxisArrowForRotation(compositeAxis, sphereRadius, 0, CompositeRotationColor, 1f);
                    SetupRotationCircleForRotation(compositeAxis, sphereRadius, featureCentroid, 0, CompositeRotationColor, 1f);
                    
                    // Force Cell mode for composite rotation motion arcs
                    if (featureCentroid.HasValue && featurePolygon != null && featurePolygon.Count >= 3 && resolution > 0) {
                        SetupCellMotionArcs(compositeAxis, compositeVelocity, sphereRadius, 
                                           featureCentroid.Value, featurePolygon, resolution, CompositeRotationColor);
                    }
                }
                return;
            }
            
            // Individual rotations mode: draw axis arrow, rotation circle, and motion arc for each visible rotation
            for (int i = 0; i < rotations.Count; i++) {
                var rotation = rotations[i];
                
                // Skip hidden rotations
                if (!rotation.IsPreviewVisible) continue;
                
                float opacityMultiplier = i == 0 ? 1f : 0.85f; // First rotation full opacity, others 85%
                
                // Use rotation's own color
                SetupAxisArrowForRotation(rotation.Axis, sphereRadius, i, rotation.Color, opacityMultiplier);
                SetupRotationCircleForRotation(rotation.Axis, sphereRadius, featureCentroid, i, rotation.Color, opacityMultiplier);
                
                // Draw motion arc for THIS rotation based on mode
                if (featureCentroid.HasValue) {
                    if (MotionMode == MotionArcMode.Cell && featurePolygon != null && featurePolygon.Count >= 3 && resolution > 0) {
                        // Cell mode: arcs from ALL cells (most discreet)
                        SetupCellMotionArcs(rotation.Axis, rotation.AngularVelocity, sphereRadius, featureCentroid.Value, featurePolygon, resolution, rotation.Color);
                    } else if (MotionMode == MotionArcMode.Boundary && featurePolygon != null && featurePolygon.Count >= 3 && resolution > 0) {
                        // Boundary mode: arcs from boundary cells facing movement
                        SetupBoundaryMotionArcs(rotation.Axis, rotation.AngularVelocity, sphereRadius, featureCentroid.Value, featurePolygon, resolution, rotation.Color);
                    } else {
                        // Single mode: single arc from centroid + centroid marker circle
                        SetupMotionArcForRotation(rotation.Axis, rotation.AngularVelocity, sphereRadius, featureCentroid.Value, i, rotation.Color);
                        SetupCentroidMarker(featureCentroid.Value, sphereRadius, rotation.Color);
                    }
                }
            }
        }

        /// <summary>
        /// Clears all preview visualization.
        /// </summary>
        public void Clear() {
            ClearAxesAndCircles();
            ClearMotionArcs();
            ClearBoundaryArcs();
            ClearCellArcs();
            ClearCentroidMarkers();
        }
        
        /// <summary>
        /// Clears all axis arrows and rotation circles.
        /// </summary>
        void ClearAxesAndCircles() {
            foreach (var obj in _axisArrowObjects) {
                if (obj != null) DestroyImmediate(obj);
            }
            _axisArrowObjects.Clear();
            _axisArrowMeshFilters.Clear();
            _axisArrowMeshRenderers.Clear();
            
            foreach (var mesh in _axisArrowMeshes) {
                if (mesh != null) DestroyImmediate(mesh);
            }
            _axisArrowMeshes.Clear();
            
            foreach (var obj in _rotationArcObjects) {
                if (obj != null) DestroyImmediate(obj);
            }
            _rotationArcObjects.Clear();
            _rotationArcRenderers.Clear();
            
            foreach (var mat in _axisMaterials) {
                if (mat != null) DestroyImmediate(mat);
            }
            _axisMaterials.Clear();
            
            foreach (var mat in _lineMaterials) {
                if (mat != null) DestroyImmediate(mat);
            }
            _lineMaterials.Clear();
        }
        
        /// <summary>
        /// Clears all motion arc objects.
        /// </summary>
        void ClearMotionArcs() {
            foreach (var obj in _motionArcObjects) {
                if (obj != null) DestroyImmediate(obj);
            }
            _motionArcObjects.Clear();
            _motionArcRenderers.Clear();
            
            foreach (var obj in _motionArrowHeadObjects) {
                if (obj != null) DestroyImmediate(obj);
            }
            _motionArrowHeadObjects.Clear();
            _motionArrowHeadRenderers.Clear();
            
            foreach (var mat in _motionArcMaterials) {
                if (mat != null) DestroyImmediate(mat);
            }
            _motionArcMaterials.Clear();
        }
        
        /// <summary>
        /// Clears all boundary motion arc objects.
        /// </summary>
        void ClearBoundaryArcs() {
            foreach (var obj in _boundaryArcObjects) {
                if (obj != null) DestroyImmediate(obj);
            }
            _boundaryArcObjects.Clear();
            _boundaryArcRenderers.Clear();
            
            foreach (var obj in _boundaryArrowObjects) {
                if (obj != null) DestroyImmediate(obj);
            }
            _boundaryArrowObjects.Clear();
            _boundaryArrowRenderers.Clear();
        }
        
        /// <summary>
        /// Clears all cell motion arc objects.
        /// </summary>
        void ClearCellArcs() {
            foreach (var obj in _cellArcObjects) {
                if (obj != null) DestroyImmediate(obj);
            }
            _cellArcObjects.Clear();
            _cellArcRenderers.Clear();
            
            foreach (var obj in _cellArrowObjects) {
                if (obj != null) DestroyImmediate(obj);
            }
            _cellArrowObjects.Clear();
            _cellArrowRenderers.Clear();
        }
        
        /// <summary>
        /// Clears all centroid marker objects.
        /// </summary>
        void ClearCentroidMarkers() {
            foreach (var obj in _centroidMarkerObjects) {
                if (obj != null) DestroyImmediate(obj);
            }
            _centroidMarkerObjects.Clear();
            _centroidMarkerRenderers.Clear();
        }

        #endregion

        #region 3D Axis Arrow

        /// <summary>
        /// Sets up a 3D axis arrow for a specific rotation index.
        /// </summary>
        void SetupAxisArrowForRotation(Double3 axis, float sphereRadius, int index, Color color, float opacityMultiplier) {
            Double3 normalizedAxis = axis.normalized;
            
            // Calculate arrow dimensions
            float extension = sphereRadius * 1.15f;
            Vector3 northPole = (normalizedAxis * extension).ToVector3();
            Vector3 southPole = (-normalizedAxis * extension).ToVector3();
            
            // Create new axis arrow object
            var axisArrowObject = new GameObject($"AxisArrow_{index}");
            axisArrowObject.transform.SetParent(transform, worldPositionStays: false);
            axisArrowObject.transform.localPosition = Vector3.zero;
            axisArrowObject.transform.localRotation = Quaternion.identity;
            axisArrowObject.transform.localScale = Vector3.one;
            
            var meshFilter = axisArrowObject.AddComponent<MeshFilter>();
            var meshRenderer = axisArrowObject.AddComponent<MeshRenderer>();
            
            // Create material with rotation's color
            var material = new Material(_axisMaterial);
            Color axisColor = color;
            axisColor.a *= opacityMultiplier;
            material.color = axisColor;
            meshRenderer.material = material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            
            var mesh = new Mesh();
            mesh.name = $"AxisArrowMesh_{index}";
            meshFilter.mesh = mesh;
            
            // Store references
            _axisArrowObjects.Add(axisArrowObject);
            _axisArrowMeshFilters.Add(meshFilter);
            _axisArrowMeshRenderers.Add(meshRenderer);
            _axisArrowMeshes.Add(mesh);
            _axisMaterials.Add(material);
            
            // Build the arrow mesh
            BuildArrowMeshForIndex(mesh, southPole, northPole);
        }

        /// <summary>
        /// Builds the 3D arrow mesh with a cylinder shaft and cone head for a specific mesh.
        /// </summary>
        void BuildArrowMeshForIndex(Mesh mesh, Vector3 start, Vector3 end) {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var normals = new List<Vector3>();
            
            Vector3 direction = (end - start).normalized;
            float totalLength = Vector3.Distance(start, end);
            float shaftLength = totalLength - _coneLength;
            
            // Build shaft (cylinder)
            Vector3 shaftEnd = start + direction * shaftLength;
            BuildCylinder(vertices, triangles, normals, start, shaftEnd, _shaftRadius, ArrowSegments);
            
            // Build cone head
            BuildCone(vertices, triangles, normals, shaftEnd, end, _coneRadius, ArrowSegments);
            
            // Apply to mesh
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetNormals(normals);
            mesh.RecalculateBounds();
        }

        /// <summary>
        /// Gets two perpendicular vectors to the given direction.
        /// </summary>
        void GetPerpendicularVectors(Vector3 direction, out Vector3 perp1, out Vector3 perp2) {
            Vector3 reference = Mathf.Abs(Vector3.Dot(direction, Vector3.up)) < 0.9f ? Vector3.up : Vector3.forward;
            perp1 = Vector3.Cross(reference, direction).normalized;
            perp2 = Vector3.Cross(direction, perp1).normalized;
        }

        /// <summary>
        /// Builds a cylinder mesh between two points.
        /// </summary>
        void BuildCylinder(List<Vector3> vertices, List<int> triangles, List<Vector3> normals, 
                          Vector3 start, Vector3 end, float radius, int segments) {
            Vector3 direction = (end - start).normalized;
            Vector3 perp1, perp2;
            GetPerpendicularVectors(direction, out perp1, out perp2);
            
            int baseIndex = vertices.Count;
            
            // Create vertices for both circular ends
            for (int i = 0; i < segments; i++) {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 offset = (perp1 * Mathf.Cos(angle) + perp2 * Mathf.Sin(angle)) * radius;
                Vector3 normal = offset.normalized;
                
                // Start cap vertices
                vertices.Add(start + offset);
                normals.Add(normal);
                
                // End cap vertices
                vertices.Add(end + offset);
                normals.Add(normal);
            }
            
            // Create triangles for the cylinder sides
            for (int i = 0; i < segments; i++) {
                int current = baseIndex + i * 2;
                int next = baseIndex + ((i + 1) % segments) * 2;
                
                // Two triangles per quad
                triangles.Add(current);
                triangles.Add(current + 1);
                triangles.Add(next);
                
                triangles.Add(next);
                triangles.Add(current + 1);
                triangles.Add(next + 1);
            }
            
            // Add cap at start
            int startCapCenter = vertices.Count;
            vertices.Add(start);
            normals.Add(-direction);
            
            for (int i = 0; i < segments; i++) {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 offset = (perp1 * Mathf.Cos(angle) + perp2 * Mathf.Sin(angle)) * radius;
                vertices.Add(start + offset);
                normals.Add(-direction);
            }
            
            for (int i = 0; i < segments; i++) {
                int current = startCapCenter + 1 + i;
                int next = startCapCenter + 1 + ((i + 1) % segments);
                triangles.Add(startCapCenter);
                triangles.Add(next);
                triangles.Add(current);
            }
        }

        /// <summary>
        /// Builds a cone mesh between base and tip.
        /// </summary>
        void BuildCone(List<Vector3> vertices, List<int> triangles, List<Vector3> normals,
                      Vector3 baseCenter, Vector3 tip, float radius, int segments) {
            Vector3 direction = (tip - baseCenter).normalized;
            Vector3 perp1, perp2;
            GetPerpendicularVectors(direction, out perp1, out perp2);
            
            int baseIndex = vertices.Count;
            
            // Calculate cone normal slope
            float coneHeight = Vector3.Distance(baseCenter, tip);
            float normalSlope = radius / coneHeight;
            
            // Create base circle vertices with outward-sloped normals for the cone surface
            for (int i = 0; i < segments; i++) {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 offset = (perp1 * Mathf.Cos(angle) + perp2 * Mathf.Sin(angle));
                Vector3 pos = baseCenter + offset * radius;
                
                // Cone surface normal (points outward and up along the cone slope)
                Vector3 normal = (offset + direction * normalSlope).normalized;
                
                vertices.Add(pos);
                normals.Add(normal);
            }
            
            // Tip vertex (duplicated for each face for proper normals)
            int tipStartIndex = vertices.Count;
            for (int i = 0; i < segments; i++) {
                float angle = ((float)i + 0.5f) / segments * Mathf.PI * 2f;
                Vector3 offset = (perp1 * Mathf.Cos(angle) + perp2 * Mathf.Sin(angle));
                Vector3 normal = (offset + direction * normalSlope).normalized;
                
                vertices.Add(tip);
                normals.Add(normal);
            }
            
            // Create triangles for cone surface
            for (int i = 0; i < segments; i++) {
                int current = baseIndex + i;
                int next = baseIndex + ((i + 1) % segments);
                int tipIdx = tipStartIndex + i;
                
                triangles.Add(current);
                triangles.Add(tipIdx);
                triangles.Add(next);
            }
            
            // Add cap at base
            int baseCapCenter = vertices.Count;
            vertices.Add(baseCenter);
            normals.Add(-direction);
            
            for (int i = 0; i < segments; i++) {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 offset = (perp1 * Mathf.Cos(angle) + perp2 * Mathf.Sin(angle)) * radius;
                vertices.Add(baseCenter + offset);
                normals.Add(-direction);
            }
            
            for (int i = 0; i < segments; i++) {
                int current = baseCapCenter + 1 + i;
                int next = baseCapCenter + 1 + ((i + 1) % segments);
                triangles.Add(baseCapCenter);
                triangles.Add(next);
                triangles.Add(current);
            }
        }

        #endregion

        #region Rotation Circle

        /// <summary>
        /// Sets up a rotation circle for a specific rotation index.
        /// </summary>
        void SetupRotationCircleForRotation(Double3 axis, float sphereRadius, Double3? featureCentroid, int index, Color color, float opacityMultiplier) {
            Double3 normalizedAxis = axis.normalized;
            
            // Calculate the colatitude (angle from axis) based on feature centroid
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
            double smallCircleRadius = sphereRadius * sinColat;
            double smallCircleHeight = sphereRadius * cosColat;
            
            float circleSurfaceRadius = (float)(smallCircleRadius * (1.0 + _arcHeight / sphereRadius));
            float circleSurfaceHeight = (float)(smallCircleHeight * (1.0 + _arcHeight / sphereRadius));
            
            Double3 reference = Math.Abs(normalizedAxis.y) < 0.9 ? Double3.up : Double3.forward;
            Double3 tangent = Double3.Cross(reference, normalizedAxis).normalized;
            Double3 bitangent = Double3.Cross(normalizedAxis, tangent).normalized;
            
            // Create new rotation arc object
            var rotationArcObject = new GameObject($"RotationCircle_{index}");
            rotationArcObject.transform.SetParent(transform, worldPositionStays: false);
            rotationArcObject.transform.localPosition = Vector3.zero;
            
            // Create material with rotation's color
            var material = new Material(_lineMaterial);
            _lineMaterials.Add(material);
            
            var rotationArcRenderer = rotationArcObject.AddComponent<LineRenderer>();
            rotationArcRenderer.material = material;
            rotationArcRenderer.useWorldSpace = false;
            rotationArcRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rotationArcRenderer.receiveShadows = false;
            
            _rotationArcObjects.Add(rotationArcObject);
            _rotationArcRenderers.Add(rotationArcRenderer);
            
            // Generate full circle points (360°)
            int numPoints = ArcSegments + 1;
            rotationArcRenderer.positionCount = numPoints;
            rotationArcRenderer.loop = true;
            
            for (int i = 0; i < numPoints; i++) {
                float t = (float)i / ArcSegments;
                float angle = t * Mathf.PI * 2f;
                
                Double3 pointOnCircle = tangent * Math.Cos(angle) + bitangent * Math.Sin(angle);
                Double3 point = pointOnCircle * circleSurfaceRadius + normalizedAxis * circleSurfaceHeight;
                
                rotationArcRenderer.SetPosition(i, point.ToVector3());
            }
            
            // Apply rotation's color with transparency
            Color transparentArcColor = new Color(color.r, color.g, color.b, ArcAlpha * opacityMultiplier);
            rotationArcRenderer.startColor = transparentArcColor;
            rotationArcRenderer.endColor = transparentArcColor;
            rotationArcRenderer.startWidth = _arcLineWidth;
            rotationArcRenderer.endWidth = _arcLineWidth;
        }

        #endregion

        #region Motion Arc

        /// <summary>
        /// Sets up a motion preview arc for a specific rotation index.
        /// Shows the displacement of the feature centroid over MotionPreviewTimeMy million years.
        /// </summary>
        void SetupMotionArcForRotation(Double3 axis, double angularVelocity, float sphereRadius, Double3 featureCentroid, int index, Color color) {
            Double3 normalizedAxis = axis.normalized;
            Double3 normalizedCentroid = featureCentroid.normalized;
            
            // Calculate the rotation angle - either fixed or velocity-based
            double rotationAngleDegrees = angularVelocity * MotionPreviewTimeMy;
            double rotationAngleRad = UseFixedArcLength 
                ? (_fixedArcAngleRad * Math.Sign(angularVelocity))
                : (rotationAngleDegrees * Double3.Deg2Rad);
            
            // If no rotation, skip
            if (Math.Abs(rotationAngleRad) < 0.001) return;
            
            // Create material for this rotation's motion arc
            var material = new Material(_motionArcMaterial);
            material.color = color;
            _motionArcMaterials.Add(material);
            
            // Create motion arc object
            var motionArcObject = new GameObject($"MotionArc_{index}");
            motionArcObject.transform.SetParent(transform, worldPositionStays: false);
            motionArcObject.transform.localPosition = Vector3.zero;
            
            var motionArcRenderer = motionArcObject.AddComponent<LineRenderer>();
            motionArcRenderer.material = material;
            motionArcRenderer.useWorldSpace = false;
            motionArcRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            motionArcRenderer.receiveShadows = false;
            
            _motionArcObjects.Add(motionArcObject);
            _motionArcRenderers.Add(motionArcRenderer);
            
            // Calculate the colatitude of the centroid
            double dot = Double3.Dot(normalizedCentroid, normalizedAxis);
            double colatitude = Math.Acos(Math.Clamp(dot, -1.0, 1.0));
            
            // Calculate small circle parameters for the centroid
            double sinColat = Math.Sin(colatitude);
            double cosColat = Math.Cos(colatitude);
            double smallCircleRadius = sphereRadius * sinColat;
            double smallCircleHeight = sphereRadius * cosColat;
            
            // Motion arc is drawn slightly above the rotation circle
            float motionHeight = _arcHeight * 1.5f;
            float arcSurfaceRadius = (float)(smallCircleRadius * (1.0 + motionHeight / sphereRadius));
            float arcSurfaceHeight = (float)(smallCircleHeight * (1.0 + motionHeight / sphereRadius));
            
            // Project centroid onto small circle to get starting direction
            Double3 startDirection = ProjectOntoSmallCircle(normalizedCentroid, normalizedAxis);
            Double3 bitangent = Double3.Cross(normalizedAxis, startDirection).normalized;
            
            // Determine number of segments based on arc length
            int numSegments = Math.Max(8, (int)(Math.Abs(rotationAngleDegrees) / 3));  // ~3 degrees per segment
            int numPoints = numSegments + 1;
            motionArcRenderer.positionCount = numPoints;
            
            // Generate arc from centroid position
            Double3 lastPoint = Double3.zero;
            for (int i = 0; i < numPoints; i++) {
                float t = (float)i / numSegments;
                double angle = t * rotationAngleRad;
                
                // Calculate point on the small circle (rotating from start direction)
                Double3 pointOnCircle = startDirection * Math.Cos(angle) + bitangent * Math.Sin(angle);
                Double3 point = pointOnCircle * arcSurfaceRadius + normalizedAxis * arcSurfaceHeight;
                
                motionArcRenderer.SetPosition(i, point.ToVector3());
                
                if (i == numPoints - 1) {
                    lastPoint = point;
                }
            }
            
            motionArcRenderer.startColor = color;
            motionArcRenderer.endColor = color;
            motionArcRenderer.startWidth = _motionArcLineWidth;
            motionArcRenderer.endWidth = _motionArcLineWidth;
            
            // Draw arrow head at the end of the motion arc
            float direction = rotationAngleRad >= 0 ? 1f : -1f;
            DrawMotionArrowHeadForRotation(normalizedAxis, lastPoint, direction, index, color, material);
        }

        /// <summary>
        /// Projects a point onto the small circle plane perpendicular to the axis.
        /// Returns the direction from the axis to the projected point.
        /// </summary>
        Double3 ProjectOntoSmallCircle(Double3 point, Double3 axis) {
            // Remove the component along the axis
            Double3 projected = point - axis * Double3.Dot(point, axis);
            
            // Normalize to get direction
            if (projected.sqrMagnitude > Double3.kEpsilon) {
                return projected.normalized;
            }
            
            // Point is on the axis, return a default perpendicular direction
            Double3 reference = Math.Abs(axis.y) < 0.9 ? Double3.up : Double3.forward;
            return Double3.Cross(reference, axis).normalized;
        }

        /// <summary>
        /// Draws an arrow head at the end of a motion arc for a specific rotation.
        /// </summary>
        void DrawMotionArrowHeadForRotation(Double3 axis, Double3 endPoint, float direction, int index, Color color, Material material) {
            // Create arrow head object
            var arrowHeadObject = new GameObject($"MotionArrowHead_{index}");
            arrowHeadObject.transform.SetParent(transform, worldPositionStays: false);
            arrowHeadObject.transform.localPosition = Vector3.zero;
            
            var arrowHeadRenderer = arrowHeadObject.AddComponent<LineRenderer>();
            arrowHeadRenderer.material = material;
            arrowHeadRenderer.useWorldSpace = false;
            arrowHeadRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            arrowHeadRenderer.receiveShadows = false;
            
            _motionArrowHeadObjects.Add(arrowHeadObject);
            _motionArrowHeadRenderers.Add(arrowHeadRenderer);
            
            // Calculate tangent direction at the end point (perpendicular to radius, in direction of rotation)
            Double3 radialDir = ProjectOntoSmallCircle(endPoint, axis);
            Double3 tangentDir = Double3.Cross(axis, radialDir).normalized * direction;
            
            // Normal at this point on the sphere (points outward)
            Double3 surfaceNormal = endPoint.normalized;
            
            // Arrow head points - create a V shape tangent to the sphere surface
            float arrowAngleRad = MotionArrowHeadAngle * Mathf.Deg2Rad;
            
            // Calculate arrow head lines
            Double3 arrowBack = -tangentDir * _motionArrowHeadLength;
            
            // Rotate arrow back around the surface normal to get the two sides
            Double3 arrowSide1 = RotateAroundAxis(arrowBack, surfaceNormal, arrowAngleRad);
            Double3 arrowSide2 = RotateAroundAxis(arrowBack, surfaceNormal, -arrowAngleRad);
            
            Vector3 endPointV3 = endPoint.ToVector3();
            Vector3 arrow1 = (endPoint + arrowSide1).ToVector3();
            Vector3 arrow2 = (endPoint + arrowSide2).ToVector3();
            
            arrowHeadRenderer.positionCount = 3;
            arrowHeadRenderer.SetPosition(0, arrow1);
            arrowHeadRenderer.SetPosition(1, endPointV3);
            arrowHeadRenderer.SetPosition(2, arrow2);
            
            arrowHeadRenderer.startColor = color;
            arrowHeadRenderer.endColor = color;
            arrowHeadRenderer.startWidth = _motionArcLineWidth;
            arrowHeadRenderer.endWidth = _motionArcLineWidth;
        }

        /// <summary>
        /// Rotates a vector around an axis by the given angle.
        /// </summary>
        Double3 RotateAroundAxis(Double3 vector, Double3 axis, double angleRad) {
            return SphericalRotation.RotatePoint(vector, axis, angleRad);
        }

        #endregion

        #region Boundary Motion Arcs

        /// <summary>
        /// Sets up multiple motion arcs from boundary cells that face the movement direction.
        /// </summary>
        void SetupBoundaryMotionArcs(Double3 axis, double angularVelocity, float sphereRadius, 
                                     Double3 featureCentroid, List<Double3> featurePolygon, int resolution, Color color) {
            // Calculate rotation angle - either fixed or velocity-based
            double rotationAngleDegrees = angularVelocity * MotionPreviewTimeMy;
            double rotationAngleRad = UseFixedArcLength 
                ? (_fixedArcAngleRad * Math.Sign(angularVelocity))
                : (rotationAngleDegrees * Double3.Deg2Rad);
            
            // If no significant rotation, don't draw anything
            if (Math.Abs(rotationAngleRad) < 0.001) return;
            
            Double3 normalizedAxis = axis.normalized;
            Double3 normalizedCentroid = featureCentroid.normalized;
            
            // Create cell collection from polygon
            var collection = CellCollection.FromPolygon(resolution, featurePolygon);
            if (collection == null || collection.Set.Count == 0) return;
            
            // Get boundary cells
            var boundaryCells = collection.TraceBoundary();
            if (boundaryCells == null || boundaryCells.Count == 0) return;
            
            var dual = collection.Dual;
            
            // For each boundary cell, check if it faces the movement direction
            foreach (var cellIndex in boundaryCells) {
                var cell = dual.GetCell(cellIndex);
                if (cell == null) continue;
                
                Double3 cellCenter = cell.Centre.normalized;
                
                // Calculate movement direction at this cell (tangent to rotation around axis)
                Double3 radialDir = ProjectOntoSmallCircle(cellCenter, normalizedAxis);
                Double3 movementDir = Double3.Cross(normalizedAxis, radialDir).normalized;
                if (angularVelocity < 0) movementDir = -movementDir;
                
                // Calculate outward direction from feature centroid
                Double3 outwardDir = (cellCenter - normalizedCentroid).normalized;
                
                // Only draw arc if cell faces the movement direction
                double facing = Double3.Dot(movementDir, outwardDir);
                if (facing <= 0) continue;
                
                // Draw motion arc from this cell with the rotation's color
                DrawBoundaryMotionArc(normalizedAxis, rotationAngleRad, sphereRadius, cellCenter, color);
            }
        }

        /// <summary>
        /// Draws a single motion arc from a boundary cell position.
        /// </summary>
        void DrawBoundaryMotionArc(Double3 axis, double rotationAngleRad, float sphereRadius, Double3 startPosition, Color color) {
            // Create new line renderers for this arc
            var arcObj = new GameObject("BoundaryArc");
            arcObj.transform.SetParent(transform, worldPositionStays: false);
            arcObj.transform.localPosition = Vector3.zero;
            
            var arcRenderer = arcObj.AddComponent<LineRenderer>();
            arcRenderer.material = _motionArcMaterial;
            arcRenderer.useWorldSpace = false;
            arcRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            arcRenderer.receiveShadows = false;
            
            _boundaryArcObjects.Add(arcObj);
            _boundaryArcRenderers.Add(arcRenderer);
            
            // Calculate small circle parameters for the cell position
            Double3 normalizedPosition = startPosition.normalized;
            double dot = Double3.Dot(normalizedPosition, axis);
            double colatitude = Math.Acos(Math.Clamp(dot, -1.0, 1.0));
            
            double sinColat = Math.Sin(colatitude);
            double cosColat = Math.Cos(colatitude);
            double smallCircleRadius = sphereRadius * sinColat;
            double smallCircleHeight = sphereRadius * cosColat;
            
            // Arc is drawn slightly above the sphere surface
            float motionHeight = _arcHeight * 1.5f;
            float arcSurfaceRadius = (float)(smallCircleRadius * (1.0 + motionHeight / sphereRadius));
            float arcSurfaceHeight = (float)(smallCircleHeight * (1.0 + motionHeight / sphereRadius));
            
            // Project position onto small circle to get starting direction
            Double3 startDirection = ProjectOntoSmallCircle(normalizedPosition, axis);
            Double3 bitangent = Double3.Cross(axis, startDirection).normalized;
            
            // Determine number of segments
            double rotationAngleDegrees = Math.Abs(rotationAngleRad * Double3.Rad2Deg);
            int numSegments = Math.Max(4, (int)(rotationAngleDegrees / 5));  // ~5 degrees per segment
            int numPoints = numSegments + 1;
            arcRenderer.positionCount = numPoints;
            
            // Generate arc points
            Double3 lastPoint = Double3.zero;
            for (int i = 0; i < numPoints; i++) {
                float t = (float)i / numSegments;
                double angle = t * rotationAngleRad;
                
                Double3 pointOnCircle = startDirection * Math.Cos(angle) + bitangent * Math.Sin(angle);
                Double3 point = pointOnCircle * arcSurfaceRadius + axis * arcSurfaceHeight;
                
                arcRenderer.SetPosition(i, point.ToVector3());
                
                if (i == numPoints - 1) {
                    lastPoint = point;
                }
            }
            
            arcRenderer.startColor = color;
            arcRenderer.endColor = color;
            arcRenderer.startWidth = _boundaryArcLineWidth;
            arcRenderer.endWidth = _boundaryArcLineWidth;
            
            // Draw arrow head with rotation's color
            DrawBoundaryArrowHead(axis, lastPoint, rotationAngleRad >= 0 ? 1f : -1f, color);
        }

        /// <summary>
        /// Draws an arrow head for a boundary motion arc.
        /// </summary>
        void DrawBoundaryArrowHead(Double3 axis, Double3 endPoint, float direction, Color color) {
            var arrowObj = new GameObject("BoundaryArrowHead");
            arrowObj.transform.SetParent(transform, worldPositionStays: false);
            arrowObj.transform.localPosition = Vector3.zero;
            
            var arrowRenderer = arrowObj.AddComponent<LineRenderer>();
            arrowRenderer.material = _motionArcMaterial;
            arrowRenderer.useWorldSpace = false;
            arrowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            arrowRenderer.receiveShadows = false;
            
            _boundaryArrowObjects.Add(arrowObj);
            _boundaryArrowRenderers.Add(arrowRenderer);
            
            // Calculate tangent direction at the end point
            Double3 radialDir = ProjectOntoSmallCircle(endPoint, axis);
            Double3 tangentDir = Double3.Cross(axis, radialDir).normalized * direction;
            
            // Surface normal at this point
            Double3 surfaceNormal = endPoint.normalized;
            
            // Arrow head geometry (using discreet boundary size)
            float arrowAngleRad = MotionArrowHeadAngle * Mathf.Deg2Rad;
            Double3 arrowBack = -tangentDir * _boundaryArrowHeadLength;
            
            Double3 arrowSide1 = RotateAroundAxis(arrowBack, surfaceNormal, arrowAngleRad);
            Double3 arrowSide2 = RotateAroundAxis(arrowBack, surfaceNormal, -arrowAngleRad);
            
            Vector3 endPointV3 = endPoint.ToVector3();
            Vector3 arrow1 = (endPoint + arrowSide1).ToVector3();
            Vector3 arrow2 = (endPoint + arrowSide2).ToVector3();
            
            arrowRenderer.positionCount = 3;
            arrowRenderer.SetPosition(0, arrow1);
            arrowRenderer.SetPosition(1, endPointV3);
            arrowRenderer.SetPosition(2, arrow2);
            
            arrowRenderer.startColor = color;
            arrowRenderer.endColor = color;
            arrowRenderer.startWidth = _boundaryArcLineWidth;
            arrowRenderer.endWidth = _boundaryArcLineWidth;
        }

        #endregion
        
        #region Cell Motion Arcs

        /// <summary>
        /// Sets up motion arcs from ALL cells in the feature (most discreet mode).
        /// </summary>
        void SetupCellMotionArcs(Double3 axis, double angularVelocity, float sphereRadius, 
                                 Double3 featureCentroid, List<Double3> featurePolygon, int resolution, Color color) {
            // Calculate rotation angle - either fixed or velocity-based
            double rotationAngleDegrees = angularVelocity * MotionPreviewTimeMy;
            double rotationAngleRad = UseFixedArcLength 
                ? (_fixedArcAngleRad * Math.Sign(angularVelocity))
                : (rotationAngleDegrees * Double3.Deg2Rad);
            
            // If no significant rotation, don't draw anything
            if (Math.Abs(rotationAngleRad) < 0.001) return;
            
            Double3 normalizedAxis = axis.normalized;
            
            // Create cell collection from polygon
            var collection = CellCollection.FromPolygon(resolution, featurePolygon);
            if (collection == null || collection.Set.Count == 0) return;
            
            var dual = collection.Dual;
            
            // For each cell in the feature
            foreach (var cellIndex in collection.Set) {
                var cell = dual.GetCell(cellIndex);
                if (cell == null) continue;
                
                Double3 cellCenter = cell.Centre.normalized;
                
                // Draw motion arc from this cell
                DrawCellMotionArc(normalizedAxis, rotationAngleRad, sphereRadius, cellCenter, color);
            }
        }

        /// <summary>
        /// Draws a single motion arc from a cell position (most discreet).
        /// </summary>
        void DrawCellMotionArc(Double3 axis, double rotationAngleRad, float sphereRadius, Double3 startPosition, Color color) {
            // Create new line renderers for this arc
            var arcObj = new GameObject("CellArc");
            arcObj.transform.SetParent(transform, worldPositionStays: false);
            arcObj.transform.localPosition = Vector3.zero;
            
            var arcRenderer = arcObj.AddComponent<LineRenderer>();
            arcRenderer.material = _motionArcMaterial;
            arcRenderer.useWorldSpace = false;
            arcRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            arcRenderer.receiveShadows = false;
            
            _cellArcObjects.Add(arcObj);
            _cellArcRenderers.Add(arcRenderer);
            
            // Calculate small circle parameters for the cell position
            Double3 normalizedPosition = startPosition.normalized;
            double dot = Double3.Dot(normalizedPosition, axis);
            double colatitude = Math.Acos(Math.Clamp(dot, -1.0, 1.0));
            
            double sinColat = Math.Sin(colatitude);
            double cosColat = Math.Cos(colatitude);
            double smallCircleRadius = sphereRadius * sinColat;
            double smallCircleHeight = sphereRadius * cosColat;
            
            // Arc is drawn slightly above the sphere surface
            float motionHeight = _arcHeight * 1.5f;
            float arcSurfaceRadius = (float)(smallCircleRadius * (1.0 + motionHeight / sphereRadius));
            float arcSurfaceHeight = (float)(smallCircleHeight * (1.0 + motionHeight / sphereRadius));
            
            // Project position onto small circle to get starting direction
            Double3 startDirection = ProjectOntoSmallCircle(normalizedPosition, axis);
            Double3 bitangent = Double3.Cross(axis, startDirection).normalized;
            
            // Determine number of segments
            double rotationAngleDegrees = Math.Abs(rotationAngleRad * Double3.Rad2Deg);
            int numSegments = Math.Max(4, (int)(rotationAngleDegrees / 5));  // ~5 degrees per segment
            int numPoints = numSegments + 1;
            arcRenderer.positionCount = numPoints;
            
            // Generate arc points
            Double3 lastPoint = Double3.zero;
            for (int i = 0; i < numPoints; i++) {
                float t = (float)i / numSegments;
                double angle = t * rotationAngleRad;
                
                Double3 pointOnCircle = startDirection * Math.Cos(angle) + bitangent * Math.Sin(angle);
                Double3 point = pointOnCircle * arcSurfaceRadius + axis * arcSurfaceHeight;
                
                arcRenderer.SetPosition(i, point.ToVector3());
                
                if (i == numPoints - 1) {
                    lastPoint = point;
                }
            }
            
            arcRenderer.startColor = color;
            arcRenderer.endColor = color;
            arcRenderer.startWidth = _cellArcLineWidth;
            arcRenderer.endWidth = _cellArcLineWidth;
            
            // Draw arrow head with rotation's color (most discreet)
            DrawCellArrowHead(axis, lastPoint, rotationAngleRad >= 0 ? 1f : -1f, color);
        }

        /// <summary>
        /// Draws an arrow head for a cell motion arc (most discreet).
        /// </summary>
        void DrawCellArrowHead(Double3 axis, Double3 endPoint, float direction, Color color) {
            var arrowObj = new GameObject("CellArrowHead");
            arrowObj.transform.SetParent(transform, worldPositionStays: false);
            arrowObj.transform.localPosition = Vector3.zero;
            
            var arrowRenderer = arrowObj.AddComponent<LineRenderer>();
            arrowRenderer.material = _motionArcMaterial;
            arrowRenderer.useWorldSpace = false;
            arrowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            arrowRenderer.receiveShadows = false;
            
            _cellArrowObjects.Add(arrowObj);
            _cellArrowRenderers.Add(arrowRenderer);
            
            // Calculate tangent direction at the end point
            Double3 radialDir = ProjectOntoSmallCircle(endPoint, axis);
            Double3 tangentDir = Double3.Cross(axis, radialDir).normalized * direction;
            
            // Surface normal at this point
            Double3 surfaceNormal = endPoint.normalized;
            
            // Arrow head geometry (using most discreet cell size)
            float arrowAngleRad = MotionArrowHeadAngle * Mathf.Deg2Rad;
            Double3 arrowBack = -tangentDir * _cellArrowHeadLength;
            
            Double3 arrowSide1 = RotateAroundAxis(arrowBack, surfaceNormal, arrowAngleRad);
            Double3 arrowSide2 = RotateAroundAxis(arrowBack, surfaceNormal, -arrowAngleRad);
            
            Vector3 endPointV3 = endPoint.ToVector3();
            Vector3 arrow1 = (endPoint + arrowSide1).ToVector3();
            Vector3 arrow2 = (endPoint + arrowSide2).ToVector3();
            
            arrowRenderer.positionCount = 3;
            arrowRenderer.SetPosition(0, arrow1);
            arrowRenderer.SetPosition(1, endPointV3);
            arrowRenderer.SetPosition(2, arrow2);
            
            arrowRenderer.startColor = color;
            arrowRenderer.endColor = color;
            arrowRenderer.startWidth = _cellArcLineWidth;
            arrowRenderer.endWidth = _cellArcLineWidth;
        }

        #endregion
        
        #region Centroid Marker

        /// <summary>
        /// Sets up a small circle marker at the feature centroid (for Single mode reference).
        /// </summary>
        void SetupCentroidMarker(Double3 centroid, float sphereRadius, Color color) {
            Double3 normalizedCentroid = centroid.normalized;
            
            // Create marker object
            var markerObj = new GameObject("CentroidMarker");
            markerObj.transform.SetParent(transform, worldPositionStays: false);
            markerObj.transform.localPosition = Vector3.zero;
            
            var markerRenderer = markerObj.AddComponent<LineRenderer>();
            markerRenderer.material = _motionArcMaterial;
            markerRenderer.useWorldSpace = false;
            markerRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            markerRenderer.receiveShadows = false;
            markerRenderer.loop = true;
            
            _centroidMarkerObjects.Add(markerObj);
            _centroidMarkerRenderers.Add(markerRenderer);
            
            // Height above surface (same as motion arc)
            float markerHeight = _arcHeight * 1.5f;
            float surfaceDistance = sphereRadius + markerHeight;
            
            // Calculate perpendicular vectors for the circle plane
            Double3 reference = Math.Abs(normalizedCentroid.y) < 0.9 ? Double3.up : Double3.forward;
            Double3 tangent = Double3.Cross(reference, normalizedCentroid).normalized;
            Double3 bitangent = Double3.Cross(normalizedCentroid, tangent).normalized;
            
            // Generate circle points around the centroid
            int numPoints = CentroidMarkerSegments;
            markerRenderer.positionCount = numPoints;
            
            for (int i = 0; i < numPoints; i++) {
                float t = (float)i / numPoints;
                float angle = t * Mathf.PI * 2f;
                
                // Point on the circle in the tangent plane
                Double3 offset = tangent * Math.Cos(angle) * _centroidMarkerRadius + 
                                 bitangent * Math.Sin(angle) * _centroidMarkerRadius;
                
                // Position on the sphere surface + height
                Double3 point = (normalizedCentroid * surfaceDistance + offset);
                
                markerRenderer.SetPosition(i, point.ToVector3());
            }
            
            markerRenderer.startColor = color;
            markerRenderer.endColor = color;
            markerRenderer.startWidth = _motionArcLineWidth * 0.5f;  // Thinner than motion arc
            markerRenderer.endWidth = _motionArcLineWidth * 0.5f;
        }

        #endregion
        
        #region Composite Rotation

        /// <summary>
        /// Calculates the composite rotation (equivalent axis and angular velocity) from all rotations.
        /// Uses quaternion composition for 1 My then extracts axis-angle.
        /// </summary>
        /// <param name="rotations">List of rotations to compose.</param>
        /// <returns>Tuple of composite axis and angular velocity in deg/My.</returns>
        (Double3 axis, double angularVelocity) CalculateCompositeRotation(List<FeatureKinematics.FeatureRotation> rotations) {
            if (rotations == null || rotations.Count == 0) 
                return (Double3.up, 0.0);
            
            // Compose quaternions for 1 My (so angular velocity = rotation angle for 1 My)
            Quaternion composed = Quaternion.identity;
            foreach (var rotation in rotations) {
                if (Math.Abs(rotation.AngularVelocity) < 0.0001) continue;
                Quaternion q = SphericalRotation.ToQuaternionDegrees(rotation.Axis, rotation.AngularVelocity);
                composed = q * composed;
            }
            
            // Extract axis and angle from composed quaternion
            composed.ToAngleAxis(out float angleDegrees, out Vector3 axis);
            
            // Handle near-identity quaternion (no net rotation)
            if (angleDegrees < 0.001f) return (Double3.up, 0.0);
            
            // Handle angle > 180 (Unity returns angles 0-360, we want shortest path)
            if (angleDegrees > 180f) {
                angleDegrees = 360f - angleDegrees;
                axis = -axis;
            }
            
            return (new Double3(axis.x, axis.y, axis.z).normalized, angleDegrees);
        }

        #endregion

        #region Materials

        /// <summary>
        /// Ensures all materials exist.
        /// </summary>
        void EnsureMaterials() {
            if (_axisMaterial == null) {
                // Use unlit shader for consistent visibility of 3D arrow
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) {
                    shader = Shader.Find("Unlit/Color");
                }
                if (shader == null) {
                    shader = Shader.Find("Standard");
                }
                
                _axisMaterial = new Material(shader);
                _axisMaterial.name = "AxisArrowMaterial";
                _axisMaterial.color = AxisColor;
            }
            
            if (_lineMaterial == null) {
                // Use sprites/default shader for transparent line renderers
                var shader = Shader.Find("Sprites/Default");
                if (shader == null) {
                    shader = Shader.Find("Universal Render Pipeline/Unlit");
                }
                if (shader == null) {
                    shader = Shader.Find("Unlit/Color");
                }
                
                _lineMaterial = new Material(shader);
                _lineMaterial.name = "RotationCircleMaterial";
                
                // Enable transparency
                _lineMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _lineMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _lineMaterial.SetInt("_ZWrite", 0);
                _lineMaterial.renderQueue = 3000;  // Transparent queue
            }
            
            if (_motionArcMaterial == null) {
                // Use sprites/default shader for motion arc (opaque)
                var shader = Shader.Find("Sprites/Default");
                if (shader == null) {
                    shader = Shader.Find("Universal Render Pipeline/Unlit");
                }
                if (shader == null) {
                    shader = Shader.Find("Unlit/Color");
                }
                
                _motionArcMaterial = new Material(shader);
                _motionArcMaterial.name = "MotionArcMaterial";
            }
        }

        #endregion
    }
}
