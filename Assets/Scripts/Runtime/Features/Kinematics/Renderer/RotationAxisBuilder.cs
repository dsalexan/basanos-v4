using System.Collections.Generic;
using Basanos.Runtime.Features.Kinematics.Renderer.Drivers;
using Basanos.Runtime.Visualization;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Unity;
using Basanos.Utilities.Utilities.Unity;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Renderer {
    public class RotationAxisBuilder : MeshBuilder {
        private VisualizationContext _visualizationContext;
        private AxisDefinition _axisDefinition;

        private GameObject _2dOuterCircle;
        private GameObject _2dInnerCircle;

        public void Build(VisualizationContext visualizationContext, AxisDefinition axisDefinition, float lineWidth, Color color) {
            _visualizationContext = visualizationContext;
            _axisDefinition = axisDefinition;

            BuildMesh(lineWidth);
            AssignMaterials(color);
        }

        public void BuildMesh(float lineWidth) {
            if (_visualizationContext.IsSphere) {
                transform.localPosition = Vector3.zero;
                BuildMesh3DArrow();
                return;
            }

            transform.localPosition = new Vector3(
                0f,
                0f,
                VisualizationService.GetLayerMapDepth(_visualizationContext, VisualizationLayer.Analysis));

            var meshFilter = gameObject.GetComponent<MeshFilter>();
            if (meshFilter?.mesh != null) {
                Object.DestroyImmediate(meshFilter.mesh);
            }

            Vector2 projected = VisualizationService.ProjectDirectionToMap(_visualizationContext, _axisDefinition.Axis)
                * _visualizationContext.SphereRadius;

            BuildMesh2DOuterCircle(projected, lineWidth);
            BuildMesh2DInnerCircle(projected, lineWidth);
        }

        public void AssignMaterials(Color color) {
            if (_visualizationContext.IsSphere) {
                if (_2dOuterCircle) _2dOuterCircle.SetActive(false);
                if (_2dInnerCircle) _2dInnerCircle.SetActive(false);

                var meshRenderer = gameObject.GetComponent<MeshRenderer>() ?? gameObject.AddComponent<MeshRenderer>();
                meshRenderer.enabled = true;
                var mat = CreateMaterial("RotationAxis_3D_Arrow_Material", MaterialUtils.GetUnlitMaterial());
                mat.color = color;
                meshRenderer.sharedMaterial = mat;
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
                return;
            }

            var renderer = gameObject.GetComponent<MeshRenderer>();
            if (renderer) {
                renderer.enabled = false;
            }

            if (_2dOuterCircle) {
                var outerRenderer = _2dOuterCircle.GetComponent<LineRenderer>();
                if (outerRenderer) {
                    var mat = CreateMaterial("RotationAxis_2D_Outer_Material", MaterialUtils.GetSpriteMaterial());
                    mat.color = color;
                    outerRenderer.sharedMaterial = mat;
                }
            }

            if (_2dInnerCircle) {
                var innerRenderer = _2dInnerCircle.GetComponent<LineRenderer>();
                if (innerRenderer) {
                    var mat = CreateMaterial("RotationAxis_2D_Inner_Material", MaterialUtils.GetSpriteMaterial());
                    mat.color = color;
                    innerRenderer.sharedMaterial = mat;
                }
            }
        }

        private void BuildMesh3DArrow() {
            var mesh = CreateMesh("RotationAxis_3D_Arrow_Mesh");

            var meshFilter = gameObject.GetComponent<MeshFilter>() ?? gameObject.AddComponent<MeshFilter>();
            meshFilter.mesh = mesh;

            var indices = new MeshIndices {
                Vertices = new List<Vector3>(),
                Triangles = new List<int>(),
                Normals = new List<Vector3>()
            };

            float baseRadius = VisualizationService.GetLayerSphereRadius(_visualizationContext, VisualizationLayer.Analysis);
            float extension = baseRadius * 1.15f;
            Vector3 northPole = (_axisDefinition.Axis * extension).ToVector3();
            Vector3 southPole = (-_axisDefinition.Axis * extension).ToVector3();

            Vector3 direction = _axisDefinition.Axis.ToVector3();
            float totalLength = Vector3.Distance(northPole, southPole);
            float shaftLength = totalLength - (_axisDefinition.ConeLength * extension);

            Vector3 shaftEnd = southPole + direction * shaftLength;
            MeshBuildingUtils.BuildCylinder(indices, southPole, shaftEnd, _axisDefinition.ShaftRadius * extension, _axisDefinition.Segments);
            MeshBuildingUtils.BuildCone(indices, shaftEnd, northPole, _axisDefinition.ConeRadius * extension, _axisDefinition.Segments);

            mesh.Clear();
            mesh.SetVertices(indices.Vertices);
            mesh.SetTriangles(indices.Triangles, 0);
            mesh.SetNormals(indices.Normals);
            mesh.RecalculateBounds();
        }

        private void BuildMesh2DOuterCircle(Vector2 centre, float lineWidth) {
            float outerRadius = _axisDefinition.ConeRadius * 1.2f;

            if (!_2dOuterCircle) {
                _2dOuterCircle = CreateChild("RotationAxis_2D_OuterCircle_Mesh");
            }

            var outerRenderer = _2dOuterCircle.GetComponent<LineRenderer>() ?? _2dOuterCircle.AddComponent<LineRenderer>();
            MeshBuildingUtils.BuildCircle(outerRenderer, centre, outerRadius, lineWidth, _axisDefinition.Segments);
        }

        private void BuildMesh2DInnerCircle(Vector2 centre, float lineWidth) {
            float innerRadius = _axisDefinition.ConeRadius * 0.6f;

            if (!_2dInnerCircle) {
                _2dInnerCircle = CreateChild("RotationAxis_2D_InnerCircle_Mesh");
            }

            var innerRenderer = _2dInnerCircle.GetComponent<LineRenderer>() ?? _2dInnerCircle.AddComponent<LineRenderer>();
            MeshBuildingUtils.BuildCircle(innerRenderer, centre, innerRadius, lineWidth, _axisDefinition.Segments);
        }
    }
}
