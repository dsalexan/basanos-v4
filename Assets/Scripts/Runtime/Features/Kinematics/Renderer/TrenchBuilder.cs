using System.Collections.Generic;
using Basanos.Runtime.Visualization;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Unity;
using Basanos.Utilities.Utilities.Unity;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Renderer {
    /// <summary>
    /// Renders a trench visualization consisting of line ribbons and vertex markers.
    /// All elements are combined into a single mesh for efficiency.
    /// </summary>
    public class TrenchBuilder : MeshBuilder {
        private VisualizationContext _visualizationContext;
        private TrenchDefinition _trench;

        public void Build(VisualizationContext visualizationContext, TrenchDefinition trench, Color color) {
            _visualizationContext = visualizationContext;
            _trench = trench;

            BuildMesh();
            AssignMaterials(color);
        }

        public void BuildMesh() {
            transform.localPosition = Vector3.zero;

            var meshFilter = gameObject.GetComponent<MeshFilter>() ?? gameObject.AddComponent<MeshFilter>();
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

            if (_visualizationContext.IsSphere) {
                BuildMesh3D(indices);
            } else {
                BuildMesh2D(indices);
            }

            mesh.Clear();
            mesh.SetVertices(indices.Vertices);
            mesh.SetTriangles(indices.Triangles, 0);
            mesh.SetNormals(indices.Normals);
            mesh.RecalculateBounds();
        }

        private void BuildMesh3D(MeshIndices indices) {
            for (int i = 0; i < _trench.Points.Count - 1; i++) {
                MeshBuildingUtils.BuildGreatArc(
                    indices,
                    _trench.Points[i].ToVector3(),
                    _trench.Points[i + 1].ToVector3(),
                    _trench.Radius,
                    _trench.LineWidth,
                    _trench.Segments);
            }

            foreach (Double3 point in _trench.Points) {
                BuildMarker3D(indices, point, _trench.MarkerRadius, _trench.Radius);
            }
        }

        private void BuildMesh2D(MeshIndices indices) {
            for (int seg = 0; seg < _trench.Points.Count - 1; seg++) {
                Vector3 start = VisualizationService.ProjectDirectionToWorld(
                    _visualizationContext,
                    _trench.Points[seg],
                    VisualizationLayer.Analysis);
                Vector3 end = VisualizationService.ProjectDirectionToWorld(
                    _visualizationContext,
                    _trench.Points[seg + 1],
                    VisualizationLayer.Analysis);
                BuildFlatRibbon2D(indices, start, end, _trench.LineWidth);
            }

            foreach (Double3 point in _trench.Points) {
                BuildMarker2D(indices, point, _trench.MarkerRadius);
            }
        }

        private static void BuildMarker3D(MeshIndices indices, Double3 center, float markerRadius, float sphereRadius) {
            Vector3 centerPos = center.ToVector3().normalized * sphereRadius;
            Vector3 normal = centerPos.normalized;

            MeshBuildingUtils.GetPerpendicularVectors(normal, out Vector3 binormal, out Vector3 tangent);

            int segments = 16;
            int baseIdx = indices.Vertices.Count;

            indices.Vertices.Add(centerPos + normal * (0.002f * sphereRadius));
            indices.Normals.Add(normal);

            for (int i = 0; i < segments; i++) {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 offset = (binormal * Mathf.Cos(angle) + tangent * Mathf.Sin(angle)) * markerRadius;
                Vector3 pos = (centerPos + offset).normalized * (sphereRadius * 1.0021f);

                indices.Vertices.Add(pos);
                indices.Normals.Add(normal);

                int cur = baseIdx + 1 + i;
                int next = baseIdx + 1 + ((i + 1) % segments);

                indices.Triangles.Add(baseIdx);
                indices.Triangles.Add(next);
                indices.Triangles.Add(cur);
            }
        }

        private void BuildMarker2D(MeshIndices indices, Double3 center, float markerRadius) {
            Vector3 centerPos = VisualizationService.ProjectDirectionToWorld(
                _visualizationContext,
                center,
                VisualizationLayer.Analysis);

            int segments = 16;
            int baseIdx = indices.Vertices.Count;

            indices.Vertices.Add(centerPos);
            indices.Normals.Add(Vector3.back);

            for (int i = 0; i < segments; i++) {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 pos = centerPos + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * markerRadius;

                indices.Vertices.Add(pos);
                indices.Normals.Add(Vector3.back);

                int cur = baseIdx + 1 + i;
                int next = baseIdx + 1 + ((i + 1) % segments);

                indices.Triangles.Add(baseIdx);
                indices.Triangles.Add(next);
                indices.Triangles.Add(cur);
            }
        }

        private static void BuildFlatRibbon2D(MeshIndices indices, Vector3 start, Vector3 end, float lineWidth) {
            Vector3 delta = end - start;
            if (delta.sqrMagnitude <= Mathf.Epsilon) {
                return;
            }

            Vector3 direction = delta.normalized;
            Vector3 perpendicular = new(-direction.y, direction.x, 0f);
            Vector3 offset = perpendicular * (lineWidth * 0.5f);
            Vector3 normal = Vector3.back;
            int baseIndex = indices.Vertices.Count;

            indices.Vertices.Add(start + offset);
            indices.Vertices.Add(start - offset);
            indices.Vertices.Add(end + offset);
            indices.Vertices.Add(end - offset);
            indices.Normals.Add(normal);
            indices.Normals.Add(normal);
            indices.Normals.Add(normal);
            indices.Normals.Add(normal);
            indices.Triangles.Add(baseIndex);
            indices.Triangles.Add(baseIndex + 2);
            indices.Triangles.Add(baseIndex + 1);
            indices.Triangles.Add(baseIndex + 1);
            indices.Triangles.Add(baseIndex + 2);
            indices.Triangles.Add(baseIndex + 3);
        }

        public void AssignMaterials(Color color) {
            var meshRenderer = gameObject.GetComponent<MeshRenderer>() ?? gameObject.AddComponent<MeshRenderer>();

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
