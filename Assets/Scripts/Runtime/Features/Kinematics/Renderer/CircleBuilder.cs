using System;
using System.Collections.Generic;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Projection;
using Basanos.Utilities.Unity;
using Basanos.Utilities.Utilities.Unity;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Renderer {
    /// <summary>
    /// Renders a small circle/disc marker at a specific point on the sphere.
    /// Used for anchor points and other location markers.
    /// </summary>
    public class CircleBuilder : MeshBuilder {
        /// <summary>
        /// Builds a single circle marker.
        /// </summary>
        public void Build(PlanetProjectionDefinition projection, Double3 center, float markerRadius, Color color) {
            Build(projection, new List<Double3> { center }, markerRadius, color);
        }
        
        /// <summary>
        /// Builds multiple circle markers into a single mesh (batch mode).
        /// </summary>
        public void Build(PlanetProjectionDefinition projection, List<Double3> centers, float markerRadius, Color color) {
            var meshFilter = gameObject.GetComponent<MeshFilter>();
            if (meshFilter == null) meshFilter = gameObject.AddComponent<MeshFilter>();
            
            var mesh = CreateMesh("CircleMarker_Mesh");
            meshFilter.mesh = mesh;
            
            var indices = new MeshIndices {
                Vertices = new List<Vector3>(),
                Triangles = new List<int>(),
                Normals = new List<Vector3>()
            };

            foreach (var center in centers) {
                if (projection.Projection == SphereProjectionType.Orthographic3D) {
                    BuildMesh_3D(indices, center, markerRadius, projection.Radius);
                } else {
                    BuildMesh_2D(indices, center, markerRadius, projection.Radius);
                }
            }
            
            mesh.Clear();
            mesh.SetVertices(indices.Vertices);
            mesh.SetTriangles(indices.Triangles, 0);
            mesh.SetNormals(indices.Normals);
            mesh.RecalculateBounds();

            AssignMaterials(color);
        }

        private void BuildMesh_3D(MeshIndices indices, Double3 center, float markerRadius, float sphereRadius) {
            Vector3 centerPos = center.ToVector3().normalized * sphereRadius;
            Vector3 normal = centerPos.normalized;
            
            // Perpendicular basis
            Vector3 binormal = Vector3.Cross(normal, Vector3.up).normalized;
            if (binormal.sqrMagnitude < 0.001f) binormal = Vector3.Cross(normal, Vector3.right).normalized;
            Vector3 tangent = Vector3.Cross(binormal, normal).normalized;
            
            int segments = 16;
            int baseIdx = indices.Vertices.Count;
            
            // Center point (slight offset to avoid Z-fighting)
            indices.Vertices.Add(centerPos + normal * 0.002f * sphereRadius);
            indices.Normals.Add(normal);
            
            for (int i = 0; i < segments; i++) {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 offset = (binormal * Mathf.Cos(angle) + tangent * Mathf.Sin(angle)) * markerRadius;
                // Project offset onto sphere surface for 3D look
                Vector3 pos = (centerPos + offset).normalized * (sphereRadius * 1.0021f);
                
                indices.Vertices.Add(pos);
                indices.Normals.Add(normal);
                
                int cur = baseIdx + 1 + i;
                int next = baseIdx + 1 + (i + 1) % segments;
                
                // CCW winding
                indices.Triangles.Add(baseIdx);
                indices.Triangles.Add(next);
                indices.Triangles.Add(cur);
            }
        }

        private void BuildMesh_2D(MeshIndices indices, Double3 center, float markerRadius, float sphereRadius) {
            Vector2 proj = Mollweide.Project(center) * sphereRadius;
            Vector3 centerPos = new Vector3(proj.x, proj.y, -0.01f); // Layer slightly above
            
            int segments = 16;
            int baseIdx = indices.Vertices.Count;
            
            indices.Vertices.Add(centerPos);
            indices.Normals.Add(Vector3.back);
            
            for (int i = 0; i < segments; i++) {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 pos = centerPos + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * markerRadius;
                
                indices.Vertices.Add(pos);
                indices.Normals.Add(Vector3.back);
                
                int cur = baseIdx + 1 + i;
                int next = baseIdx + 1 + (i + 1) % segments;
                
                // CCW winding
                indices.Triangles.Add(baseIdx);
                indices.Triangles.Add(next);
                indices.Triangles.Add(cur);
            }
        }

        public void AssignMaterials(Color color) {
            var meshRenderer = gameObject.GetComponent<MeshRenderer>();
            if (meshRenderer == null) meshRenderer = gameObject.AddComponent<MeshRenderer>();
            
            var mat = CreateMaterial("CircleMarker_Material", MaterialUtils.GetUnlitMaterial());
            mat.color = color;
            mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            
            // Enable transparency if alpha < 1
            if (color.a < 1.0f) MaterialUtils.EnableTransparency(mat);
            
            meshRenderer.sharedMaterial = mat;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.enabled = true;
        }
    }
}
