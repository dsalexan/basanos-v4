using System.Collections.Generic;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Projection;
using Basanos.Utilities.Spherical;
using Basanos.Utilities.Unity;
using Basanos.Utilities.Utilities.Unity;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Renderer {
    /// <summary>
    /// Renders a trench visualization consisting of great circle arcs (polyline) and markers at vertices.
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

            if (_trench.Points == null || _trench.Points.Count == 0) {
                mesh.Clear();
                return;
            }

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
            // 1. Build arcs for each segment
            for (int i = 0; i < _trench.Points.Count - 1; i++) {
                MeshBuildingUtils.BuildGreatArc(
                    indices, 
                    _trench.Points[i].ToVector3(), 
                    _trench.Points[i + 1].ToVector3(), 
                    _trench.Radius, 
                    _trench.LineWidth, 
                    _trench.Segments);
            }

            // 2. Build markers at all vertices
            foreach (var point in _trench.Points) {
                BuildMarker3D(indices, point, _trench.MarkerRadius, _trench.Radius);
            }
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
            // Build arcs for each segment
            for (int seg = 0; seg < _trench.Points.Count - 1; seg++) {
                Double3 segStart = _trench.Points[seg];
                Double3 segEnd = _trench.Points[seg + 1];
                
                Vector3 startNorm = segStart.ToVector3().normalized;
                Vector3 endNorm = segEnd.ToVector3().normalized;
                Vector3 axis = Vector3.Cross(startNorm, endNorm);
                
                if (axis.sqrMagnitude < 0.001f) {
                    // Degenerate case: simple line
                    Vector2 v0 = Mollweide.Project(segStart) * _trench.Radius;
                    Vector2 v1 = Mollweide.Project(segEnd) * _trench.Radius;
                    MeshBuildingUtils.BuildGreatArc(indices, v0, v1, 1f, _trench.LineWidth, 1);
                } else {
                    axis = axis.normalized;
                    float angle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(startNorm, endNorm), -1f, 1f));
                    
                    for (int i = 0; i < _trench.Segments; i++) {
                        float t0 = (float)i / _trench.Segments;
                        float t1 = (float)(i + 1) / _trench.Segments;
                        
                        Double3 p0 = Rotation.RotateAroundAxis(segStart, axis, angle * t0);
                        Double3 p1 = Rotation.RotateAroundAxis(segStart, axis, angle * t1);
                        
                        Vector2 v0 = Mollweide.Project(p0) * _trench.Radius;
                        Vector2 v1 = Mollweide.Project(p1) * _trench.Radius;
                        
                        MeshBuildingUtils.BuildGreatArc(indices, v0, v1, 1f, _trench.LineWidth, 1);
                    }
                }
            }

            // Build markers at all vertices
            foreach (var point in _trench.Points) {
                BuildMarker2D(indices, point, _trench.MarkerRadius, _trench.Radius);
            }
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
