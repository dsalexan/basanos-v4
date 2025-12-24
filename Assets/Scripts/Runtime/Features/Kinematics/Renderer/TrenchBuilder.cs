using System;
using System.Collections.Generic;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Spherical;
using Basanos.Utilities.Unity;
using Basanos.Utilities.Utilities.Unity;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Renderer {
    /// <summary>
    /// Renders a trench visualization consisting of a great circle arc and two end markers.
    /// All elements are combined into a single mesh for efficiency.
    /// </summary>
    public class TrenchBuilder : MeshBuilder {
        private PlanetProjectionDefinition _projection;
        private TrenchDefinition _trench;

        public void Build(PlanetProjectionDefinition projection, TrenchDefinition trench, Color color) {
            _projection = projection;
            _trench = trench;

            BuildMesh();
            AssignMaterials(color);
        }

        public void BuildMesh() {
            var meshFilter = gameObject.GetComponent<MeshFilter>();
            if (meshFilter == null) meshFilter = gameObject.AddComponent<MeshFilter>();
            
            var mesh = CreateMesh("Trench_Mesh");
            meshFilter.mesh = mesh;
            
            var indices = new MeshIndices {
                Vertices = new List<Vector3>(),
                Triangles = new List<int>(),
                Normals = new List<Vector3>()
            };

            if (_projection.Projection == SphereProjectionType.Orthographic3D) {
                BuildMesh_3D(indices);
            } else {
                BuildMesh_2D(indices);
            }
            
            mesh.Clear();
            mesh.SetVertices(indices.Vertices);
            mesh.SetTriangles(indices.Triangles, 0);
            mesh.SetNormals(indices.Normals);
            mesh.RecalculateBounds();
        }

        private void BuildMesh_3D(MeshIndices indices) {
            // 1. Build the arc
            MeshBuildingUtils.BuildGreatArc(
                indices, 
                _trench.Start.ToVector3(), 
                _trench.End.ToVector3(), 
                _trench.Radius, 
                _trench.LineWidth, 
                _trench.Segments);

            // 2. Build markers at ends
            BuildMarker3D(indices, _trench.Start, _trench.MarkerRadius, _trench.Radius);
            BuildMarker3D(indices, _trench.End, _trench.MarkerRadius, _trench.Radius);
        }

        private void BuildMarker3D(MeshIndices indices, Double3 center, float markerRadius, float sphereRadius) {
            Vector3 centerPos = center.ToVector3().normalized * sphereRadius;
            Vector3 normal = centerPos.normalized;
            
            Vector3 binormal, tangent;
            MeshBuildingUtils.GetPerpendicularVectors(normal, out binormal, out tangent);
            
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

        private void BuildMesh_2D(MeshIndices indices) {
            // 1. Build projected arc
            int arcSegments = _trench.Segments;
            Vector3 startNorm = _trench.Start.ToVector3().normalized;
            Vector3 endNorm = _trench.End.ToVector3().normalized;
            Vector3 axis = Vector3.Cross(startNorm, endNorm);
            
            if (axis.sqrMagnitude < 0.001f) {
                // Degenerate case: simple line
                Vector2 v0 = Mollweide.Project(_trench.Start) * _trench.Radius;
                Vector2 v1 = Mollweide.Project(_trench.End) * _trench.Radius;
                MeshBuildingUtils.BuildGreatArc(indices, v0, v1, 1f, _trench.LineWidth, 1);
            } else {
                axis = axis.normalized;
                float angle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(startNorm, endNorm), -1f, 1f));
                
                for (int i = 0; i < arcSegments; i++) {
                    float t0 = (float)i / arcSegments;
                    float t1 = (float)(i + 1) / arcSegments;
                    
                    Double3 p0 = Rotation.RotateAroundAxis(_trench.Start, axis, angle * t0);
                    Double3 p1 = Rotation.RotateAroundAxis(_trench.Start, axis, angle * t1);
                    
                    Vector2 v0 = Mollweide.Project(p0) * _trench.Radius;
                    Vector2 v1 = Mollweide.Project(p1) * _trench.Radius;
                    
                    MeshBuildingUtils.BuildGreatArc(indices, v0, v1, 1f, _trench.LineWidth, 1);
                }
            }

            // 2. Build markers at ends
            BuildMarker2D(indices, _trench.Start, _trench.MarkerRadius, _trench.Radius);
            BuildMarker2D(indices, _trench.End, _trench.MarkerRadius, _trench.Radius);
        }

        private void BuildMarker2D(MeshIndices indices, Double3 center, float markerRadius, float sphereRadius) {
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
            
            var mat = CreateMaterial("Trench_Material", MaterialUtils.GetUnlitMaterial());
            mat.color = color;
            mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            meshRenderer.sharedMaterial = mat;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.enabled = true;
        }
    }
}
