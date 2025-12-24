using System.Collections.Generic;
using UnityEngine;
namespace Basanos.Utilities.Unity {
    public struct MeshIndices {
        public List<Vector3> Vertices;
        public List<int> Triangles;
        public List<Vector3> Normals;
    }
    
    public static class MeshBuildingUtils {
        #region Auxiliar Function
        
        /// <summary>
        /// Gets two perpendicular vectors to the given direction.
        /// </summary>
        public static void GetPerpendicularVectors(Vector3 direction, out Vector3 perp1, out Vector3 perp2) {
            Vector3 reference = Mathf.Abs(Vector3.Dot(direction, Vector3.up)) < 0.9f ? Vector3.up : Vector3.forward;
            perp1 = Vector3.Cross(reference, direction).normalized;
            perp2 = Vector3.Cross(direction, perp1).normalized;
        }
        
        #endregion
        
        #region Primitives
        
        /// <summary>
        /// Builds a cylinder mesh between two points.
        /// </summary>
        public static void BuildCylinder(MeshIndices meshIndices, Vector3 start, Vector3 end, float radius, int segments) {
            Vector3 direction = (end - start).normalized;
            GetPerpendicularVectors(direction, out Vector3 perp1, out Vector3 perp2);
            
            int baseIndex = meshIndices.Vertices.Count;
            
            // Create vertices for both circular ends
            for (int i = 0; i < segments; i++) {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 offset = (perp1 * Mathf.Cos(angle) + perp2 * Mathf.Sin(angle)) * radius;
                Vector3 normal = offset.normalized;
                
                // Start cap vertices
                meshIndices.Vertices.Add(start + offset);
                meshIndices.Normals.Add(normal);
                
                // End cap vertices
                meshIndices.Vertices.Add(end + offset);
                meshIndices.Normals.Add(normal);
            }
            
            // Create triangles for the cylinder sides
            for (int i = 0; i < segments; i++) {
                int current = baseIndex + i * 2;
                int next = baseIndex + ((i + 1) % segments) * 2;
                
                // Two triangles per quad
                meshIndices.Triangles.Add(current);
                meshIndices.Triangles.Add(current + 1);
                meshIndices.Triangles.Add(next);
                
                meshIndices.Triangles.Add(next);
                meshIndices.Triangles.Add(current + 1);
                meshIndices.Triangles.Add(next + 1);
            }
            
            // Add cap at start
            int startCapCenter = meshIndices.Vertices.Count;
            meshIndices.Vertices.Add(start);
            meshIndices.Normals.Add(-direction);
            
            for (int i = 0; i < segments; i++) {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 offset = (perp1 * Mathf.Cos(angle) + perp2 * Mathf.Sin(angle)) * radius;
                meshIndices.Vertices.Add(start + offset);
                meshIndices.Normals.Add(-direction);
            }
            
            for (int i = 0; i < segments; i++) {
                int current = startCapCenter + 1 + i;
                int next = startCapCenter + 1 + ((i + 1) % segments);
                meshIndices.Triangles.Add(startCapCenter);
                meshIndices.Triangles.Add(next);
                meshIndices.Triangles.Add(current);
            }
        }
        
        /// <summary>
        /// Builds a cone mesh between base and tip.
        /// </summary>
        public static void BuildCone(MeshIndices meshIndices, Vector3 baseCenter, Vector3 tip, float radius, int segments) {
            Vector3 direction = (tip - baseCenter).normalized;
            GetPerpendicularVectors(direction, out Vector3 perp1, out Vector3 perp2);
            
            int baseIndex = meshIndices.Vertices.Count;
            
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
                
                meshIndices.Vertices.Add(pos);
                meshIndices.Normals.Add(normal);
            }
            
            // Tip vertex (duplicated for each face for proper normals)
            int tipStartIndex = meshIndices.Vertices.Count;
            for (int i = 0; i < segments; i++) {
                float angle = ((float)i + 0.5f) / segments * Mathf.PI * 2f;
                Vector3 offset = (perp1 * Mathf.Cos(angle) + perp2 * Mathf.Sin(angle));
                Vector3 normal = (offset + direction * normalSlope).normalized;
                
                meshIndices.Vertices.Add(tip);
                meshIndices.Normals.Add(normal);
            }
            
            // Create triangles for cone surface (Current -> Next -> Tip for CCW winding)
            for (int i = 0; i < segments; i++) {
                int current = baseIndex + i;
                int next = baseIndex + ((i + 1) % segments);
                int tipIdx = tipStartIndex + i;
                
                meshIndices.Triangles.Add(current);
                meshIndices.Triangles.Add(next);
                meshIndices.Triangles.Add(tipIdx);
            }
            
