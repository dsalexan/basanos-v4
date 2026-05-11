using Basanos.Runtime.Visualization;
using Basanos.Utilities.Unity;
using Basanos.Utilities.Utilities.Unity;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Renderer {
    public class RotationCircleBuilder : MeshBuilder {
        private VisualizationContext _visualizationContext;
        private GreatCircleDefinition _greatCircleDefinition;

        public void Build(VisualizationContext visualizationContext, GreatCircleDefinition greatCircleDefinition, Color color) {
            _visualizationContext = visualizationContext;
            _greatCircleDefinition = greatCircleDefinition;

            BuildMesh();
            AssignMaterials(color);
        }

        public void BuildMesh() {
            if (_visualizationContext.IsSphere) {
                transform.localPosition = Vector3.zero;
                BuildMesh3DRotationCircle();
                return;
            }

            transform.localPosition = new Vector3(
                0f,
                0f,
                VisualizationService.GetLayerMapDepth(_visualizationContext, VisualizationLayer.Analysis));

            BuildMesh2DRotationCircle();
        }

        public void AssignMaterials(Color color) {
            var lineRenderers = gameObject.GetComponents<LineRenderer>();
            Color halfOpaqueColor = color;
            halfOpaqueColor.a = 0.5f;

            foreach (var lineRenderer in lineRenderers) {
                if (lineRenderer == null) {
                    continue;
                }

                var mat = CreateMaterial("RotationCircle_Line_Material", MaterialUtils.GetSpriteMaterial());
                MaterialUtils.EnableTransparency(mat);
                mat.color = halfOpaqueColor;
                lineRenderer.sharedMaterial = mat;
                lineRenderer.startColor = halfOpaqueColor;
                lineRenderer.endColor = halfOpaqueColor;
                lineRenderer.enabled = true;
            }
        }

        private void BuildMesh3DRotationCircle() {
            var lineRenderer = gameObject.GetComponent<LineRenderer>() ?? gameObject.AddComponent<LineRenderer>();

            MeshBuildingUtils.BuildGreatCircle(
                lineRenderer,
                _greatCircleDefinition.Axis.ToVector3(),
                _greatCircleDefinition.Point.ToVector3(),
                _greatCircleDefinition.Radius,
                _greatCircleDefinition.LineWidth,
                _greatCircleDefinition.Segments);
        }

        private void BuildMesh2DRotationCircle() {
            // Full Mollweide rotation-circle rendering is still deferred, but projection state now
            // comes from the shared visualization context so the 2D fallback cannot drift.
            var lineRenderer = gameObject.GetComponent<LineRenderer>();
            if (lineRenderer != null) {
                lineRenderer.enabled = false;
            }
        }
    }
}
