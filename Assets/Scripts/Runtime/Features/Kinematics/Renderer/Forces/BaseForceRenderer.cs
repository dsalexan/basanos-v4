using System;
using System.Collections.Generic;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Renderer.Forces {
    #region Scaled Values
    
    /// <summary>
    /// Struct containing all computed scaled values based on planet radius.
    /// </summary>
    public struct ForceRendererScaledValues {
        public float ShaftRadius;
        public float ConeRadius;
        public float ConeLength;
        public float ArcLineWidth;
        public float ArcHeight;
        public float MotionArcLineWidth;
        public float MotionArrowHeadLength;
        public float BoundaryArcLineWidth;
        public float BoundaryArrowHeadLength;
        public float CellArcLineWidth;
        public float CellArrowHeadLength;
        public float ComponentArcLineWidth;
        public float ComponentArrowHeadLength;
        public float CentroidMarkerRadius;
        public double FixedArcAngleRad;
    }
    
    #endregion
    
    #region Force Renderer Settings
    
    /// <summary>
    /// Configuration settings for force rendering, shared across renderers.
    /// </summary>
    [Serializable]
    public class ForceRendererSettings {
        [Header("3D Axis Arrow Settings (as fraction of planet radius)")]
        public Color AxisColor = new Color(1f, 0.85f, 0f, 1f);
        [Tooltip("Shaft radius as fraction of planet radius")]
        public float ShaftRadiusRatio = 0.015f;
        [Tooltip("Cone radius as fraction of planet radius")]
        public float ConeRadiusRatio = 0.04f;
        [Tooltip("Cone length as fraction of planet radius")]
        public float ConeLengthRatio = 0.12f;
        public int ArrowSegments = 16;

        [Header("Rotation Circle Settings (as fraction of planet radius)")]
        public Color ArcColor = new Color(0f, 0.8f, 1f, 1f);
        [Range(0f, 1f)]
        [Tooltip("Transparency of the rotation circle (0 = invisible, 1 = opaque)")]
        public float ArcAlpha = 0.5f;
        [Tooltip("Arc line width as fraction of planet radius")]
        public float ArcLineWidthRatio = 0.0075f;
        public int ArcSegments = 64;
        [Tooltip("Height above sphere surface as fraction of planet radius")]
        public float ArcHeightRatio = 0.001f;

        [Header("Motion Preview Settings")]
        public Color MotionArcColor = new Color(0f, 1f, 0.5f, 1f);
        [Tooltip("Standard timespan for motion preview in millions of years")]
        public float MotionPreviewTimeMy = 10f;
        [Tooltip("Motion arc line width as fraction of planet radius")]
        public float MotionArcLineWidthRatio = 0.0075f;
        [Tooltip("Motion arrow head length as fraction of planet radius")]
        public float MotionArrowHeadLengthRatio = 0.05f;
        public float MotionArrowHeadAngle = 30f;
        
        [Header("Boundary Mode Settings")]
        [Tooltip("Line width multiplier for boundary arcs (relative to single arc)")]
        public float BoundaryLineWidthMultiplier = 0.5f;
        [Tooltip("Arrow head length multiplier for boundary arcs (relative to single arc)")]
        public float BoundaryArrowHeadMultiplier = 0.5f;
        
        [Header("Cell Mode Settings")]
        [Tooltip("Line width multiplier for cell arcs (relative to single arc)")]
        public float CellLineWidthMultiplier = 0.3f;
        [Tooltip("Arrow head length multiplier for cell arcs (relative to single arc)")]
        public float CellArrowHeadMultiplier = 0.3f;
        
        [Header("Components Mode Settings")]
        [Tooltip("Line width multiplier for component arcs (relative to single arc)")]
        public float ComponentLineWidthMultiplier = 0.25f;
        [Tooltip("Arrow head length multiplier for component arcs (relative to single arc)")]
        public float ComponentArrowHeadMultiplier = 0.25f;
        
        [Header("Centroid Marker Settings")]
        [Tooltip("Radius of centroid marker circle as fraction of planet radius")]
        public float CentroidMarkerRadiusRatio = 0.02f;
        public int CentroidMarkerSegments = 24;
    }
    
    #endregion
    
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
        Cell,
        /// <summary>One arrow per cell edge showing velocity component perpendicular to that edge.</summary>
        Components
    }
    
    #endregion
    
    #region Marker Type
    
    /// <summary>
    /// Type of marker to display for a force.
    /// </summary>
    public enum MarkerType {
        /// <summary>No marker.</summary>
        None,
        /// <summary>Diamond-shaped anchor marker (PointTraction).</summary>
        Diamond,
        /// <summary>Circle marker at north pole only.</summary>
        Circle,
        /// <summary>Circle markers at both north and south poles (Rotational).</summary>
        CirclePair
    }
    
    #endregion
    
    #region Force Render Data
    
    /// <summary>
    /// Normalized data structure for rendering a single force visualization.
    /// Used by ForceRenderingCore to render axis, rotation circle, and motion arcs.
    /// </summary>
    public struct ForceRenderData {
        /// <summary>Rotation axis direction (normalized).</summary>
        public Double3 Axis;
        /// <summary>Angular velocity in degrees per million years.</summary>
        public double AngularVelocity;
        /// <summary>Color for all visualization elements.</summary>
        public Color Color;
        /// <summary>Opacity multiplier (0-1) for layered forces.</summary>
        public float OpacityMultiplier;
        /// <summary>Index for naming rendered objects.</summary>
        public int Index;
        /// <summary>Optional position for a marker (e.g., anchor point).</summary>
        public Double3? MarkerPosition;
        /// <summary>Type of marker to render.</summary>
        public MarkerType MarkerType;
        /// <summary>Whether this force is visible.</summary>
        public bool IsVisible;
    }
    
    #endregion
    
    #region BaseForceRenderer
    
    /// <summary>
    /// Static utility class providing shared functionality for force renderers.
    /// Includes mesh building, material creation, and scaled value computation.
    /// </summary>
    public static class BaseForceRenderer {
        #region Cached Materials
        
        private static Material _axisMaterial;
        private static Material _lineMaterial;
        private static Material _motionArcMaterial;
        
        #endregion
        
        #region Scaled Values
        
        /// <summary>
        /// Computes all scaled values based on the planet radius and settings.
        /// </summary>
        /// <param name="sphereRadius">The radius of the planet sphere.</param>
        /// <param name="settings">The renderer settings.</param>
        /// <param name="resolution">Optional mesh resolution for fixed arc length calculation.</param>
        /// <returns>Struct containing all computed scaled values.</returns>
        public static ForceRendererScaledValues ComputeScaledValues(float sphereRadius, ForceRendererSettings settings, int resolution = 0) {
            var values = new ForceRendererScaledValues {
                ShaftRadius = settings.ShaftRadiusRatio * sphereRadius,
                ConeRadius = settings.ConeRadiusRatio * sphereRadius,
                ConeLength = settings.ConeLengthRatio * sphereRadius,
                ArcLineWidth = settings.ArcLineWidthRatio * sphereRadius,
                ArcHeight = settings.ArcHeightRatio * sphereRadius,
                MotionArcLineWidth = settings.MotionArcLineWidthRatio * sphereRadius,
                MotionArrowHeadLength = settings.MotionArrowHeadLengthRatio * sphereRadius,
                CentroidMarkerRadius = settings.CentroidMarkerRadiusRatio * sphereRadius
            };
            
            values.BoundaryArcLineWidth = values.MotionArcLineWidth * settings.BoundaryLineWidthMultiplier;
            values.BoundaryArrowHeadLength = values.MotionArrowHeadLength * settings.BoundaryArrowHeadMultiplier;
            values.CellArcLineWidth = values.MotionArcLineWidth * settings.CellLineWidthMultiplier;
            values.CellArrowHeadLength = values.MotionArrowHeadLength * settings.CellArrowHeadMultiplier;
            values.ComponentArcLineWidth = values.MotionArcLineWidth * settings.ComponentLineWidthMultiplier;
            values.ComponentArrowHeadLength = values.MotionArrowHeadLength * settings.ComponentArrowHeadMultiplier;
            
            // Fixed arc length: approximately one cell diameter
            if (resolution > 0) {
                values.FixedArcAngleRad = 1.051 / Math.Max(1, (1 << resolution));
            } else {
                values.FixedArcAngleRad = 0.1; // Default ~5.7 degrees
            }
            
            return values;
        }
        
        #endregion
        
        #region Materials
        
        /// <summary>
        /// Gets or creates the axis material (unlit, opaque).
        /// </summary>
        public static Material GetAxisMaterial(Color? color = null) {
            if (_axisMaterial == null) {
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Unlit/Color");
                if (shader == null) shader = Shader.Find("Standard");
                
                _axisMaterial = new Material(shader);
                _axisMaterial.name = "ForceRenderer_AxisMaterial";
            }
            
            if (color.HasValue) {
                _axisMaterial.color = color.Value;
            }
            
            return _axisMaterial;
        }
        
        /// <summary>
        /// Creates a new axis material instance with the specified color.
        /// </summary>
        public static Material CreateAxisMaterial(Color color) {
            var baseMaterial = GetAxisMaterial();
            var material = new Material(baseMaterial);
            material.color = color;
            return material;
        }
        
        /// <summary>
        /// Gets or creates the line material (transparent).
        /// </summary>
        public static Material GetLineMaterial() {
            if (_lineMaterial == null) {
                var shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Unlit/Color");
                
                _lineMaterial = new Material(shader);
                _lineMaterial.name = "ForceRenderer_LineMaterial";
                
                // Enable transparency
                _lineMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _lineMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _lineMaterial.SetInt("_ZWrite", 0);
                _lineMaterial.renderQueue = 3000;
            }
            
            return _lineMaterial;
        }
        
        /// <summary>
        /// Gets or creates the motion arc material.
        /// </summary>
        public static Material GetMotionArcMaterial() {
            if (_motionArcMaterial == null) {
                var shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Unlit/Color");
                
                _motionArcMaterial = new Material(shader);
                _motionArcMaterial.name = "ForceRenderer_MotionArcMaterial";
            }
            
            return _motionArcMaterial;
        }
        
        /// <summary>
        /// Cleans up cached materials.
        /// </summary>
        public static void CleanupMaterials() {
            if (_axisMaterial != null) {
                UnityEngine.Object.DestroyImmediate(_axisMaterial);
                _axisMaterial = null;
            }
            if (_lineMaterial != null) {
                UnityEngine.Object.DestroyImmediate(_lineMaterial);
                _lineMaterial = null;
            }
            if (_motionArcMaterial != null) {
                UnityEngine.Object.DestroyImmediate(_motionArcMaterial);
                _motionArcMaterial = null;
            }
        }
        
        #endregion
        
        #region Vector Utilities
        
        /// <summary>
        /// Gets two perpendicular vectors to the given direction.
        /// </summary>
        public static void GetPerpendicularVectors(Vector3 direction, out Vector3 perp1, out Vector3 perp2) {
            Vector3 reference = Mathf.Abs(Vector3.Dot(direction, Vector3.up)) < 0.9f ? Vector3.up : Vector3.forward;
            perp1 = Vector3.Cross(reference, direction).normalized;
            perp2 = Vector3.Cross(direction, perp1).normalized;
        }
        
        #endregion
        
        #region Mesh Building
        
        /// <summary>
        /// Builds a complete arrow mesh with cylinder shaft and cone head.
        /// </summary>
        /// <param name="mesh">The mesh to populate.</param>
        /// <param name="start">Start position of the arrow.</param>
        /// <param name="end">End position (tip) of the arrow.</param>
        /// <param name="shaftRadius">Radius of the cylinder shaft.</param>
        /// <param name="coneRadius">Radius of the cone base.</param>
        /// <param name="coneLength">Length of the cone.</param>
        /// <param name="segments">Number of segments for smoothness.</param>
        public static void BuildArrowMesh(Mesh mesh, Vector3 start, Vector3 end, 
                                         float shaftRadius, float coneRadius, float coneLength, int segments) {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var normals = new List<Vector3>();
            
            Vector3 direction = (end - start).normalized;
            float totalLength = Vector3.Distance(start, end);
            float shaftLength = totalLength - coneLength;
            
            // Build shaft (cylinder)
            Vector3 shaftEnd = start + direction * shaftLength;
            BuildCylinder(vertices, triangles, normals, start, shaftEnd, shaftRadius, segments);
            
            // Build cone head
            BuildCone(vertices, triangles, normals, shaftEnd, end, coneRadius, segments);
            
            // Apply to mesh
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetNormals(normals);
            mesh.RecalculateBounds();
        }
        
        /// <summary>
        /// Builds a cylinder mesh between two points.
        /// </summary>
        public static void BuildCylinder(List<Vector3> vertices, List<int> triangles, List<Vector3> normals, 
                                        Vector3 start, Vector3 end, float radius, int segments) {
            Vector3 direction = (end - start).normalized;
            GetPerpendicularVectors(direction, out Vector3 perp1, out Vector3 perp2);
            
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
        public static void BuildCone(List<Vector3> vertices, List<int> triangles, List<Vector3> normals,
                                    Vector3 baseCenter, Vector3 tip, float radius, int segments) {
            Vector3 direction = (tip - baseCenter).normalized;
            GetPerpendicularVectors(direction, out Vector3 perp1, out Vector3 perp2);
            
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
        
        /// <summary>
        /// Builds a small diamond/quad marker mesh at a position.
        /// </summary>
        /// <param name="mesh">The mesh to populate.</param>
        /// <param name="position">World position for the marker.</param>
        /// <param name="normal">Normal direction (up from surface).</param>
        /// <param name="size">Size of the marker.</param>
        public static void BuildMarkerMesh(Mesh mesh, Vector3 position, Vector3 normal, float size) {
            Vector3 up = normal.normalized;
            Vector3 perp1 = Math.Abs(up.y) < 0.9f 
                ? Vector3.Cross(up, Vector3.up).normalized 
                : Vector3.Cross(up, Vector3.right).normalized;
            Vector3 perp2 = Vector3.Cross(up, perp1).normalized;
            
            float halfSize = size * 0.5f;
            Vector3 v1 = position + (perp1 * halfSize + perp2 * halfSize);
            Vector3 v2 = position + (perp1 * halfSize - perp2 * halfSize);
            Vector3 v3 = position + (-perp1 * halfSize - perp2 * halfSize);
            Vector3 v4 = position + (-perp1 * halfSize + perp2 * halfSize);
            
            mesh.Clear();
            mesh.vertices = new Vector3[] { v1, v2, v3, v4 };
            mesh.triangles = new int[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 };  // Double-sided
            mesh.RecalculateNormals();
        }
        
        #endregion
        
        #region LineRenderer Setup
        
        /// <summary>
        /// Configures a LineRenderer with common settings.
        /// </summary>
        public static void ConfigureLineRenderer(LineRenderer renderer, Material material, Color color, 
                                                 float width, bool useWorldSpace = false) {
            renderer.material = material;
            renderer.useWorldSpace = useWorldSpace;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.startColor = color;
            renderer.endColor = color;
            renderer.startWidth = width;
            renderer.endWidth = width;
        }
        
        /// <summary>
        /// Creates a circle of points for a LineRenderer.
        /// </summary>
        /// <param name="center">Center of the circle.</param>
        /// <param name="normal">Normal axis of the circle plane.</param>
        /// <param name="radius">Radius of the circle.</param>
        /// <param name="segments">Number of segments.</param>
        /// <returns>Array of positions for the circle.</returns>
        public static Vector3[] CreateCirclePoints(Vector3 center, Vector3 normal, float radius, int segments) {
            GetPerpendicularVectors(normal.normalized, out Vector3 perp1, out Vector3 perp2);
            
            var points = new Vector3[segments + 1];
            for (int i = 0; i <= segments; i++) {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 offset = (perp1 * Mathf.Cos(angle) + perp2 * Mathf.Sin(angle)) * radius;
                points[i] = center + offset;
            }
            
            return points;
        }
        
        #endregion
        
        #region GameObject Helpers
        
        /// <summary>
        /// Creates a child GameObject with optional components.
        /// </summary>
        public static GameObject CreateChildObject(Transform parent, string name) {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, worldPositionStays: false);
            obj.transform.localPosition = Vector3.zero;
            obj.transform.localRotation = Quaternion.identity;
            obj.transform.localScale = Vector3.one;
            return obj;
        }
        
        /// <summary>
        /// Destroys all objects in a list and clears the list.
        /// </summary>
        public static void DestroyAndClear<T>(List<T> list) where T : UnityEngine.Object {
            foreach (var item in list) {
                if (item != null) {
                    UnityEngine.Object.DestroyImmediate(item);
                }
            }
            list.Clear();
        }
        
        /// <summary>
        /// Destroys all GameObjects in a list and clears the list.
        /// </summary>
        public static void DestroyGameObjectsAndClear(List<GameObject> list) {
            foreach (var obj in list) {
                if (obj != null) {
                    UnityEngine.Object.DestroyImmediate(obj);
                }
            }
            list.Clear();
        }
        
        #endregion
        
        #region Projection Utilities
        
        /// <summary>
        /// Default Z offset for 2D projected elements to render in front of the planet mesh.
        /// </summary>
        public const float DefaultProjectionZOffset = -0.00125f;
        
        /// <summary>
        /// Checks if the current planet visualization mode is Mollweide projection.
        /// </summary>
        /// <returns>True if Mollweide projection is active, false otherwise.</returns>
        public static bool IsMollweideProjection() {
            return Planet.PlanetSettings.GetInstance().GetGridMode() == Planet.PlanetMeshSettings.GridMode.Mollweide;
        }
        
        /// <summary>
        /// Gets the current planet radius from PlanetSettings.
        /// </summary>
        /// <returns>The planet radius.</returns>
        public static float GetPlanetRadius() {
            return Planet.PlanetSettings.GetInstance().GetRadius();
        }
        
        /// <summary>
        /// Gets the central meridian offset in degrees from PlanetSettings.
        /// </summary>
        /// <returns>The central meridian offset in degrees.</returns>
        public static double GetCentralMeridianOffsetDegrees() {
            return Planet.PlanetSettings.GetInstance().GetCentralMeridianOffset();
        }
        
        /// <summary>
        /// Projects a 3D position to 2D Mollweide coordinates.
        /// </summary>
        /// <param name="position">The 3D position on the sphere (will be normalized).</param>
        /// <param name="radius">The scale factor (planet radius).</param>
        /// <param name="zOffset">Z offset for rendering order (negative = in front).</param>
        /// <returns>The projected 2D position as Vector3 with z = zOffset, or Vector3.zero if invalid.</returns>
        public static Vector3 ProjectPosition(Double3 position, float radius, float zOffset = DefaultProjectionZOffset) {
            // Validate input - avoid NaN from normalizing zero vectors
            if (position.sqrMagnitude < Double3.kEpsilon) {
                return new Vector3(0, 0, zOffset);
            }
            
            var normalized = position.normalized;
            var projected = Mollweide.Project(normalized, new ProjectionOptions {
                CentralMeridianOffset = GetCentralMeridianOffsetDegrees() * Double3.Deg2Rad
            });
            
            // Validate output - check for NaN/Infinity
            float x = (float)(projected.x * radius);
            float y = (float)(projected.y * radius);
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(y) || float.IsInfinity(y)) {
                return new Vector3(0, 0, zOffset);
            }
            
            return new Vector3(x, y, zOffset);
        }
        
        /// <summary>
        /// Projects an array of 3D positions to 2D Mollweide coordinates.
        /// </summary>
        /// <param name="positions">The 3D positions on the sphere.</param>
        /// <param name="radius">The scale factor (planet radius).</param>
        /// <param name="zOffset">Z offset for rendering order (negative = in front).</param>
        /// <returns>Array of projected 2D positions as Vector3 with z = zOffset.</returns>
        public static Vector3[] ProjectPositions(Double3[] positions, float radius, float zOffset = DefaultProjectionZOffset) {
            var result = new Vector3[positions.Length];
            double centralMeridianRad = GetCentralMeridianOffsetDegrees() * Double3.Deg2Rad;
            var options = new ProjectionOptions { CentralMeridianOffset = centralMeridianRad };
            
            for (int i = 0; i < positions.Length; i++) {
                var pos = positions[i];
                
                // Validate input
                if (pos.sqrMagnitude < Double3.kEpsilon) {
                    result[i] = new Vector3(0, 0, zOffset);
                    continue;
                }
                
                var projected = Mollweide.Project(pos.normalized, options);
                float x = (float)(projected.x * radius);
                float y = (float)(projected.y * radius);
                
                // Validate output
                if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(y) || float.IsInfinity(y)) {
                    result[i] = new Vector3(0, 0, zOffset);
                    continue;
                }
                
                result[i] = new Vector3(x, y, zOffset);
            }
            
            return result;
        }
        
        /// <summary>
        /// Gets a position in either 3D sphere space or 2D projected space depending on projection mode.
        /// </summary>
        /// <param name="spherePosition">The 3D position on the sphere.</param>
        /// <param name="radius">The planet radius.</param>
        /// <param name="isMollweide">Whether Mollweide projection is active.</param>
        /// <param name="zOffset">Z offset for 2D projection (negative = in front).</param>
        /// <returns>The position in the appropriate coordinate space.</returns>
        public static Vector3 GetPosition(Double3 spherePosition, float radius, bool isMollweide, float zOffset = DefaultProjectionZOffset) {
            if (isMollweide) {
                return ProjectPosition(spherePosition, radius, zOffset);
            }
            return spherePosition.ToVector3();
        }
        
        /// <summary>
        /// Safely normalizes a 2D direction vector. Returns fallback if the vector is too small.
        /// </summary>
        /// <param name="from">Start position.</param>
        /// <param name="to">End position.</param>
        /// <param name="fallback">Fallback direction if normalization fails.</param>
        /// <returns>Normalized direction or fallback.</returns>
        public static Vector3 SafeDirection2D(Vector3 from, Vector3 to, Vector3 fallback) {
            Vector3 diff = to - from;
            float sqrMag = diff.x * diff.x + diff.y * diff.y;
            if (sqrMag < 0.0001f) {
                return fallback;
            }
            float mag = Mathf.Sqrt(sqrMag);
            return new Vector3(diff.x / mag, diff.y / mag, 0);
        }
        
        #endregion
    }
    
    #endregion
}