            // Add cap at base
            int baseCapCenter = meshIndices.Vertices.Count;
            meshIndices.Vertices.Add(baseCenter);
            meshIndices.Normals.Add(-direction);
            
            for (int i = 0; i < segments; i++) {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 offset = (perp1 * Mathf.Cos(angle) + perp2 * Mathf.Sin(angle)) * radius;
                meshIndices.Vertices.Add(baseCenter + offset);
                meshIndices.Normals.Add(-direction);
            }
            
            for (int i = 0; i < segments; i++) {
                int current = baseCapCenter + 1 + i;
                int next = baseCapCenter + 1 + ((i + 1) % segments);
                meshIndices.Triangles.Add(baseCapCenter);
                meshIndices.Triangles.Add(next);
                meshIndices.Triangles.Add(current);
            }
        }

        /// <summary>
        /// Builds a great arc mesh (flat ribbon) between two points on a sphere surface.
        /// Creates a flat strip following the great circle path, lying on the sphere surface.
        /// </summary>
        public static void BuildGreatArc(MeshIndices meshIndices, Vector3 start, Vector3 end, float radius, float lineWidth, int segments) {
            // Normalize start and end to unit vectors on the sphere
            Vector3 startNormalized = start.normalized;
            Vector3 endNormalized = end.normalized;
            
            // Calculate rotation axis (perpendicular to both start and end)
            Vector3 axis = Vector3.Cross(startNormalized, endNormalized);
            
            // Handle degenerate case (start and end are parallel/antiparallel)
            if (axis.sqrMagnitude < 0.001f) {
                // Points are aligned - create a simple flat strip
                Vector3 direction = (endNormalized * radius - startNormalized * radius).normalized;
                GetPerpendicularVectors(direction, out Vector3 perp1, out Vector3 perp2);
                
                float degenerateHalfWidth = lineWidth * 0.5f;
                int degenerateBaseIndex = meshIndices.Vertices.Count;
                
                Vector3 startPos = startNormalized * radius;
                Vector3 endPos = endNormalized * radius;
                
                // Create vertices for flat strip
                meshIndices.Vertices.Add(startPos + perp1 * degenerateHalfWidth);
                meshIndices.Normals.Add(startNormalized);
                meshIndices.Vertices.Add(startPos - perp1 * degenerateHalfWidth);
                meshIndices.Normals.Add(startNormalized);
                meshIndices.Vertices.Add(endPos + perp1 * degenerateHalfWidth);
                meshIndices.Normals.Add(endNormalized);
                meshIndices.Vertices.Add(endPos - perp1 * degenerateHalfWidth);
                meshIndices.Normals.Add(endNormalized);
                
                // Create two triangles
                meshIndices.Triangles.Add(degenerateBaseIndex);
                meshIndices.Triangles.Add(degenerateBaseIndex + 2);
                meshIndices.Triangles.Add(degenerateBaseIndex + 1);
                meshIndices.Triangles.Add(degenerateBaseIndex + 1);
                meshIndices.Triangles.Add(degenerateBaseIndex + 2);
                meshIndices.Triangles.Add(degenerateBaseIndex + 3);
                
                return;
            }
            
            axis = axis.normalized;
            
            // Calculate angle between start and end
            float angle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(startNormalized, endNormalized), -1f, 1f));
            
            // Number of points along the arc
            int pointCount = segments + 1;
            float halfWidth = lineWidth * 0.5f;
            
            // Store center points, tangents, and width directions for each point
            Vector3[] centerPoints = new Vector3[pointCount];
            Vector3[] tangents = new Vector3[pointCount];
            Vector3[] widthDirs = new Vector3[pointCount];
            
            // Generate center points and directions along the great arc
            for (int i = 0; i < pointCount; i++) {
                float t = (float)i / segments;
                float currentAngle = angle * t;
                
                // Rotate start around axis by currentAngle using Rodrigues rotation formula
                float cosAngle = Mathf.Cos(currentAngle);
                float sinAngle = Mathf.Sin(currentAngle);
                Vector3 rotated = startNormalized * cosAngle + Vector3.Cross(axis, startNormalized) * sinAngle + axis * Vector3.Dot(axis, startNormalized) * (1f - cosAngle);
                
                // Scale by radius to get position on sphere surface
                centerPoints[i] = rotated * radius;
                
                // Calculate tangent direction (perpendicular to both the point and the rotation axis)
                tangents[i] = Vector3.Cross(axis, rotated).normalized;
                
                // Calculate width direction (perpendicular to tangent, in the plane tangent to sphere)
                // Width direction is perpendicular to both the center point (radial) and the tangent
                widthDirs[i] = Vector3.Cross(rotated, tangents[i]).normalized;
            }
            
            int baseIndex = meshIndices.Vertices.Count;
            
            // Create vertices for the flat ribbon (two vertices per point: one on each side)
            for (int i = 0; i < pointCount; i++) {
                // Left side vertex (relative to tangent direction)
                Vector3 leftVertex = centerPoints[i] + widthDirs[i] * halfWidth;
                // Project back onto sphere surface to ensure it lies on the sphere
                leftVertex = leftVertex.normalized * radius;
                meshIndices.Vertices.Add(leftVertex);
                meshIndices.Normals.Add(leftVertex.normalized);
                
                // Right side vertex
                Vector3 rightVertex = centerPoints[i] - widthDirs[i] * halfWidth;
                // Project back onto sphere surface
                rightVertex = rightVertex.normalized * radius;
                meshIndices.Vertices.Add(rightVertex);
                meshIndices.Normals.Add(rightVertex.normalized);
            }
            
            // Create triangles connecting adjacent segments
            for (int i = 0; i < segments; i++) {
                int left0 = baseIndex + i * 2;
                int right0 = baseIndex + i * 2 + 1;
                int left1 = baseIndex + (i + 1) * 2;
                int right1 = baseIndex + (i + 1) * 2 + 1;
                
                // First triangle: left0, right0, left1
                meshIndices.Triangles.Add(left0);
                meshIndices.Triangles.Add(right0);
                meshIndices.Triangles.Add(left1);
                
                // Second triangle: right0, right1, left1
                meshIndices.Triangles.Add(right0);
                meshIndices.Triangles.Add(right1);
                meshIndices.Triangles.Add(left1);
            }
        }

        /// <summary>
        /// Builds a spherical arc mesh (ribbon) starting from anchor, rotating around axis by angle.
        /// This supports both great arcs (axis 90 deg from anchor) and small arcs (arbitrary axis).
        /// </summary>
        public static void BuildArc(MeshIndices meshIndices, Vector3 anchor, Vector3 axis, float angle, float radius, float lineWidth, int segments) {
            Vector3 anchorNorm = anchor.normalized;
            Vector3 axisNorm = axis.normalized;
            
            int pointCount = segments + 1;
            float halfWidth = lineWidth * 0.5f;
            
            int baseIndex = meshIndices.Vertices.Count;
            
            for (int i = 0; i < pointCount; i++) {
                float t = (float)i / segments;
                float currentAngle = angle * t;
                
                // Rotate anchor around axis
                float cosAngle = Mathf.Cos(currentAngle);
                float sinAngle = Mathf.Sin(currentAngle);
                Vector3 rotated = anchorNorm * cosAngle + Vector3.Cross(axisNorm, anchorNorm) * sinAngle + axisNorm * Vector3.Dot(axisNorm, anchorNorm) * (1f - cosAngle);
                
                Vector3 pos = rotated * radius;
                
                // Tangent to motion at this point
                Vector3 tangent = Vector3.Cross(axisNorm, rotated).normalized;
                // If tangent is zero (at pole), width is perpendicular to axis
                if (tangent.sqrMagnitude < 0.001f) tangent = Vector3.Cross(axisNorm, Vector3.up).normalized;
                
                // Direction of ribbon width (perpendicular to point and motion tangent)
                Vector3 widthDir = Vector3.Cross(rotated, tangent).normalized;
                
                // Vertices
                Vector3 vLeft = (pos + widthDir * halfWidth).normalized * radius;
                Vector3 vRight = (pos - widthDir * halfWidth).normalized * radius;
                
                meshIndices.Vertices.Add(vLeft);
                meshIndices.Normals.Add(vLeft.normalized);
                meshIndices.Vertices.Add(vRight);
                meshIndices.Normals.Add(vRight.normalized);
            }
            
            for (int i = 0; i < segments; i++) {
                int left0 = baseIndex + i * 2;
                int right0 = baseIndex + i * 2 + 1;
                int left1 = baseIndex + (i + 1) * 2;
                int right1 = baseIndex + (i + 1) * 2 + 1;
                
                // CCW winding: outer face
                meshIndices.Triangles.Add(left0);
                meshIndices.Triangles.Add(right0);
                meshIndices.Triangles.Add(left1);
                
                meshIndices.Triangles.Add(right0);
                meshIndices.Triangles.Add(right1);
                meshIndices.Triangles.Add(left1);
            }
        }

        /// <summary>
        /// Builds a triangle mesh from three vertices.
        /// </summary>
        public static void BuildTriangle(MeshIndices meshIndices, Vector3 A, Vector3 B, Vector3 C) {
            int baseIndex = meshIndices.Vertices.Count;
            
            // Calculate face normal
            Vector3 edge1 = B - A;
            Vector3 edge2 = C - A;
            Vector3 normal = Vector3.Cross(edge1, edge2).normalized;
            
            // Add vertices
            meshIndices.Vertices.Add(A);
            meshIndices.Normals.Add(normal);
            
            meshIndices.Vertices.Add(B);
            meshIndices.Normals.Add(normal);
            
            meshIndices.Vertices.Add(C);
            meshIndices.Normals.Add(normal);
            
            // Add triangle indices (counter-clockwise winding from outside)
            meshIndices.Triangles.Add(baseIndex);
            meshIndices.Triangles.Add(baseIndex + 2);
            meshIndices.Triangles.Add(baseIndex + 1);
        }
        
        #endregion
        
        #region Line Renderers

        public static void BuildCircle(LineRenderer lineRenderer, Vector3 centre, float radius, float lineWidth, int segments) {
            lineRenderer.useWorldSpace = false;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
            lineRenderer.alignment = LineAlignment.TransformZ;
            lineRenderer.loop = true;
            
            lineRenderer.positionCount = segments;
            for (int i = 0; i < segments; i++) {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * radius;
                lineRenderer.SetPosition(i, centre + offset);
            }
            
            float axisLineWidth = lineWidth;
            lineRenderer.startWidth = axisLineWidth;
            lineRenderer.endWidth = axisLineWidth;
        }

        /// <summary>
        /// Builds a great circle arc (geodesic) between two points on a sphere.
        /// A great arc is the shortest path between two points on a sphere's surface.
        /// </summary>
        public static void BuildGreatArc(LineRenderer lineRenderer, Vector3 start, Vector3 end, float radius, float lineWidth, int segments) {
            // Normalize start and end to unit vectors on the sphere
            Vector3 startNormalized = start.normalized;
            Vector3 endNormalized = end.normalized;
            
            // Calculate rotation axis (perpendicular to both start and end)
            Vector3 axis = Vector3.Cross(startNormalized, endNormalized);
            
            // Handle degenerate case (start and end are parallel/antiparallel)
            if (axis.sqrMagnitude < 0.001f) {
                // Points are aligned - create a simple line
                lineRenderer.useWorldSpace = true;
                lineRenderer.positionCount = 2;
                lineRenderer.SetPosition(0, startNormalized * radius);
                lineRenderer.SetPosition(1, endNormalized * radius);
                lineRenderer.startWidth = lineWidth;
                lineRenderer.endWidth = lineWidth;
                lineRenderer.loop = false;
                return;
            }
            
            axis = axis.normalized;
            
            // Calculate angle between start and end
            float angle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(startNormalized, endNormalized), -1f, 1f));
            
            // Set up LineRenderer
            lineRenderer.useWorldSpace = true;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
            lineRenderer.alignment = LineAlignment.TransformZ;
            lineRenderer.loop = false;
            
            lineRenderer.positionCount = segments + 1;
            
            // Generate points along the great arc using spherical interpolation
            for (int i = 0; i <= segments; i++) {
                float t = (float)i / segments;
                float currentAngle = angle * t;
                
                // Rotate start around axis by currentAngle using Rodrigues rotation formula
                float cosAngle = Mathf.Cos(currentAngle);
                float sinAngle = Mathf.Sin(currentAngle);
                Vector3 rotated = startNormalized * cosAngle + Vector3.Cross(axis, startNormalized) * sinAngle + axis * Vector3.Dot(axis, startNormalized) * (1f - cosAngle);
                
                // Scale by radius and set position
                lineRenderer.SetPosition(i, rotated * radius);
            }
            
            lineRenderer.startWidth = lineWidth;
            lineRenderer.endWidth = lineWidth;
        }

        /// <summary>
        /// Builds a full circle of rotation (trajectory/small circle) on a sphere.
        /// </summary>
        public static void BuildGreatCircle(LineRenderer lineRenderer, Vector3 axis, Vector3 point, float radius, float lineWidth, int segments) {
            lineRenderer.useWorldSpace = true;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
            lineRenderer.loop = true;
            lineRenderer.positionCount = segments;
            
            Vector3 axisNorm = axis.normalized;
            Vector3 centerOnAxis = Vector3.Project(point, axisNorm);
            Vector3 arm = point - centerOnAxis;
            
            if (arm.sqrMagnitude < 0.0001f) {
                lineRenderer.positionCount = 0;
                return;
            }
            
            float circleRadius = arm.magnitude;
            Vector3 b = Vector3.Cross(axisNorm, arm).normalized * circleRadius;
            
            for (int i = 0; i < segments; i++) {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 pos = centerOnAxis + arm * Mathf.Cos(angle) + b * Mathf.Sin(angle);
                // Ensure it sits exactly on the sphere radius if point was slightly off
                lineRenderer.SetPosition(i, pos.normalized * radius);
            }
            
            lineRenderer.startWidth = lineWidth;
            lineRenderer.endWidth = lineWidth;
        }
        
        #endregion
    }
}
